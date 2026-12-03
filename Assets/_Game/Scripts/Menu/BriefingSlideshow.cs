// BriefingSlideshow.cs
//
// The slideshow both briefings use (PrisonerBriefing and GrannyWeaponTutorial), so they look and work
// the same: a slide title and "2 / 4" on a text card, NEXT goes forward, BACK goes back (on the first
// slide it leaves the briefing), SKIP jumps to the last slide from anywhere, and READY (only on the
// last slide) starts the game.
//
// Videos: a slide with Has Video shows a 7:5 video frame on the left and its text on the right. If
// the slide has no clip yet, the frame shows a "VIDEO COMING SOON" placeholder instead. A clip that
// isn't 7:5 (e.g. the 16:9 weapon videos) is fitted inside the frame without stretching.
//
// Setup: Tools > Escape Granny > Build Main Menu builds both panels and fills in every field.

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

public abstract class BriefingSlideshow : MonoBehaviour
{
    [System.Serializable]
    public class Slide
    {
        public string title;
        [TextArea(3, 8)] public string text;
        [Tooltip("Show the video area on this slide (a placeholder until a Video clip is added).")]
        public bool hasVideo;
        [Tooltip("Optional. Leave empty to show the 'video coming soon' placeholder.")]
        public VideoClip video;
        [Tooltip("File name the menu builder looks for in the project (no extension), e.g. Tutorial_Hiding.")]
        public string videoFile;

        public Slide() { } // for Unity, when a slide is added with + in the Inspector

        public Slide(string title, string text, string videoFile = null)
        {
            this.title = title;
            this.text = text;
            this.videoFile = videoFile;
            hasVideo = !string.IsNullOrEmpty(videoFile);
        }
    }

    [SerializeField] protected MenuController menuController;

    [Header("Text (filled in by the menu builder)")]
    [SerializeField] private Text slideTitleText;
    [SerializeField] private Text stepText;
    [SerializeField] private Text briefingText;

    [Header("Buttons")]
    [Tooltip("Shown on every slide but the last.")]
    [SerializeField] private GameObject nextButton;
    [Tooltip("Shown only on the last slide.")]
    [SerializeField] private GameObject readyButton;
    [Tooltip("Jumps to the last slide (with READY). Hidden on the last slide.")]
    [SerializeField] private GameObject skipButton;

    [Header("Video area")]
    [SerializeField] private GameObject videoFrame;
    [SerializeField] private RawImage videoImage;
    [SerializeField] private VideoPlayer videoPlayer;
    [Tooltip("Shown in the video frame while a slide has no clip yet.")]
    [SerializeField] private GameObject videoPlaceholder;

    [Header("Text card layout")]
    [SerializeField] private RectTransform textCard;
    [SerializeField] private Vector2 cardPositionWithVideo = new Vector2(169f, -55f);
    [SerializeField] private Vector2 cardSizeWithVideo = new Vector2(562f, 230f);
    [SerializeField] private Vector2 cardPositionNoVideo = new Vector2(0f, -55f);
    [SerializeField] private Vector2 cardSizeNoVideo = new Vector2(900f, 230f);

    private Slide[] shown;
    private int current;
    private RenderTexture videoTexture;
    private bool videoInsetSaved;
    private Vector2 videoOffsetMin, videoOffsetMax; // the video's border inside its frame, as built

    // The slides to show, worked out each time the briefing opens.
    protected abstract Slide[] GetSlides();

    // BACK on the first slide: leave the briefing.
    protected abstract void OnBackFromFirstSlide();

    // Text shown on a slide, after {placeholders} are filled in. Override to add your own.
    protected virtual string FillIn(string text) => text;

    protected virtual void OnEnable()
    {
        // Opening the briefing (again) always starts at the first slide.
        shown = GetSlides();
        ShowSlide(0);
    }

    private void OnDisable()
    {
        if (videoPlayer != null) videoPlayer.Stop();
    }

    private void OnDestroy()
    {
        if (videoTexture != null) videoTexture.Release();
    }

    public void OnNextPressed() => ShowSlide(current + 1);

    // For players who already know the game: straight to the last slide, where READY is.
    public void OnSkipPressed() => ShowSlide(shown != null ? shown.Length - 1 : 0);

    public void OnBackPressed()
    {
        if (current > 0) ShowSlide(current - 1);
        else OnBackFromFirstSlide();
    }

    public void OnReadyPressed()
    {
        if (menuController != null) menuController.StartGame();
    }

    private void ShowSlide(int index)
    {
        if (shown == null || shown.Length == 0) return;
        current = Mathf.Clamp(index, 0, shown.Length - 1);
        var slide = shown[current];
        bool last = current == shown.Length - 1;

        if (slideTitleText != null) slideTitleText.text = slide.title;
        if (stepText != null) stepText.text = $"{current + 1} / {shown.Length}";
        if (briefingText != null) briefingText.text = FillIn(slide.text ?? "");

        // An older menu without a NEXT button just shows READY on every slide.
        if (nextButton != null) nextButton.SetActive(!last);
        if (readyButton != null) readyButton.SetActive(last || nextButton == null);
        if (skipButton != null) skipButton.SetActive(!last);

        ShowVideo(slide);
    }

    private void ShowVideo(Slide slide)
    {
        bool area = slide.hasVideo && videoFrame != null;
        bool playing = area && slide.video != null && videoPlayer != null && videoImage != null;

        if (videoFrame != null) videoFrame.SetActive(area);
        if (videoPlaceholder != null) videoPlaceholder.SetActive(area && !playing);
        if (videoImage != null) videoImage.enabled = playing;
        if (textCard != null)
        {
            textCard.anchoredPosition = area ? cardPositionWithVideo : cardPositionNoVideo;
            textCard.sizeDelta = area ? cardSizeWithVideo : cardSizeNoVideo;
        }

        if (videoPlayer == null) return;
        if (!playing)
        {
            videoPlayer.Stop();
            return;
        }

        // A texture the clip's own size, so nothing is squashed.
        int width = (int)Mathf.Max(16, slide.video.width), height = (int)Mathf.Max(16, slide.video.height);
        if (videoTexture == null || videoTexture.width != width || videoTexture.height != height)
        {
            if (videoTexture != null) videoTexture.Release();
            videoTexture = new RenderTexture(width, height, 0);
            videoTexture.Create();
        }
        videoImage.texture = videoTexture;
        FitVideo((float)width / height);

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = true;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = videoTexture;
        videoPlayer.clip = slide.video;
        videoPlayer.Play();
    }

    // Shrinks the video inside its frame to the clip's shape, with even bars top and bottom (wide
    // clips) or left and right (tall clips).
    private void FitVideo(float clipAspect)
    {
        var rt = videoImage.rectTransform;
        var frame = rt.parent as RectTransform;
        if (frame == null) return;
        if (!videoInsetSaved)
        {
            videoOffsetMin = rt.offsetMin;
            videoOffsetMax = rt.offsetMax;
            videoInsetSaved = true;
        }

        Vector2 inner = frame.rect.size - videoOffsetMin + videoOffsetMax;
        if (inner.x <= 0f || inner.y <= 0f) return;
        Vector2 fitted = inner.x / inner.y > clipAspect
            ? new Vector2(inner.y * clipAspect, inner.y)
            : new Vector2(inner.x, inner.x / clipAspect);
        Vector2 bars = (inner - fitted) / 2f;
        rt.offsetMin = videoOffsetMin + bars;
        rt.offsetMax = videoOffsetMax - bars;
    }
}
