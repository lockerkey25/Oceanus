using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// The intro: three clips under one pair of cinematic bars, which slide in once and stay.
//   1. the story so far, then an "a few years later" card (YearsLaterCard: a ticking clock on black)
//   2. the boy asleep, cut straight into
//   3. the water spirit: it holds still on its first picture while it speaks; at "@wave" in
//      Resources/Dialogue/spirit.txt the clip plays (the wand wave, the spell and their sound) under the next line,
//      then a bubble wipe into the game.
//   - Swap a clip: replace the file in Assets/StreamingAssets/Video (keep H.264). The spirit's is made from a plain
//     animation by Tools/spirit_spell.swift, which adds the spell: put a new one in Tools/video_sources and run it.
//   - Skipping is only possible with the SKIP button, so a stray click or key can't skip it.
//   - If no video can play, the old typed "lines" play instead.
// When it ends or is skipped, it's marked as seen (first play only) and the game loads.
public class IntroCutscene : MonoBehaviour
{
    public Text line;
    public Text skipHint;   // old "SPACE / CLICK" label; hidden, the SKIP button replaces it

    [Header("Video")]
    [Tooltip("Path inside Assets/StreamingAssets. Replace the file to swap the cutscene.")]
    public string videoPath = "Video/first_section.mp4";
    [Tooltip("The boy asleep, after the time skip.")]
    public string sleepVideoPath = "Video/mc_sleep.mp4";
    [Tooltip("The water spirit. Holds its first picture until the dialogue's @wave, then plays, and holds its last.")]
    public string spiritVideoPath = "Video/spirit_curse.mp4";
    [Range(0f, 1f)] public float videoVolume = 1f;
    [Tooltip("Seconds to wait for the video to load before giving up.")]
    public float videoLoadTimeout = 6f;

    [Header("Letterbox")]
    [Tooltip("Cinematic black bars over the top and bottom of the video, in reference pixels (1080 tall). Same look as the chase opening. 0 = none.")]
    public float letterboxHeight = 130f;
    [Tooltip("On: the bars cover part of the picture (true cinematic crop). Off: the video shrinks to fit between the bars, nothing is cut off.")]
    public bool cropVideoToBars = true;
    public float letterboxSlideTime = 0.6f;

    [Header("Years later")]
    [Tooltip("The words under the clock between the first and second clip.")]
    public string yearsLaterText = "A few years later...";
    [Tooltip("The least seconds the clock is on screen, fades included. (The ticking runs 7.7.)")]
    public float yearsLaterSeconds = 5f;

    [Header("Falling canister (in the shot of her eyes, at the end of the first clip)")]
    [Tooltip("The first clip's time, in seconds, when the canister's shadow starts down into view. Her eyes open about 2.5 s later. 0 = no canister.")]
    public float canisterFallAt = 21.7f;
    [Tooltip("Its height, as a part of the picture's height.")]
    [Range(0.05f, 0.8f)] public float canisterHeight = 0.5f;
    [Tooltip("Degrees its top leans to the left. The main menu's can leans 15.")]
    public float canisterLean = 30f;
    [Tooltip("How dark the shadow is.")]
    [Range(0f, 1f)] public float canisterShadow = 0.6f;

    [Header("Water spirit")]
    [Tooltip("The dialogue file in Resources/Dialogue spoken over the spirit's clip.")]
    public string spiritDialogue = "spirit";
    [Tooltip("Seconds the spirit's line stays after it has typed out, before going on by itself.")]
    public float spiritHoldSeconds = 2.5f;
    [Tooltip("Seconds of bubble wipe into the game.")]
    public float wipeSeconds = 1.1f;

    [Header("Text")]
    [Tooltip("Only plays if the video is missing or fails.")]
    [TextArea]
    public string[] lines =
    {
        "The reef was quiet, once.",
        "Then the trash started falling.",
        "Eat. Hide. Survive.",
    };
    [Tooltip("Only plays if the boy's and the spirit's clips are both missing or fail.")]
    [TextArea]
    public string[] afterVideoLines =
    {
        "The main character turns into a fish.",
    };

    public float charactersPerSecond = 28f;
    public float holdTime = 1.4f;
    public float fadeOutTime = 0.4f;
    [Tooltip("Seconds of the opening before the SKIP button shows.")]
    public float skipAfter = 3f;
    [Tooltip("The same, the first time the opening is ever played.")]
    public float skipAfterFirstTime = 5f;

