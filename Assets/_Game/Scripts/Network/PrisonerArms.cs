using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the Prisoner's arms follow their controllers: the hands go where the controllers are, the elbows
/// and shoulders follow, and the fingers close with the grip (index finger: the trigger).
/// Both players see it. The Prisoner sees only their own arms, because the rest of their body would block
/// the view. The controllers and buttons are already synced (FusionNetworkPlayer), so this syncs nothing.
/// Setup: nothing in the scene, NetworkAvatarBody adds it. The Prisoner's model file (Prisoner Character)
/// needs Read/Write ticked (Inspector > Model), or the Prisoner keeps seeing the old hands.
/// </summary>
public class PrisonerArms : MonoBehaviour
{
    /// <summary>True while this headset's player sees their own arms, so the old hand models stay off.</summary>
    public static bool ShowingOwnArms { get; private set; }

    // Where the wrist is from the controller (m), measured from the old hand models. X is for the left hand.
    private static readonly Vector3 WristFromController = new Vector3(0.024f, 0f, -0.05f);

    // The Prisoner's own view: where the shoulders are from the eyes (m).
    private const float ShouldersBelowEyes = 0.22f;
    private const float ShouldersBehindEyes = 0.06f;

    private const float MaxStretch = 1.4f;     // arms grow up to this much for players with longer arms
    private const float MinHandFromHead = 0.1f; // closer than this = not tracked (e.g. the Editor, no headset)
    private const float RelaxedCurl = 0.25f;   // how closed the hand is with nothing pressed
    private const float CurlSpeed = 8f;
    private const float StartDelay = 0.5f;     // lets NetworkAvatarBody measure the body's height first

    // Degrees each finger joint bends in a full fist, from the knuckle to the tip.
    private static readonly float[] FistAngles = { 65f, 85f, 50f };

    private class Arm
    {
        public bool left;
        public Transform upper, lower, hand;
        public Vector3 lowerRest, handRest;       // joint positions at the arm's normal length
        public Quaternion handFrame;              // in the hand bone's space: forward = fingers, up = back of the hand
        public Transform[] fingers = new Transform[15]; // thumb, index, middle, ring, little; 3 joints each
        public Quaternion[] fingerRest = new Quaternion[15];
        public Animator input;                    // holds this hand's synced Grip and Trigger
        public Transform target;                  // the controller, or its synced copy on the other headset
        public float grip, trigger;
    }

    private Arm[] arms;
    private Transform body;
    private Transform head;
    private bool own;
    private GameObject ownArms;
    private float startTime;

    /// <summary>Connects the arms to the body. False if the model has no arm bones.</summary>
    public bool SetUp(FusionNetworkPlayer player, GameObject bodyModel, bool isOwn)
    {
        if (arms != null) return true; // already done
        var animator = bodyModel.GetComponentInChildren<Animator>();
        if (player == null || animator == null || !animator.isHuman) return false;

        var left = FindArm(animator, true);
        var right = FindArm(animator, false);
        if (left == null || right == null) return false;

        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        body = bodyModel.transform;
        own = isOwn;
        left.input = player.leftHandAnimator;
        right.input = player.rightHandAnimator;
        head = player.head;
        left.target = player.leftHand;
        right.target = player.rightHand;

        if (own)
        {
            // Only in the house: the menus keep their controllers. Our own controllers are used directly,
            // because the synced copies lag a little behind.
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig == null || FindFirstObjectByType<GrannyHandsSwitch>() == null) return false;
            head = rig.transform.Find("Camera Offset/Main Camera");
            left.target = rig.transform.Find("Camera Offset/Left Controller");
            right.target = rig.transform.Find("Camera Offset/Right Controller");
            if (head == null || left.target == null || right.target == null) return false;
            ownArms = MakeOwnArms(bodyModel, left.upper, right.upper);
            if (ownArms == null) return false;
            ShowingOwnArms = true;
        }

