using Fusion;
using UnityEngine;

/// <summary>
/// The Prisoner's health (4), shared by both players. To kill: 4 bullets, 2 knife hits, 2 axe hits or 1 bomb
/// up close. Any hit leaves the Prisoner injured and slower; the last one ends the round as a win for Granny (NetworkRoleSelect shows the result and takes both players back to the Lobby).
/// Hiding (PlayerHideState) makes the Prisoner safe from hits, and so does getting out of the front door.
/// Weapons hit an invisible capsule this script keeps on the Prisoner's body (PlayerHitbox).
/// The attacker's headset detects the hit and asks the Prisoner's headset (the owner) to lower the
/// health, so a hit only counts once.
/// Every hit sprays blood where it landed, and the killing hit makes the Prisoner's body fall over,
/// on both headsets (they both see Damage change).
/// Setup: put this on the Network Player prefab root, next to NetworkAvatarBody, and drag a dark red
/// particle material into Blood Material.
/// </summary>
[RequireComponent(typeof(NetworkObject), typeof(NetworkAvatarBody))]
public class PrisonerHealth : NetworkBehaviour
{
    [Tooltip("The Prisoner dies after this much damage (a bullet does 1, a knife or axe hit 2, a close bomb 4).")]
    [SerializeField, Min(1)] private int health = 4;
    [Tooltip("Walk speed while injured, compared to normal (0.8 = 20% slower).")]
    [SerializeField, Range(0.1f, 1f)] private float injuredSpeed = 0.8f;
    [Tooltip("Size of the body that weapons can hit (m).")]
    [SerializeField] private float hitboxHeight = 1.7f;
    [SerializeField] private float hitboxRadius = 0.3f;
    [Tooltip("Material for the blood: Universal Render Pipeline/Particles/Unlit, Surface Type Transparent, white.")]
    [SerializeField] private Material bloodMaterial;
    [Tooltip("While injured, a drop of blood lands on the floor every this many metres walked (a trail Granny can follow).")]
    [SerializeField, Min(0.2f)] private float dripEveryMetres = 1.2f;

    // Where the last hit landed, so both headsets spray blood in the same spot. Set before Damage.
    [Networked] public Vector3 LastHitPoint { get; private set; }

    // How many hits the Prisoner has taken. Fusion copies it to the other player.
    [Networked, OnChangedRender(nameof(OnDamageChanged))]
    public int Damage { get; private set; }

    public bool IsDead => Damage >= health;
    public bool IsInjured => Damage > 0 && !IsDead;

    private NetworkAvatarBody avatar;
    private PlayerHideState hideState;
    private CapsuleCollider hitbox;
    private bool roundEnding;
    private int shownDamage; // the Damage this headset has already shown blood for
    private Vector3 lastDripFeet;
    private float walkedSinceDrip;

    public override void Spawned()
    {
        avatar = GetComponent<NetworkAvatarBody>();
        hideState = GetComponent<PlayerHideState>();

        var go = new GameObject("Prisoner Hitbox");
        go.transform.SetParent(transform, false);
        hitbox = go.AddComponent<CapsuleCollider>();
        hitbox.isTrigger = true;
        hitbox.height = hitboxHeight;
        hitbox.radius = hitboxRadius;
        go.AddComponent<PlayerHitbox>().Health = this;

        if (HasStateAuthority) PlayerSpeed.SetInjured(1f);
        shownDamage = Damage;
    }

    // Called by weapons on the attacker's headset. Ignored on the Prisoner's own headset, so the
    // Prisoner can't hurt themselves by waving a weapon around.
    public void TakeHit(int amount, Vector3 point)
    {
        if (!Object || !Object.IsValid || HasStateAuthority || IsDead) return;
        RpcTakeHit(amount, point);
    }

    // Runs on the Prisoner's headset, which owns the health.
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RpcTakeHit(int amount, Vector3 point)
    {
        if (IsDead || avatar.Role != PlayerRole.Prisoner) return;
        if (hideState != null && hideState.IsHidden) return;
        if (avatar.FeetPosition.z > GrannyStaysInside.FrontDoorZ) return;
        // The round is already decided (they escaped, or time ran out).
        var round = NetworkRoleSelect.Instance;
        if (round != null && round.IsReady && round.Result != RoundResult.None) return;
        LastHitPoint = point;
        Damage = Mathf.Min(health, Damage + amount);
    }

    private void OnDamageChanged()
    {
        Debug.Log($"[PrisonerHealth] Prisoner hit: {Damage}/{health}{(IsDead ? ", dead" : "")}");
        if (HasStateAuthority) PlayerSpeed.SetInjured(IsInjured ? injuredSpeed : 1f);

        if (Damage > shownDamage)
        {
            // Spray outwards from the middle of the body, through the hit point.
            Vector3 centre = avatar.FeetPosition + Vector3.up * (hitboxHeight / 2f);
            Vector3 outwards = LastHitPoint - centre;
            outwards.y = Mathf.Max(outwards.y, 0.2f);
            BloodEffect.Spawn(LastHitPoint, outwards, bloodMaterial);
        }
        shownDamage = Damage;

        if (IsDead && !roundEnding)
        {
            roundEnding = true;
            avatar.FallOver();
            // Asked for once, by the Prisoner's own headset.
            var round = NetworkRoleSelect.Instance;
            if (HasStateAuthority && round != null && round.IsReady) round.RequestEndRound(RoundResult.GrannyWon);
        }
    }

    // Every frame: keep the hitbox on the Prisoner's body, and only switch it on while it can be hit.
    public override void Render()
    {
        if (hitbox == null || avatar == null) return;
        bool hittable = avatar.Role == PlayerRole.Prisoner && !IsDead && !(hideState != null && hideState.IsHidden);
        hitbox.enabled = hittable;
        if (hittable)
            hitbox.transform.position = avatar.FeetPosition + Vector3.up * (hitboxHeight / 2f);
        LeaveDrips();
        if (HasStateAuthority) ShowHealthBar();
    }

    // Only on the Prisoner's own headset, and only while the round is being played.
    private void ShowHealthBar()
    {
        bool playing = avatar.Role == PlayerRole.Prisoner && RoundTimer.Instance != null && RoundTimer.Instance.Running;
        if (playing) PrisonerHealthBar.Show(1f - (float)Damage / health);
        else PrisonerHealthBar.Hide();
    }

    // Injured: drops of blood on the floor as the Prisoner walks, on both headsets (each sees them move).
    private void LeaveDrips()
    {
        Vector3 feet = avatar.FeetPosition;
        if (!IsInjured || (hideState != null && hideState.IsHidden))
        {
            lastDripFeet = feet;
            return;
        }
        float step = Vector3.Distance(new Vector3(feet.x, 0f, feet.z), new Vector3(lastDripFeet.x, 0f, lastDripFeet.z));
        lastDripFeet = feet;
        if (step > 1f) return; // a teleport or respawn, not walking

        walkedSinceDrip += step;
        if (walkedSinceDrip < dripEveryMetres) return;
        walkedSinceDrip = 0f;
        Vector3 side = new Vector3(Random.Range(-0.15f, 0.15f), 0.5f, Random.Range(-0.15f, 0.15f));
        BloodEffect.Drip(feet + side, bloodMaterial);
    }
}
