using UnityEngine;

/// <summary>
/// Keeps Granny inside the house: she can't go through the front door, even when it's open. If her head
/// passes the doorway (walking with the thumbstick, teleporting or stepping forward for real), her rig is
/// moved straight back. The front door is the only way out, so only the front wall needs checking.
/// Setup: nothing. NetworkRoleSelect adds it to Granny's own rig when the round starts.
/// </summary>
public class GrannyStaysInside : MonoBehaviour
{
    /// <summary>The front wall and its doorway (z, m). Past this is outside.</summary>
    public const float FrontDoorZ = 14f;

    private const float StopBefore = 0.25f; // her head stops this far inside the doorway

    private Transform head;
    private CharacterController body;

    private void Start()
    {
        var cam = GetComponentInChildren<Camera>();
        head = cam != null ? cam.transform : null;
        body = GetComponent<CharacterController>();
    }

    // After this frame's movement, so she never sees herself outside.
    private void LateUpdate()
    {
        if (head == null) return;
        float over = head.position.z - (FrontDoorZ - StopBefore);
        if (over <= 0f) return;

        // A CharacterController ignores direct position changes while enabled, so switch it off for the move.
        if (body != null) body.enabled = false;
        transform.position += Vector3.back * over;
        if (body != null) OfflineGameLauncher.ReEnableBody(body);
    }
}
