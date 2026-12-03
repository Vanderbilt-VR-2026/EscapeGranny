using UnityEngine;
using Unity.XR.CoreUtils;

/// <summary>
/// Put on an empty object OUTSIDE the door with a Box Collider set to Is Trigger.
/// When the player walks into it (after the door is open) the congratulations panel appears in front of them,
/// and the round timer at the top of their view stops and disappears.
/// Online the box isn't used: the Prisoner being anywhere outside the front door ends the round as a win for
/// them, on both headsets (NetworkRoleSelect), however fast they ran out.
/// </summary>
[RequireComponent(typeof(Collider))]
public class EscapeExit : MonoBehaviour
{
    [SerializeField] EscapeDoor door;
    [Tooltip("World Space canvas with the 'Congratulations' text. Leave it disabled in the scene.")]
    [SerializeField] GameObject congratsPanel;
    [SerializeField] float distanceInFront = 1.8f;
    [SerializeField] float heightOffset = 0f;
    [SerializeField] AudioSource successSound;

    bool shown;

    /// <summary>Fired once when the prisoner escapes (e.g. HouseAmbience fades out).</summary>
    public static event System.Action Escaped;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Start()
    {
        if (congratsPanel != null) congratsPanel.SetActive(false);
    }

    const float PastDoor = 0.5f;    // metres past the front door that count as outside
    const float UpperFloorY = 3f;   // heads above this are upstairs, not outside

    // Online: is the Prisoner's head outside the house?
    void Update()
    {
        var online = NetworkRoleSelect.Instance;
        if (shown || online == null || !online.IsReady) return;
        if (door != null && !door.IsOpening) return;
        if (online.RoleOf(online.Runner.LocalPlayer) != PlayerRole.Prisoner) return; // Granny can't escape

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 head = cam.transform.position;
        if (head.z < GrannyStaysInside.FrontDoorZ + PastDoor || head.y > UpperFloorY) return;

        shown = true;
        Escaped?.Invoke();
        if (successSound != null) successSound.Play();
        online.RequestEndRound(RoundResult.PrisonerWon);
    }

    // Also checked while standing in it: the player can get here before the door has finished swinging open.
    void OnTriggerStay(Collider other) => OnTriggerEnter(other);

    void OnTriggerEnter(Collider other)
    {
        if (shown) return;
        if (door != null && !door.IsOpen) return;
        if (other.GetComponentInParent<XROrigin>() == null && !other.CompareTag("Player")) return;

        var online = NetworkRoleSelect.Instance;
        if (online != null && online.IsReady) return; // Update handles it

        Show();
    }

    [ContextMenu("Show")]
    public void Show()
    {
        shown = true;
        Escaped?.Invoke();
        // The round is over: take the countdown off the player's view.
        if (RoundTimer.Instance != null) RoundTimer.Instance.Hide();
        if (successSound != null) successSound.Play();
        if (congratsPanel == null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 pos = cam.transform.position + flat * distanceInFront;
            pos.y = cam.transform.position.y + heightOffset;
            congratsPanel.transform.position = pos;
            congratsPanel.transform.rotation = Quaternion.LookRotation(flat, Vector3.up);   // text faces the player
        }
        congratsPanel.SetActive(true);
    }
}
