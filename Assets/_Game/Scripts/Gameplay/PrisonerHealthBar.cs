using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// The Prisoner's health bar, at the bottom of their own view: a dark box with a line that drains when
/// they're hit and turns red when they're nearly dead. Granny never sees it.
/// Setup: nothing. PrisonerHealth shows it on the Prisoner's own headset while the round is running.
/// </summary>
public class PrisonerHealthBar : MonoBehaviour
{
    // In front of the eyes (metres, in the camera's space): low in the view, like the timer is high in it.
    private const float Distance = 0.8f;
    private const float Down = 0.22f;
    private const float DrainPerSecond = 0.8f;  // how fast the line slides to its new length
    private const float LowHealth = 0.3f;       // red below this

    private static readonly Color Healthy = new Color32(0x4F, 0xA0, 0x4A, 0xFF);
    private static readonly Color Low = new Color32(0xD9, 0x3A, 0x2B, 0xFF); // the timer's red

    private static PrisonerHealthBar current;

    private RectTransform fill;
    private Image fillImage;
    private float target = 1f, shown = 1f;

    /// <summary>Shows the bar at this health (1 = full, 0 = dead).</summary>
    public static void Show(float health)
    {
        if (current == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            current = new GameObject("Prisoner Health Bar").AddComponent<PrisonerHealthBar>();
            current.Build(cam.transform);
        }
        current.target = Mathf.Clamp01(health);
    }

    public static void Hide()
    {
        if (current != null) Destroy(current.gameObject);
        current = null;
    }

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, target, DrainPerSecond * Time.deltaTime);
        fill.anchorMax = new Vector2(shown, 1f);
        fillImage.color = target <= LowHealth ? Low : Healthy;
    }

    private void Build(Transform head)
    {
        transform.SetParent(head, false);
        transform.localPosition = new Vector3(0f, -Down, Distance);
        transform.localRotation = Quaternion.LookRotation(transform.localPosition.normalized, Vector3.up); // face the eye
        transform.localScale = Vector3.one * 0.001f; // 1 canvas unit = 1 mm

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 1002; // over the Prisoner's dark vignette
        ((RectTransform)transform).sizeDelta = new Vector2(240f, 26f);

        // Draw on top of walls and furniture.
        var onTop = new Material(Shader.Find("UI/Default"));
        onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

        MakeBar("Box", transform, onTop, 0f).color = new Color(0f, 0f, 0f, 0.75f);
        MakeBar("Empty", transform, onTop, 4f).color = new Color(0.22f, 0.22f, 0.22f, 0.9f);
        var lineArea = MakeBar("Line Area", transform, onTop, 4f);
        lineArea.color = Color.clear;
        fillImage = MakeBar("Line", lineArea.transform, onTop, 0f);
        fill = fillImage.rectTransform;
    }

    // A rectangle filling its parent, with this much border left around it.
    private static Image MakeBar(string name, Transform parent, Material material, float border)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(border, border);
        rect.offsetMax = new Vector2(-border, -border);
        image.material = material;
        image.raycastTarget = false;
        return image;
    }
}
