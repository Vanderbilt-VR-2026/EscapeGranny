// ChestSpawner.cs
//
// Moves the Key Chest (with the front-door key inside it) to a random spot at the start of each round,
// so the prisoner has to search for it. The chest is no longer locked: no keypad, no code.
//
// Online: the shared-mode master client (state authority of scene objects) picks the spot once and
// stores it in a [Networked] number, so both headsets put the chest in the same place.
// Offline (OfflineGameLauncher, no Fusion room): this headset just picks a spot itself.
//
// Setup in House_Bishal:
//   1. Make an empty "Chest Spots" object under Gameplay. Under it, add one empty per spot (C1, C2, ...)
//      on OPEN FLOOR (not inside furniture). The chest is placed at the spot's position and turned
//      to its blue (forward) arrow.
//   2. Make an empty "Chest Spawner" under Gameplay. Add a NetworkObject and this script.
//   3. Drag in: Chest = Key Chest, Spots Parent = Chest Spots, Key = the Key_Root in the scene,
//      Key Slot = an empty child of Key Chest where the key should sit inside.
//   4. On the chest's LidPivot, untick Locked on the Lid component (nothing unlocks it any more).
//
// Note: the key itself is still local-only (not networked), so once the prisoner picks it up the
// other headset doesn't see it move. That needs a networked key, which is a separate job.

using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class ChestSpawner : NetworkBehaviour
{
    [Tooltip("The chest to move (Key Chest). Its whole hierarchy moves with it.")]
    [SerializeField] private Transform chest;

    [Tooltip("Parent whose children are the possible chest spots (C1, C2, ...). Put them on open floor.")]
    [SerializeField] private Transform spotsParent;

    [Tooltip("Optional. The front-door key (Key_Root). If set, it's put at Key Slot after the chest moves.")]
    [SerializeField] private Transform key;

    [Tooltip("Optional. Empty child of the chest where the key should sit. Needed if Key is set.")]
    [SerializeField] private Transform keySlot;

    [Tooltip("Offline only: seconds to wait for a Fusion runner before deciding this is an offline test.")]
    [SerializeField, Min(0f)] private float offlineWait = 1f;

    // Spot number + 1, so the default 0 means "not picked yet" rather than "spot 0".
    [Networked] private int SpotPlusOne { get; set; }

    private const string LastSpotKey = "ChestSpawner.LastSpot";

    private readonly List<Transform> spots = new List<Transform>();
    private int placedSpot = -1;

    private void Awake()
    {
        if (spotsParent != null)
            foreach (Transform child in spotsParent) spots.Add(child);

        if (chest == null) Debug.LogWarning("[ChestSpawner] No Chest set.", this);
        if (spots.Count == 0) Debug.LogWarning("[ChestSpawner] Spots Parent has no children, so the chest stays put.", this);
        if (key != null && keySlot == null) Debug.LogWarning("[ChestSpawner] Key is set but Key Slot isn't, so the key won't move.", this);
    }

    // Online: runs on every headset once the scene's network objects are ready.
    public override void Spawned()
    {
        // Only the authority picks, and only once (a late joiner just reads the stored value).
        if (HasStateAuthority && SpotPlusOne == 0 && spots.Count > 0)
            SpotPlusOne = PickSpot() + 1;
    }

    // Online: each headset moves its own copy of the chest when the shared spot arrives or changes.
    public override void Render()
    {
        if (SpotPlusOne > 0) PlaceAt(SpotPlusOne - 1);
    }

    // Offline: no runner means Spawned() never runs, so pick a spot locally.
    private IEnumerator Start()
    {
        yield return new WaitForSeconds(offlineWait);
        if (Object != null && Object.IsValid) yield break;          // online: Spawned() handles it
        if (FindFirstObjectByType<NetworkRunner>() != null) yield break; // a runner exists, so not offline
        if (spots.Count > 0) PlaceAt(PickSpot());
    }

    // Picks a random spot that isn't the one used last round, so the chest never shows up in the
    // same place twice in a row. The last spot is saved on this headset (PlayerPrefs), so it's
    // remembered between rounds, Play sessions and app launches. Online only the picker saves it,
    // so if a different headset hosts the next round, a repeat is still possible.
    private int PickSpot()
    {
        int last = PlayerPrefs.GetInt(LastSpotKey, -1);
        int pick;
        if (spots.Count == 1) pick = 0;
        else if (last < 0 || last >= spots.Count) pick = Random.Range(0, spots.Count);
        else
        {
            // Pick from the other spots: choose among count-1 numbers and skip over the last one.
            pick = Random.Range(0, spots.Count - 1);
            if (pick >= last) pick++;
        }
        PlayerPrefs.SetInt(LastSpotKey, pick);
        PlayerPrefs.Save();
        return pick;
    }

    private void PlaceAt(int index)
    {
        if (index == placedSpot || index < 0 || index >= spots.Count || chest == null) return;
        placedSpot = index;

        Transform spot = spots[index];
        chest.SetPositionAndRotation(spot.position, spot.rotation);
        Debug.Log($"[ChestSpawner] Chest placed at {spot.name}.", spot);

        if (key != null && keySlot != null)
        {
            // Stop the key's physics carrying it off, then drop it into the chest.
            if (key.TryGetComponent(out Rigidbody body))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = keySlot.position;
                body.rotation = keySlot.rotation;
            }
            key.SetPositionAndRotation(keySlot.position, keySlot.rotation);

            // If the key ever falls out of the world, send it back to the chest, not its old spot.
            if (key.TryGetComponent(out RespawnIfFallen respawn)) respawn.respawnPoint = keySlot;
        }
    }
}
