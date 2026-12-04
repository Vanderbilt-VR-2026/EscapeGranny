using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Points Granny's arms at her controllers, so the Prisoner sees her raise the axe or aim the gun.
/// Her model has no skeleton, so each arm swings from the shoulder in one stiff piece and gets shorter or
/// longer to reach the hand. The model's own hands are cut off, because the hand models holding the
/// weapon (NetworkAvatarBody copies them) take their place.
/// Setup: nothing in the scene, NetworkAvatarBody adds it. The GrannyAvatar model file needs Read/Write
/// ticked (Inspector > Model), or her arms stay still.
/// </summary>
public class GrannyArms : MonoBehaviour
{
    // How far down the arm piece these are (0 = top of the shoulder, 1 = fingertips), measured from the model.
    private const float ShoulderEnd = 0.1f;
    private const float WristStart = 0.74f;
    private const float WristEnd = 0.8f;

    private const float MinLength = 0.5f, MaxLength = 1.5f; // compared to the arm's normal length
    private const float MinHandFromHead = 0.1f; // closer than this = not tracked (e.g. the Editor, no headset)
    private const float StartDelay = 0.5f;      // lets NetworkAvatarBody measure the body first

    private class Arm
    {
        public bool left;
        public Transform target;
        public Transform pivot;            // at the shoulder, pointing down the arm
        public Quaternion restRotation;    // in the body's space
        public float restLength;           // in the body's space
    }

    private readonly List<Arm> arms = new List<Arm>();
    private Transform body, head;
    private float startTime;

    /// <summary>Finds the arm pieces and connects them to the (synced) controllers.</summary>
    public void SetUp(FusionNetworkPlayer player, GameObject bodyModel)
    {
        body = bodyModel.transform;
        head = player.head;
        // The model faces backwards in its file, so its "LeftArm" is on her right.
        AddArm("RightArm", true, player.leftHand);
        AddArm("LeftArm", false, player.rightHand);
        startTime = Time.time + StartDelay;
    }

    private void AddArm(string pieceName, bool left, Transform target)
    {
        var piece = body.Find(pieceName);
        var filter = piece != null ? piece.GetComponent<MeshFilter>() : null;
        if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
        {
            Debug.LogWarning($"[GrannyArms] {pieceName} can't move. Tick Read/Write on the GrannyAvatar model.");
            return;
        }

        var mesh = Instantiate(filter.sharedMesh);
        var points = mesh.vertices;
        float top = mesh.bounds.max.y, height = mesh.bounds.size.y;
        float Down(Vector3 p) => (top - p.y) / height;
        Vector3 shoulder = piece.TransformPoint(Middle(points, p => Down(p) < ShoulderEnd));
        Vector3 wrist = piece.TransformPoint(Middle(points, p => Down(p) > WristStart && Down(p) < WristEnd));

        // Cut the hand off.
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var all = mesh.GetTriangles(sub);
            var kept = new List<int>();
            for (int t = 0; t < all.Length; t += 3)
            {
                if (Down(points[all[t]]) > WristEnd || Down(points[all[t + 1]]) > WristEnd || Down(points[all[t + 2]]) > WristEnd) continue;
                kept.Add(all[t]);
                kept.Add(all[t + 1]);
                kept.Add(all[t + 2]);
            }
            mesh.SetTriangles(kept, sub, false);
        }
        filter.sharedMesh = mesh;

        var pivot = new GameObject(pieceName + " Pivot").transform;
        pivot.SetParent(body, false);
        pivot.SetPositionAndRotation(shoulder, Quaternion.LookRotation(wrist - shoulder, body.forward));
        piece.SetParent(pivot, true);

        arms.Add(new Arm
        {
            left = left,
            target = target,
            pivot = pivot,
            restRotation = pivot.localRotation,
            restLength = body.InverseTransformVector(wrist - shoulder).magnitude,
        });
    }

    private static Vector3 Middle(Vector3[] points, System.Predicate<Vector3> include)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (var p in points)
        {
            if (!include(p)) continue;
            sum += p;
            count++;
        }
        return sum / Mathf.Max(1, count);
    }

    private void LateUpdate()
    {
        if (Time.time < startTime) return;
        foreach (var arm in arms)
        {
            arm.pivot.localRotation = arm.restRotation;
            arm.pivot.localScale = Vector3.one;
            if (Vector3.Distance(arm.target.position, head.position) < MinHandFromHead) continue;

            Vector3 reach = PrisonerArms.WristPosition(arm.target, arm.left) - arm.pivot.position;
            arm.pivot.rotation = Quaternion.FromToRotation(arm.pivot.forward, reach) * arm.pivot.rotation;
            float length = body.InverseTransformVector(reach).magnitude / arm.restLength;
            arm.pivot.localScale = new Vector3(1f, 1f, Mathf.Clamp(length, MinLength, MaxLength));
        }
    }
}
