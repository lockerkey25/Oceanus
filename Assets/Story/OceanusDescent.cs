using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The way down to Oceanus, before phase 1 (OceanusStage runs it the first time):
//   1. The dive: you swim the turtle down. The water darkens, rock walls slide up past you, and the
//      light fades until there is only a faint circle of it round the turtle.
//      As you near her, the trash drifting by is gone: what's left is knotted in her hair.
//   2. Cutscene: the turtle swims on its own to the middle of the screen, and the camera comes in close.
//   3. She emerges slowly out of the dark (OceanusStage), seen close up, and the darkness lifts.
//   4. A conversation (Resources/Dialogue/oceanus.txt); the camera pulls back to show all of her, and
//      the turtle moves off to start the fight.
// Sound: the dive's music (Resources/Music/dive_theme) sinks with you, muffled and lower the deeper you
// go, over DiveAmbience. The conversation has its own (Music/oceanus_meet); both die away as the turtle
// moves off.
public class OceanusDescent : MonoBehaviour
{
    [Header("Dive")]
    [Tooltip("Seconds of swimming down to reach her. Letting go still sinks, much more slowly.")]
    public float diveSeconds = 15f;
    [Range(0f, 1f)] public float sinkWithoutSwimming = 0.22f;
    [Tooltip("How far down (0..1) the drifting trash starts to disappear, so the water round her is clear.")]
    [Range(0f, 1f)] public float clearTrashFrom = 0.62f;
    [Header("Conversation")]
    [Tooltip("How close the camera is on her face as she appears and while you talk (view half-height; 5 = the whole screen). " +
             "Multiplied by OceanusStage.WorldScale, like the centre below.")]
    public float talkZoom = 3.5f;
    [Tooltip("Where it centres then, in world units (below the middle, so her face sits above the box).")]
    public Vector2 talkCentre = new Vector2(0f, -1.55f);
    [Tooltip("Seconds to come in close, in the dark before she appears.")]
    public float closeInSeconds = 2.6f;
    [Tooltip("Seconds to pull back after the conversation, showing all of her.")]
    public float pullOutSeconds = 2.6f;
    [Tooltip("Seconds to hold on the whole view before the turtle moves off.")]
    public float lookSeconds = 0.9f;
    [Header("Dark")]
    [Tooltip("Radius of the faint circle of light round the turtle, world units.")]
    public float lightRadius = 2.3f;
    [Tooltip("How dark it gets outside the circle (1 = nothing can be seen).")]
    [Range(0f, 1f)] public float darkness = 0.96f;
    public Color surfaceWater = new Color(0.08f, 0.34f, 0.62f, 1f);
    public Color deepWater = new Color(0.028f, 0.045f, 0.17f, 1f);

    // 0 at the start of the dive, 1 at the bottom (the journey card counts the last metres with it).
    public float Progress { get; private set; }
    public TurtleController Turtle { get; private set; }

    Camera cam;
    SpriteRenderer water, dark, glow;
    Material shafts, caustics;             // the same water textures as the whale's scene; they fade as it gets deep
    float wallIn = 1f;                     // the rock walls fade in, so they don't pop up at the change of scene
    Text hint;
    Canvas hintCanvas, bars;
    float scroll, flow;                    // how fast the world is rising past, and how far it has
    float gloom;                           // 0..1: how much of the darkness is showing
    float glowing;
    DiveAmbience sounds;

    class Drift { public SpriteRenderer r; public float speed, x, alpha; public bool wall, trash; }
    readonly List<Drift> drifts = new List<Drift>();