        arms = new[] { left, right };
        startTime = Time.time + StartDelay;
        return true;
    }

    /// <summary>The Prisoner died: the arms fall with the body.</summary>
    public void Stop()
    {
        enabled = false;
        if (ownArms != null) ownArms.SetActive(false);
    }

    private void OnDestroy()
    {
        if (own) ShowingOwnArms = false;
    }

    // After the walk animation has posed the body for this frame.
    private void LateUpdate()
    {
        if (arms == null || Time.time < startTime) return;
        if (own) PutShouldersUnderEyes();
        foreach (var arm in arms) MoveArm(arm);
    }

    // Our own body is invisible except the arms, so it can hang from the head instead of standing on the
    // floor. That way the shoulders are right for any player height, and when crouching.
    private void PutShouldersUnderEyes()
    {
        var yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
        body.rotation = yaw;
        Vector3 shoulders = (arms[0].upper.position + arms[1].upper.position) / 2f;
        Vector3 wanted = head.position + Vector3.down * ShouldersBelowEyes - yaw * Vector3.forward * ShouldersBehindEyes;
        body.position += wanted - shoulders;
    }

    private void MoveArm(Arm arm)
    {
        arm.lower.localPosition = arm.lowerRest;
        arm.hand.localPosition = arm.handRest;

        // No controller (asleep, or the Editor without a headset): the arm just hangs.
        bool tracked = arm.target.gameObject.activeInHierarchy &&
            Vector3.Distance(arm.target.position, head.position) > MinHandFromHead;
        if (tracked) ReachFor(arm);
        CurlFingers(arm, tracked);
    }

    /// <summary>Where the wrist of the hand holding this controller is.</summary>
    public static Vector3 WristPosition(Transform controller, bool left)
    {
        Vector3 offset = WristFromController;
        if (!left) offset.x = -offset.x;
        return controller.position + controller.rotation * offset;
    }

    private void ReachFor(Arm arm)
    {
        Quaternion controller = arm.target.rotation;
        Vector3 wrist = WristPosition(arm.target, arm.left);

        // The elbow's place: the two arm bones and the shoulder-to-wrist line make a triangle.
        Vector3 shoulder = arm.upper.position;
        float upperLength = Vector3.Distance(shoulder, arm.lower.position);
        float lowerLength = Vector3.Distance(arm.lower.position, arm.hand.position);
        Vector3 reach = wrist - shoulder;
        float distance = Mathf.Max(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f);
        Vector3 direction = reach.normalized;

        float stretch = Mathf.Clamp(distance / ((upperLength + lowerLength) * 0.999f), 1f, MaxStretch);
        upperLength *= stretch;
        lowerLength *= stretch;
        distance = Mathf.Min(distance, (upperLength + lowerLength) * 0.999f);
        wrist = shoulder + direction * distance;

        float along = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) / (2f * distance);
        float outwards = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        // Elbows point down, a little out to the side and back.
        Vector3 elbowHint = -body.up + body.right * (arm.left ? -0.5f : 0.5f) - body.forward * 0.3f;
        Vector3 elbow = shoulder + direction * along + Vector3.ProjectOnPlane(elbowHint, direction).normalized * outwards;

        arm.upper.rotation = Quaternion.FromToRotation(arm.lower.position - shoulder, elbow - shoulder) * arm.upper.rotation;
        arm.lower.position = elbow;
        arm.lower.rotation = Quaternion.FromToRotation(arm.hand.position - elbow, wrist - elbow) * arm.lower.rotation;
        arm.hand.position = wrist;

        // Fingers forward along the controller, palms facing each other (like the old hand models).
        Quaternion handRotation = controller * Quaternion.LookRotation(Vector3.forward, arm.left ? Vector3.left : Vector3.right)
            * Quaternion.Inverse(arm.handFrame);

        // Turning the wrist turns the forearm half as much, so the skin doesn't twist like a sweet wrapper.
        Vector3 forearm = (wrist - elbow).normalized;
        arm.lower.rotation = Quaternion.AngleAxis(TwistAround(forearm, handRotation * Quaternion.Inverse(arm.hand.rotation)) / 2f, forearm)
            * arm.lower.rotation;
        arm.hand.SetPositionAndRotation(wrist, handRotation);
    }

    // How many degrees (-180 to 180) this rotation turns around the axis.
    private static float TwistAround(Vector3 axis, Quaternion rotation)
    {
        float along = Vector3.Dot(new Vector3(rotation.x, rotation.y, rotation.z), axis);
        return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, rotation.w) * Mathf.Rad2Deg);
    }

    private static void CurlFingers(Arm arm, bool tracked)
    {
        float grip = tracked && arm.input != null ? arm.input.GetFloat("Grip") : 0f;
        float trigger = tracked && arm.input != null ? arm.input.GetFloat("Trigger") : 0f;
        arm.grip = Mathf.MoveTowards(arm.grip, grip, CurlSpeed * Time.deltaTime);
        arm.trigger = Mathf.MoveTowards(arm.trigger, trigger, CurlSpeed * Time.deltaTime);

        Quaternion frame = arm.hand.rotation * arm.handFrame;
        Vector3 fingersForward = frame * Vector3.forward, palm = frame * Vector3.down;
        Vector3 bendAxis = Vector3.Cross(fingersForward, palm);
        Vector3 thumbSide = frame * (arm.left ? Vector3.right : Vector3.left);
        Vector3 thumbAxis = Vector3.Cross(thumbSide, palm);

        for (int i = 0; i < arm.fingers.Length; i++)
        {
            var joint = arm.fingers[i];
            if (joint == null) continue;
            int finger = i / 3;
            joint.localRotation = arm.fingerRest[i];
            float closed = Mathf.Lerp(RelaxedCurl, 1f, finger == 1 ? arm.trigger : arm.grip);
            if (finger > 0) joint.rotation = Quaternion.AngleAxis(FistAngles[i % 3] * closed, bendAxis) * joint.rotation;
            else if (i < 2) joint.rotation = Quaternion.AngleAxis(25f * closed, thumbAxis) * joint.rotation;
        }
    }

    private static Arm FindArm(Animator animator, bool left)
    {
        var arm = new Arm
        {
            left = left,
            upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
            lower = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm),
            hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
        };
        if (arm.upper == null || arm.lower == null || arm.hand == null) return null;
        arm.lowerRest = arm.lower.localPosition;
        arm.handRest = arm.hand.localPosition;

        // Unity lists the finger bones in order: thumb, index, middle, ring, little, 3 joints each.
        int first = (int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal);
        for (int i = 0; i < arm.fingers.Length; i++)
        {
            arm.fingers[i] = animator.GetBoneTransform((HumanBodyBones)(first + i));
            if (arm.fingers[i] != null) arm.fingerRest[i] = arm.fingers[i].localRotation;
        }
        Transform index = arm.fingers[3], middle = arm.fingers[6], little = arm.fingers[12];
        if (index == null || middle == null || little == null) return null;

        // Work out which way the hand bone points from where its knuckles are.
        Vector3 fingersForward = middle.position - arm.hand.position;
        Vector3 palm = Vector3.Cross(fingersForward, little.position - index.position) * (left ? 1f : -1f);
        arm.handFrame = Quaternion.Inverse(arm.hand.rotation) * Quaternion.LookRotation(fingersForward, -palm);
        return arm;
    }

    // A copy of the body with everything but the arms cut away, moved by the same bones.
    private GameObject MakeOwnArms(GameObject bodyModel, Transform leftUpper, Transform rightUpper)
    {
        var source = bodyModel.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var mesh = source != null ? source.sharedMesh : null;
        if (mesh == null || !mesh.isReadable)
        {
            Debug.LogWarning("[PrisonerArms] Tick Read/Write on the Prisoner Character model to see your own arms.");
            return null;
        }

        var bones = source.bones;
        var weights = mesh.boneWeights;
        var isArm = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            isArm[i] = bones[i] != null && (bones[i].IsChildOf(leftUpper) || bones[i].IsChildOf(rightUpper));

        var armsMesh = Instantiate(mesh);
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var all = mesh.GetTriangles(sub);
            var kept = new List<int>();
            for (int t = 0; t < all.Length; t += 3)
            {
                // boneIndex0 is the bone that moves this point the most.
                if (!isArm[weights[all[t]].boneIndex0] || !isArm[weights[all[t + 1]].boneIndex0] || !isArm[weights[all[t + 2]].boneIndex0]) continue;
                kept.Add(all[t]);
                kept.Add(all[t + 1]);
                kept.Add(all[t + 2]);
            }
            armsMesh.SetTriangles(kept, sub, false);
        }

        // Not under the body: NetworkAvatarBody hides everything there on our own headset.
        var go = new GameObject("My Arms") { layer = source.gameObject.layer };
        go.transform.SetParent(transform, false);
        var arms = go.AddComponent<SkinnedMeshRenderer>();
        arms.sharedMesh = armsMesh;
        arms.bones = bones;
        arms.rootBone = source.rootBone;
        arms.sharedMaterials = source.sharedMaterials;
        arms.material.SetFloat("_Cull", 0f); // draw the inside too, so the cut sleeve isn't see-through
        arms.updateWhenOffscreen = true;
        arms.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
}
