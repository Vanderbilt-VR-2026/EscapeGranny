// HouseAmbience.cs
//
// Background horror ambience for the whole round. Every clip in Assets/_Game/Resources/Ambience/ is
// played one after another (A, B, A, B...) with a slow crossfade between them, so it keeps going
// however long the round lasts. It fades in when the house loads and fades out when time runs out
// (RoundTimer.TimeUp) or the prisoner escapes (EscapeExit.Escaped).
//
// It's "2D" sound: the same in both ears wherever you are, not coming from a place in the house, and
// it ignores the floor rules. Each headset plays it itself, so both players hear it with no networking.
//
// Setup: nothing. It starts itself in the game scene (the one with the escape door), not in the main
// menu (which has its own MenuAudio). To change the sounds, put clips in Resources/Ambience.
// Tip: select long ambience clips and set Load Type = Streaming in the Inspector, so a several-minute
// file isn't loaded into memory all at once.

using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HouseAmbience : MonoBehaviour
{
    private const string ClipsFolder = "Ambience"; // Assets/_Game/Resources/Ambience
    private const float Volume = 0.4f;             // under footsteps, doors and weapons
    private const float FadeInSeconds = 4f;
    private const float CrossfadeSeconds = 5f;
    private const float FadeOutSeconds = 3f;

    private static HouseAmbience current;

    private AudioClip[] clips;
    private AudioSource[] sources; // two, so one can fade out while the next fades in
    private int playing;           // which source is the current one
    private int nextClip;
    private bool stopping;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded += (scene, mode) => StartIfGameScene(scene);
        StartIfGameScene(SceneManager.GetActiveScene());
    }

    private static void StartIfGameScene(Scene scene)
    {
        if (current != null) return;
        // The game scene is the one with the escape door (the menu has a house too, but no escape door).
        if (FindFirstObjectByType<EscapeDoor>() == null) return;

        var clips = Resources.LoadAll<AudioClip>(ClipsFolder);
        if (clips.Length == 0)
        {
            Debug.LogWarning("[HouseAmbience] No clips in Assets/_Game/Resources/Ambience, so no ambience.");
            return;
        }

        // Lives in the game scene, so it's removed when the scene changes (back to the menu or lobby).
        var go = new GameObject("HouseAmbience");
        SceneManager.MoveGameObjectToScene(go, scene);
        current = go.AddComponent<HouseAmbience>();
        current.Begin(clips);
    }

    private void Begin(AudioClip[] loadedClips)
    {
        clips = loadedClips;
        nextClip = Random.Range(0, clips.Length); // start with either one

        sources = new AudioSource[2];
        for (int i = 0; i < 2; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f; // 2D: same in both ears, everywhere
            s.volume = 0f;
            s.priority = 0;      // never cut off when lots of other sounds play
            sources[i] = s;
        }

        RoundTimer.TimeUp += FadeOutAndStop;
        EscapeExit.Escaped += FadeOutAndStop;

        StartCoroutine(PlayForever());
        Debug.Log($"[HouseAmbience] Playing {clips.Length} ambience clip(s).");
    }

    private void OnDestroy()
    {
        RoundTimer.TimeUp -= FadeOutAndStop;
        EscapeExit.Escaped -= FadeOutAndStop;
        if (current == this) current = null;
    }

    private IEnumerator PlayForever()
    {
        float fade = FadeInSeconds; // the first clip fades in from silence
        while (!stopping)
        {
            var clip = clips[nextClip];
            nextClip = (nextClip + 1) % clips.Length; // alternate A, B, A, B (or loop one clip)

            int incoming = 1 - playing;
            sources[incoming].clip = clip;
            sources[incoming].volume = 0f;
            sources[incoming].Play();
            yield return Crossfade(sources[playing], sources[incoming], fade);
            playing = incoming;

            // Let this clip play until it's time to fade into the next one.
            float wait = clip.length - fade - CrossfadeSeconds;
            if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
            fade = Mathf.Min(CrossfadeSeconds, clip.length * 0.5f);
        }
    }

    private IEnumerator Crossfade(AudioSource from, AudioSource to, float seconds)
    {
        float fromStart = from.volume;
        for (float t = 0f; t < seconds && !stopping; t += Time.unscaledDeltaTime)
        {
            float k = t / seconds;
            from.volume = fromStart * (1f - k);
            to.volume = Volume * k;
            yield return null;
        }
        if (stopping) yield break;
        from.volume = 0f;
        from.Stop();
        to.volume = Volume;
    }

    private void FadeOutAndStop()
    {
        if (stopping) return;
        stopping = true;
        StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        float a = sources[0].volume, b = sources[1].volume;
        for (float t = 0f; t < FadeOutSeconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / FadeOutSeconds;
            sources[0].volume = a * k;
            sources[1].volume = b * k;
            yield return null;
        }
        sources[0].Stop();
        sources[1].Stop();
    }
}
