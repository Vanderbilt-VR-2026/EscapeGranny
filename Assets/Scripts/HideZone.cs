using UnityEngine;
using UnityEngine.Events;

// Put this on an empty object INSIDE the locker that has a Box Collider with "Is Trigger" ticked.
// The player counts as hidden while their HEAD (the camera) is inside that box.
[RequireComponent(typeof(Collider))]
public class HideZone : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;   // leave empty to use Camera.main
    [SerializeField] private Door lockerDoor;       // the locker's Door.cs (on its pivot). Empty = hidden whenever inside.

    [Header("Events (close the door, fade the screen, play a sound...)")]
    [SerializeField] private UnityEvent onEnter;
    [SerializeField] private UnityEvent onExit;

    // Enemy AI can read this: if (HideZone.PlayerHidden) ignore the player.
    // A counter is used so several lockers or beds can each have their own zone.
    private static int zonesContainingPlayer;
    public static bool PlayerHidden => zonesContainingPlayer > 0;

    private Collider zone;
    private bool isInside;

    private void Awake()
    {
        zone = GetComponent<Collider>();
        zone.isTrigger = true;
    }

    private void Start()
    {
        if (playerCamera == null) playerCamera = Camera.main;
    }

    private void Update()
    {
        if (playerCamera == null) return;

        Vector3 head = playerCamera.transform.position;

        // ClosestPoint returns the point itself when it is inside the collider.
        bool headInside = zone.ClosestPoint(head) == head;

        // Hidden only while the head is inside AND the locker door is closed.
        bool shouldBeHidden = headInside && (lockerDoor == null || lockerDoor.IsClosed);

        if (shouldBeHidden == isInside) return;

        isInside = shouldBeHidden;
        zonesContainingPlayer += isInside ? 1 : -1;

        SetNetworkHidden(isInside);

        if (isInside) onEnter.Invoke();
        else onExit.Invoke();
    }

    // Tells the network that the LOCAL player is (or is no longer) hidden.
    // PlayerHideState.IsHidden is [Networked], so every other client updates automatically.
    private void SetNetworkHidden(bool hidden)
    {
        PlayerHideState net = PlayerHideState.LocalPlayer;
        if (net == null) return; // the networked player hasn't spawned yet

        if (hidden) net.RequestHide();
        else net.RequestUnhide();
    }

    private void OnDisable()
    {
        if (isInside)
        {
            isInside = false;
            zonesContainingPlayer = Mathf.Max(0, zonesContainingPlayer - 1);
            SetNetworkHidden(false);
        }
    }
}
