using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Finds a random, safe place to start a player on one floor of the house (-1 = basement, 0 = ground,
/// 1 = upper), so every round starts somewhere different. A spot is only used if:
///   - straight below it is a real floor of the generated house at exactly that floor's height
///     (not a stair hole, ramp, tabletop, bed or the ground outside),
///   - a person-sized capsule there touches nothing solid (no wall, door or furniture), so the player
///     is never half inside a wall or object,
///   - there's open space around it (not squeezed into a closet corner).
/// The returned point is ON the floor, so the player's feet stand on it.
/// Setup: nothing. NetworkRoleSelect calls it in the house.
/// </summary>
public static class SpawnFinder
{
    // House measurements (HouseBuilder): 18 x 14 m, floors 3 m apart with the ground floor at y = 0.
    const float MinX = 0.4f, MaxX = 17.6f, MinZ = 0.4f, MaxZ = 13.6f;
    const float FloorHeight = 3f;
    const string HouseRootName = "House (generated)";

    const float BodyRadius = 0.35f;     // a little wider than a person, so they never start touching a wall
    const float BodyHeight = 1.8f;
    const float MinOpenSpace = 0.7f;    // free space (m) needed in every direction around the head
    const int Tries = 300;

    /// <summary>A safe random spot on that floor, or false if none was found (use a spawn marker instead).</summary>
    public static bool TryFind(int floor, out Vector3 feet, out float yaw)
    {
        feet = default;
        yaw = 0f;
        var house = GameObject.Find(HouseRootName);
        if (house == null) return false;

        float floorY = floor * FloorHeight;
        for (int i = 0; i < Tries; i++)
        {
            var probe = new Vector3(Random.Range(MinX, MaxX), floorY + 1.5f, Random.Range(MinZ, MaxZ));

            // The first thing straight below must be one of the house's floors, at this floor's height.
            if (!Physics.Raycast(probe, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!hit.collider.transform.IsChildOf(house.transform) || !hit.collider.name.StartsWith("Floor")) continue;
            if (Mathf.Abs(hit.point.y - floorY) > 0.3f || hit.normal.y < 0.9f) continue;

            Vector3 spot = hit.point;
            if (!BodyFits(spot) || !OpenAround(spot)) continue;

            feet = spot;
            yaw = MostOpenYaw(spot + Vector3.up * 1.5f);
            return true;
        }
        return false;
    }

    // Nothing solid inside a person-sized capsule standing on the spot (other players don't count).
    static readonly Collider[] overlaps = new Collider[16];
    static bool BodyFits(Vector3 feet)
    {
        Vector3 bottom = feet + Vector3.up * (BodyRadius + 0.05f);  // just above the floor, so the floor itself isn't hit
        Vector3 top = feet + Vector3.up * (BodyHeight - BodyRadius);
        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, BodyRadius, overlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!IsPlayer(overlaps[i])) return false;
        return true;
    }

    // At head height, at least MinOpenSpace of free room in 8 directions.
    static bool OpenAround(Vector3 feet)
    {
        Vector3 head = feet + Vector3.up * 1.5f;
        for (int i = 0; i < 8; i++)
        {
            var dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            if (Physics.Raycast(head, dir, out var hit, MinOpenSpace, ~0, QueryTriggerInteraction.Ignore) && !IsPlayer(hit.collider))
                return false;
        }
        return true;
    }

    // Face the direction with the most room in front, so the player doesn't start staring at a wall.
    static float MostOpenYaw(Vector3 head)
    {
        float bestYaw = 0f, best = -1f;
        for (int i = 0; i < 16; i++)
        {
            float yaw = i * 22.5f;
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float d = Physics.Raycast(head, dir, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 20f;
            if (d > best) { best = d; bestYaw = yaw; }
        }
        return bestYaw;
    }

    // The local XR rig and the network avatars move with the players, so they never block a spot.
    static bool IsPlayer(Collider c) =>
        c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null || c.GetComponentInParent<FusionNetworkPlayer>() != null;

    /// <summary>Two different floors (-1, 0 or 1) picked at random: one for Granny, one for the Prisoner.</summary>
    public static void PickTwoFloors(out int grannyFloor, out int prisonerFloor)
    {
        var floors = new List<int> { -1, 0, 1 };
        grannyFloor = floors[Random.Range(0, floors.Count)];
        floors.Remove(grannyFloor);
        prisonerFloor = floors[Random.Range(0, floors.Count)];
    }
}
