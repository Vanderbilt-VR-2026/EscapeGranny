// RoundEndScreen.cs
//
// The results panel shown in front of each player when the round ends, in the start menu's style:
//   Winner  -> "YOU WON"    Loser -> "YOU LOST" and who won    Time ran out -> "TIME'S UP", nobody won
// The panel appears at eye height, straight ahead, and glides along with the player so they can't run
// away from it.
// It's drawn on top of walls, so it can't end up hidden inside one.
//
// Setup: nothing to put in a scene. Online, NetworkRoleSelect shows it on both headsets. Offline,
// RoundTimer calls RoundEndScreen.ShowTimeUp() at 0:00. The fonts are the menu's, in Resources/Fonts.
// To change the wording or colours, edit the texts below.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class RoundEndScreen : MonoBehaviour
{
    // ---- Look (menu palette) ----
    private static readonly Color Bone = new Color32(0xE8, 0xE1, 0xD3, 0xFF);
    private static readonly Color BloodRed = new Color32(0xD9, 0x3A, 0x2B, 0xFF);
    private static readonly Color Mustard = new Color32(0xD9, 0xAF, 0x1E, 0xFF); // the menu's mustard, brighter for black

    // ---- Placement ----
    private const float Distance = 1.6f;   // metres in front of the player
    private const float HeightOffset = -0.05f;
    private const float FollowSpeed = 5f;  // higher = sticks closer to the player's view

    private Transform head;

    public static RoundEndScreen Current { get; private set; }

    /// <summary>Offline: the clock ran out on this headset.</summary>
    public static void ShowTimeUp() => ShowResult(RoundResult.TimeUp, PlayerRole.None);

    /// <summary>Shows how the round ended, worded for this player's role.</summary>
    public static void ShowResult(RoundResult result, PlayerRole role)
    {
        bool granny = role == PlayerRole.Granny;
        switch (result)
        {
            case RoundResult.GrannyWon when granny:
                Show("YOU WON", "You caught the prisoner.", Mustard);
                break;
            case RoundResult.GrannyWon:
                Show("YOU LOST", "Granny caught you. Granny won.", BloodRed);
                break;
            case RoundResult.PrisonerWon when granny:
                Show("YOU LOST", "The prisoner escaped. The prisoner won.", BloodRed);
                break;
            case RoundResult.PrisonerWon:
                Show("YOU WON", "You escaped from Granny's house.", Mustard);
                break;
            case RoundResult.TimeUp:
                Show("TIME'S UP", "Nobody won this round.", Bone);
                break;
        }
    }

    /// <summary>Shows a results panel straight ahead of the player.</summary>
    public static void Show(string title, string message, Color titleColor)
    {
        if (Current != null) Destroy(Current.gameObject);

        var cam = Camera.main;
        var screen = new GameObject("Round End Screen").AddComponent<RoundEndScreen>();
        Current = screen;

        if (cam != null)
        {
            screen.head = cam.transform;
            screen.MoveInFront(1f);
        }

        screen.Build(title, message, titleColor);
        Debug.Log($"[RoundEndScreen] {title}: {message}");
    }

    private void LateUpdate()
    {
        if (head != null) MoveInFront(1f - Mathf.Exp(-FollowSpeed * Time.deltaTime));
    }

    // Moves the panel this much of the way (1 = all) to straight ahead of the player, at eye height.
    private void MoveInFront(float amount)
    {
        Vector3 flat = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.001f) flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
        flat.Normalize();
        Vector3 pos = head.position + flat * Distance + Vector3.up * HeightOffset;
        transform.SetPositionAndRotation(
            Vector3.Lerp(transform.position, pos, amount),
            Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat, Vector3.up), amount));
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private void Build(string title, string message, Color titleColor)
    {
        transform.localScale = Vector3.one * 0.0015f;   // 900 x 420 units = 1.35 m x 0.63 m

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 1001;
        ((RectTransform)transform).sizeDelta = new Vector2(900f, 420f);

        // Draw on top of walls and furniture.
        var onTop = new Material(Shader.Find("UI/Default"));
        onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        var displayFont = MenuFont("BigShoulders-Black");
        var bodyFont = MenuFont("BigShoulders-SemiBold");

        var bg = MakeChild<Image>("Background", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bg.color = new Color(0f, 0f, 0f, 0.85f);
        bg.material = onTop;

        // Thin accent line under the title, like the menu's dividers.
        var divider = MakeChild<Image>("Divider", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-70f, 38f), new Vector2(70f, 42f));
        divider.color = titleColor;
        divider.material = onTop;

        var titleText = MakeChild<Text>("Title", new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(30f, 0f), new Vector2(-30f, -20f));
        Style(titleText, displayFont, onTop, title, 150, titleColor);
        // The offset copy behind the title, like ESCAPE THE GRANNY in the menu.
        var shadow = titleText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = titleColor == Bone ? BloodRed : Bone;
        shadow.effectDistance = new Vector2(4f, -4f);

        var messageText = MakeChild<Text>("Message", new Vector2(0f, 0f), new Vector2(1f, 0.45f), new Vector2(70f, 30f), new Vector2(-70f, 0f));
        Style(messageText, bodyFont, onTop, message, 46, Bone);
        messageText.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    // Falls back to Unity's built-in font if the menu's font is missing.
    private static Font MenuFont(string name)
    {
        var font = Resources.Load<Font>("Fonts/" + name);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private T MakeChild<T>(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax) where T : Graphic
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
        var rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        var graphic = go.GetComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void Style(Text text, Font font, Material material, string content, int size, Color color)
    {
        text.font = font;
        text.material = material;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.verticalOverflow = VerticalWrapMode.Overflow;
    }
}