    // ------------------------------------------------------------------ scene
    public void Build()
    {
        cam = Camera.main;
        water = Piece("Deep Water", Block(), "Default", -60);
        BuildTextures();
        if (SpiritHandoff.Active) wallIn = -0.2f;
        Vector2 half = Half();
        Sprite speck = Spirit.DotSprite();
        for (int i = 0; i < 90; i++)
        {
            Drift d = new Drift { r = Piece("Snow", speck, "Default", i % 5 == 0 ? 62 : -45), speed = Random.Range(0.5f, 1.5f), alpha = Random.Range(0.12f, 0.5f) };
            float size = i % 5 == 0 ? 0.09f : 0.04f;
            d.r.transform.localScale = new Vector3(size, size * 1.4f, 1f);
            d.r.transform.position = new Vector3(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y), 0f);
            drifts.Add(d);
        }
        // Ledges of rock down both sides, so the way down is felt.
        for (int i = 0; i < 10; i++)
        {
            bool left = i % 2 == 0;
            Drift d = new Drift { r = Piece("Rock", Rock(31 + i), "Default", -50), speed = Random.Range(0.85f, 1.1f), wall = true, alpha = 1f };
            d.r.flipX = !left;
            d.r.transform.localScale = Vector3.one * Random.Range(0.9f, 1.35f);
            d.x = (left ? -1f : 1f) * (half.x - Random.Range(-0.2f, 0.7f));
            d.r.transform.position = new Vector3(d.x, -half.y - 3f + (i / 2) * (half.y * 2f + 6f) / 5f + (left ? 0f : 1.4f), 0f);
            drifts.Add(d);
        }
        for (int i = 0; i < 6; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/trash_" + i % 4);
            if (t == null) break;
            Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.height / 0.6f);
            Drift d = new Drift { r = Piece("Sinking Trash", s, "Default", -44), speed = Random.Range(0.35f, 0.6f), alpha = 0.75f, trash = true };
            d.r.transform.position = new Vector3(Random.Range(-half.x * 0.7f, half.x * 0.7f), -half.y - i * 3.2f - 1f, 0f);
            drifts.Add(d);
        }
        glow = Piece("Turtle Light", Disc(false, 0.5f), "Default", 79);
        dark = Piece("Dark", Disc(true, lightRadius), "Default", 80);
        Vector2 start = SpiritHandoff.Active ? Vector2.Scale(SpiritHandoff.At, half) : new Vector2(0f, half.y - 1.4f);
        Turtle = TurtleController.Create(start, transform);
        Turtle.safe = true;
        if (SpiritHandoff.Active)
        {   // it arrives as the spirit from the whale's scene, and becomes the turtle as it dives
            Turtle.shapeAlpha = 0f;
            orb = Spirit.Create(Turtle.Position, "Default", 90, false);
            orb.glow = 1.5f; orb.bob = false; orb.Awaken(false);       // exactly as the whale scene left it: the same glow, and the face
            orb.size = Spirit.OnWhale * OceanusStage.WorldScale;       // and the same size on screen (this view is wider)
        }
        Paint();
    }
    Spirit orb;

    // The streaks of light and the rippling caustics, sized so they look as they did in the whale's scene (this
    // view is wider by OceanusStage.WorldScale).
    void BuildTextures()
    {
        if (!VisualSettings.DepthFXOn) return;
        Vector2 half = Half();
        const float W = OceanusStage.WorldScale;
        shafts = OceanusFinale.LightShafts(transform, "Default", -55, new Vector2(half.x * 2.4f, half.y * 2.4f), 0.045f * W, half.y, 0.09f);
        if (shafts != null) { shafts.SetFloat("_Zoom", W); shafts.SetFloat("_Vary", 1f); }
        Shader ripple = Shader.Find("Oceanus/DepthFX/Caustics");
        if (ripple == null) return;
        caustics = new Material(ripple);
        caustics.SetFloat("_Intensity", 0.07f);
        caustics.SetFloat("_Scale", 0.35f / W);
        caustics.SetFloat("_SurfaceY", 7f * W);
        caustics.SetFloat("_FadeDepth", 18f * W);
        OceanusFinale.Square(transform, "Caustics", caustics, "overlay", 10, new Vector2(half.x * 2.1f, half.y * 2.1f));
    }

    // Half the whole view, however close the camera is at the moment.
    Vector2 Half()
    {
        if (cam == null) cam = Camera.main;
        return new Vector2(OceanusStage.ViewSize * (cam != null ? cam.aspect : 16f / 9f), OceanusStage.ViewSize);
    }

    SpriteRenderer Piece(string name, Sprite sprite, string layer, int order)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = sprite;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        return r;
    }

    void Update()
    {
        if (water == null) return;
        Paint();
    }

    void Paint()
    {
        float dt = Time.deltaTime;
        Vector2 half = Half();
        Color deep = Color.Lerp(surfaceWater, deepWater, Mathf.SmoothStep(0f, 1f, Progress * 1.15f));
        if (water != null)
        {
            water.color = deep;
            water.transform.localScale = new Vector3(half.x * 2f + 2f, half.y * 2f + 2f, 1f);
        }
        flow += scroll * dt;
        float lit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, Progress));      // no light from above that deep
        if (shafts != null) shafts.SetFloat("_Intensity", 0.09f * lit);
        if (caustics != null)
        {
            caustics.SetFloat("_Intensity", 0.07f * lit);
            caustics.SetVector("_Drift", new Vector4(0f, -flow * 0.6f * OceanusStage.WorldScale, 0f, 0f));      // it rises past with the rest
        }
        wallIn = Mathf.MoveTowards(wallIn, 1f, Mathf.Min(dt, 0.05f) / 3f);
        float walls = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, wallIn));
        foreach (Drift d in drifts)
        {
            if (d.r == null) continue;
            Vector3 p = d.r.transform.position;
            p.y += (scroll * d.speed + (d.wall ? 0f : 0.08f)) * OceanusStage.WorldScale * dt;     // same pace across the screen
            if (p.y > half.y + (d.wall ? 3.5f : 0.5f))
            {
                p.y -= half.y * 2f + (d.wall ? 7f : 1f);
                if (!d.wall) p.x = Random.Range(-half.x, half.x);
            }
            d.r.transform.position = p;
            if (d.trash && Progress > clearTrashFrom) d.alpha = Mathf.MoveTowards(d.alpha, 0f, 0.7f * dt);
            Color c = d.wall ? Color.Lerp(new Color(0.07f, 0.16f, 0.36f), deepWater, Mathf.Clamp01(Progress * 1.1f)) : new Color(0.8f, 0.9f, 1f);
            c.a = d.alpha * (d.wall ? walls : 1f - gloom * 0.4f);
            if (d.trash) c = new Color(0.7f, 0.76f, 0.95f, d.alpha);
            d.r.color = c;
        }
        if (Turtle != null && dark != null)
        {
            dark.transform.position = glow.transform.position = Turtle.transform.position;
            Color k = Color.Lerp(new Color(0.01f, 0.016f, 0.075f), deepWater, 0.15f);
            k.a = gloom * darkness;
            dark.color = k;
            glow.transform.localScale = Vector3.one * lightRadius * 2.4f * (1f + Mathf.Sin(Time.time * 1.7f) * 0.03f);
            glow.color = new Color(0.55f, 0.76f, 1f, 0.13f * glowing);
        }
    }

    // ------------------------------------------------------------------ 1 and 2: down, then to the middle
    public IEnumerator Dive()
    {
        hintCanvas = UIKit.NewCanvas("Dive Hint", 110, transform);
        CanisterGoal.Hidden = false;                          // the quest marker shows at the start of the dive (hidden again as the hint goes)
        hint = UIKit.Text("Hint", hintCanvas.transform, "HOLD S TO DIVE", 26, Color.white);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        hint.rectTransform.sizeDelta = new Vector2(800f, 50f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, 215f);      // the canister marker sits just under it
        Outline o = hint.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(3f, -3f);
        AudioClip theme = AudioManager.Track("dive_theme");
        if (theme != null) AudioManager.FadeMusicTo(theme, 0.2f, 0.2f); else AudioManager.PlayAmbience();
        sounds = DiveAmbience.Create();
        bool deepSound = false;

        while (Progress < 1f)
        {
            Keyboard kb = Keyboard.current;
            bool down = kb != null && (kb.sKey.isPressed || kb.downArrowKey.isPressed);
            float effort = down ? 1f : sinkWithoutSwimming;
            if (Turtle.IsDashing && down) effort = 1.8f;
            if (Time.timeScale > 0f) Progress = Mathf.Min(1f, Progress + effort * Time.deltaTime / Mathf.Max(1f, diveSeconds));
            scroll = Mathf.MoveTowards(scroll, 0.5f + effort * 2.8f, 5f * Time.deltaTime);
            // The turtle stays in the upper middle: the sea moves past it instead.
            Vector2 at = Turtle.Position;
            float floor = -0.6f * OceanusStage.WorldScale;
            if (at.y < floor) Turtle.transform.position = new Vector3(at.x, Mathf.MoveTowards(at.y, floor, 8f * Time.deltaTime), 0f);
            if (orb != null)
            {   // the spirit sinks and gradually becomes the turtle
                float m = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.58f, Progress));    // a spirit until about 24 m from her, then the turtle
                Turtle.shapeAlpha = m;
                orb.transform.position = Turtle.Position;
                orb.glow = Mathf.Lerp(1.5f, 0f, m);
                if (m >= 1f) { Destroy(orb.gameObject); orb = null; Turtle.shapeAlpha = 1f; SpiritHandoff.Active = false; }
            }
            gloom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.95f, Progress));
            glowing = gloom;
            // The music goes down with you (the dive's music only: hers, once it takes over, plays as it is).
            if (!talkMusic) AudioManager.SetMusicDepth(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 1f, Progress)));
            sounds.Set(Progress, Mathf.InverseLerp(0.8f, 3.3f, scroll));
            if (!deepSound && Progress > 0.6f)
            {
                deepSound = true;
                AudioClip rumble = Resources.Load<AudioClip>("Ambient/deep_rumble");
                if (rumble != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(rumble, 0.5f);
            }
            Color c = hint.color; c.a = Mathf.Clamp01((0.55f - Progress) * 6f); hint.color = c;
            if (Progress > 0.5f) CanisterGoal.Hidden = true;
            // The dive's music stays nearly to the bottom; hers takes over just before she appears (no silence between:
            // her track starts a few seconds in, see AudioLoops.txt).
            if (!talkMusic && Progress > 0.94f) StartTalkMusic(3.5f);
            yield return null;
        }

        // Cutscene: the turtle swims itself to the middle.
        Destroy(hintCanvas.gameObject);
        cutscene = Cutscenes.Begin("oceanus.arrive", transform);     // SKIP once seen, to the end of the talk (OceanusStage ends it)
        yield return Bars(true);
        Turtle.autoTarget = Vector2.zero;
        Coroutine closer = StartCoroutine(Zoom(talkZoom * OceanusStage.WorldScale, talkCentre * OceanusStage.WorldScale, closeInSeconds));
        for (float t = 0f; t < 6f && Vector2.Distance(Turtle.Position, Vector2.zero) > 0.12f; t += Time.deltaTime)
        {
            scroll = Mathf.MoveTowards(scroll, 0f, 1.5f * Time.deltaTime);
            sounds.Set(1f, Mathf.InverseLerp(0f, 3.3f, scroll));
            yield return null;
        }
        while (scroll > 0.01f) { scroll = Mathf.MoveTowards(scroll, 0f, 1.5f * Time.deltaTime); yield return null; }
        sounds.Set(1f, 0f);
        yield return closer;
        yield return new WaitForSeconds(0.9f);
    }

    // The cutscene from the turtle swimming itself to the middle until the turtle moves off to fight (OceanusStage.Arrive).
    public CutsceneRun cutscene;

    // ------------------------------------------------------------------ 3: the dark lifts as she appears
    // k: 0 to 1 over her emergence.
    public void Lift(float k)
    {
        // (the dive's underwater effect on the music must not reach hers: it left it muffled and low all through the talk)
        if (!talkMusic) AudioManager.SetMusicDepth(Mathf.Lerp(1f, 0.55f, Mathf.SmoothStep(0f, 1f, k)));
        gloom = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.75f, k));
        glowing = Mathf.Max(gloom, 1f - k);
        // The open water gives way to her as the dark goes.
        float fade = 1f - Mathf.Clamp01(k * 2.5f);
        foreach (Drift d in drifts) if (d.r != null) d.alpha = Mathf.Min(d.alpha, d.wall ? fade : fade * 0.5f);
    }

    bool talkMusic;
    // True from when her music comes in until the fight's own music starts: a whale calls now and then over it.
    public static bool TalkSounding;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTalk() { TalkSounding = false; }

    static IEnumerator WhaleCalls()
    {
        yield return new WaitForSeconds(Random.Range(14f, 20f));       // none right as the music starts
        string[] calls = { "whale_low", "whale_call", "whale_low", "whale_high" };
        while (TalkSounding && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == SceneFlow.Oceanus)
        {
            WhaleCry.Play(calls[Random.Range(0, calls.Length)], 0.55f, Random.Range(-0.4f, 0.4f), true);
            yield return new WaitForSeconds(Random.Range(18f, 28f));
        }
    }

    void StartTalkMusic(float fade)
    {
        talkMusic = true;
        TalkSounding = true;
        if (AudioManager.Instance != null) AudioManager.Instance.StartCoroutine(WhaleCalls());
        // Her music for the talk: two ocean ambience loops laid over each other (the finale keeps oceanus_talk).
        AudioClip words = AudioManager.Track("oceanus_meet") ?? AudioManager.Track("oceanus_talk");
        if (words != null) AudioManager.FadeMusicTo(words, Mathf.Min(fade, 2f), 1.2f);
    }

    // ------------------------------------------------------------------ 3b: her name, centred, like the card that names a new region
    // Resources/SFX/oceanus_title.wav is cropped so its hit lands 0.02 s in: the name appears the moment it is played.
    public IEnumerator Title(string words)
    {
        Canvas c = UIKit.NewCanvas("Oceanus Title", 260, transform);
        Text t = UIKit.Text("Name", c.transform, words, 240, Color.white);
        t.font = UIKit.TitleFont();
        UIKit.Center(t.rectTransform, new Vector2(1700f, 300f), Vector2.zero);
        Outline edge = t.gameObject.AddComponent<Outline>();               // the old UNTANGLE HER HAIR banner's ink-blue outline, scaled up with the letters
        edge.effectColor = UIKit.Ink;
        edge.effectDistance = new Vector2(6f, -6f);
        t.color = new Color(1f, 1f, 1f, 0f);
        AudioManager.Sfx("oceanus_title", 0.85f, 0f, 0f);
        const float inTime = 0.12f, hold = 2.4f, outTime = 0.9f;
        for (float s = 0f; s < inTime + hold + outTime; s += Time.deltaTime)
        {
            float a = Mathf.Clamp01(Mathf.Min(s / inTime, (inTime + hold + outTime - s) / outTime));
            t.color = new Color(1f, 1f, 1f, a);
            float settle = 1f - Mathf.Clamp01(s / 0.7f);                    // lands a little big, then eases to size
            t.rectTransform.localScale = Vector3.one * (1f + 0.07f * settle * settle);
            yield return null;
        }
        Destroy(c.gameObject);
    }

    // ------------------------------------------------------------------ 4: she speaks (seen close), then all of her
    public IEnumerator Talk(OceanusRig rig)
    {
        CanisterGoal.Hidden = true;                          // no quest marker while she speaks
        DialogueScript script = DialogueScript.Load("oceanus");
        if (script != null)
        {
            if (!talkMusic) StartTalkMusic(0.5f);
            DialogueUI ui = DialogueUI.Create(transform, true);
            int at = 0, guard = 0;
            while (at < script.steps.Count && guard++ < 500)
            {
                DialogueScript.Step step = script.steps[at++];
                if (step.kind == DialogueScript.Kind.Line)
                {
                    bool hers = step.speaker == "Oceanus";
                    if (hers && rig != null) rig.Anger(0.5f);
                    string name = string.IsNullOrEmpty(step.speaker) || step.speaker == "Narrator" ? null
                                : step.speaker == "MC" ? PlayerName.Plate : step.speaker.ToUpperInvariant();
                    yield return ui.Say(name, step.text, step.speaker);
                }
                else if (step.kind == DialogueScript.Kind.Jump) at = script.IndexOf(step.text);
                else if (step.kind == DialogueScript.Kind.Choices)
                {
                    var labels = new List<string>();
                    foreach (DialogueScript.Option option in step.options) labels.Add(option.text);
                    int pick = 0;
                    yield return ui.Choose(labels, i => pick = i);
                    DialogueScript.Option chosen = step.options[pick];
                    if (chosen.karma) { Karma.Add(1, "Words with Oceanus"); ui.Popup("+1 " + StoryEndings.karmaName); }
                    if (!string.IsNullOrEmpty(chosen.target)) at = script.IndexOf(chosen.target);
                }
                else if (step.speaker == "sound") AudioManager.Sfx(step.text, 0.8f, 0f);
                else if (step.speaker == "ending") break;
            }
            ui.Hide();
        }
        yield return Zoom(OceanusStage.ViewSize, Vector2.zero, pullOutSeconds);
        yield return new WaitForSeconds(lookSeconds);
        yield return Bars(false);
    }

    // Eases the camera to a new size and centre.
    IEnumerator Zoom(float size, Vector2 centre, float seconds)
    {
        if (cam == null) yield break;
        float from = cam.orthographicSize;
        Vector3 start = cam.transform.position, end = new Vector3(centre.x, centre.y, start.z);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            cam.orthographicSize = Mathf.Lerp(from, size, k);
            cam.transform.position = Vector3.Lerp(start, end, k);
            yield return null;
        }
        cam.orthographicSize = size;
        cam.transform.position = end;
    }

    // The turtle moves off to where the fight starts.
    public IEnumerator MoveOff(Vector2 to)
    {
        Turtle.autoTarget = null;                          // it stays where it is: the fight starts from here
        // (her music keeps playing right through to the fight's own: no silence between them)
        if (sounds != null) sounds.FadeOut(2.5f);
        yield return new WaitForSeconds(0.4f);
    }

    // Letterbox bars for the cutscene.
    IEnumerator Bars(bool on)
    {
        if (bars == null)
        {
            bars = UIKit.NewCanvas("Cutscene Bars", 250, transform);
            for (int i = 0; i < 2; i++)
            {
                Image bar = UIKit.Image("Bar", bars.transform, Color.black);
                RectTransform r = bar.rectTransform;
                r.anchorMin = new Vector2(0f, i); r.anchorMax = new Vector2(1f, i);
                r.pivot = new Vector2(0.5f, i);
                r.sizeDelta = new Vector2(0f, 0f);
            }
        }
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
            foreach (RectTransform r in bars.transform) r.sizeDelta = new Vector2(0f, 90f * (on ? k : 1f - k));
            yield return null;
        }
        foreach (RectTransform r in bars.transform) r.sizeDelta = new Vector2(0f, on ? 90f : 0f);
    }

    // ------------------------------------------------------------------ pictures
    static Sprite Block() =>
        Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

    // Dark: clear-ish round the middle, solid beyond `radius` world units; the picture spans 40 units (times
    // the stage's scale, so it still covers the wider view with the turtle at its edge).
    // Light: a soft round glow one unit across.
    static Sprite Disc(bool dark, float radius)
    {
        const int n = 512;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        float span = dark ? 40f * OceanusStage.WorldScale : 1f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / n * span;
                float a = dark ? Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius * 0.4f, radius * 1.25f, d)))
                               : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.5f, d));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / span);
    }

    // A jagged ledge of rock jutting from the left edge (white, tinted by the water).
    static Sprite Rock(int seed)
    {
        const int w = 56, h = 72;
        System.Random random = new System.Random(seed);
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        float reach = 8f;
        for (int y = 0; y < h; y++)
        {
            float bulge = Mathf.Sin(y / (float)h * Mathf.PI);
            reach = Mathf.Clamp(reach + random.Next(-3, 4), 4f, 22f);
            int to = Mathf.Min(w, Mathf.RoundToInt(bulge * 30f + reach * bulge + 2f));
            for (int x = 0; x < to; x++)
            {
                byte shade = x > to - 3 ? (byte)255 : (byte)(random.Next(0, 9) == 0 ? 200 : 150);
                px[y * w + x] = new Color32(shade, shade, shade, 255);
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.35f, 0.5f), 20f);
    }
}
