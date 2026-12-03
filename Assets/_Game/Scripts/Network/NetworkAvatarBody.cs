using Fusion;
using UnityEngine;

/// <summary>
/// Swaps the Network Player's dummy body for the Granny or Prisoner model, so the other player sees
/// who they're up against.
/// The owner decides the role when the avatar spawns and shares it; every headset then shows the
/// matching model and keeps it standing on the floor under the player's (already synced) head. No
/// extra position syncing is needed. Feet go on the floor, not a fixed distance below the head, so a
/// crouching player (or the Editor with no headset, whose head sits at floor level) doesn't sink
/// through the floor.
/// Role: GameSession.SelectedRole if the menu set one. The networked lobby has no role menu yet, so
/// until it does, the first player in the room (the master client) is Granny and the other the Prisoner.
/// Setup: put this on the Network Player root (next to FusionNetworkPlayer). Drag the Head child into
/// Head, the two models (children of Network Player) into Granny Body / Prisoner Body, and the dummy
/// parts to hide (Neck, and Head's visual) into Dummy Parts. Hands stay as they are.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkAvatarBody : NetworkBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField] private GameObject grannyBody;
    [SerializeField] private GameObject prisonerBody;
    [Tooltip("Dummy shapes hidden once a real body is showing (e.g. Neck, the head sphere). Not the hands.")]
    [SerializeField] private GameObject[] dummyParts;
    [Tooltip("Granny's height in the game (m). The model is scaled to this, whatever size its file is. 0 = keep the file's size.")]
    [SerializeField, Min(0f)] private float grannyHeight = 1.65f;
    [Tooltip("The Prisoner's height in the game (m). 0 = keep the file's size.")]
    [SerializeField, Min(0f)] private float prisonerHeight = 1.75f;
    [Tooltip("Granny's walk speed compared to the Prisoner's (the game rules say 0.75).")]
    [SerializeField, Range(0.3f, 1.5f)] private float grannySpeed = 0.75f;
    [Tooltip("How far down from the head to look for the floor (m).")]
    [SerializeField, Min(1f)] private float floorSearchDistance = 4f;

    // The shared role. Fusion copies it to the other player; OnChangedRender swaps the model when it arrives.
    [Networked, OnChangedRender(nameof(ApplyRole))]
    public PlayerRole Role { get; private set; }

    // Point on the floor under this player's head, updated every frame. PrisonerHealth puts the hitbox here.
    public Vector3 FeetPosition { get; private set; }

    [Tooltip("Seconds the body takes to fall to the floor when the Prisoner dies.")]
    [SerializeField, Min(0.1f)] private float fallSeconds = 0.8f;

    // The Prisoner's animator values (Tools > Escape Granny > Set Up Prisoner Animations adds them).
    public const string SpeedParameter = "Speed";
    public const string WalkRateParameter = "WalkRate";
    public const string DeathState = "Death";
    [Tooltip("Speed (m/s) at which the walk animation's feet match the floor. Higher = slower legs.")]
    [SerializeField, Min(0.1f)] private float walkAnimationSpeed = 1.5f;

    private Animator walkAnimator; // null if this body has no walk animation (Granny has no skeleton)
    private Vector3 lastFeet;
    private Vector3 walkVelocity;

    private GameObject activeBody;
    private bool fallen; // dead: the body lies where it fell instead of following the head
    private float pivotAboveFeet; // the model's pivot can be at its feet or its middle
    private Vector3 bodyCentre;    // where the middle of the model is from its pivot (Granny's is off to the side)
    private float bodyYaw;         // extra turn for a model that faces backwards in its file (Granny's does)
    private readonly RaycastHit[] floorHits = new RaycastHit[8];
    // Renderers kept switched off: the dummy shapes everywhere, plus our own body on our own headset.
    // Re-checked every frame because PlayerHideState switches all renderers back on (see LateUpdate).
    private readonly System.Collections.Generic.List<Renderer> keepHidden = new System.Collections.Generic.List<Renderer>();

    private FusionNetworkPlayer networkPlayer;
    private bool blueHandsHidden;
    private GameObject copiedLeftHand, copiedRightHand; // the role's hand models, on the other player's avatar
    private PlayerHideState hideState;
    private PrisonerArms arms; // null unless this body's arms follow the controllers

    public override void Spawned()
    {
        // FusionNetworkPlayer keeps Ground Contact (an old floor marker) at height 0 under the head, and it
        // has a solid collider: the player ends up standing on their own marker, so they can't walk down
        // the basement stairs (they float out at ground level). The real bodies replace the marker, so
        // turn its collider off and hide it.
        var player = GetComponent<FusionNetworkPlayer>();
        var groundContact = player != null ? player.GroundContact : null;
        if (groundContact != null)
            foreach (var col in groundContact.GetComponentsInChildren<Collider>(true)) col.enabled = false;

        if (HasStateAuthority)
        {
            Role = PickRole();
            PlayerSpeed.ResetAll(); // new round: nothing carried over from the last one
        }
        ApplyRole();
    }

    private PlayerRole PickRole()
    {
        // Networked start menu: the role this player claimed there.
        var select = NetworkRoleSelect.Instance;
        if (select != null && select.IsReady)
        {
            var claimed = select.RoleOf(Runner.LocalPlayer);
            if (claimed != PlayerRole.None) return claimed;
        }
        if (GameSession.Instance != null && GameSession.Instance.SelectedRole != PlayerRole.None)
            return GameSession.Instance.SelectedRole;
        return Runner.IsSharedModeMasterClient ? PlayerRole.Granny : PlayerRole.Prisoner;
    }

    private void ApplyRole()
    {
        if (grannyBody != null) grannyBody.SetActive(Role == PlayerRole.Granny);
        if (prisonerBody != null) prisonerBody.SetActive(Role == PlayerRole.Prisoner);
        activeBody = Role == PlayerRole.Granny ? grannyBody : Role == PlayerRole.Prisoner ? prisonerBody : null;
        if (activeBody == null) return;

        ScaleToHeight(activeBody, Role == PlayerRole.Granny ? grannyHeight : prisonerHeight);
        pivotAboveFeet = MeasurePivotAboveFeet(activeBody);
        bodyYaw = 0f;
        bodyCentre = Vector3.zero;
        if (Role == PlayerRole.Granny)
        {
            bodyYaw = 180f;
            var model = activeBody.transform;
            bodyCentre = Quaternion.Inverse(model.rotation) * (MeasureBounds(activeBody).center - model.position);
            bodyCentre.y = 0f;
        }

        // Imported character meshes can carry wrong bounds, so Unity thinks they're off-screen and
        // skips drawing them. Always draw the body (it's only one model per player).
        foreach (var skinned in activeBody.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            skinned.updateWhenOffscreen = true;

        walkAnimator = activeBody.GetComponentInChildren<Animator>();
        if (walkAnimator != null && (walkAnimator.runtimeAnimatorController == null ||
            !System.Array.Exists(walkAnimator.parameters, p => p.name == SpeedParameter))) walkAnimator = null;

        // The dummy shapes would poke out of the model, so hide them everywhere.
        keepHidden.Clear();
        foreach (var part in dummyParts)
            if (part != null) keepHidden.AddRange(part.GetComponentsInChildren<Renderer>(true));
        var owner = GetComponent<FusionNetworkPlayer>();
        var marker = owner != null ? owner.GroundContact : null;
        if (marker != null) keepHidden.AddRange(marker.GetComponentsInChildren<Renderer>(true));

        if (HasStateAuthority) PlayerSpeed.SetRole(Role == PlayerRole.Granny ? grannySpeed : 1f);

        // On our own headset the model would block the camera, so only the other player sees it.
        if (HasStateAuthority) keepHidden.AddRange(activeBody.GetComponentsInChildren<Renderer>(true));

        // The old blue avatar hands. Our own: always hidden (the rig shows the role's hand models).
        // The other player's: hidden once their role's hand models are copied on (see LateUpdate).
        networkPlayer = GetComponent<FusionNetworkPlayer>();
        blueHandsHidden = false; // keepHidden was just cleared
        if (HasStateAuthority || copiedLeftHand != null) HideBlueHands();

        // The Prisoner's own arms follow the controllers.
        if (Role == PlayerRole.Prisoner && arms == null)
        {
            var newArms = gameObject.AddComponent<PrisonerArms>();
            if (newArms.SetUp(networkPlayer, activeBody, HasStateAuthority)) arms = newArms;
            else Destroy(newArms);
        }
        if (arms != null) HideBlueHands();

        // Granny's arms point at her controllers. Only the other player can see her body.
        if (Role == PlayerRole.Granny && !HasStateAuthority && GetComponent<GrannyArms>() == null)
            gameObject.AddComponent<GrannyArms>().SetUp(networkPlayer, activeBody);

        Debug.Log($"[NetworkAvatarBody] Player {Object.StateAuthority} is {Role}, model {MeasureBounds(activeBody).size.y:0.00} m tall");
    }

    // Every frame on every headset: stand the model on the floor under the head, turned the way the
    // head faces (left/right only, so looking down doesn't tip the body over).
    public override void Render()
    {
        if (activeBody == null || head == null || fallen) return;

        var body = activeBody.transform;
        FeetPosition = new Vector3(head.position.x, FloorBelowHead(), head.position.z);
        body.rotation = Quaternion.Euler(0f, head.eulerAngles.y + bodyYaw, 0f);
        body.position = FeetPosition + Vector3.up * pivotAboveFeet - body.rotation * bodyCentre;
        AnimateWalk(body);
    }

    // Moves the legs while the player moves. Worked out from the head's synced position, so it needs no
    // networking of its own.
    private void AnimateWalk(Transform body)
    {
        Vector3 moved = FeetPosition - lastFeet;
        lastFeet = FeetPosition;
        moved.y = 0f;
        if (walkAnimator == null || Time.deltaTime <= 0f || moved.magnitude > 1f) return; // over 1 m = a teleport

        // Smoothed, because the other player's position arrives in small steps.
        walkVelocity = Vector3.Lerp(walkVelocity, moved / Time.deltaTime, 10f * Time.deltaTime);
        float speed = walkVelocity.magnitude;
        bool backwards = Vector3.Dot(walkVelocity, body.forward) < -0.3f * speed;
        float rate = Mathf.Clamp(speed / walkAnimationSpeed, 0.5f, 2f);
        walkAnimator.SetFloat(SpeedParameter, speed);
        walkAnimator.SetFloat(WalkRateParameter, backwards ? -rate : rate);
    }

    // Death (PrisonerHealth calls this on both headsets): the body stops following the head, plays its
    // death animation and stays on the floor. Without one, it tips over backwards around its feet.
    public void FallOver()
    {
        if (fallen || activeBody == null) return;
        fallen = true;
        if (arms != null) arms.Stop();

        var animator = activeBody.GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(DeathState)))
            animator.CrossFadeInFixedTime(DeathState, 0.15f);
        else
            StartCoroutine(FallRoutine());
    }

    private System.Collections.IEnumerator FallRoutine()
    {
        var body = activeBody.transform;
        var animator = activeBody.GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false; // freeze the idle pose so it doesn't fight the fall

        Vector3 feet = FeetPosition;
        Vector3 axis = body.right; // falling backwards = rotating around the body's left-right line
        float turned = 0f;
        for (float t = 0f; t < fallSeconds; t += Time.deltaTime)
        {
            float target = 90f * Mathf.Pow(t / fallSeconds, 2f); // slow start, fast finish
            body.RotateAround(feet, axis, -(target - turned));
            turned = target;
            yield return null;
        }
        body.RotateAround(feet, axis, -(90f - turned));
    }

    // PlayerHideState switches every renderer under Avatar Visuals back on each frame (in Render), so
    // hide ours again in LateUpdate, which always runs after Fusion's Render. Only ever switches off,
    // so hiding a Prisoner from the other player still works.
    private void LateUpdate()
    {
        if (Object != null && Object.IsValid && !HasStateAuthority && copiedLeftHand == null && arms == null) CopyRoleHands();
        foreach (var r in keepHidden) if (r != null && r.enabled) r.enabled = false;

        // The copied hands aren't in PlayerHideState's list, so hide them with the rest of the body.
        if (copiedLeftHand != null)
        {
            if (hideState == null) hideState = GetComponent<PlayerHideState>();
            bool visible = hideState == null || !hideState.IsHidden;
            if (copiedLeftHand.activeSelf != visible) copiedLeftHand.SetActive(visible);
            if (copiedRightHand != null && copiedRightHand.activeSelf != visible) copiedRightHand.SetActive(visible);
        }
    }

    private void HideBlueHands()
    {
        if (blueHandsHidden || networkPlayer == null) return;
        blueHandsHidden = true;
        if (networkPlayer.leftHand != null) keepHidden.AddRange(networkPlayer.leftHand.GetComponentsInChildren<Renderer>(true));
        if (networkPlayer.rightHand != null) keepHidden.AddRange(networkPlayer.rightHand.GetComponentsInChildren<Renderer>(true));
    }

    // The other player's avatar: copy their role's hand models from this headset's own rig (where
    // GrannyHandsSwitch keeps both roles' hands) onto the avatar's synced hands, in the same pose they
    // have on a controller, then hide the blue hands. Tried each frame until the house's rig exists.
    private void CopyRoleHands()
    {
        if (networkPlayer == null || networkPlayer.leftHand == null || Role == PlayerRole.None) return;
        var switcher = FindFirstObjectByType<GrannyHandsSwitch>();
        if (switcher == null) return;

        copiedLeftHand = CopyHand(switcher.HandModel(Role, true), "XR Origin (XR Rig)/Camera Offset/Left Controller", networkPlayer.leftHand);
        copiedRightHand = CopyHand(switcher.HandModel(Role, false), "XR Origin (XR Rig)/Camera Offset/Right Controller", networkPlayer.rightHand);
        if (copiedLeftHand != null || copiedRightHand != null) HideBlueHands();
    }

    private static GameObject CopyHand(GameObject model, string controllerPath, Transform avatarHand)
    {
        var controller = GameObject.Find(controllerPath);
        if (model == null || controller == null || avatarHand == null) return null;

        // Where the model sits relative to its controller, so it sits the same way on the avatar's hand
        // (the avatar's hand follows that player's controller exactly).
        var c = controller.transform;
        Vector3 localPosition = c.InverseTransformPoint(model.transform.position);
        Quaternion localRotation = Quaternion.Inverse(c.rotation) * model.transform.rotation;
        Vector3 worldScale = model.transform.lossyScale;

        var copy = Instantiate(model, avatarHand);
        copy.name = model.name + " (other player)";
        // Only the looks: no XR scripts, colliders or physics from the rig (scripts first, since a script
        // can require a collider or Rigidbody and block removing it).
        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(script);
        foreach (var col in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        copy.transform.localPosition = localPosition;
        copy.transform.localRotation = localRotation;
        Vector3 parentScale = avatarHand.lossyScale;
        copy.transform.localScale = new Vector3(worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        copy.SetActive(true);
        return copy;
    }

    // Height of the nearest floor under the head. Starts a little above the head, because without a
    // headset (Editor) the head can sit exactly at floor level and a ray starting there misses the floor.
    // Skips this player's own colliders (hands) and triggers.
    private float FloorBelowHead()
    {
        Vector3 from = head.position + Vector3.up * 0.3f;
        int count = Physics.RaycastNonAlloc(from, Vector3.down, floorHits, floorSearchDistance, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue, floorY = head.position.y - 1.6f; // no floor found: assume standing
        for (int i = 0; i < count; i++)
        {
            var hit = floorHits[i];
            if (hit.transform.IsChildOf(transform) || hit.distance >= best) continue;
            best = hit.distance;
            floorY = hit.point.y;
        }
        return floorY;
    }

    // The two model files aren't the same scale (Granny's is much bigger), so size each one to a real
    // person's height. Skipped if the model's measured size makes no sense (bad bounds in the file).
    private static void ScaleToHeight(GameObject model, float height)
    {
        if (height <= 0f) return;
        float current = MeasureBounds(model).size.y;
        if (current < 0.1f || current > 20f) return;
        model.transform.localScale *= height / current;
    }

    private static Bounds MeasureBounds(GameObject model)
    {
        var renderers = model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(model.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // How far the model's pivot is above its feet. A silly result (bad bounds in the model file)
    // falls back to 0, i.e. the pivot is at the feet like most character models.
    private static float MeasurePivotAboveFeet(GameObject model)
    {
        Bounds b = MeasureBounds(model);
        float pivotAboveFeet = model.transform.position.y - b.min.y;
        return pivotAboveFeet > -0.5f && pivotAboveFeet < 1.2f ? pivotAboveFeet : 0f;
    }
}
