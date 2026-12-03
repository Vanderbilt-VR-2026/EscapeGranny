using UnityEngine;

// Attach to "Prisoner Body" in the Network Player prefab.
// Works the same on every client, so nothing extra needs to be synced.
// It measures how fast the (already networked) Head moves along the floor
// and feeds that into the Animator's "Speed" float.
public class AvatarLocomotion : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] Transform head;          // same Head as NetworkAvatarBody
    [SerializeField] string speedParameter = "Speed";
    [SerializeField] float smoothing = 5f;    // higher = snappier, lower = smoother
    [SerializeField] float maxSpeed = 6f;     // ignore teleports / spawn jumps above this

    int speedHash;
    Vector3 lastPos;
    float speed;
    bool hasLast;

    void Awake()
    {
        if (!animator) animator = GetComponentInChildren<Animator>();
        speedHash = Animator.StringToHash(speedParameter);
    }

    void OnEnable() { hasLast = false; }

    void LateUpdate()
    {
        if (!animator || !head) return;

        Vector3 pos = head.position;
        pos.y = 0f; // ignore head bobbing and crouching

        if (!hasLast)
        {
            lastPos = pos;
            hasLast = true;
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float raw = (pos - lastPos).magnitude / dt;
        lastPos = pos;

        if (raw > maxSpeed) raw = 0f; // teleport or respawn, not walking

        speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-smoothing * dt));
        animator.SetFloat(speedHash, speed);
    }
}