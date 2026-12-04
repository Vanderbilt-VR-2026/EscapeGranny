// GrannyTutorialPanelBuilder.cs  (goes in an Editor folder, e.g. Assets/_Game/Editor/)
//
// Adds Granny's briefing to the main menu: copies the prisoner's briefing panel (so the slides,
// buttons, video frame and look are identical), swaps PrisonerBriefing for GrannyWeaponTutorial,
// rewires NEXT / BACK / SKIP / READY, recolours it Granny red, fills in the slide videos, and plugs
// it into MenuController.
//
// How to use: nothing. Tools > Escape Granny > Build Main Menu runs it (AddTo) after building and
// theming the menu, and saves the scene.

#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

public static class GrannyTutorialPanelBuilder
{
    const string PanelName = "GrannyTutorialPanel";

    // BriefingSlideshow's fields, copied from the prisoner's panel to Granny's.
    static readonly string[] SharedFields =
    {
        "slideTitleText", "stepText", "briefingText", "nextButton", "readyButton", "skipButton",
        "videoFrame", "videoImage", "videoPlayer", "videoPlaceholder", "textCard",
        "cardPositionWithVideo", "cardSizeWithVideo", "cardPositionNoVideo", "cardSizeNoVideo",
    };

    // Slides in GrannyWeaponTutorial whose video is looked up by its Video File name.
    static readonly string[] SlideFields = { "mission", "controls", "hunt", "axe", "knife", "gun", "bomb" };

    // Builds the panel in the given (menu) scene. The caller saves the scene. Returns problems to
    // show the user, or an empty string if everything worked.
    public static string AddTo(Scene scene)
    {
        var problems = new List<string>();
        var roots = scene.GetRootGameObjects();
        var menu = roots.SelectMany(r => r.GetComponentsInChildren<MenuController>(true)).FirstOrDefault();
        var brief = roots.SelectMany(r => r.GetComponentsInChildren<PrisonerBriefing>(true)).FirstOrDefault();
        if (menu == null || brief == null)
        {
            problems.Add("- Granny's tutorial was skipped: no MenuController or prisoner briefing panel in the scene.");
            return string.Join("\n", problems);
        }

        var parent = brief.transform.parent;
        var existing = parent.Find(PanelName);
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        // Copy the prisoner's screen so the layout and style match exactly. The copy's PrisonerBriefing
        // already points at the copy's own buttons and texts.
        bool wasActive = brief.gameObject.activeSelf;
        var panel = Object.Instantiate(brief.gameObject, parent);
        panel.name = PanelName;
        panel.transform.SetSiblingIndex(brief.transform.GetSiblingIndex() + 1);
        brief.gameObject.SetActive(wasActive);

        var copiedBrief = panel.GetComponent<PrisonerBriefing>();
        var tutorial = panel.AddComponent<GrannyWeaponTutorial>();
        var from = new SerializedObject(copiedBrief);
        var to = new SerializedObject(tutorial);
        foreach (string field in SharedFields)
            to.CopyFromSerializedProperty(from.FindProperty(field));
        to.FindProperty("menuController").objectReferenceValue = menu;
        Object.DestroyImmediate(copiedBrief);

        // Fill in each slide's video from its Video File name (Tutorial_Controls, Tutorial_Axe, ...).
        var missing = new List<string>();
        foreach (string field in SlideFields)
        {
            var slide = to.FindProperty(field);
            string file = slide.FindPropertyRelative("videoFile").stringValue;
            if (string.IsNullOrEmpty(file)) continue;
            var clip = FindClip(file);
            slide.FindPropertyRelative("video").objectReferenceValue = clip;
            if (clip == null) missing.Add(file);
        }
        to.ApplyModifiedPropertiesWithoutUndo();
        if (missing.Count > 0)
            problems.Add("- Videos not found yet (those slides show 'video coming soon'): " + string.Join(", ", missing));

        foreach (var (button, action) in new (string, UnityAction)[]
        {
            ("NextButton", tutorial.OnNextPressed), ("ReadyButton", tutorial.OnReadyPressed),
            ("BackButton", tutorial.OnBackPressed), ("SkipButton", tutorial.OnSkipPressed),
        })
        {
            if (!Rewire(panel.transform.Find(button), action))
                problems.Add($"- Couldn't find the tutorial's {button}; hook its OnClick to GrannyWeaponTutorial by hand.");
        }

        var heading = panel.transform.Find("Heading")?.GetComponent<Text>();
        if (heading != null) heading.text = "YOUR BRIEFING";

        // The copy still has the prisoner's blue slide title and stripe. The theme colours by name
        // (anything under "Prisoner..." is blue, the rest red), so re-applying it to the copy turns it red.
        MenuThemeApplier.Apply(panel);

        var mso = new SerializedObject(menu);
        mso.FindProperty("grannyTutorialPanel").objectReferenceValue = panel;
        mso.ApplyModifiedPropertiesWithoutUndo();

        panel.SetActive(false); // MenuController shows it when Granny confirms a weapon
        return string.Join("\n", problems);
    }

    static VideoClip FindClip(string fileName)
    {
        return AssetDatabase.FindAssets(fileName + " t:VideoClip")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == fileName)
            .Select(AssetDatabase.LoadAssetAtPath<VideoClip>)
            .FirstOrDefault(c => c != null);
    }

    // Replaces a button's OnClick list with a single call.
    static bool Rewire(Transform t, UnityAction action)
    {
        var button = t != null ? t.GetComponent<Button>() : null;
        if (button == null) return false;
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return true;
    }
}
#endif
