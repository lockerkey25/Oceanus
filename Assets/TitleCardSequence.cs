using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The OCEANUS title card at the start of the Reef (stage 2), right after the shark chase.
//   1. The chase ends with a bubble wipe that covers the screen. The Reef loads under it.
//   2. The bubbles pop and show the sky with cinematic bars. OCEANUS slams in letter by
//      letter, the title theme swells.
//   3. The camera rolls down out of the sky, splashes through the water line, and settles
//      on the fish. The bars open, the HUD slides back and the player gets control.
// Nothing here is saved in the scene: the sequence builds itself when the Reef loads
// (see Hook), and only after the chase (SceneFlow.TitleCardPending) or when the dev
// toggle "Oceanus > Test Shortcuts > Reef Title Card Every Time" is on.
// Everything is a public field below so it is easy to tune.
public class TitleCardSequence : MonoBehaviour
{
    [Header("Text")]
    public string title = "OCEANUS";
    [Tooltip("Same size and look as the OCEANUS title on the main menu.")]
    public int titleSize = 200;
    public Color titleColor = Color.white;
    [Header("Fish drop point")]
    [Tooltip("The fish is placed here (X) when the title card plays, so the camera lands inside the map instead of past its left edge. Y is kept.")]
    public bool moveFishToDrop = true;
    public float dropX = -50f;   // was -14.5: start at the left end, where the seafloor is in view
    [Header("Camera")]
    [Tooltip("Height of the camera at the start, up in the sky (world units).")]
    public float skyY = 8f;
    [Tooltip("Camera zoom (orthographic size) at the start. It pulls back to the normal size while rolling down.")]
    public float startSize = 2.4f;
    [Header("Timing (seconds)")]
    public float revealSeconds = 1.3f;
    public float titleDelay = 0.55f;
    public float letterStagger = 0.09f;
    public float holdSeconds = 1.9f;    // was 3.2: playtest said it stayed on OCEANUS too long
    public float rollSeconds = 4.6f;    // was 5.5
    [Header("Cinematic")]
    public float letterboxHeight = 130f;
    public float skipDelay = 0.8f;

