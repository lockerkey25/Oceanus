using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// The intro. Plays the cutscene video (with sound), then a placeholder card for the part
// that isn't made yet (the main character turning into a fish), then the game loads.
//   - Swap the video: replace Assets/StreamingAssets/Video/first_section.mp4 (keep H.264).
//   - Skipping is only possible with the SKIP button, so a stray click or key can't skip it.
//   - If the video file is missing or fails, the old typed "lines" play instead.
// When it ends or is skipped, it's marked as seen (first play only) and the game loads.
public class IntroCutscene : MonoBehaviour
{
    public Text line;
    public Text skipHint;   // old "SPACE / CLICK" label; hidden, the SKIP button replaces it

    [Header("Video")]
    [Tooltip("Path inside Assets/StreamingAssets. Replace the file to swap the cutscene.")]
    public string videoPath = "Video/first_section.mp4";
    [Tooltip("Played in order right after the main video (paths inside Assets/StreamingAssets): the boy going to\n" +
             "sleep, then the ocean spirit cursing him. When any of them plays, the placeholder card is skipped.")]
    public string[] moreVideos = { "Video/mc_sleep.mp4", "Video/spirit_curse.mp4" };
    [Range(0f, 1f)] public float videoVolume = 1f;
    [Tooltip("Seconds to wait for the video to load before giving up.")]
    public float videoLoadTimeout = 6f;

    [Header("Letterbox")]
    [Tooltip("Cinematic black bars over the top and bottom of the video, in reference pixels (1080 tall). Same look as the chase opening. 0 = none.")]
    public float letterboxHeight = 130f;
    [Tooltip("On: the bars cover part of the picture (true cinematic crop). Off: the video shrinks to fit between the bars, nothing is cut off.")]
    public bool cropVideoToBars = true;
    public float letterboxSlideTime = 0.6f;

    [Header("Text")]
    [Tooltip("Only plays if the video is missing or fails.")]
    [TextArea]
    public string[] lines =
    {
        "The reef was quiet, once.",
        "Then the trash started falling.",
        "Eat. Hide. Survive.",
    };
    [Tooltip("Always plays after the video. Replace with the real scene when it exists.")]
    [TextArea]
    public string[] afterVideoLines =
    {
        "The main character turns into a fish.",
    };

    public float charactersPerSecond = 28f;
    public float holdTime = 1.4f;
    public float fadeOutTime = 0.4f;
    [Tooltip("Seconds before the SKIP button works, so the click that started the game doesn't hit it.")]
    public float skipDelay = 0.6f;

    private bool finished;
    private float startedAt;
    private bool videoDone, videoFailed;
    private RectTransform skipRect;
    private Image skipFace;
    private Text skipLabel;

    IEnumerator Start()
    {
        startedAt = Time.unscaledTime;
        EnsureAudioListener();
        AudioManager.PlayAmbience();  // the menu theme is for the main menu only
        BuildSkipButton();

        bool videoPlayed = false;
        // On the web, StreamingAssets is a URL on the server, not a folder: File.Exists can't see it
        // (it always says false), so there we skip the check and let the VideoPlayer load the URL.
        bool web = Application.platform == RuntimePlatform.WebGLPlayer;
        string path = web ? Application.streamingAssetsPath + "/" + (videoPath ?? "")
                          : Path.Combine(Application.streamingAssetsPath, videoPath ?? "");
        if (!string.IsNullOrEmpty(videoPath) && (web || File.Exists(path)))
        {
            if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();  // the video has its own sound
            yield return PlayVideo(path);
            videoPlayed = !videoFailed;
            AudioManager.PlayAmbience();
        }

        // The next part of the story (the boy falls asleep, the ocean spirit curses him).
        bool morePlayed = false;
        if (moreVideos != null)
            foreach (string more in moreVideos)
            {
                if (string.IsNullOrEmpty(more) || finished) continue;
                string p2 = web ? Application.streamingAssetsPath + "/" + more : Path.Combine(Application.streamingAssetsPath, more);
                if (!web && !File.Exists(p2)) continue;
                videoDone = false; videoFailed = false;
                if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();
                yield return PlayVideo(p2);
                if (!videoFailed) morePlayed = true;
            }
        if (morePlayed) AudioManager.PlayAmbience();

        if (line != null && !finished)
        {
            if (!videoPlayed && !morePlayed) yield return TypeLines(lines);
            if (!morePlayed) yield return TypeLines(afterVideoLines);   // placeholder, until the real scene exists
        }
        Finish();
    }

