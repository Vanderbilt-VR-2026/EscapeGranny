using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Escape Granny > Put House In Lobby
// Players wait for each other inside Granny's house instead of on the grey plane: this builds the same
// house shell and horror lighting the start menu uses (HouseBuilder) into the Lobby scene, switches off
// the old grey Plane and its Invisible Walls (kept, not deleted, so they can be switched back on), and
// starts the player in the living room at the start menu's spot (MenuRoomPicker), so the lobby, the
// menu and the game feel like one place. The waiting panel (1/2, countdown) still appears in front of
// the player, now inside the room.
// Run it again any time; it rebuilds the house in the Lobby. Nothing else in the scene changes.
public static class LobbyHouseBuilder
{
    const string LobbyScenePath = "Assets/Scenes/Lobby Scene.unity";
    const string RigName = "XR Origin (XR Rig)";
    const string PickerName = "LobbyRoomPicker";
    static readonly string[] GreyRoomObjects = { "Plane", "Invisible Walls" };

    // Same spot and facing as the start menu (MainMenuSceneBuilder): living room, facing the east wall.
    static readonly Vector3 PlayerSpot = new Vector3(13.4f, 0f, 9.85f);
    const float PlayerYaw = 90f;

    [MenuItem("Tools/Escape Granny/Put House In Lobby")]
    static void PutHouseInLobby()
    {
        StageUtility.GoToMainStage();
        if (SceneManager.GetActiveScene().path != LobbyScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(LobbyScenePath);
        }

        var rig = GameObject.Find(RigName);
        if (rig == null)
        {
            EditorUtility.DisplayDialog("Put House In Lobby", $"No '{RigName}' found in the Lobby scene.", "OK");
            return;
        }

        HouseBuilder.BuildHouse();
        HouseBuilder.ApplyHorrorLighting();
        // Same invisible walls as the start menu, so players can't wander the house while they wait.
        MenuAreaWalls.Build();

        foreach (var name in GreyRoomObjects)
        {
            var go = GameObject.Find(name);
            if (go == null) continue;
            Undo.RecordObject(go, "Put House In Lobby");
            go.SetActive(false);
        }

        // Start the rig on the spot now (Editor view), and let MenuRoomPicker put the HEAD there once the
        // headset tracks, wherever the player stands in their play area.
        Undo.RecordObject(rig.transform, "Put House In Lobby");
        rig.transform.SetPositionAndRotation(PlayerSpot, Quaternion.Euler(0f, PlayerYaw, 0f));

        var picker = GameObject.Find(PickerName);
        if (picker == null)
        {
            picker = new GameObject(PickerName);
            Undo.RegisterCreatedObjectUndo(picker, "Put House In Lobby");
        }
        var pickerComponent = picker.GetComponent<MenuRoomPicker>();
        if (pickerComponent == null) pickerComponent = Undo.AddComponent<MenuRoomPicker>(picker);
        var so = new SerializedObject(pickerComponent);
        so.FindProperty("rig").objectReferenceValue = rig.transform;
        so.FindProperty("useFixedSpot").boolValue = true;
        so.FindProperty("fixedPosition").vector3Value = PlayerSpot;
        so.FindProperty("fixedYaw").floatValue = PlayerYaw;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Put House In Lobby",
            "Done: the Lobby now has the house and dark lighting, the grey Plane and Invisible Walls are switched off, " +
            "and players start in the living room. The scene is saved.", "OK");
    }
}
