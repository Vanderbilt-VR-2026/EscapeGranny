// QuestPerformance.cs
//
// Keeps the game at the Quest's 72 frames per second. Measured on a Quest 3 the house ran at ~28 fps
// with the graphics chip (GPU) maxed out; these are the biggest savings that need no scene editing:
//
//   1. The outdoor landscape copied from the success scene ("Nature (from Success_Scene)": terrain,
//      trees, cliffs, rocks and its own sun) is hidden until the escape door starts opening. Nobody can
//      see outside before that (the house has no windows), but it was drawn every frame anyway.
//      The ground stays solid the whole time, so nobody can fall by walking out early, and the rest
//      comes back a couple of objects per frame while the door swings, so the game doesn't freeze.
//   2. Fixed foveated rendering: the edges of each eye's view are drawn at lower resolution, where
//      the lenses blur them anyway. "Dynamic" means it only goes as far as needed to keep 72 fps.
//   3. No real-time shadows from any light (the project already says "shadows off on Quest"): even if
//      a light in a scene still has shadows ticked, the extra shadow drawing pass is skipped.
//
// Setup: nothing. It starts itself in every scene, in builds and in the Editor. To turn one of these
// off, change the matching constant below.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class QuestPerformance : MonoBehaviour
{
    private const string OutdoorsRootName = "Nature (from Success_Scene)";
    private static readonly bool HideOutdoorsUntilEscape = true;
    private static readonly bool UseFoveatedRendering = true;
    private static readonly bool TurnOffRealtimeShadows = true;

    private static QuestPerformance instance;

    // Grass and land detail is trimmed, because drawing the whole field makes the Quest stutter.
    private const float GrassDistance = 40f;
    private const float GrassDensity = 0.4f;
    private const float LandPixelError = 15f;
    private const int ObjectsPerFrame = 2;

    private readonly List<Terrain> hiddenLand = new List<Terrain>();
    private readonly List<GameObject> hiddenObjects = new List<GameObject>();
    private EscapeDoor escapeDoor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        if (instance != null) return;
        instance = new GameObject("QuestPerformance").AddComponent<QuestPerformance>();
        DontDestroyOnLoad(instance.gameObject);
        SceneManager.sceneLoaded += (scene, mode) => instance.SetUpScene(scene);
        instance.SetUpScene(SceneManager.GetActiveScene());
        if (UseFoveatedRendering) instance.StartCoroutine(instance.TurnOnFoveation());
    }

    private void SetUpScene(Scene scene)
    {
        if (TurnOffRealtimeShadows)
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                light.shadows = LightShadows.None;

        if (!HideOutdoorsUntilEscape) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != OutdoorsRootName || !root.activeSelf) continue;
            // Only hide it if there's an escape door to bring it back; otherwise leave it alone.
            escapeDoor = FindFirstObjectByType<EscapeDoor>();
            if (escapeDoor == null) return;
            foreach (Transform group in root.transform) HideGroup(group);
            Debug.Log("[QuestPerformance] Outdoors hidden until the escape door opens.");
        }
    }

    // The land is only made invisible (its collider keeps working). Everything else is switched off.
    private void HideGroup(Transform group)
    {
        if (!group.gameObject.activeSelf) return;

        if (group.TryGetComponent(out Terrain land))
        {
            land.detailObjectDistance = Mathf.Min(land.detailObjectDistance, GrassDistance);
            land.detailObjectDensity = Mathf.Min(land.detailObjectDensity, GrassDensity);
            land.heightmapPixelError = Mathf.Max(land.heightmapPixelError, LandPixelError);
            land.enabled = false;
            hiddenLand.Add(land);
            return;
        }

        if (group.childCount == 0) Hide(group.gameObject); // the sun
        foreach (Transform child in group) Hide(child.gameObject);
    }

    private void Hide(GameObject thing)
    {
        if (!thing.activeSelf) return;
        thing.SetActive(false);
        hiddenObjects.Add(thing);
    }

    private void Update()
    {
        if (hiddenLand.Count == 0 && hiddenObjects.Count == 0) return;
        if (escapeDoor != null && !escapeDoor.IsOpening) return;

        // The land first, then a few trees and rocks per frame until everything is back.
        if (hiddenLand.Count > 0)
        {
            foreach (var land in hiddenLand) if (land != null) land.enabled = true;
            hiddenLand.Clear();
            Debug.Log("[QuestPerformance] Escape door opening: showing the outdoors.");
            return;
        }
        for (int i = 0; i < ObjectsPerFrame && hiddenObjects.Count > 0; i++)
        {
            var thing = hiddenObjects[hiddenObjects.Count - 1];
            hiddenObjects.RemoveAt(hiddenObjects.Count - 1);
            if (thing != null) thing.SetActive(true);
        }
    }

    // The OpenXR session only exists once the headset has started, so try for a few seconds.
    private IEnumerator TurnOnFoveation()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            try
            {
                Meta.XR.MetaXRFoveationFeature.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.High;
                Meta.XR.MetaXRFoveationFeature.useDynamicFoveatedRendering = true;
                if (Meta.XR.MetaXRFoveationFeature.foveatedRenderingLevel != OVRManager.FoveatedRenderingLevel.Off)
                {
                    Debug.Log("[QuestPerformance] Foveated rendering on (High, dynamic).");
                    yield break;
                }
            }
            catch (System.Exception e)
            {
                // No headset (e.g. Editor on a Mac) or the feature isn't available: nothing to do.
                Debug.Log($"[QuestPerformance] Foveated rendering not available here: {e.Message}");
                yield break;
            }
        }
    }
}