    IEnumerator TypeLines(string[] texts)
    {
        if (texts == null) yield break;
        foreach (string text in texts)
        {
            SetAlpha(1f);
            line.text = "";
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
        if (!cropVideoToBars && letterboxHeight > 0f)
        {
            // The picture area is the space between the bars.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(0f, letterboxHeight);
            rt.offsetMax = new Vector2(0f, -letterboxHeight);
        }
        // Above the black background, under the text and the skip button.
        if (line != null) go.transform.SetSiblingIndex(line.transform.GetSiblingIndex());

        RectTransform barTop = null, barBottom = null;
        if (letterboxHeight > 0f)
        {
            barTop = MakeBar("Letterbox Top", canvas.transform, true);
            barBottom = MakeBar("Letterbox Bottom", canvas.transform, false);
        }

        bool web = Application.platform == RuntimePlatform.WebGLPlayer;
        VideoPlayer vp = go.AddComponent<VideoPlayer>();
        vp.playOnAwake = false;
        vp.source = VideoSource.Url;
        vp.url = web ? path : "file://" + path.Replace('\\', '/');   // the web build loads it over http
        vp.isLooping = false;
        if (web)
        {
            // Web builds can't route video sound through an AudioSource; play it directly.
            vp.audioOutputMode = VideoAudioOutputMode.Direct;
            vp.controlledAudioTrackCount = 1;
            vp.EnableAudioTrack(0, true);
            vp.SetDirectAudioVolume(0, videoVolume);
        }
        else
        {
            AudioSource audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.volume = videoVolume;
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.controlledAudioTrackCount = 1;
            vp.SetTargetAudioSource(0, audio);
        }
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.errorReceived += (v, msg) => { Debug.LogWarning("IntroCutscene video: " + msg); videoFailed = true; };
        vp.loopPointReached += v => videoDone = true;
        vp.Prepare();

        float waited = 0f;
        float timeout = web ? Mathf.Max(videoLoadTimeout, 20f) : videoLoadTimeout;  // it downloads first on the web
        while (!vp.isPrepared && !videoFailed && waited < timeout)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!vp.isPrepared) { videoFailed = true; Destroy(go); yield break; }

        RenderTexture rtex = new RenderTexture((int)vp.width, (int)vp.height, 0);
        vp.targetTexture = rtex;
        img.texture = rtex;
        fit.aspectRatio = (float)vp.width / vp.height;
        vp.Play();
        yield return null;
        img.enabled = true;
        yield return SlideBars(barTop, barBottom, 0f, letterboxHeight);

        while (!videoDone && !videoFailed) yield return null;

        yield return SlideBars(barTop, barBottom, letterboxHeight, 0f);
        if (barTop != null) Destroy(barTop.gameObject);
        if (barBottom != null) Destroy(barBottom.gameObject);
        Destroy(go);
        rtex.Release();
    }

    // A black bar stuck to the top or bottom edge. SlideBars animates its height.
    RectTransform MakeBar(string name, Transform parent, bool top)
    {
        Image bar = UIKit.Image(name, parent, Color.black);
        RectTransform r = bar.rectTransform;
        float y = top ? 1f : 0f;
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = Vector2.zero;
        if (line != null) r.SetSiblingIndex(line.transform.GetSiblingIndex());  // under text and skip button
        return r;
    }

    IEnumerator SlideBars(RectTransform top, RectTransform bottom, float from, float to)
    {
        if (top == null || bottom == null) yield break;
        float time = Mathf.Max(0.01f, letterboxSlideTime);
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float h = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            top.sizeDelta = bottom.sizeDelta = new Vector2(0f, h);
            yield return null;
        }
        top.sizeDelta = bottom.sizeDelta = new Vector2(0f, to);
    }

    // With no AudioListener in the scene nothing can be heard. The Intro scene's camera had none.
    void EnsureAudioListener()
    {
        if (FindAnyObjectByType<AudioListener>() != null) return;
        Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (cam != null) cam.gameObject.AddComponent<AudioListener>();
        else gameObject.AddComponent<AudioListener>();
    }

    // The only way to skip: a pixel-style button in the bottom-right corner.
    void BuildSkipButton()
    {
        if (skipHint != null) skipHint.gameObject.SetActive(false);
        Canvas canvas = line != null ? line.canvas : FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        Image border = UIKit.Image("Skip Button", canvas.transform, Color.black);
        skipRect = border.rectTransform;
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(1f, 0f);
        skipRect.sizeDelta = new Vector2(220f, 64f);
        skipRect.anchoredPosition = new Vector2(-48f, 40f);
        skipFace = UIKit.Image("Face", skipRect, new Color(0.03f, 0.09f, 0.19f, 0.85f));
        UIKit.Stretch(skipFace.rectTransform, 4f);
        skipLabel = UIKit.Text("Label", skipFace.rectTransform, "SKIP >>", 20, UIKit.LightBlue);
        UIKit.Stretch(skipLabel.rectTransform);
    }

    void Update()
    {
        if (finished || skipRect == null) return;
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        bool over = RectTransformUtility.RectangleContainsScreenPoint(skipRect, mouse.position.ReadValue(), null);
        skipFace.color = over ? UIKit.Blue : new Color(0.03f, 0.09f, 0.19f, 0.85f);
        skipLabel.color = over ? Color.white : UIKit.LightBlue;

        if (over && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - startedAt >= skipDelay)
        {
            AudioManager.PlaySelect();
            Finish();
        }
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
