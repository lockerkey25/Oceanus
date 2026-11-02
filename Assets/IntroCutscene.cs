using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Placeholder intro: a black screen that types out a few lines, one at a time.
// Space, Enter, Esc or a click skips it. When it ends or is skipped, it's marked as
// seen (so it only plays on the first play) and the game loads.
// If StreamingAssets/<videoFile> exists, that video plays first (swap it by replacing the file).
// If it is missing or fails to load, the typed lines play instead.
public class IntroCutscene : MonoBehaviour
{
    public Text line;
    public Text skipHint;

    [TextArea]
    public string[] lines =
    {
        "[ CUTSCENE PLACEHOLDER ]",
        "The reef was quiet, once.",
        "Then the trash started falling.",
        "Eat. Hide. Survive.",
    };

    public float charactersPerSecond = 28f;
    public float holdTime = 1.4f;
    public float fadeOutTime = 0.4f;
    [Tooltip("Seconds before skipping works, so the click that started the game doesn't skip it.")]
    public float skipDelay = 0.4f;

    [Header("Video")]
    [Tooltip("Path inside Assets/StreamingAssets. Replace the file to swap the cutscene.")]
    public string videoFile = "Video/first_section.mov";
    [Tooltip("Also type the placeholder lines after the video.")]
    public bool playLinesAfterVideo = false;
    [Tooltip("Seconds to wait for the video to load before giving up.")]
    public float videoLoadTimeout = 6f;

    private bool finished;
    private float startedAt;
    private bool videoDone, videoFailed;

    IEnumerator Start()
    {
        startedAt = Time.unscaledTime;
        AudioManager.PlayAmbience();  // the menu theme is for the main menu only

        bool videoPlayed = false;
        string path = Path.Combine(Application.streamingAssetsPath, videoFile);
        if (!string.IsNullOrEmpty(videoFile) && File.Exists(path))
        {
            yield return PlayVideo(path);
            videoPlayed = !videoFailed;
        }
        if (videoPlayed && !playLinesAfterVideo) { Finish(); yield break; }
        if (line == null) { Finish(); yield break; }

        foreach (string text in lines)
        {
            SetAlpha(1f);
            line.text = "";

            // Type it out.
            for (float shown = 0f; shown < text.Length; shown += charactersPerSecond * Time.unscaledDeltaTime)
            {
                line.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(shown) + 1));
                yield return null;
            }
            line.text = text;

            yield return new WaitForSecondsRealtime(holdTime);

            for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
            {
                SetAlpha(1f - t / fadeOutTime);
                yield return null;
            }
            SetAlpha(0f);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        Finish();
    }

    IEnumerator PlayVideo(string path)
    {
        Canvas canvas = line != null ? line.canvas : FindAnyObjectByType<Canvas>();
        if (canvas == null) { videoFailed = true; yield break; }

        GameObject go = new GameObject("Cutscene Video");
        go.transform.SetParent(canvas.transform, false);
        RawImage img = go.AddComponent<RawImage>();
        img.raycastTarget = false;
        img.enabled = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        AspectRatioFitter fit = go.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        // Sit above the black background but under the text and skip hint.
        if (line != null) go.transform.SetSiblingIndex(line.transform.GetSiblingIndex());

        VideoPlayer vp = go.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.source = VideoSource.Url;
        vp.url = "file://" + path;
        vp.isLooping = false;
        vp.audioOutputMode = VideoAudioOutputMode.None;  // the video has no sound; ambience keeps playing
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.errorReceived += (v, msg) => { Debug.LogWarning("IntroCutscene video: " + msg); videoFailed = true; };
        vp.loopPointReached += v => videoDone = true;
        vp.Prepare();

        float waited = 0f;
        while (!vp.isPrepared && !videoFailed && waited < videoLoadTimeout)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!vp.isPrepared) { videoFailed = true; Destroy(go); yield break; }

        RenderTexture rtex = new RenderTexture((int)vp.width, (int)vp.height, 0);
        rtex.filterMode = FilterMode.Point;  // keep pixel art crisp
        vp.targetTexture = rtex;
        img.texture = rtex;
        fit.aspectRatio = (float)vp.width / vp.height;
        vp.Play();
        yield return null;
        img.enabled = true;

        while (!videoDone && !videoFailed) yield return null;

        if (videoFailed) { Destroy(go); rtex.Release(); yield break; }
        // Finished normally: leave the last frame up while the next thing starts.
        if (playLinesAfterVideo) { Destroy(go); rtex.Release(); }
    }

    void Update()
    {
        if (finished || Time.unscaledTime - startedAt < skipDelay) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool skip = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                                    kb.escapeKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (skip) Finish();
    }

    public void Finish()
    {
        if (finished) return;
        finished = true;
        StopAllCoroutines();
        SceneFlow.MarkIntroSeen();
        SceneFlow.LoadFirstLevel();
    }

    void SetAlpha(float a)
    {
        Color c = line.color;
        c.a = a;
        line.color = c;
    }
}
