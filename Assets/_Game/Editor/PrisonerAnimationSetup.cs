using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Tools > Escape Granny > Set Up Prisoner Animations
// Put animations from mixamo.com in Assets/Avatars/Prisoner: a walk (an .fbx with "walk" in its name)
// and a death ("death" or "dying" in its name), then run this. It imports them for the Prisoner's skeleton
// and adds them to PrisonerController next to the breathing idle. NetworkAvatarBody plays them in the game.
// Safe to run again, for example with different animations.
public static class PrisonerAnimationSetup
{
    const string Folder = "Assets/Avatars/Prisoner";
    const string ControllerPath = Folder + "/PrisonerController.controller";
    const string Title = "Set Up Prisoner Animations";

    [MenuItem("Tools/Escape Granny/Set Up Prisoner Animations")]
    static void SetUp()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        string report = AddWalk(controller) + "\n" + AddDeath(controller);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog(Title, report, "OK");
    }

    static string AddWalk(AnimatorController controller)
    {
        string path = FindFile("walk");
        if (path == null) return $"Walk: no file found in {Folder}.";
        var clip = Import(path, loops: true);
        if (clip == null) return $"Walk: {path} has no usable animation.";

        AddFloat(controller, NetworkAvatarBody.SpeedParameter);
        AddFloat(controller, NetworkAvatarBody.WalkRateParameter);
        var walk = State(controller, "Walk", out bool isNew);
        if (isNew)
        {
            var idle = controller.layers[0].stateMachine.defaultState;
            Connect(idle, walk, AnimatorConditionMode.Greater, 0.3f);
            Connect(walk, idle, AnimatorConditionMode.Less, 0.2f);
        }
        walk.motion = clip;
        walk.speedParameter = NetworkAvatarBody.WalkRateParameter; // legs match how fast the player moves
        walk.speedParameterActive = true;
        return "Walk: ready.";
    }

    // No transitions: the game jumps straight to it, and it stays on its last frame (lying on the floor).
    static string AddDeath(AnimatorController controller)
    {
        string path = FindFile("death") ?? FindFile("dying");
        if (path == null) return $"Death: no file found in {Folder}, so the simple fall is used.";
        var clip = Import(path, loops: false);
        if (clip == null) return $"Death: {path} has no usable animation, so the simple fall is used.";

        State(controller, NetworkAvatarBody.DeathState, out _).motion = clip;
        return "Death: ready.";
    }

    static string FindFile(string word) =>
        AssetDatabase.FindAssets(word + " t:Model", new[] { Folder }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();

    static AnimationClip Import(string path, bool loops)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.SaveAndReimport();

        var clips = importer.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = c.loopPose = loops;
            // Turning and height stay in the pose (so a dying body really ends up on the floor).
            c.lockRootRotation = c.keepOriginalOrientation = true;
            c.lockRootHeightY = c.keepOriginalPositionY = true;
            // A fall moves the body sideways; a walk must not, because the player's own movement does that.
            c.lockRootPositionXZ = c.keepOriginalPositionXZ = !loops;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                            .FirstOrDefault(c => !c.name.StartsWith("__preview__") && c.isHumanMotion);
    }

    static AnimatorState State(AnimatorController controller, string name, out bool isNew)
    {
        var machine = controller.layers[0].stateMachine;
        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
        isNew = state == null;
        return isNew ? machine.AddState(name) : state;
    }

    static void AddFloat(AnimatorController controller, string name)
    {
        if (controller.parameters.All(p => p.name != name)) controller.AddParameter(name, AnimatorControllerParameterType.Float);
    }

    static void Connect(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float speed)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.2f;
        transition.AddCondition(mode, speed, NetworkAvatarBody.SpeedParameter);
    }
}