    // ------------------------------------------------------------------ hook
    // Domain reload is off in this project, so unsubscribe before subscribing.
    private static bool devShownThisSession;
    public static void DevAllowAgain() => devShownThisSession = false;   // the dev tools jumped: "every time" means it

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        devShownThisSession = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool pending = SceneFlow.TitleCardPending;
        SceneFlow.TitleCardPending = false;
        bool isReef = scene.name == SceneFlow.Game;
        // After the chase it always plays. The dev toggle plays it once per Play session, so
        // "try again" after dying doesn't bring it back.
        bool dev = SceneFlow.DevForceTitleCard && !devShownThisSession;
        if (isReef && (pending || dev))
        {
            devShownThisSession = true;
            new GameObject("Title Card Sequence").AddComponent<TitleCardSequence>();
            return;
        }
        // The title theme plays for the whole Reef stage. Locking stops the Reef's own
        // MusicStarter from swapping it for the ambience; leaving the Reef unlocks it again.
        AudioManager.MusicLocked = isReef;
        if (isReef) AudioManager.EnsureMusic(AudioManager.TitleTheme, 0.4f, 1.5f);
        if (BubbleWipe.Exists)
        {
            GameObject go = new GameObject("Bubble Reveal");
            go.AddComponent<BubbleRevealOnly>();
        }
    }

    // Runs a plain bubble reveal, for when a wipe was left over but there is no title card.
    class BubbleRevealOnly : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return BubbleWipe.Get().Reveal(0.9f);
            Destroy(gameObject);
        }
    }

    // ------------------------------------------------------------------ state
    private Camera cam;
    private Behaviour brain;            // Cinemachine's brain, switched off while we drive the camera
    private PlayerMovement player;
    private FishHealth health;
    private ReefTutorial tutorial;
    private bool prevDecay;
    private float camZ;
    private float origSize;
    private Vector2 endPos;
    private Vector2 camBase;
    private float camSize;
    private float shake;
    private Vector2 titleWorld;

    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<Collider2D> hiddenColliders = new List<Collider2D>();

    private Canvas canvas;
    private RectTransform barTop, barBottom, titleRoot, frame;
    private Text[] letters;
    private RectTransform[] letterRects;
    private float[] letterScale;
    private Image flash;
    private SkipButton skipButton;
    private bool skipped, revealDone, finishing;
    private float startedAt;
    private float titleStart = -1f;

    private class Bit { public RectTransform rt; public Image img; public float vy, wob, phase, age, life, baseX; }
    private readonly List<Bit> bits = new List<Bit>();

    // ------------------------------------------------------------------ setup
    void Awake()
    {
        startedAt = Time.unscaledTime;
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        player = FindAnyObjectByType<PlayerMovement>();
        if (cam == null || player == null)
        {
            Debug.LogWarning("TitleCardSequence: no camera or player in this scene, skipping the title card.");
            AudioManager.MusicLocked = false;
            if (BubbleWipe.Exists) gameObject.AddComponent<BubbleRevealOnly>();
            else Destroy(gameObject);
            enabled = false;
            return;
        }

        // Take over the camera from Cinemachine for the duration.
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
            if (b != null && b.GetType().Name == "CinemachineBrain") { brain = b; b.enabled = false; }
        camZ = cam.transform.position.z;
        origSize = cam.orthographicSize;
        if (moveFishToDrop)
        {
            Vector3 fp = player.transform.position;
            player.transform.position = new Vector3(dropX, fp.y, fp.z);
        }
        FindBounds();
        camSize = startSize;
        endPos = ClampToBounds(player.transform.position, origSize);
        camBase = new Vector2(endPos.x, skyY);
        titleWorld = camBase + new Vector2(0f, 0.15f);
        ApplyCamera(0f);

        // Keep the fish safe and the HUD out of the shot.
        player.inputEnabled = false;
        health = player.GetComponent<FishHealth>();
        if (health != null) { prevDecay = health.decayOverTime; health.decayOverTime = false; }
        foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>())
            if (c.enabled) { c.enabled = false; hiddenColliders.Add(c); }
        tutorial = FindAnyObjectByType<ReefTutorial>();
        if (tutorial != null) tutorial.enabled = false;   // its start-up delay then begins after the title
        foreach (Canvas c in FindObjectsByType<Canvas>())
        {
            if (c.GetComponentInParent<BubbleWipe>() != null) continue;   // the wipe carried over from the chase must stay, to pop open
            if (c.isRootCanvas && c.enabled) { c.enabled = false; hiddenCanvases.Add(c); }
        }

        BuildUi();
        BubbleWipe.Get().SetCovered();   // the screen stays covered until Run reveals it

        // Title theme (the chase normally has already started fading it in).
        AudioManager.MusicLocked = true;
        AudioManager.EnsureMusic(AudioManager.TitleTheme, 0.3f, 1.5f);   // no restart if the chase already faded it in
    }

    // The same area the Cinemachine confiner keeps the normal camera inside.
    private bool hasBounds;
    private Bounds bounds;
    void FindBounds()
    {
        GameObject go = GameObject.Find("CameraBounds");
        Collider2D c = go != null ? go.GetComponent<Collider2D>() : null;
        if (c == null) return;
        hasBounds = true;
        bounds = c.bounds;
    }

    Vector2 ClampToBounds(Vector2 p, float size)
    {
        if (!hasBounds) return p;
        float halfH = size, halfW = size * cam.aspect;
        if (bounds.size.x > halfW * 2f) p.x = Mathf.Clamp(p.x, bounds.min.x + halfW, bounds.max.x - halfW);
        if (bounds.size.y > halfH * 2f) p.y = Mathf.Clamp(p.y, bounds.min.y + halfH, bounds.max.y - halfH);
        return p;
    }

    void Start()
    {
        if (enabled) StartCoroutine(Run());
    }

    void BuildUi()
    {
        canvas = UIKit.NewCanvas("Title Card", 800, transform);

        barTop = MakeBar("Bar Top", true);
        barBottom = MakeBar("Bar Bottom", false);
        barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, letterboxHeight);   // bars are already in, like the chase

        // Everything that moves (title, bubbles, flash) is clipped to the area between the bars.
        frame = UIKit.Rect("Frame", canvas.transform);
        frame.gameObject.AddComponent<RectMask2D>();
        UIKit.Stretch(frame);
        UpdateFrame();

        titleRoot = UIKit.Rect("Title", frame);
        titleRoot.anchorMin = titleRoot.anchorMax = new Vector2(0.5f, 0.5f);
        titleRoot.sizeDelta = Vector2.zero;

        int n = title.Length;
        letters = new Text[n];
        letterRects = new RectTransform[n];
        letterScale = new float[n];
        // Exactly the main menu's title: Jersey 10, white, a dark outline and a soft drop shadow. Each letter
        // is its own Text so it can slam in, but they are laid out with the font's own letter widths, so
        // together they read as the same word.
        Font font = UIKit.TitleFont();
        font.RequestCharactersInTexture(title, titleSize, FontStyle.Normal);
        float[] advance = new float[n];
        float total = 0f;
        for (int i = 0; i < n; i++)
        {
            font.GetCharacterInfo(title[i], out CharacterInfo info, titleSize, FontStyle.Normal);
            advance[i] = Mathf.Max(8f, info.advance);
            total += advance[i];
        }
        float cursor = -total * 0.5f;
        for (int i = 0; i < n; i++)
        {
            Text t = UIKit.Text("Letter " + title[i], titleRoot, title[i].ToString(), titleSize, titleColor);
            t.font = font;
            Outline outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = UIKit.Ink;
            outline.effectDistance = new Vector2(6f, -6f);
            Shadow sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(0f, -14f);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(advance[i] + 24f, titleSize * 1.3f);
            rt.anchoredPosition = new Vector2(cursor + advance[i] * 0.5f, 0f);
            cursor += advance[i];
            rt.localScale = Vector3.zero;
            letters[i] = t;
            letterRects[i] = rt;
        }

        flash = UIKit.Image("Flash", frame, new Color(1f, 1f, 1f, 0f));
        UIKit.Stretch(flash.rectTransform);

        // above this card's own canvas; it appears after the first moments
        skipButton = SkipButton.Create(transform, () => { if (!finishing) skipped = true; }, skipDelay, 810);
    }

    RectTransform MakeBar(string name, bool top)
    {
        Image bar = UIKit.Image(name, canvas.transform, Color.black);
        RectTransform r = bar.rectTransform;
        float y = top ? 1f : 0f;
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = Vector2.zero;
        return r;
    }

    // ------------------------------------------------------------------ the show
    IEnumerator Run()
    {
        // 1. Pop the bubbles.
        StartCoroutine(RevealWipe());
        yield return Wait(titleDelay);

        // 2. OCEANUS slams in, letter by letter.
        titleStart = Time.unscaledTime;
        AudioManager.Sfx("chase_start", 0.8f, 0f);
        for (int i = 0; i < letters.Length && !skipped; i++)
        {
            StartCoroutine(PopLetter(i));
            AudioManager.Sfx("coral_break", 0.4f, 0.12f, 0.02f);
            shake = Mathf.Max(shake, 0.05f);
            yield return Wait(letterStagger);
        }
        yield return Wait(0.35f);
        shake = Mathf.Max(shake, 0.12f);

        // Hold on the title, camera barely drifting up.
        float holdEnd = Time.unscaledTime + holdSeconds;
        while (Time.unscaledTime < holdEnd && !skipped)
        {
            camBase.y += 0.05f * Time.unscaledDeltaTime;
            yield return null;
        }

        // 3. Roll down out of the sky.
        float startY = camBase.y;
        Vector2 startPos = camBase;
        bool crossed = false;
        for (float t = 0f; t < rollSeconds && !skipped; t += Time.unscaledDeltaTime)
        {
            float e = EaseInOutCubic(t / rollSeconds);
            camBase = Vector2.Lerp(startPos, LandingSpot(), e);        // where the fish is now, not where it was when the card began
            camSize = Mathf.Lerp(startSize, origSize, e);
            float water = WaterSurface.SurfaceY(camBase.x, player.waterLevelY);
            if (!crossed && camBase.y <= water + 0.25f)
            {
                crossed = true;
                SplashDown();
            }
            yield return null;
        }
        if (!crossed) SplashDown(skipped);   // skipped: no big show, just switch the music

        endPos = LandingSpot();
        camBase = endPos;
        camSize = origSize;
        yield return Finish();
    }

    // Where the game's own camera will want to be: on the fish, kept inside the same bounds as the Cinemachine confiner.
    Vector2 LandingSpot() => player != null ? ClampToBounds(player.transform.position, origSize) : endPos;

    IEnumerator RevealWipe()
    {
        yield return BubbleWipe.Get().Reveal(revealSeconds, true);   // the title card has its own bars
        revealDone = true;
    }

    void SplashDown(bool quiet = false)
    {
        if (quiet) return;
        shake = Mathf.Max(shake, 0.25f);
        AudioManager.Sfx("splash_in", 1f, 0.03f);
        if (WaterSurface.Active != null)
        {
            float x = camBase.x;
            WaterSurface.Active.Splash(x - 1.4f, -2.5f, 1.1f);
            WaterSurface.Active.Splash(x + 1.4f, -2.2f, 1.0f);
            WaterSurface.Active.Splash(x, -2.5f, 1.4f);
        }
        StartCoroutine(FlashScreen(0.35f, 0.3f));
        SpawnBubbleBurst(34);
    }

    IEnumerator Finish()
    {
        if (finishing) yield break;
        finishing = true;
        while (!revealDone) yield return null;   // never leave bubbles hanging

        // Landed. It used to stop dead here, hold still while the bars slid away, and then pop the whole HUD in and let
        // the game's camera start moving. Now the game's own camera has the shot at once (it is already on the fish, so
        // nothing moves), the bars open while the HUD fades in, and the fish gets control part-way through.
        float open = skipped ? 0.25f : 0.7f;
        if (skipButton != null) skipButton.Remove();
        camBase = LandingSpot();
        shake = 0f;
        ApplyCamera(0f);
        ReleaseCamera();
        BeginFadeIn();
        for (float t = 0f; t < open; t += Time.unscaledDeltaTime)
        {
            float h = Mathf.Lerp(letterboxHeight, 0f, Mathf.SmoothStep(0f, 1f, t / open));
            barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, h);
            SetFade(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 1f, t / open)));
            if (t >= open * 0.55f) GiveControl();
            yield return null;
        }

        Restore();
        Destroy(gameObject);
    }

    bool cameraReleased, controlGiven, fadeStarted, fadeEnded;
    readonly List<CanvasGroup> fadeGroups = new List<CanvasGroup>();
    readonly List<float> fadeAlpha = new List<float>();
    readonly List<bool> fadeAdded = new List<bool>();

    // Cinemachine takes over again, from where the card stopped.
    void ReleaseCamera()
    {
        if (cameraReleased) return;
        cameraReleased = true;
        if (cam != null) cam.orthographicSize = origSize;
        WarpVirtualCamera();
        if (brain != null) brain.enabled = true;
    }

    // The HUD canvases that were switched off come back at alpha 0 and are faded up (a canvas that already has a
    // CanvasGroup keeps its own alpha as the end point).
    void BeginFadeIn()
    {
        if (fadeStarted) return;
        fadeStarted = true;
        foreach (Canvas c in hiddenCanvases)
        {
            if (c == null) continue;
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            bool added = g == null;
            if (added) g = c.gameObject.AddComponent<CanvasGroup>();
            fadeGroups.Add(g); fadeAlpha.Add(g.alpha); fadeAdded.Add(added);
            g.alpha = 0f;
            c.enabled = true;
        }
    }

    void SetFade(float k)
    {
        for (int i = 0; i < fadeGroups.Count; i++) if (fadeGroups[i] != null) fadeGroups[i].alpha = fadeAlpha[i] * k;
    }

    void EndFade()
    {
        if (fadeEnded) return;
        fadeEnded = true;
        BeginFadeIn();                                     // (a card that never got as far still gives the canvases back)
        for (int i = 0; i < fadeGroups.Count; i++)
        {
            if (fadeGroups[i] == null) continue;
            fadeGroups[i].alpha = fadeAlpha[i];
            if (fadeAdded[i]) Destroy(fadeGroups[i]);
        }
    }

    // The fish can swim again, and bites again.
    void GiveControl()
    {
        if (controlGiven) return;
        controlGiven = true;
        foreach (Collider2D c in hiddenColliders) if (c != null) c.enabled = true;
        if (health != null) health.decayOverTime = prevDecay;
        if (player != null) player.inputEnabled = true;
        EcosystemKeeper.KeepPredatorsAwayFromPlayer();   // nothing waiting right on top of the fish
    }

    void Restore()
    {
        EndFade();
        GiveControl();
        if (tutorial != null) tutorial.enabled = true;
        ReleaseCamera();
    }

    // Cinemachine's camera still thinks the fish is at its old spot. Put it where the camera is
    // now and tell it not to blend from its old state, so control returns with no swing.
    void WarpVirtualCamera()
    {
        if (cam == null) return;
        foreach (Behaviour b in FindObjectsByType<Behaviour>())
        {
            if (b == null || b.GetType().Name != "CinemachineCamera") continue;
            Vector3 p = cam.transform.position;
            b.transform.position = new Vector3(p.x, p.y, b.transform.position.z);
            System.Reflection.PropertyInfo prop = b.GetType().GetProperty("PreviousStateIsValid");
            if (prop != null && prop.CanWrite) prop.SetValue(b, false);
        }
    }

    // If the object is destroyed early (scene change), give everything back.
    void OnDestroy()
    {
        if (enabled && cam != null && (!finishing || !fadeEnded)) { finishing = true; Restore(); }
    }

    // ------------------------------------------------------------------ frame updates
    void ApplyCamera(float dt)
    {
        if (cameraReleased) return;                          // Cinemachine has the shot again
        Vector2 off = Vector2.zero;
        if (shake > 0.002f)
        {
            off = Random.insideUnitCircle * shake;
            shake *= Mathf.Exp(-7f * dt);
        }
        Vector2 pos = ClampToBounds(camBase, camSize);
        cam.transform.position = new Vector3(pos.x + off.x, pos.y + off.y, camZ);
        cam.orthographicSize = camSize;
    }

    void LateUpdate()
    {
        if (cam == null || canvas == null) return;
        ApplyCamera(Time.unscaledDeltaTime);

        // The title lives in the world: it moves with the sky as the camera rolls down.
        float px = 540f / camSize;
        Vector3 cp = cam.transform.position;
        titleRoot.anchoredPosition = new Vector2((titleWorld.x - cp.x) * px, (titleWorld.y - cp.y) * px);
        titleRoot.localScale = Vector3.one * (px / (540f / startSize));

        // Gentle wave through the letters, plus the pop scale.
        float now = Time.unscaledTime;
        for (int i = 0; i < letterRects.Length; i++)
        {
            Vector2 p = letterRects[i].anchoredPosition;
            p.y = titleStart < 0f ? 0f : Mathf.Sin(now * 2.4f + i * 0.75f) * titleSize * 0.05f;
            letterRects[i].anchoredPosition = p;
            letterRects[i].localScale = Vector3.one * letterScale[i];
        }

        UpdateFrame();
        UpdateBits(Time.unscaledDeltaTime);
    }

    // Keeps the clipping area exactly between the bars, also while they slide open.
    void UpdateFrame()
    {
        float h = barTop != null ? barTop.sizeDelta.y : letterboxHeight;
        frame.offsetMin = new Vector2(0f, h);
        frame.offsetMax = new Vector2(0f, -h);
    }

    // ------------------------------------------------------------------ little animations
    IEnumerator PopLetter(int i)
    {
        const float time = 0.38f;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            float k = t / time;
            // Starts huge, slams down a little past 1 and settles.
            letterScale[i] = Mathf.Lerp(2.6f, 1f, EaseOutBack(t / time));
            yield return null;
        }
        letterScale[i] = 1f;
    }

    IEnumerator FlashScreen(float peak, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            flash.color = new Color(1f, 1f, 1f, peak * (1f - t / seconds));
            yield return null;
        }
        flash.color = new Color(1f, 1f, 1f, 0f);
    }

    void SpawnBubbleBurst(int count)
    {
        Sprite sprite = BubbleWipe.MakeBubbleSprite();
        for (int i = 0; i < count; i++)
        {
            Image img = UIKit.Image("Bit", frame, new Color(1f, 1f, 1f, 0.9f));
            img.sprite = sprite;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            float size = Random.Range(18f, 70f);
            rt.sizeDelta = new Vector2(size, size);
            float x = Random.Range(-900f, 900f);
            rt.anchoredPosition = new Vector2(x, -40f);
            rt.SetSiblingIndex(rt.parent.childCount - 2);   // under the flash
            bits.Add(new Bit
            {
                rt = rt, img = img, baseX = x,
                vy = Random.Range(500f, 1100f) * (1.4f - size / 100f),
                wob = Random.Range(20f, 60f), phase = Random.value * 6.28f,
                life = Random.Range(1.4f, 2.4f),
            });
        }
    }

    void UpdateBits(float dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.age += dt;
            if (b.age >= b.life) { Destroy(b.rt.gameObject); bits.RemoveAt(i); continue; }
            Vector2 p = b.rt.anchoredPosition;
            p.y += b.vy * dt;
            p.x = b.baseX + Mathf.Sin(b.age * 5f + b.phase) * b.wob;
            b.rt.anchoredPosition = p;
            b.img.color = new Color(1f, 1f, 1f, 0.9f * (1f - Mathf.Pow(b.age / b.life, 2f)));
        }
    }

    // ------------------------------------------------------------------ helpers
    // Waits in real time but ends early if the player skips.
    IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !skipped; t += Time.unscaledDeltaTime) yield return null;
    }

    static float EaseInOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }

    static float EaseOutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.9f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }
}
