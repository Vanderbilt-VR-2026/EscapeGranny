// ChestSpawner.cs
//
// Moves the Key Chest to a random spot at the start of each round, and hides the front-door key either
// inside the chest or in one of several other slots placed inside other objects (drawers, cabinets...).
//
// Online: the shared-mode master client (state authority of scene objects) picks the chest spot and the
// key's hiding place once and stores them in [Networked] numbers, so both headsets agree.
// Offline (OfflineGameLauncher, no Fusion room): this headset just picks them itself.
//
// Setup in House_Bishal:
//   1. "Chest Spots" object with one empty per spot (C1, C2, ...) on OPEN FLOOR.
//   2. "Chest Spawner" object with a NetworkObject and this script.
//   3. Drag in: Chest = Key Chest, Spots Parent = Chest Spots, Key = Key_Root,
//      Key Slot = empty child of Key Chest where the key sits inside.
//   4. Other Key Slots (optional): empties placed INSIDE other objects, just above a surface.
//
// Note: the key itself is still local-only (not networked).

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

    [Tooltip("The front-door key (Key_Root).")]
    [SerializeField] private Transform key;

    [Tooltip("Empty child of the chest where the key sits when it is hidden in the chest.")]
    [SerializeField] private Transform keySlot;

    [Tooltip("Other places the key can hide besides the chest. Each is an empty child placed INSIDE another object (drawer, cabinet, couch...), resting just above a surface.")]
    [SerializeField] private Transform[] otherKeySlots;

    [Tooltip("Offline only: seconds to wait for a Fusion runner before deciding this is an offline test.")]
    [SerializeField, Min(0f)] private float offlineWait = 1f;

    // Spot number + 1, so the default 0 means "not picked yet" rather than "spot 0".
    [Networked] private int SpotPlusOne { get; set; }

    // Where the key is this round: 0 = not picked yet, 1 = in the chest, 2+ = otherKeySlots[value - 2].
    [Networked] private int KeyHomePlusOne { get; set; }

    private const string LastSpotKey = "ChestSpawner.LastSpot";

    private readonly List<Transform> spots = new List<Transform>();
    private int placedSpot = -1;
    private int placedKeyHome = -1;

    private void Awake()
    {
        if (spotsParent != null)
            foreach (Transform child in spotsParent) spots.Add(child);

        if (chest == null) Debug.LogWarning("[ChestSpawner] No Chest set.", this);
        if (spots.Count == 0) Debug.LogWarning("[ChestSpawner] Spots Parent has no children, so the chest stays put.", this);
        if (key != null && keySlot == null) Debug.LogWarning("[ChestSpawner] Key is set but Key Slot isn't, so a key hidden in the chest won't move.", this);
    }

    // Online: runs on every headset once the scene's network objects are ready.
    public override void Spawned()
    {
        // Only the authority picks, and only once (a late joiner just reads the stored values).
        if (!HasStateAuthority) return;
        if (SpotPlusOne == 0 && spots.Count > 0) SpotPlusOne = PickSpot() + 1;
        if (KeyHomePlusOne == 0) KeyHomePlusOne = PickKeyHome();
    }

    // Online: each headset moves its own copy of the chest and key when the shared values arrive.
    public override void Render()
    {
        if (SpotPlusOne > 0) PlaceChest(SpotPlusOne - 1);
        if (KeyHomePlusOne > 0) PlaceKey(KeyHomePlusOne);
    }

    // Offline: no runner means Spawned() never runs, so pick locally.
    private IEnumerator Start()
    {
        yield return new WaitForSeconds(offlineWait);
        if (Object != null && Object.IsValid) yield break;               // online: Spawned() handles it
        if (FindFirstObjectByType<NetworkRunner>() != null) yield break; // a runner exists, so not offline
        if (spots.Count > 0) PlaceChest(PickSpot());
        PlaceKey(PickKeyHome());
    }

    // Picks a random spot that isn't the one used last round.
    private int PickSpot()
    {
        int last = PlayerPrefs.GetInt(LastSpotKey, -1);
        int pick;
        if (spots.Count == 1) pick = 0;
        else if (last < 0 || last >= spots.Count) pick = Random.Range(0, spots.Count);
        else
        {
            pick = Random.Range(0, spots.Count - 1);
            if (pick >= last) pick++;
        }
        PlayerPrefs.SetInt(LastSpotKey, pick);
        PlayerPrefs.Save();
        return pick;
    }

    // 1 = chest, 2+ = one of the other slots. Equal odds for every hiding place.
    private int PickKeyHome()
    {
        int options = 1 + (otherKeySlots != null ? otherKeySlots.Length : 0);
        return Random.Range(0, options) + 1;
    }

    private void PlaceChest(int index)
    {
        if (index == placedSpot || index < 0 || index >= spots.Count || chest == null) return;
        placedSpot = index;

        Transform spot = spots[index];
        chest.SetPositionAndRotation(spot.position, spot.rotation);
        Debug.Log($"[ChestSpawner] Chest placed at {spot.name}.", spot);

        // The chest moved, so a key that lives in it has to follow.
        placedKeyHome = -1;
    }

    private void PlaceKey(int home)
    {
        if (home == placedKeyHome || key == null) return;

        Transform slot = home == 1 ? keySlot : OtherSlot(home - 2);
        if (slot == null)
        {
            Debug.LogWarning($"[ChestSpawner] No key slot for home {home}.", this);
            return;
        }
        placedKeyHome = home;

        // Stop the key's physics carrying it off, then put it in its hiding place.
        if (key.TryGetComponent(out Rigidbody body))
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = slot.position;
            body.rotation = slot.rotation;
        }
        key.SetPositionAndRotation(slot.position, slot.rotation);

        // If the key ever falls out of the world, send it back to its hiding place.
        if (key.TryGetComponent(out RespawnIfFallen respawn)) respawn.respawnPoint = slot;
        Debug.Log($"[ChestSpawner] Key placed at {slot.name}.", slot);
    }

    private Transform OtherSlot(int i) =>
        otherKeySlots != null && i >= 0 && i < otherKeySlots.Length ? otherKeySlots[i] : null;
}