    // One video on screen: its player and the picture it draws on.
    class Clip
    {
        public GameObject go;
        public VideoPlayer player;
        public RawImage picture;
        public AspectRatioFitter fit;
        public RenderTexture texture;
        public bool done, failed;
    }

    const int BarOrder = 310;   // over the dialogue box (300), under SKIP (580) and the bubbles (900)

    private readonly List<Clip> clips = new List<Clip>();
    private RectTransform barTop, barBottom;
    private bool finished;
    private AudioSource theme;       // the opening's music (the start of the remix), played a few bars at a time
    private int themeBar;            // the bar line it will go on from (it pauses on bar lines)
    private LoopingSource water;     // underwater ambience under the whole opening

    [Header("Music")]
    [Tooltip("Resources/Music clip: the start of the Aquatic Ambiance remix. It plays in pieces that start and stop on bar lines.")]
    public string themeTrack = "intro_theme";
    [Tooltip("The first clip's time when the music starts: the canister floats on the sea.")]
    public float themeStartAt = 13f;
    [Tooltip("On: the music starts at the drift and plays straight through the whole opening, no pauses (the beat comes in during the clock). Off: pieces that pause on bar lines, as set below.")]
    public bool playThrough = true;
    [Tooltip("Bars played over the canister's drift, until the shot of her eyes (it pauses on the bar line).")]
    public int barsInStory = 2;
    [Tooltip("Bars played over the clock (it pauses on the bar line, and stays quiet through the boy's sleep).")]
    public int barsInClock = 2;
    [Tooltip("The spirit scene goes on from the pause and keeps playing, into the remix's beat. Off: it plays one more bar and stops.")]
    public bool spiritPlaysBeat = true;
    [Tooltip("In the clip, the second the first note sounds = the first bar line.")]
    public float themeFirstBar = 0.115f;
    [Tooltip("Seconds in one bar of the clip (4 beats at about 70 BPM).")]
    public float themeBarSeconds = 3.436f;
    [Tooltip("Seconds after the clock appears that the music starts: its first chord lands on the first tick.")]
    public float themeDelay = 0.6f;
    [Range(0f, 1f)] public float themeVolume = 1f;
    [Tooltip("The water ambience layered under the whole opening (0 = none).")]
    [Range(0f, 1f)] public float waterVolume = 0.5f;

    IEnumerator Start()
    {
        EnsureAudioListener();
        ChaseDirector.PlayOpeningAgain();
        StopMusic();                  // the menu theme is for the main menu only
        StartWater();                 // the sea under everything that follows
        BuildSkipButton();

        // 1. The story so far.
        Clip story = Open(videoPath);
        yield return Ready(story);
        bool storyPlayed = Usable(story);
        if (storyPlayed)
        {
            StopMusic();  // the video has its own sound
            yield return Show(story);
            if (!story.failed) StartCoroutine(StoryMusic(story));
            if (!story.failed) CanisterShadow.Create(story.picture, story.player, canisterFallAt, canisterHeight, canisterLean, canisterShadow);
            yield return PlayToEnd(story);
            storyPlayed = !story.failed;
        }

        // 2. Years pass; the boy sleeps. (The next clip loads while the clock turns.)
        Clip sleep = Open(sleepVideoPath);
        if (storyPlayed && sleep != null) yield return YearsLater(story);
        yield return Ready(sleep);
        bool sleepPlayed = Usable(sleep);

        // 3. The spirit loads while the boy sleeps, so one can cut straight into the other.
        Clip spirit = Open(spiritVideoPath);
        if (sleepPlayed)
        {
            Close(story);
            StopMusic();
            yield return Show(sleep, 0.8f);
            yield return PlayToEnd(sleep, 2);   // its very last picture is black: stop just short of it
        }

        yield return Ready(spirit);
        if (Usable(spirit))
        {
            StopMusic();
            yield return PutUp(spirit, true);        // held on its first picture until the wand wave
            if (!spirit.failed)
            {
                if (!playThrough || theme == null) StartCoroutine(PlayBars(spiritPlaysBeat ? 0 : 1));   // the music goes on from its pause
                spirit.picture.color = Color.white;  // a straight cut
                Close(story);
                Close(sleep);
                StartCoroutine(PlayToEnd(spirit, 2));    // (stops just short of the very end)
                yield return SpiritSpeaks(spirit);
                Finish();
                yield break;
            }
        }

        if (!sleepPlayed && line != null)
        {
            Close(story);
            AudioManager.PlayAmbience();
            if (!storyPlayed) yield return TypeLines(lines);
            yield return TypeLines(afterVideoLines);
        }
        Finish();
    }

