// MenuAreaWalls.cs
//
// Invisible walls that keep the player in the front part of the living room in the start menu and the
// lobby, so nobody wanders off through the house (stairs, basement, kitchen, outside) before the round.
//
// House coordinates (HouseBuilder): the living room is x 12-18, z 0-14; the player stands at
// (13.4, 9.85) facing the menu on the east wall (x = 17.88, z 5.85-13.85). The walls make a box with
// the menu side open:
//
//   North  z = 13.8, x 12-17.7   closes the front door gap (D1)
//   West   x = 12.2, z 5.9-13.8  closes the hallway opening (z 5-8) and the kitchen door (D8)
//   South  z = 5.9,  x 12-17.7   in front of Stairs C, the basement doorway (D11) and Living Room (L)
//
// North and South stop at x = 17.7 so they never poke into the menu (the player can't squeeze through
// the 0.2 m left before the real wall). No east wall: the real wall and the menu are already there, and a
// collider in front of the menu would catch the pointer ray.
//
// They stop joystick movement (the rig's CharacterController). They do NOT stop someone physically
// walking in their play area: colliders can't push a real headset back.
//
// Called by MainMenuSceneBuilder (Build Main Menu) and LobbyHouseBuilder (Put House In Lobby). It lives at
// the scene root, not inside "House (generated)", and each run replaces the earlier walls.

using UnityEditor;
using UnityEngine;

public static class MenuAreaWalls
{
    public const string RootName = "Menu Area Walls (invisible)";

    const float Height = 3f;      // floor (y = 0) to the ceiling
    const float Thickness = 0.2f;

    // name, centre line, start, end. 'h' runs along x at a fixed z; 'v' runs along z at a fixed x.
    static readonly (string name, char o, float line, float from, float to)[] Walls =
    {
        ("Wall N (front door)",        'h', 13.8f, 12f,   17.7f),
        ("Wall W (hallway, kitchen)",  'v', 12.2f, 5.9f,  13.8f),
        ("Wall S (stairs, basement)",  'h', 5.9f,  12f,   17.7f),
    };

    /// Builds the walls in the active scene, replacing any earlier ones. Returns the root object.
    public static GameObject Build()
    {
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Menu Area Walls");
        root.AddComponent<InvisibleWallGizmo>(); // outlines them in the Scene view

        // Ignore Raycast, so they aren't hit by things that use Unity's default raycast layers.
        int ignoreRaycast = LayerMask.NameToLayer("Ignore Raycast");

        foreach (var w in Walls)
        {
            float mid = (w.from + w.to) / 2f;
            float length = w.to - w.from;

            var wall = new GameObject(w.name);
            wall.transform.SetParent(root.transform, false);
            wall.transform.position = w.o == 'h'
                ? new Vector3(mid, Height / 2f, w.line)
                : new Vector3(w.line, Height / 2f, mid);
            wall.isStatic = true;
            if (ignoreRaycast >= 0) wall.layer = ignoreRaycast;

            // Just a collider: no mesh, so nothing to see and nothing to render on the Quest.
            var box = wall.AddComponent<BoxCollider>();
            box.size = w.o == 'h'
                ? new Vector3(length, Height, Thickness)
                : new Vector3(Thickness, Height, length);
        }
        return root;
    }
}
