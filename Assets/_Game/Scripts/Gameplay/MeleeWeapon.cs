using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Lets the knife and axe hurt the Prisoner: a hit counts when the held weapon touches the
/// Prisoner while swinging faster than Min Swing Speed, at most once per Attack Cooldown (10 s on every weapon).
/// Only the headset holding the weapon checks hits (the other player just sees it move).
/// Balance (set in the Inspector):
///   Knife: Min Swing Speed 1.5 (quick)
///   Axe:   Min Swing Speed 2.5 (needs a real swing)
/// Both kill in two hits.
/// Setup: put this on Knife_Root and Axe_Root (next to XRGrabInteractable and the Rigidbody).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class MeleeWeapon : MonoBehaviour
{
    [Tooltip("Damage of each hit (the Prisoner has 6 health, so 2 hits kill).")]
    [SerializeField, Min(1)] private int hitDamage = 3;
    [Tooltip("How fast the weapon must be moving to count as a hit (m/s). Higher = needs a bigger swing.")]
    [SerializeField, Min(0f)] private float minSwingSpeed = 1.5f;
    [Tooltip("Seconds after a hit before this weapon can hit again. A miss does not start it.")]
    [SerializeField, Min(0f)] private float attackCooldown = 10f;

    private XRGrabInteractable grab;
    private Vector3 lastPosition;
    private float speed;
    private float lastHitTime = -999f;

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        lastPosition = transform.position;
    }

    // Measured from movement, because a held weapon's Rigidbody often reports no velocity.
    private void FixedUpdate()
    {
        speed = (transform.position - lastPosition).magnitude / Time.fixedDeltaTime;
        lastPosition = transform.position;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!grab.isSelected || speed < minSwingSpeed || Time.time - lastHitTime < attackCooldown) return;
        if (PlayerHitbox.TryHit(other, hitDamage, other.ClosestPoint(transform.position)))
        {
            lastHitTime = Time.time;
            Debug.Log($"[MeleeWeapon] {name} hit the Prisoner at {speed:0.0} m/s");
        }
    }
}