    // The sea's own sound, from the first moment to the last, faded in so it is not there at once.
    void StartWater()
    {
        if (waterVolume <= 0f || AudioManager.Instance == null) return;
        AudioClip clip = AudioManager.Instance.underwaterAmbience;
        if (clip == null) return;
        water = LoopingSource.Create("Opening Water", transform, AudioManager.Instance.musicGroup);
        water.clip = clip;
        water.volume = 0f;
        water.Play();
        StartCoroutine(RiseWater());
    }

    // What a music AudioSource's volume of 1 is: the mixer applies the Options slider, otherwise it is the slider.
    static float MusicLevel()
    {
        AudioManager m = AudioManager.Instance;
        if (m == null) return 1f;
        return m.musicGroup != null ? 1f : (m.MusicEnabled ? m.MusicVolume : 0f);
    }

    IEnumerator RiseWater()
    {
        for (float t = 0f; t < 2.5f && water != null; t += Time.unscaledDeltaTime)
        {
            water.volume = waterVolume * MusicLevel() * Mathf.SmoothStep(0f, 1f, t / 2.5f);
            yield return null;
        }
        if (water != null) water.volume = waterVolume * MusicLevel();
    }

    // The music is one clip played in pieces. Each piece starts on a bar line, runs a whole number of bars
    // and pauses on the next bar line (a short fade into it), so every pause and every restart is on the beat.
    // bars <= 0: plays on to the end.
    IEnumerator PlayBars(int bars, float delay = 0f)
    {
        AudioClip clip = string.IsNullOrEmpty(themeTrack) ? null : AudioManager.Track(themeTrack);
        if (clip == null || AudioManager.Instance == null) yield break;
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        if (theme == null)
        {
            theme = new GameObject("Opening Theme").AddComponent<AudioSource>();
            theme.transform.SetParent(transform, false);
            theme.playOnAwake = false;
            theme.loop = false;
            theme.clip = clip;
            theme.outputAudioMixerGroup = AudioManager.Instance.musicGroup;
        }
        float level = themeVolume * MusicLevel();
        float from = themeFirstBar + themeBar * themeBarSeconds;
        theme.volume = level;
        theme.time = Mathf.Min(from, clip.length - 0.01f);
        theme.Play();
        if (bars <= 0) yield break;

        float to = themeFirstBar + (themeBar + bars) * themeBarSeconds;
        themeBar += bars;
        const float soften = 0.06f;
        while (theme != null && theme.isPlaying && theme.time < to)
        {
            theme.volume = level * Mathf.Clamp01((to - theme.time) / soften);
            yield return null;
        }
        if (theme == null) yield break;
        theme.Pause();
        theme.volume = level;
    }

    // Over the canister's drift: waits for the second in the first clip, then plays up to the shot of her eyes.
    IEnumerator StoryMusic(Clip story)
    {
        while (!story.done && !story.failed && story.player.time < themeStartAt) yield return null;
        if (story.done || story.failed) yield break;
        yield return PlayBars(playThrough ? 0 : barsInStory);
    }

    static void StopMusic()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();
    }

    // ------------------------------------------------------------------ the clips

    // Starts loading a video (path inside StreamingAssets). Null when there is none to load.
    Clip Open(string file)
    {
        if (string.IsNullOrEmpty(file)) return null;
        // On the web, StreamingAssets is a URL on the server, not a folder: File.Exists can't see it
        // (it always says false), so there we skip the check and let the VideoPlayer load the URL.
        bool web = Application.platform == RuntimePlatform.WebGLPlayer;
        string path = web ? Application.streamingAssetsPath + "/" + file : Path.Combine(Application.streamingAssetsPath, file);
        if (!web && !File.Exists(path)) return null;
        Canvas canvas = line != null ? line.canvas : FindAnyObjectByType<Canvas>();
        if (canvas == null) return null;

        Clip clip = new Clip { go = new GameObject("Cutscene Video") };
        clips.Add(clip);
        clip.go.transform.SetParent(canvas.transform, false);
        clip.picture = clip.go.AddComponent<RawImage>();
        clip.picture.raycastTarget = false;
        clip.picture.enabled = false;
        RectTransform rt = clip.picture.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        clip.fit = clip.go.AddComponent<AspectRatioFitter>();
        clip.fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        if (!cropVideoToBars && letterboxHeight > 0f)
        {
            // The picture area is the space between the bars.
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(0f, letterboxHeight);
            rt.offsetMax = new Vector2(0f, -letterboxHeight);
        }

        VideoPlayer vp = clip.player = clip.go.AddComponent<VideoPlayer>();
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
            AudioSource audio = clip.go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.volume = videoVolume;
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.controlledAudioTrackCount = 1;
            vp.SetTargetAudioSource(0, audio);
        }
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.errorReceived += (v, msg) => { Debug.LogWarning("IntroCutscene video: " + msg); clip.failed = true; };
        vp.loopPointReached += v => clip.done = true;
        vp.Prepare();
        return clip;
    }

    // Waits until it has loaded, or gives up on it.
    IEnumerator Ready(Clip clip)
    {
        if (clip == null) yield break;
        bool web = Application.platform == RuntimePlatform.WebGLPlayer;
        float timeout = web ? Mathf.Max(videoLoadTimeout, 20f) : videoLoadTimeout;  // it downloads first on the web
        for (float waited = 0f; !clip.player.isPrepared && !clip.failed && waited < timeout; waited += Time.unscaledDeltaTime)
            yield return null;
        if (!clip.player.isPrepared) clip.failed = true;
        if (clip.failed) { Close(clip); yield break; }

        clip.texture = new RenderTexture((int)clip.player.width, (int)clip.player.height, 0);
        clip.player.targetTexture = clip.texture;
        clip.picture.texture = clip.texture;
        clip.fit.aspectRatio = (float)clip.player.width / clip.player.height;
    }

    static bool Usable(Clip clip) => clip != null && !clip.failed && clip.go != null;

    // Puts the clip's picture up (over any earlier one, under the bars, the text and the skip button) and starts it.
    // fadeIn > 0: it comes up from black first, then plays.
    IEnumerator Show(Clip clip, float fadeIn = 0f)
    {
        yield return PutUp(clip, fadeIn > 0f);
        if (clip.failed) yield break;
        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            clip.picture.color = new Color(1f, 1f, 1f, t / fadeIn);
            yield return null;
        }
        clip.picture.color = Color.white;
        if (fadeIn > 0f) clip.player.Play();
        yield return BarsIn();
    }

    // Draws the first picture and, if asked, pauses on it (see-through then, ready to fade in).
    // The picture only appears once it is really there, so cutting from one clip to the next shows no black between.
    IEnumerator PutUp(Clip clip, bool pause)
    {
        clip.player.Play();
        for (float waited = 0f; clip.player.frame < 1 && !clip.failed && waited < 1f; waited += Time.unscaledDeltaTime)
            yield return null;
        if (pause) clip.player.Pause();
        if (clip.failed) { Close(clip); yield break; }

        clip.go.transform.SetSiblingIndex(clip.go.transform.parent.childCount - 1);
        if (line != null) clip.go.transform.SetSiblingIndex(line.transform.GetSiblingIndex());
        clip.picture.color = new Color(1f, 1f, 1f, pause ? 0f : 1f);
        clip.picture.enabled = true;
    }

    // Waits for the end, leaving the last picture up. framesShort: stop that many frames early.
    static IEnumerator PlayToEnd(Clip clip, int framesShort = 0)
    {
        while (!clip.done && !clip.failed)
        {
            long frames = (long)clip.player.frameCount;
            if (framesShort > 0 && frames > framesShort + 1 && clip.player.frame >= frames - 1 - framesShort)
            {
                clip.player.Pause();
                clip.done = true;
                yield break;
            }
            yield return null;
        }
    }

    void Close(Clip clip)
    {
        if (clip == null) return;
        if (clip.go != null) Destroy(clip.go);
        if (clip.texture != null) { clip.texture.Release(); Destroy(clip.texture); }
        clip.go = null;
        clip.texture = null;
        clips.Remove(clip);
    }

    void OnDestroy()
    {
        foreach (Clip clip in clips)                       // skipped part way through
            if (clip.texture != null) { clip.texture.Release(); Destroy(clip.texture); }
        clips.Clear();
    }

    // ------------------------------------------------------------------ years later

    // The first clip sinks into black, and on it the years go by (YearsLaterCard).
    IEnumerator YearsLater(Clip last)
    {
        for (float t = 0f; t < 1.4f; t += Time.unscaledDeltaTime)
        {
            last.picture.color = Color.Lerp(Color.white, Color.black, Mathf.SmoothStep(0f, 1f, t / 1.4f));
            yield return null;
        }
        last.picture.color = Color.black;
        yield return new WaitForSecondsRealtime(0.5f);

        if (!playThrough || theme == null) StartCoroutine(PlayBars(playThrough ? 0 : barsInClock, themeDelay));
        yield return YearsLaterCard.Run(yearsLaterText, yearsLaterSeconds);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    // ------------------------------------------------------------------ the spirit

    IEnumerator SpiritSpeaks(Clip spirit)
    {
        yield return BarsIn();                       // (already up unless the clips before it were missing)
        yield return new WaitForSecondsRealtime(0.2f);

        DialogueScript script = DialogueScript.Load(spiritDialogue);
        bool waved = false;
        if (script != null)
        {
            DialogueUI dialogue = DialogueUI.Create(null);   // a root of its own, like the clock
            dialogue.autoAdvance = Mathf.Max(0.5f, spiritHoldSeconds);   // part of the cutscene: no click
            dialogue.SetBottom(145f);                // clear of the bottom bar, where the fish's own first words sit too
            foreach (DialogueScript.Step step in script.steps)
                if (step.kind == DialogueScript.Kind.Command && step.speaker == "wave")
                {
                    spirit.player.Play();            // under the line that follows
                    waved = true;
                }
                else if (step.kind == DialogueScript.Kind.Line)
                    yield return dialogue.Say(step.speaker, step.text, "spirit");
        }
        if (!waved) spirit.player.Play();            // no @wave in the file: after the words

        while (!spirit.done && !spirit.failed) yield return null;   // let the animation finish first

        BubbleWipe wipe = BubbleWipe.Get();
        wipe.SetBars(letterboxHeight);               // the same bars, so they never move
        yield return wipe.Cover(wipeSeconds);        // TitleCardSequence's scene hook pops them in the next scene
        yield return new WaitForSecondsRealtime(0.15f);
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

    // The cinematic bars slide in the first time and then stay until the scene ends. They have a canvas of their
    // own (a root, not under the intro's), so they are drawn over the spirit's dialogue box.
    IEnumerator BarsIn()
    {
        if (letterboxHeight <= 0f || barTop != null) yield break;
        Canvas canvas = UIKit.NewCanvas("Intro Bars", BarOrder);
        barTop = MakeBar("Letterbox Top", canvas.transform, true);
        barBottom = MakeBar("Letterbox Bottom", canvas.transform, false);
        yield return SlideBars(barTop, barBottom, 0f, letterboxHeight);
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

    // The only way to skip: the SKIP button (the same one as everywhere).
    void BuildSkipButton()
    {
        if (skipHint != null) skipHint.gameObject.SetActive(false);
        SkipButton.Create(transform, Finish, SceneFlow.IntroSeen ? skipAfter : skipAfterFirstTime);
    }

    public void Finish()
    {
        if (finished) return;
        finished = true;
        StopAllCoroutines();
        AudioManager.PlayAmbience();  // a clip may have stopped it (also when skipped part way)
        // The opening's own sounds go out under the bubbles instead of being cut.
        var fade = new GameObject("Opening Fade").AddComponent<OpeningFade>();
        if (water != null) fade.Add(water, null);
        if (theme != null) fade.Add(null, theme);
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

// Takes the opening's music and water out over a second, after the scene they belong to has gone.
public class OpeningFade : MonoBehaviour
{
    readonly System.Collections.Generic.List<LoopingSource> loops = new System.Collections.Generic.List<LoopingSource>();
    readonly System.Collections.Generic.List<AudioSource> sources = new System.Collections.Generic.List<AudioSource>();
    readonly System.Collections.Generic.List<float> from = new System.Collections.Generic.List<float>();

    public void Add(LoopingSource loop, AudioSource source)
    {
        DontDestroyOnLoad(gameObject);
        if (loop != null) { loop.transform.SetParent(transform, false); loops.Add(loop); from.Add(loop.volume); }
        if (source != null) { source.transform.SetParent(transform, false); sources.Add(source); from.Add(source.volume); }
        StartCoroutine(Run());
    }

    System.Collections.IEnumerator Run()
    {
        const float seconds = 1.2f;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / seconds;
            int i = 0;
            foreach (LoopingSource l in loops) if (l != null) l.volume = from[i++] * k;
            foreach (AudioSource s in sources) if (s != null) s.volume = from[i++] * k;
            yield return null;
        }
        Destroy(gameObject);
    }
}
