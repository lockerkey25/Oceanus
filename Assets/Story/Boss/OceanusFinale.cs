using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The culmination of the Oceanus phase (it replaces the scrapped "phase 2"): a cutscene with one quick time event.
//
//   1. The last piece of trash (ATONE): the typed keys take the blow where they were, in one move (flash, spring, streaming lines),
//      and sink into the dark; then calls in it.
//   2. Deeper still: Oceanus, drawn from the team's phase_2.psd (640 x 360 pixel art, two animation frames, cut between),
//      fades up out of the black in a deep-sea scene. Her hair is a soft mesh (like a Live2D puppet) that sways.
//   3. Her top bundle of hair flows in from the right to the left; then the single layer of hair lying over the canister
//      slowly draws back into the bottom right corner and shows it.
//   4. The camera comes down on the turtle and the canister (black bars, darkened edges). The canister beats like a
//      heart, faster as time runs out, with a soft glow and three rings behind it that light from the widest in,
//      then it beats: press SPACE in time. Out of time = game over
//      (her eyes closed); TRY AGAIN comes straight back to this moment (OceanusStage.finaleRetry).
//   5. The turtle coils, leaps, slows as it closes, and hits. The canister cracks and bursts and is gone. The turtle turns
//      back into the spirit (the dive, in reverse), the camera goes in on her eye in the picture on screen, a warm light
//      softens it, and it ends in black, where OceanusStage plays the ending. With too little karma it cuts to black
//      right after the hit instead (BadEnding).
//
// Art: Resources/Oceanus/finale (a_B..a_E and b_B..b_E are the two frames' four layers, hair.png the covering strands,
// canister.png), cut from the PSD by a script; the Overlay layers are baked in.
public class OceanusFinale : MonoBehaviour
{
    // ---- the picture's own measurements (canvas pixels, origin top left)
    const float CW = 640f, CH = 360f;
    static readonly Vector2 CanisterTopLeft = new Vector2(579f, 256f);
    static readonly Vector2 CanisterPx = new Vector2(598.5f, 287f);
    static readonly Vector2 HairTopLeft = new Vector2(204f, 161f);
    static readonly Vector2 EyePx = new Vector2(556f, 97f);

    [Header("Timing (seconds)")]
    [Tooltip("The impact on the last word (ATONE), one continuous move: the gather, the blow, the hold, the sinking away.")]
    public float impactGather = 0.3f;
    public float impactSeconds = 0.45f;
    public float impactHold = 0.7f;
    public float impactSink = 0.9f;
    [Tooltip("Darkness after it, before the deep-water scene begins to appear (blackSeconds adds to it).")]
    public float darkSeconds = 3.4f;
    public float blackSeconds = 1.3f;
    public float arriveSeconds = 4.5f;
    public float bundleSeconds = 3.6f;
    public float retreatSeconds = 8f;
    [Tooltip("Time to press SPACE at the canister.")]
    public float qteSeconds = 6f;

    // ---- world <-> picture
    Camera cam;
    float ps;                                   // world units per picture pixel
    float shiftX;                               // pins the picture's right edge (her face, the canister) to the screen's
    const float RightBleed = 4f;                // picture pixels kept past the screen edge, so the sway never shows a seam
    Vector3 W(Vector2 px, float z = 0f) => new Vector3((px.x - CW * 0.5f) * ps + shiftX, (CH * 0.5f - px.y) * ps, z);

    OceanusStage stage;
    TurtleController turtle;
    float shake;
    float baseSize;

    // ---- the camera: what it looks at and how close (1 = the whole picture), plus a short jab in
    Vector2 viewFocus;
    float viewZoom = 1f, punch;
    int viewMove;                              // a newer move takes over from an older one
    float cine;                                // 0..1: the black bars and the darkened edges
    RectTransform barTop, barBottom;
    Image vignette;

    // ---- the canister's glow: a coloured edge behind it and a wash of light over it, beating like a heart
    readonly SpriteRenderer[] canRim = new SpriteRenderer[8];
    SpriteRenderer canWash;
    Material unlit, flat;
    float beatPhase, beat, urgency;

    // ---- a picture drawn as a mesh, so its vertices can be moved and faded one by one
    class Sheet
    {
        public delegate void Warp(float u, float v, ref Vector2 offset, ref float alpha);
        public GameObject go;
        public Warp warp;
        public float alpha = 1f;
        readonly OceanusFinale f;
        readonly Mesh mesh;
        readonly Vector3[] verts;
        readonly Color[] cols;
        readonly int cx, cy;
        readonly Vector2 topLeft, size;

        // `part`: only this piece of the picture (texture coordinates; a negative width turns it round).
        public Sheet(OceanusFinale owner, string name, Texture2D tex, Vector2 topLeft, int cx, int cy, int order, Rect? part = null)
        {
            f = owner; this.cx = cx; this.cy = cy; this.topLeft = topLeft;
            tex.filterMode = FilterMode.Point; tex.wrapMode = TextureWrapMode.Clamp;
            Rect from = part ?? new Rect(0f, 0f, 1f, 1f);
            size = new Vector2(tex.width * Mathf.Abs(from.width), tex.height * from.height);
            go = new GameObject(name);
            go.transform.SetParent(owner.transform, false);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            int n = (cx + 1) * (cy + 1);
            verts = new Vector3[n]; cols = new Color[n];
            var uv = new Vector2[n]; var tris = new int[cx * cy * 6];
            for (int j = 0; j <= cy; j++)
                for (int i = 0; i <= cx; i++)                                     // row 0 is the top of the picture
                    uv[j * (cx + 1) + i] = new Vector2(from.x + i / (float)cx * from.width, from.y + (1f - j / (float)cy) * from.height);
            int k = 0;
            for (int j = 0; j < cy; j++)
                for (int i = 0; i < cx; i++)
                {
                    int a = j * (cx + 1) + i, b = a + 1, c = a + cx + 1, d = c + 1;
                    tris[k++] = a; tris[k++] = b; tris[k++] = c; tris[k++] = b; tris[k++] = d; tris[k++] = c;
                }
            mesh.vertices = verts; mesh.uv = uv; mesh.colors = cols; mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(200f, 200f, 10f));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("Sprites/Default");
            mr.sharedMaterial = new Material(sh) { mainTexture = tex };
            mr.sortingLayerName = "Default";
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Rebuild();
        }

        public void Rebuild()
        {
            bool show = alpha > 0.002f;
            if (go.activeSelf != show) go.SetActive(show);
            if (!show) return;
            for (int j = 0; j <= cy; j++)
            {
                float v = j / (float)cy;
                for (int i = 0; i <= cx; i++)
                {
                    float u = i / (float)cx;
                    Vector2 off = Vector2.zero; float a = 1f;
                    if (warp != null) warp(u, v, ref off, ref a);
                    int idx = j * (cx + 1) + i;
                    verts[idx] = f.W(topLeft + new Vector2(u * size.x + off.x, v * size.y + off.y));
                    cols[idx] = new Color(1f, 1f, 1f, a * alpha);
                }
            }
            mesh.vertices = verts; mesh.colors = cols;
        }

        public void Destroy() { if (go != null) Object.Destroy(go); }
    }

    readonly List<Sheet> sheets = new List<Sheet>();
    Sheet hair, topA, topB;
    readonly List<Sheet> beyondB = new List<Sheet>();          // the second frame's part past the edge
    float lean;                                      // how far past the picture's right edge the view may go (world units)
    readonly Sheet[] frameB = new Sheet[4];          // the second frame's four layers
    readonly List<Sheet> frameA = new List<Sheet>(); // the first frame's (only one frame ever shows)
    float bundle;                                    // 0 = her top bundle of hair not there yet, 1 = it has flowed in
    float retreat;                                   // 0 = the hair lies over the canister, 1 = drawn back into the corner
    float fadeB;                                     // which frame shows: 0 the first, 1 the second
    const float FrameSeconds = 1f;
    float t0;

    SpriteRenderer canister, canisterGlow, sigilOuter, sigilInner;
    // The canister's colours: the health bar's red, and a paler one for the lines in its glow.
    static readonly Color CanRed = UIKit.Danger, CanPale = new Color(1f, 0.6f, 0.65f, 1f);
    readonly SpriteRenderer[] rings = new SpriteRenderer[3];           // widest first
    static readonly float[] RingAcross = { 3.95f, 3.5f, 3.05f };          // world units
    float canisterAlpha = 1f, sigil;                 // sigil: 0 = dark, 1 = fully glowing
    Image fade;
    Canvas fadeCanvas;
    Sprite ringSprite, pixel;
    bool striking;                                   // the strike drives the glow itself

    class Bit { public Transform t; public SpriteRenderer r; public Vector2 v; public float age, life, grav; public Color color; public float size; }
    readonly List<Bit> bits = new List<Bit>();

    // ------------------------------------------------------------------ entry
    public static IEnumerator Play(OceanusStage stage, TurtleController turtle, bool retry)
    {
        OceanusFinale f = new GameObject("Oceanus Finale").AddComponent<OceanusFinale>();
        f.transform.SetParent(stage.transform, false);
        yield return f.Run(stage, turtle, retry);
        Destroy(f.gameObject);
    }

    IEnumerator Run(OceanusStage owner, TurtleController swimmer, bool retry)
    {
        stage = owner;
        turtle = swimmer;
        cam = Camera.main;
        baseSize = OceanusStage.ViewSize;
        viewFocus = Vector2.zero; viewZoom = 1f;
        Shader plain = Shader.Find("Sprites/Default"), shape = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        unlit = new Material(plain);
        flat = new Material(shape != null ? shape : plain);
        float halfH = baseSize, halfW = halfH * cam.aspect;
        ps = Mathf.Max(halfW * 2f / CW, halfH * 2f / CH) * 1.06f;
        shiftX = halfW - (CW * 0.5f - RightBleed) * ps;            // a narrower window crops the far end of her hair, not her
        t0 = Time.time;

        fadeCanvas = UIKit.NewCanvas("Finale Fade", 600, transform);
        fade = UIKit.Image("Fade", fadeCanvas.transform, Color.black);
        UIKit.Stretch(fade.rectTransform);
        fade.raycastTarget = false;
        bool fromFight = !retry && turtle != null;                 // otherwise (TRY AGAIN, the dev menu) there is no fight to leave
        fade.color = new Color(Dark.r, Dark.g, Dark.b, fromFight ? 0f : 1f);
        // The dark, her hair and the canister coming into view, up to the button press: SKIP once seen (over the fade, order 700).
        CutsceneRun reveal = retry ? null : Cutscenes.Begin("oceanus.reveal", transform, 1f, 700);

        if (fromFight) yield return Transition();
        stage.ClearFight(turtle);
        yield return null;
        if (turtle == null) turtle = TurtleController.Create(new Vector2(-1f, -2f), stage.transform);
        turtle.transform.SetParent(transform, true);
        turtle.safe = true; turtle.locked = false;
        turtle.unbounded = true;                                   // the view zooms; the turtle is not to be fenced into it

        BuildScene();
        BuildCinema();
        float stageLight = stage.Ambient * 0.75f;
        stage.SetLighting(0.55f, stageLight);

        Vector2 waitSpot = new Vector2(2.0f, -2.3f);
        if (!retry)
        {
            turtle.transform.position = new Vector3(-3.4f, 2.4f, 0f);        // still up by her hair, where it was just clearing it
            turtle.autoTarget = new Vector2(-1.4f, 2f);
            yield return new WaitForSeconds(blackSeconds);
            Rumble(0.7f);
            AudioClip calm = AudioManager.Track("oceanus_talk");
            if (calm != null) AudioManager.FadeMusicTo(calm, 0.5f, 4f);
            StartCoroutine(Reveal(arriveSeconds));
            yield return new WaitForSeconds(arriveSeconds * 0.5f);
            // her top bundle of hair flows in, right to left, and what was still caught in it shakes loose
            StartCoroutine(ShedTrash(bundleSeconds));
            yield return Tween(bundleSeconds, k => bundle = Smooth(k));
            yield return new WaitForSeconds(0.8f);
            // the hair lying over the canister draws back into the corner; the turtle swims in as it goes
            StartCoroutine(TurtleTo(waitSpot, 0.35f));
            StartCoroutine(MoveView(new Vector2(3f, -1.4f), 0.84f, retreatSeconds));      // and the camera leans in after it
            AudioManager.Sfx("card_show", 0.45f, 0.05f);
            yield return Tween(retreatSeconds, k => retreat = k);
            hair.Destroy(); hair = null;
        }
        else
        {
            bundle = 1f; retreat = 1f;
            if (hair != null) { hair.Destroy(); hair = null; }
            turtle.transform.position = (Vector3)waitSpot;
            AudioClip calm = AudioManager.Track("oceanus_talk");
            if (calm != null) AudioManager.FadeMusicTo(calm, 0.3f, 2f);
            yield return Tween(1.3f, k => fade.color = new Color(Dark.r, Dark.g, Dark.b, 1f - Smooth(k)));
        }

        if (reveal != null) reveal.End();
        yield return Qte(waitSpot);
        if (!BadPath)
        {
            CutsceneRun closing = Cutscenes.Begin("oceanus.culmination", transform, 1f, 700);    // the turtle becomes the spirit again, her eye softens
            yield return Culmination();
            closing.End();
        }
    }

    // Which ending is coming (the same rule as StoryEndings).
    static bool BadPath => Karma.Value < StoryEndings.goodEndingKarma;

    // ------------------------------------------------------------------ 1. the last word, then the dark
    // The impact, one unbroken move. The word starts as it was typed (same place, size and colour) while the deep
    // blue closes over the fight and the lines draw in to it; then the blow: a flash that swells and dies away, the
    // word springs out, the lines stream outward and slow; it hangs, still creeping larger, and sinks into the dark.
    static readonly Color Dark = new Color(0.02f, 0.06f, 0.15f, 1f);      // the game's deep blue, not black
    static Sprite[] bursts;

    // Draws the speed lines ahead of time (the fight calls it), so the blow does not stutter while they are made.
    public static void WarmImpact()
    {
        if (bursts == null || bursts[0] == null) bursts = new[] { BurstLines(5), BurstLines(11), BurstLines(23) };
    }

    IEnumerator Transition()
    {
        turtle.safe = true;
        turtle.locked = false;
        turtle.autoTarget = null;
        AudioManager.FadeOutMusic(0.05f, false);
        WarmImpact();

        Image flash = UIKit.Image("Impact Flash", fadeCanvas.transform, Color.clear);
        UIKit.Stretch(flash.rectTransform);
        flash.raycastTarget = false;
        RectTransform strike = UIKit.Rect("Impact", fadeCanvas.transform);
        CanvasGroup together = strike.gameObject.AddComponent<CanvasGroup>();
        Canvas.ForceUpdateCanvases();
        float width = ((RectTransform)fadeCanvas.transform).rect.width;
        const float Spacing = 96f, Typed = 1f, Struck = 1.4f;     // the typed keys are 76 x 72, 96 apart
        int count = OceanusPhase1.LastWord.Length;
        // Exactly where the keys were typed, and it stays there: near a side edge it just grows less.
        Vector2 spot = OceanusPhase1.LastWordSpot;
        float wordHalf = ((count - 1) * Spacing + 76f) * 0.5f;
        float struck = Mathf.Clamp(Mathf.Min(spot.x, 1f - spot.x) * width / (wordHalf * 1.08f), Typed, Struck);
        strike.anchorMin = strike.anchorMax = spot;                    // (a part of the screen, not a measured distance)
        strike.sizeDelta = Vector2.zero;

        var lines = new Image[bursts.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i] = UIKit.Image("Burst Lines", strike, Color.clear);
            lines[i].sprite = bursts[i];
            lines[i].raycastTarget = false;
            UIKit.Center(lines[i].rectTransform, new Vector2(4600f, 4600f), Vector2.zero);
        }
        RectTransform word = UIKit.Rect("Word", strike);
        var keys = new List<Image>();
        var letters = new List<Text>();
        Color typed = OceanusPhase1.KeyDone;                       // the keys as typed
        for (int i = 0; i < count; i++)
        {
            Image face = UIKit.Box("Key", word, new Vector2(76f, 72f), new Vector2((i - (count - 1) * 0.5f) * Spacing, 0f), typed, 5f, out Image border);
            Text t = UIKit.Text("Letter", face.rectTransform, OceanusPhase1.LastWord[i].ToString(), 30, OceanusPhase1.KeyIdle);
            UIKit.Stretch(t.rectTransform);
            keys.Add(face); letters.Add(t);
        }

        float blow = impactGather, sink = blow + impactSeconds + impactHold, total = sink + impactSink;
        float flow = 0f;
        for (float time = 0f; time < total; time += Mathf.Min(Time.deltaTime, 1f / 30f))     // a slow frame never skips ahead
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            float gather = Smooth(Mathf.Clamp01(time / blow));
            float since = time - blow;                                         // < 0 while gathering
            float gone = Smooth(Mathf.Clamp01((time - sink) / impactSink));
            float white = since < 0f ? 0f : since < 0.08f ? Smooth(since / 0.08f)
                        : Mathf.Pow(1f - Mathf.Clamp01((since - 0.08f) / impactSeconds), 2f);

            fade.color = new Color(Dark.r, Dark.g, Dark.b, gather);
            flash.color = new Color(0.9f, 0.96f, 1f, 0.92f * white);

            // the word: draws in a little, springs out past its size, settles and creeps on
            float u = Mathf.Clamp01(since / 0.32f) - 1f;
            float spring = 1f + 2.70158f * u * u * u + 1.70158f * u * u;       // ease out, with an overshoot
            float size = since < 0f ? Mathf.Lerp(Typed, 0.88f, gather)
                                    : Mathf.LerpUnclamped(0.88f, struck, spring) + 0.12f * Mathf.Clamp01(since / (total - blow));
            word.localScale = Vector3.one * size;
            float jolt = since < 0f ? 0f : 14f * Mathf.Pow(1f - Mathf.Clamp01(since / 0.4f), 2f);
            strike.anchoredPosition = new Vector2(0f, -34f * gone)
                                    + new Vector2(Mathf.Sin(since * 61f), Mathf.Sin(since * 47f)) * jolt;
            float turn = Mathf.Clamp01(since / 0.08f);                         // the keys whiten under the flash
            foreach (Image k in keys) k.color = Color.Lerp(typed, Color.white, turn);
            foreach (Text l in letters) l.color = Color.Lerp(OceanusPhase1.KeyIdle, Dark, turn);

            // the lines: three drawings one after another, drawn in while gathering, then streaming out and slowing
            flow += dt * (since < 0f ? -3.5f : Mathf.Lerp(8f, 2.4f, Smooth(Mathf.Clamp01(since / 1.1f))));
            float strength = since < 0f ? 0.4f * gather : Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(since / (impactSeconds + impactHold)));
            Color line = Color.Lerp(Color.white, Dark, white);
            for (int i = 0; i < lines.Length; i++)
            {
                float along = Mathf.Repeat(flow + i / (float)lines.Length, 1f);
                lines[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.8f, along);
                lines[i].color = new Color(line.r, line.g, line.b, strength * Mathf.Sin(along * Mathf.PI));
            }
            together.alpha = 1f - gone;
            yield return null;
        }

        Destroy(strike.gameObject);
        Destroy(flash.gameObject);
        fade.color = Dark;
        stage.SetLighting(0.15f, stage.Ambient);
        AudioManager.Sfx("oceanus_dark_call", 1f, 0f);
        AudioManager.Sfx("dark_whale_high", 1f, 0f);
        yield return new WaitForSeconds(darkSeconds);
    }

    // Speed lines flying out from a clear middle: fine wedges of uneven width and reach.
    static Sprite BurstLines(int seed)
    {
        const int N = 768, Bins = 90;
        var random = new System.Random(seed);
        var from = new float[Bins]; var width = new float[Bins];
        for (int i = 0; i < Bins; i++)
        {
            from[i] = 0.08f + 0.2f * (float)random.NextDouble();
            width[i] = random.NextDouble() < 0.6 ? 0.16f + 0.3f * (float)random.NextDouble() : 0f;
        }
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float at = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f) * Bins;
                int bin = Mathf.Min(Bins - 1, (int)at);
                float off = Mathf.Abs(at - bin - 0.5f) * 2f;                             // 0 down the middle of the wedge
                bool clear = dx * dx / (0.21f * 0.21f) + dy * dy / (0.085f * 0.085f) < 1f;       // the word's own room: white on white would lose it
                float wide = width[bin] * Mathf.Clamp01((d - from[bin]) * 1.8f);
                float halfTexels = wide * d * N * 0.5f * Mathf.PI / Bins;              // the wedge's half width here
                bool lit = !clear && d > from[bin] && halfTexels >= 0.8f && off < wide;      // thinner than that breaks into dots
                px[y * N + x] = lit ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    IEnumerator Reveal(float seconds)
    {
        // arrives at depth: the black lifts and the view settles a little wider
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Smooth(t / seconds);
            fade.color = new Color(Dark.r, Dark.g, Dark.b, 1f - k);
            viewZoom = Mathf.Lerp(0.93f, 1f, k);
            yield return null;
        }
        fade.color = Color.clear;
        viewZoom = 1f;
    }

    // ------------------------------------------------------------------ the scene
    static Texture2D Load(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("Oceanus/finale/" + name);
        if (t == null) Debug.LogError("OceanusFinale: Resources/Oceanus/finale/" + name + ".png is missing.");
        return t;
    }

    void BuildScene()
    {
        pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        cam.backgroundColor = new Color(0.01f, 0.03f, 0.09f);
        BuildBackdrop();
        BuildWater();

        // her: four layers, two frames, cut cleanly from one to the other (a cross-fade showed her doubled).
        string[] names = { "B", "C", "D", "E" };
        for (int g = 0; g < 4; g++)
        {
            Texture2D ta = Load("a_" + names[g]), tb = Load("b_" + names[g]);
            if (ta == null || tb == null) continue;
            // The top bundle of hair is two layers: C, and B behind it, a rough fill drawn only to show through C's
            // gaps. They must arrive together, or B's brush edges hang there on their own.
            bool top = g <= 1;
            int cx = top ? 128 : 64, cy = top ? 28 : 24;
            var a = new Sheet(this, "Oceanus " + names[g] + " 1", ta, Vector2.zero, cx, cy, g * 10);          // gaps left: loose trash sits between
            var b = new Sheet(this, "Oceanus " + names[g] + " 2", tb, Vector2.zero, cx, cy, g * 10 + 1);
            float phase = g * 1.7f, amp = g == 2 ? 0.7f : 4.5f;       // the face and body hardly move; the hair does
            Sheet.Warp sway = (float u, float v, ref Vector2 off, ref float al) =>
            {
                float t = Time.time - t0;
                float w = Mathf.Pow(1f - u, 1.2f);
                off.x += Mathf.Sin(t * 0.45f + v * 3.1f + phase) * amp * w;
                off.y += Mathf.Sin(t * 0.6f + u * 4.2f + phase * 0.6f) * amp * 0.75f * (0.35f + w);
            };
            if (top)
            {
                Sheet.Warp flowIn = (float u, float v, ref Vector2 off, ref float al) =>
                {
                    sway(u, v, ref off, ref al);
                    const float soft = 0.45f;
                    float local = Mathf.Clamp01((bundle * (1f + soft) - (1f - u)) / soft);   // starts at the right edge, finishes at the left
                    float e = local * local * (3f - 2f * local);
                    float t = Time.time - t0;
                    off.x += (1f - e) * 60f;                              // slides in as it appears
                    off.y += Mathf.Sin(u * 9f - t * 3f) * (1f - e) * 9f;  // and ripples
                    al *= e;
                };
                a.warp = flowIn; b.warp = flowIn;
            }
            else { a.warp = sway; b.warp = sway; }
            frameB[g] = b;
            frameA.Add(a);
            sheets.Add(a); sheets.Add(b);
        }

        BodyBeyondTheEdge("a_D", 20, false);
        BodyBeyondTheEdge("b_D", 21, true);

        // the canister, under the hair. Everything round it (rings, halo, edge) is drawn BEHIND it.
        Texture2D tc = Load("canister");
        if (tc != null)
        {
            tc.filterMode = FilterMode.Point;
            Sprite can = Sprite.Create(tc, new Rect(0, 0, tc.width, tc.height), new Vector2(0.5f, 0.5f), 1f / ps);
            canister = NewSprite("Canister", can, 40);
            canister.sharedMaterial = Own(unlit, canister);
            canister.transform.position = W(CanisterPx);
            for (int i = 0; i < canRim.Length; i++) canRim[i] = CanisterShape("Canister Edge", can, 39);
            canWash = CanisterShape("Canister Light", can, 41);
        }
        canisterGlow = NewSprite("Canister Glow", MakeHalo(), 37);       // over the rings, so they sit soft in its haze
        canisterGlow.sharedMaterial = Own(unlit, canisterGlow);
        canisterGlow.transform.position = W(CanisterPx);
        canisterGlow.color = Color.clear;
        ringSprite = MakeRing();
        // the texture in the glow: ticks, a dashed circle and a diamond, faint and slow, under the haze
        sigilOuter = NewSprite("Glow Ticks", MakeSigil(true), 35);
        sigilInner = NewSprite("Glow Dashes", MakeSigil(false), 35);
        sigilOuter.sharedMaterial = Own(unlit, sigilOuter);
        sigilInner.sharedMaterial = Own(unlit, sigilInner);
        sigilOuter.transform.position = sigilInner.transform.position = W(CanisterPx);
        sigilOuter.color = sigilInner.color = Color.clear;
        for (int i = 0; i < rings.Length; i++)
        {
            // lines two picture pixels thick, whatever the ring's width
            rings[i] = NewSprite("Canister Ring", MakeRing(Mathf.RoundToInt(RingAcross[i] / ps), 2f, RingAcross[i]), 36);
            rings[i].sharedMaterial = Own(unlit, rings[i]);
            rings[i].transform.position = W(CanisterPx);
            rings[i].color = Color.clear;
        }

        // the single layer of hair over everything (and over the canister)
        Texture2D th = Load("hair");
        if (th != null)
        {
            hair = new Sheet(this, "Hair Over The Canister", th, HairTopLeft, 56, 40, 47);
            hair.warp = HairWarp;
        }
    }

    // Her side carried on past the picture's right edge, for the dash close-up, which looks a little further right than
    // the art goes: the last few columns of the body, turned back and forth. Only the lower half (all that shot sees);
    // above the plain flesh it is filled from lower down, so the highlight on her neck is not repeated.
    const float Strip = 10f;
    const int Strips = 4;                               // 40 picture pixels; the view leans at most Lean of them
    const float Lean = 28f;
    void BodyBeyondTheEdge(string name, int order, bool secondFrame)
    {
        Texture2D t = Load(name);
        if (t == null) return;
        // (where it goes: first and last row of the picture; the row it is read from)
        foreach (var band in new[] { (top: 180f, bottom: 236f, read: 236f), (top: 236f, bottom: CH, read: 236f) })
            for (int k = 0; k < Strips; k++)
            {
                float tall = band.bottom - band.top, u = (CW - Strip) / CW, wide = Strip / CW;
                bool turned = k % 2 == 0;
                var part = new Rect(turned ? 1f : u, 1f - (band.read + tall) / CH, turned ? -wide : wide, tall / CH);
                var sheet = new Sheet(this, "Beyond The Edge " + name, t, new Vector2(CW + k * Strip, band.top), 1, 1, order, part);
                sheets.Add(sheet);
                if (secondFrame) beyondB.Add(sheet); else frameA.Add(sheet);
            }
    }

    // A material for each picture. One material shared across different pictures was drawn with one another's (the
    // rings came out as pieces of the pattern behind them).
    readonly Dictionary<(Material, Texture), Material> perPicture = new Dictionary<(Material, Texture), Material>();
    Material Own(Material basis, SpriteRenderer r)
    {
        if (basis == null || r.sprite == null) return basis;
        var key = (basis, (Texture)r.sprite.texture);
        if (!perPicture.TryGetValue(key, out Material m)) perPicture[key] = m = new Material(basis);
        return m;
    }

    SpriteRenderer NewSprite(string name, Sprite s, int order)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        r.sprite = s; r.sortingLayerName = "Default"; r.sortingOrder = order;
        return r;
    }

    // The canister's own outline in one flat colour, riding on it (so it shakes and swells with it).
    SpriteRenderer CanisterShape(string name, Sprite shape, int order)
    {
        SpriteRenderer r = NewSprite(name, shape, order);
        r.sharedMaterial = Own(flat, r);
        r.transform.SetParent(canister.transform, false);
        r.color = Color.clear;
        return r;
    }

    // Black bars and darkened edges for the close-ups. Under the game over menu (200), over the world.
    void BuildCinema()
    {
        Canvas c = UIKit.NewCanvas("Finale Cinema", 150, transform);
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x / (N - 1f)) * 2f - 1f, dy = (y / (N - 1f)) * 2f - 1f;
                tex.SetPixel(x, y, new Color(0f, 0.01f, 0.05f, Smooth((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.85f)));
            }
        tex.Apply();
        vignette = UIKit.Image("Vignette", c.transform, Color.clear);
        vignette.sprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
        UIKit.Stretch(vignette.rectTransform);
        barTop = Bar("Bar Top", c.transform);
        barBottom = Bar("Bar Bottom", c.transform);
        ShowCinema(0f);
    }

    static RectTransform Bar(string name, Transform parent)
    {
        RectTransform r = UIKit.Image(name, parent, Color.black).rectTransform;
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }

    void ShowCinema(float k)
    {
        cine = k;
        if (barTop == null) return;
        const float tall = 0.09f;
        barTop.anchorMin = new Vector2(0f, 1f - tall * k); barTop.anchorMax = Vector2.one;
        barBottom.anchorMin = Vector2.zero; barBottom.anchorMax = new Vector2(1f, tall * k);
        barTop.offsetMin = barTop.offsetMax = barBottom.offsetMin = barBottom.offsetMax = Vector2.zero;
        vignette.color = new Color(1f, 1f, 1f, 0.85f * k);
    }

    // Eases the camera to a new framing. A later call (or setting viewMove) takes over.
    IEnumerator MoveView(Vector2 focus, float zoom, float seconds)
    {
        int mine = ++viewMove;
        Vector2 fromFocus = viewFocus;
        float fromZoom = viewZoom;
        for (float t = 0f; t < seconds && mine == viewMove; t += Time.deltaTime)
        {
            float k = Smooth(t / seconds);
            viewFocus = Vector2.Lerp(fromFocus, focus, k);
            viewZoom = Mathf.Lerp(fromZoom, zoom, k);
            yield return null;
        }
        if (mine == viewMove) { viewFocus = focus; viewZoom = zoom; }
    }

    // Like MoveView, but it keeps after something that moves, holding it in the middle (as far as the picture's edges
    // allow) until a later move takes over.
    IEnumerator FollowView(System.Func<Vector2> subject, float zoom, float seconds)
    {
        int mine = ++viewMove;
        // set off from where the camera really is: a focus past the picture's edge would leave it standing at first
        float h = baseSize * viewZoom, roomY = Mathf.Max(0f, baseSize - h);
        float roomX = Mathf.Max(0f, baseSize * cam.aspect - h * cam.aspect);
        Vector2 fromFocus = new Vector2(Mathf.Clamp(viewFocus.x, -roomX, roomX + lean), Mathf.Clamp(viewFocus.y, -roomY, roomY));
        float fromZoom = viewZoom;
        for (float t = 0f; mine == viewMove; t += Time.deltaTime)
        {
            float k = Smooth(t / seconds);
            viewFocus = Vector2.Lerp(fromFocus, subject(), k);
            viewZoom = Mathf.Lerp(fromZoom, zoom, k);
            yield return null;
        }
    }

    // A gradient, with faint textured shafts of light far behind her (Resources/Shaders/OceanusFinaleRays).
    void BuildBackdrop()
    {
        Texture2D g = new Texture2D(2, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color top = new Color(0.05f, 0.15f, 0.34f), mid = new Color(0.02f, 0.08f, 0.2f), bottom = new Color(0.01f, 0.03f, 0.09f);
        for (int y = 0; y < 128; y++)
        {
            float k = y / 127f;
            Color c = k > 0.5f ? Color.Lerp(mid, top, (k - 0.5f) * 2f) : Color.Lerp(bottom, mid, k * 2f);
            g.SetPixel(0, y, c); g.SetPixel(1, y, c);
        }
        g.Apply();
        SpriteRenderer bg = NewSprite("Deep Water", Sprite.Create(g, new Rect(0, 0, 2, 128), new Vector2(0.5f, 0.5f), 1f), -30);
        float halfH = baseSize * 1.3f, halfW = halfH * cam.aspect * 1.1f;
        bg.transform.localScale = new Vector3(halfW * 2f / 2f, halfH * 2f / 128f, 1f);

        LightShafts(transform, "Default", -25, new Vector2(halfW * 2f, halfH * 2f), ps, baseSize, 0.045f);
    }

    // The streaks of light (the whale scene hangs the same ones in its water). `top` = the view's half height,
    // `pixel` = the size of one of the streaks' dots in world units.
    public static Material LightShafts(Transform parent, string layer, int order, Vector2 size, float pixel, float top, float intensity)
    {
        Shader shafts = Resources.Load<Shader>("Shaders/OceanusFinaleRays");
        if (shafts == null) return null;
        var rays = new Material(shafts);
        rays.SetFloat("_Pixel", pixel);
        rays.SetFloat("_Top", top);
        rays.SetFloat("_Height", top * 2f);
        rays.SetFloat("_Intensity", intensity);
        Square(parent, "Light Shafts", rays, layer, order, size);
        return rays;
    }

    // One flat square at the middle of the view, for a shader that paints by position.
    public static void Square(Transform parent, string name, Material material, string layer, int order, Vector2 size)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // ------------------------------------------------------------------ what comes loose from her hair
    // The last of the rubbish, whole. Each piece starts inside the bundle, BETWEEN its layers (strands over it,
    // strands under it), just behind the front of the sweep. It is shaken out, the water brakes it, and it sinks the
    // way a flat thing does: swinging from side to side, tipping into each swing, turning its face away and back,
    // its picture rippling. It leaves a puff of grime and flecks where it tore free, and sheds bubbles as it goes.
    class Loose
    {
        public GameObject go; public Mesh mesh; public Vector3[] verts; public Color[] cols;
        public Vector2 v, size; public float age, life, sink, swing, phase, tilt, spin, roll; public Color color;
    }
    readonly List<Loose> loose = new List<Loose>();

    // Bubbles, grime and flecks: sprites pushed by their own velocity, braked by the water.
    class Mote
    {
        public SpriteRenderer r; public Vector2 v; public float age, life, rise, drag, wobble, phase, from, to; public Color color;
    }
    readonly List<Mote> motes = new List<Mote>();
    Sprite haze;
    // Sorting orders in the gaps between her layers (B 0, C 10, face 20, top strands 30).
    const int UnderBundle = 5, UnderStrands = 15;
    const int Cols = 8, Rows = 10;                       // each piece's mesh, fine enough to ripple
    const float LooseSolid = 0.55f;                      // see-through, so it does not fight with her hair

    IEnumerator ShedTrash(float seconds)
    {
        var art = new List<Material>();
        for (int i = 0; i < 4; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/trash_" + i);
            if (t == null) continue;
            t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
            art.Add(new Material(Shader.Find("Sprites/Default")) { mainTexture = t });
        }
        if (art.Count == 0) yield break;
        AudioManager.Sfx("trash_loose", 0.85f, 0f);
        const int Pieces = 11;
        for (int i = 0; i < Pieces; i++)
        {
            float k = (i + 0.5f) / Pieces;                                             // right to left, with the hair
            Vector2 at = W(new Vector2(Mathf.Min(CW - 80f, Mathf.Lerp(CW - 70f, 90f, k) + Random.Range(30f, 80f)), Random.Range(28f, 72f)));
            int order = i % 2 == 0 ? UnderBundle : UnderStrands;
            Drop(art[i % art.Count], at, Random.Range(0.55f, 1.05f), order);
            Grime(at, order);
            for (int n = Random.Range(3, 6); n > 0; n--) Bubble(at + Random.insideUnitCircle * 0.4f);
            yield return new WaitForSeconds(seconds / Pieces);
        }
    }

    void Drop(Material art, Vector2 at, float tall, int order)
    {
        var go = new GameObject("Loose Trash");
        go.transform.SetParent(transform, false);
        go.transform.position = at;
        var mesh = new Mesh { name = "Loose Trash" };
        mesh.MarkDynamic();
        var verts = new Vector3[(Cols + 1) * (Rows + 1)];
        var uv = new Vector2[verts.Length];
        var tris = new int[Cols * Rows * 6];
        for (int j = 0; j <= Rows; j++)
            for (int i = 0; i <= Cols; i++) uv[j * (Cols + 1) + i] = new Vector2(i / (float)Cols, j / (float)Rows);
        for (int j = 0, n = 0; j < Rows; j++)
            for (int i = 0; i < Cols; i++)
            {
                int a = j * (Cols + 1) + i, b = a + 1, c = a + Cols + 1, d = c + 1;
                tris[n++] = a; tris[n++] = c; tris[n++] = b; tris[n++] = b; tris[n++] = c; tris[n++] = d;
            }
        mesh.vertices = verts; mesh.uv = uv; mesh.colors = new Color[verts.Length]; mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 6f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = art;
        mr.sortingLayerName = "Default"; mr.sortingOrder = order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        Texture t = art.mainTexture;
        loose.Add(new Loose
        {
            go = go, mesh = mesh, verts = verts, cols = new Color[verts.Length], size = new Vector2(tall * t.width / t.height, tall),
            v = new Vector2(Random.Range(-1.3f, 0.2f), Random.Range(-1.1f, 0.3f)),             // shaken out
            life = Random.Range(9f, 12f), sink = Random.Range(0.22f, 0.5f), swing = Random.Range(0.3f, 0.65f),
            phase = Random.value * 6.28f, tilt = Random.Range(-70f, 70f), spin = Random.Range(-14f, 14f), roll = Random.Range(0.6f, 1.2f),
            // the deeper in the hair, the more it sits in the blue
            color = order == UnderBundle ? new Color(0.62f, 0.72f, 0.98f, 1f) : new Color(0.84f, 0.9f, 1f, 1f)
        });
    }

    // Where a piece tears free: a murky cloud that swells and thins, and flecks thrown out of it.
    void Grime(Vector2 at, int order)
    {
        if (haze == null) haze = MakeHalo();
        for (int i = 0; i < 3; i++)
            Spawn(haze, at + Random.insideUnitCircle * 0.25f, order - 1, Random.insideUnitCircle * 0.5f, Random.Range(2.5f, 4.5f), -0.05f, 1.2f, 0f,
                  Random.Range(0.12f, 0.22f), Random.Range(0.6f, 1.1f), new Color(0.2f, 0.24f, 0.2f, 0.4f));
        for (int i = 0; i < 12; i++)
        {
            Color fleck = Random.value < 0.7f ? new Color(0.5f, 0.52f, 0.46f, 0.85f)           // silt
                        : Random.value < 0.5f ? new Color(0.88f, 0.9f, 0.94f, 0.9f) : new Color(0.72f, 0.5f, 0.45f, 0.9f);   // plastic
            float size = Random.Range(0.02f, 0.055f);
            Spawn(Spirit.DotSprite(), at + Random.insideUnitCircle * 0.2f, order + 1, Random.insideUnitCircle * Random.Range(0.4f, 2.2f),
                  Random.Range(2.5f, 5f), -Random.Range(0.06f, 0.22f), Random.Range(1.6f, 2.8f), 0.12f, size, size, fleck);
        }
    }

    void Bubble(Vector2 at)
    {
        float size = Random.value < 0.8f ? Random.Range(0.05f, 0.11f) : Random.Range(0.14f, 0.22f);
        Spawn(ringSprite, at, UnderStrands + 1, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.1f, 0.3f)),
              Random.Range(1.8f, 3.4f), 0.5f + size * 6f, 1.5f, 0.35f, size, size * 1.35f, new Color(0.8f, 0.95f, 1f, 0.7f));   // bigger ones rise faster, and swell
    }

    // `rise` = the speed it settles to (up is positive), `from`/`to` = its width at birth and death.
    void Spawn(Sprite sprite, Vector2 at, int order, Vector2 v, float life, float rise, float drag, float wobble, float from, float to, Color color)
    {
        SpriteRenderer r = NewSprite("Mote", sprite, order);
        r.sharedMaterial = Own(unlit, r);
        r.transform.position = at;
        r.color = Color.clear;
        motes.Add(new Mote { r = r, v = v, life = life, rise = rise, drag = drag, wobble = wobble, phase = Random.value * 6.28f,
                             from = from / sprite.bounds.size.x, to = to / sprite.bounds.size.x, color = color });
    }

    void DriftLoose(float t)
    {
        float dt = Time.deltaTime;
        for (int i = loose.Count - 1; i >= 0; i--)
        {
            Loose l = loose[i];
            l.age += dt;
            if (l.age >= l.life) { Destroy(l.go); Destroy(l.mesh); loose.RemoveAt(i); continue; }
            float sway = Mathf.Sin(l.age * 1.7f + l.phase);
            // the water takes the throw out of it; what is left is the sinking and the swing from side to side
            float settle = Mathf.Clamp01(l.age / 1.6f);
            Vector2 want = new Vector2(sway * l.swing * settle, -l.sink * (1f - 0.55f * Mathf.Abs(sway)));      // it hangs at each end
            l.v = Vector2.Lerp(l.v, want, 1f - Mathf.Exp(-1.8f * dt));
            Transform tr = l.go.transform;
            tr.position += (Vector3)(l.v * dt);
            l.tilt = Mathf.Lerp(l.tilt, 0f, dt * 0.25f) + l.spin * dt;
            tr.rotation = Quaternion.Euler(0f, 0f, l.tilt + sway * 24f * settle);
            float face = 0.78f + 0.22f * Mathf.Cos(l.age * l.roll * 2f + l.phase);                       // turning in the water
            float alpha = Mathf.Clamp01(l.age / 0.35f) * Mathf.Clamp01((l.life - l.age) / 2.5f) * LooseSolid;
            float amp = 0.035f * l.size.y;
            Vector2 p = tr.position;
            for (int y = 0; y <= Rows; y++)
                for (int x = 0; x <= Cols; x++)
                {
                    float u = x / (float)Cols, v = y / (float)Rows;
                    int n = y * (Cols + 1) + x;
                    // two crossing ripples, tied to where it is, so they run over it as it moves through the water
                    float wx = Mathf.Sin(v * 11f + p.y * 5f + t * 4.2f + l.phase) * amp;
                    float wy = Mathf.Sin(u * 9f + p.x * 4f + t * 3.3f + l.phase * 1.7f) * amp * 0.7f;
                    l.verts[n] = new Vector3((u - 0.5f) * l.size.x * face + wx, (v - 0.5f) * l.size.y + wy, 0f);
                    float glint = 0.93f + 0.07f * Mathf.Sin(u * 7f + v * 5f + t * 2.6f + l.phase);
                    l.cols[n] = new Color(l.color.r * glint, l.color.g * glint, l.color.b * glint, alpha);
                }
            l.mesh.vertices = l.verts; l.mesh.colors = l.cols;
            if (l.age < l.life - 3f && Random.value < dt * 1.4f) Bubble(p + Random.insideUnitCircle * l.size.y * 0.3f);
        }
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            Mote m = motes[i];
            m.age += dt;
            if (m.age >= m.life || m.r == null) { if (m.r != null) Destroy(m.r.gameObject); motes.RemoveAt(i); continue; }
            m.v = Vector2.Lerp(m.v, new Vector2(0f, m.rise), 1f - Mathf.Exp(-m.drag * dt));
            m.r.transform.position += (Vector3)((m.v + new Vector2(Mathf.Sin(m.age * 6f + m.phase) * m.wobble, 0f)) * dt);
            float k = m.age / m.life;
            m.r.transform.localScale = Vector3.one * Mathf.Lerp(m.from, m.to, 1f - (1f - k) * (1f - k));
            m.r.color = new Color(m.color.r, m.color.g, m.color.b, m.color.a * Mathf.Clamp01(m.age / 0.2f) * Mathf.Clamp01((1f - k) * 2.2f));
        }
    }

    // The screen-wide water wobble the reef and the chase have (DepthFX's distortion), over the whole finale.
    void BuildWater()
    {
        if (!VisualSettings.WaterFXOn) return;
        Shader s = Resources.Load<Shader>("Shaders/OceanusDistortion");
        if (s == null) return;
        var material = new Material(s);
        material.SetFloat("_Strength", 0.0014f);
        material.SetFloat("_SurfaceY", 1000f);                       // all of it is under water
        // over everything, drawn after what it redraws
        Square(transform, "Water Distortion", material, "overlay", -2000, new Vector2(baseSize * cam.aspect, baseSize) * 2.4f);
    }

    // ------------------------------------------------------------------ the hair over the canister
    // It lies across the canister; when it goes, the tip (the end that covers the canister) leads and the rest follows, rippling,
    // away down into the bottom right corner.
    void HairWarp(float u, float v, ref Vector2 off, ref float alpha)
    {
        float t = Time.time - t0;
        float q = Mathf.Clamp01(u * 0.75f + (1f - v) * 0.45f);                 // along the strands: 0 lower left, 1 upper right (the tips)
        const float lag = 0.55f;
        float p = Mathf.Clamp01(retreat * (1f + lag) - (1f - q) * lag);
        float e = p * p * (3f - 2f * p);
        Vector2 n = new Vector2(0.6f, 0.8f);                                    // across the strands, towards the corner
        off += new Vector2(330f, 250f) * e;
        off += n * (Mathf.Sin(q * 9f - t * 3.4f) * 11f * Mathf.Sin(e * Mathf.PI));
        off += n * (Mathf.Sin(t * 0.9f + q * 6f) * 3.5f * (1f - e));           // idle sway while it still lies there
    }

    // ------------------------------------------------------------------ 4. the canister and the quick time event
    IEnumerator Qte(Vector2 waitSpot)
    {
        OceanusStage.finaleRetry = true;                       // from here on, TRY AGAIN comes back to this moment
        // the game over for this moment: her eyes stay closed
        foreach (GameOverMenu m in FindObjectsByType<GameOverMenu>(FindObjectsSortMode.None)) Destroy(m.gameObject);
        GameOverMenu gameOver = GameOverMenu.CreateRuntime(turtle.Health, "Oceanus/eyes", true);

        turtle.safe = true;
        turtle.autoTarget = waitSpot;
        Vector3 can = W(CanisterPx);
        // the sigil wakes; the camera comes down to the two of them and the bars close in
        AudioManager.Sfx("level_clear", 0.5f, 0.04f, 0.1f);
        Vector2 two = Vector2.Lerp(waitSpot, can, 0.5f);
        StartCoroutine(MoveView(two, 0.66f, 2f));
        yield return Tween(2f, k => { sigil = Smooth(k); ShowCinema(Smooth(k)); });

        // the prompt
        Canvas ui = UIKit.NewCanvas("Finale QTE", 300, transform);
        RectTransform canvasRect = (RectTransform)ui.transform;
        RectTransform root = UIKit.Rect("Prompt", ui.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        Image keyFace = UIKit.Box("Key", root, new Vector2(250f, 88f), Vector2.zero, UIKit.Navy, 6f, out Image keyBorder);
        Text key = UIKit.Text("Key Name", keyFace.rectTransform, "SPACE", 36, Color.white);
        UIKit.Stretch(key.rectTransform);
        Text label = UIKit.Text("Label", root, "DASH", 24, UIKit.LightBlue, TextAnchor.MiddleCenter);
        UIKit.Center(label.rectTransform, new Vector2(500f, 40f), new Vector2(0f, 74f));
        Image back = UIKit.Image("Timer Back", root, new Color(0.05f, 0.04f, 0.22f, 0.95f));
        UIKit.Center(back.rectTransform, new Vector2(250f, 16f), new Vector2(0f, -66f));
        Image fill = UIKit.Image("Timer", back.rectTransform, new Color(0.62f, 0.9f, 1f, 1f));
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.offsetMin = new Vector2(3f, 3f); fill.rectTransform.offsetMax = new Vector2(-3f, -3f);
        CanvasGroup group = ui.gameObject.AddComponent<CanvasGroup>();

        float total = qteSeconds, left = total, shown = Time.time;
        bool pressed = false;
        viewMove++;                                              // from here the countdown drives the camera
        while (left > 0f && !pressed)
        {
            if (Time.timeScale > 0f)
            {
                left -= Time.deltaTime;
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.spaceKey.wasPressedThisFrame && Time.time - shown > 0.3f) pressed = true;
            }
            float k = Mathf.Clamp01(left / total);
            urgency = 1f - k;
            // it creeps closer, and jabs with every beat
            viewFocus = Vector2.Lerp(two, Vector2.Lerp(waitSpot, can, 0.62f), Smooth(urgency));
            viewZoom = Mathf.Lerp(0.66f, 0.5f, Smooth(urgency));
            punch = beat * (0.008f + 0.028f * urgency);
            fill.rectTransform.anchorMax = new Vector2(k, 1f);
            fill.color = k < 0.3f ? Color.Lerp(UIKit.Danger, new Color(0.62f, 0.9f, 1f), k / 0.3f) : new Color(0.62f, 0.9f, 1f, 1f);
            float arrive = Mathf.Clamp01((Time.time - shown) / 0.25f);
            root.localScale = Vector3.one * (Mathf.Lerp(1.7f, 1f, Smooth(arrive)) + 0.07f * beat);
            group.alpha = arrive;
            keyFace.color = Color.Lerp(UIKit.Navy, new Color(0.2f, 0.45f, 0.8f, 0.96f), beat);
            Vector3 sp = cam.WorldToScreenPoint(can);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
            Vector2 half = canvasRect.rect.size * 0.5f;
            Vector2 spot = local + new Vector2(-330f, 170f);
            root.anchoredPosition = new Vector2(Mathf.Clamp(spot.x, -half.x + 270f, half.x - 270f),
                                                Mathf.Clamp(spot.y, -half.y + 220f, half.y - 230f));
            yield return null;
        }
        punch = 0f;

        if (!pressed)
        {
            // out of time: straight to the game over (her eyes closed), with its own sound
            Destroy(ui.gameObject);
            ShowCinema(0f);
            gameOver.OpenNow("Canister");
            while (true) yield return null;                   // the menu takes it from here; TRY AGAIN reloads the scene
        }
        OceanusStage.finaleRetry = false;
        StartCoroutine(PunchOut(ui, root, group, keyFace));
        yield return Strike(can);
    }

    // The key, pressed: it flashes, jumps out at you and is gone.
    IEnumerator PunchOut(Canvas ui, RectTransform root, CanvasGroup group, Image face)
    {
        for (float t = 0f; t < 0.28f; t += Time.deltaTime)
        {
            float k = t / 0.28f;
            root.localScale = Vector3.one * (1f + 0.8f * Smooth(k));
            group.alpha = 1f - k * k;
            face.color = Color.Lerp(Color.white, new Color(0.2f, 0.45f, 0.8f, 0.96f), k);
            yield return null;
        }
        Destroy(ui.gameObject);
    }

    // The dash, the hit, and the canister coming apart.
    IEnumerator Strike(Vector3 can)
    {
        striking = true;
        urgency = 1f;
        turtle.autoTarget = null;
        turtle.locked = true;
        Vector2 from = turtle.Position, at = can;
        Vector2 dir = (at - from).normalized;
        Vector2 coil = from - dir * 0.7f, contact = at - dir * 0.9f;

        // 1. it coils back; the camera snaps in close
        turtle.Puppet(from, dir);
        AudioManager.Sfx("card_show", 0.6f, 0.04f, 0.1f);
        StartCoroutine(MoveView(Vector2.Lerp(coil, at, 0.35f), 0.4f, 0.4f));
        yield return Tween(0.5f, k =>
        {
            turtle.Puppet(Vector2.Lerp(from, coil, 1f - (1f - k) * (1f - k)) + Random.insideUnitCircle * 0.05f * k, dir);
            lean = Lean * ps * Smooth(k);                       // the close-ups that follow may look further right
            if (Random.value < 0.5f * k) Streak(turtle.Position + Random.insideUnitCircle * 1.1f, -dir, 0.8f, 3f);
        });

        // 2. the leap
        AudioManager.PlayDash();
        AudioManager.Sfx("shark_lunge", 0.55f, 0.04f, 0.2f);
        shake = 0.35f;
        viewMove++;
        float ghost = 0f;
        System.Action<Vector2> fly = p =>
        {
            turtle.Puppet(p, dir);
            ghost -= Time.deltaTime;
            if (ghost <= 0f) { Ghost(); ghost = 0.035f; }
            Vector2 side = new Vector2(-dir.y, dir.x);
            Streak(p + side * Random.Range(-1.6f, 1.6f) + dir * Random.Range(-0.5f, 1.5f), -dir, Random.Range(0.7f, 1.8f), 9f);
        };
        Vector2 f0 = viewFocus;
        float z0 = viewZoom;
        yield return Tween(0.16f, k =>
        {
            fly(Vector2.Lerp(coil, contact, 0.7f * k * k));
            viewFocus = Vector2.Lerp(f0, turtle.Position, k);
            viewZoom = Mathf.Lerp(z0, 0.46f, k);
        });
        // 3. time stretches as it closes
        yield return Tween(0.65f, k =>
        {
            fly(Vector2.Lerp(coil, contact, Mathf.Lerp(0.7f, 0.88f, k)));
            viewFocus = Vector2.Lerp(turtle.Position, at, 0.2f + 0.35f * Smooth(k));
            viewZoom = Mathf.Lerp(0.46f, 0.31f, Smooth(k));
        });
        // 4. and snaps shut
        yield return Tween(0.07f, k => fly(Vector2.Lerp(coil, contact, Mathf.Lerp(0.88f, 1f, k))));

        // the hit: a held frame, white, the view slams
        AudioManager.Sfx("net_break", 0.9f, 0.04f, 0.1f);
        AudioManager.Sfx("coral_break", 0.7f, 0.1f);
        punch = 0.12f; shake = 1.3f;
        Burst(can, 30, new Color(1f, 0.95f, 0.85f), 8f, 0.5f, 0.9f);
        StartCoroutine(Shock(can, 0.5f, 9f, 0.55f, new Color(0.9f, 0.98f, 1f, 0.9f)));
        StartCoroutine(Shock(can, 0.5f, 6f, 0.8f, new Color(CanPale.r, CanPale.g, CanPale.b, 0.7f)));
        for (float t = 0f; t < 0.18f; t += Time.deltaTime) { fade.color = new Color(1f, 1f, 1f, 0.95f * (1f - t / 0.18f)); yield return null; }
        fade.color = Color.clear;

        // Too little karma (ENDING B): no burst and no light for it. The screen goes black right after the hit.
        if (BadPath)
        {
            yield return Tween(0.3f, k => fade.color = new Color(0f, 0f, 0f, k));
            ShowCinema(0f);
            punch = 0f; shake = 0f; lean = 0f;
            viewMove++;
            viewFocus = Vector2.zero; viewZoom = 1f;              // the stage's own view again, under the black
            yield return new WaitForSeconds(0.5f);
            yield break;
        }

        // the turtle is thrown back off it
        StartCoroutine(Recoil(contact, contact - dir * 1.7f, dir));

        // it cracks (shakes harder, glows through), swells, and bursts
        Vector3 home = canister != null ? canister.transform.position : can;
        StartCoroutine(MoveView(at, 0.36f, 1.6f));
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            float k = t / 1.6f;
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 0.35f);
            if (canister != null)
            {
                canister.transform.position = home + (Vector3)(Random.insideUnitCircle * (0.04f + 0.14f * k));
                canister.transform.localScale = Vector3.one * (1f + 0.25f * k * k);
            }
            canisterGlow.color = new Color(CanRed.r, CanRed.g, CanRed.b, 0.45f + 0.55f * k);
            canisterGlow.transform.localScale = Vector3.one * Mathf.Lerp(2.2f, 4.5f, k);
            sigil = Mathf.Lerp(1f, 1.6f, k);
            if (Random.value < 0.4f) Burst(can, 1, new Color(1f, 0.9f, 0.7f), 3f, 0.4f, 0.6f);
            yield return null;
        }
        AudioManager.Sfx("canister_break", 1f, 0f);
        AudioManager.Sfx("underwater_explosion", 1f, 0f);
        punch = 0.1f; shake = 1.5f;
        Burst(can, 60, new Color(0.62f, 0.34f, 0.2f), 9f, 0.7f, 1.4f);       // rust and shards
        Burst(can, 40, new Color(0.8f, 0.96f, 1f), 12f, 0.6f, 1.6f);         // light
        StartCoroutine(Shock(can, 1f, 16f, 1f, new Color(0.9f, 0.98f, 1f, 0.85f)));
        if (canister != null) { Destroy(canister.gameObject); canister = null; }
        // the view pulls back as a white flash and a column of light thin away, only as far as the QTE's framing, and
        // goes with the turtle as it drifts back out to where it rests (low in the picture, so her eyes stay above the
        // top edge until the spirit goes up to them)
        turtle.holdFacing = 1;                                        // it never turns its back on her
        turtle.autoTarget = RestSpot;
        StartCoroutine(FollowView(() => turtle.Position, 0.66f, 2.4f));
        SpriteRenderer column = NewSprite("Light", pixel, 44);
        column.sharedMaterial = Own(unlit, column);
        column.transform.position = new Vector3(can.x, can.y + 6f, 0f);
        for (float t = 0f; t < 2.4f; t += Time.deltaTime)
        {
            float k = t / 2.4f;
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 0.35f);
            lean = Mathf.MoveTowards(lean, 0f, Lean * ps / 0.35f * Time.deltaTime);     // gone while the flash covers it
            fade.color = new Color(1f, 1f, 1f, 0.8f * Mathf.Clamp01(1f - t / 0.4f));
            column.transform.localScale = new Vector3(Mathf.Lerp(2.6f, 0.2f, k), 16f, 1f);
            column.color = new Color(0.85f, 0.97f, 1f, 0.55f * (1f - k) * (1f - k));
            canisterGlow.color = new Color(CanRed.r, CanRed.g, CanRed.b, 1f - k);
            sigil = Mathf.Lerp(1.6f, 0f, k);
            yield return null;
        }
        punch = 0f; sigil = 0f; lean = 0f;
        fade.color = Color.clear;
        Destroy(column.gameObject);
        canisterGlow.color = Color.clear;
        yield return new WaitForSeconds(0.8f);
    }

    // Where the turtle comes to rest after the hit: low enough that, with it in the middle, her eyes are out of frame.
    static readonly Vector2 RestSpot = new Vector2(4.4f, -2.5f);

    IEnumerator Recoil(Vector2 from, Vector2 to, Vector2 dir)
    {
        yield return Tween(0.6f, k => turtle.Puppet(Vector2.Lerp(from, to, 1f - Mathf.Pow(1f - k, 3f)), dir));
        turtle.Release();
        turtle.autoTarget = to;
    }

    // A ring that grows (or shrinks) and fades, behind the canister.
    IEnumerator Shock(Vector3 at, float from, float to, float seconds, Color color)
    {
        SpriteRenderer r = NewSprite("Shock", ringSprite, 36);
        r.sharedMaterial = Own(unlit, r);
        r.transform.position = at;
        for (float t = 0f; t < seconds && r != null; t += Time.deltaTime)
        {
            float k = t / seconds;
            r.transform.localScale = Vector3.one * Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k));
            r.color = new Color(color.r, color.g, color.b, color.a * (1f - k));
            yield return null;
        }
        if (r != null) Destroy(r.gameObject);
    }

    // A line of water rushing past.
    void Streak(Vector2 at, Vector2 way, float length, float speed)
    {
        SpriteRenderer r = NewSprite("Streak", pixel, 65);
        r.sharedMaterial = Own(unlit, r);
        r.transform.position = at;
        r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        r.transform.localScale = new Vector3(length, 0.025f, 1f);
        Color c = new Color(0.8f, 0.95f, 1f, 0.55f);
        r.color = c;
        bits.Add(new Bit { t = r.transform, r = r, v = way * speed, life = 0.28f, grav = 0f, color = c });
    }

    // An after-image of the turtle left behind in the leap.
    void Ghost()
    {
        SpriteRenderer body = turtle.GetComponent<SpriteRenderer>();
        if (body == null || body.sprite == null) return;
        SpriteRenderer r = NewSprite("Ghost", body.sprite, 50);
        r.sharedMaterial = Own(flat, r);
        r.sortingLayerID = body.sortingLayerID;
        r.flipX = body.flipX;
        r.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        r.transform.localScale = body.transform.lossyScale;
        Color c = new Color(1f, 0.74f, 0.3f, 0.5f);
        r.color = c;
        bits.Add(new Bit { t = r.transform, r = r, v = Vector2.zero, life = 0.35f, grav = 0f, color = c });
    }

    // ------------------------------------------------------------------ 5. her eyes
    IEnumerator Culmination()
    {
        turtle.Release();
        turtle.locked = false;
        turtle.holdFacing = 1;
        turtle.autoTarget = RestSpot;                                 // below her chin
        StartCoroutine(Tween(1.6f, k => ShowCinema(1f - 0.4f * k)));   // the edges ease; the bars stay, thinner
        StartCoroutine(FollowView(() => turtle.Position, 0.64f, 2.8f));   // it stays in the middle; her eyes still unseen
        yield return new WaitForSeconds(2.6f);
        turtle.autoTarget = turtle.Position;

        // the turtle turns back into the spirit: the dive in reverse
        Spirit orb = Spirit.Create(turtle.Position, "Default", 90, false);
        orb.glow = 0f; orb.bob = false; orb.Awaken(false);
        orb.size = Spirit.OnWhale * OceanusStage.WorldScale;                        // the same small spirit as in the dive
        AudioManager.Sfx("card_show", 0.4f, 0.03f);
        Vector3 eye = W(EyePx);
        StartCoroutine(FollowView(() => turtle.Position, 0.61f, 3.6f));
        for (float t = 0f; t < 3.6f; t += Time.deltaTime)
        {
            float m = Smooth(t / 3.6f);
            turtle.shapeAlpha = 1f - m;
            orb.glow = Mathf.Lerp(0f, 1.5f, m);
            orb.transform.position = turtle.Position;
            yield return null;
        }
        turtle.shapeAlpha = 0f;
        turtle.gameObject.SetActive(false);
        orb.glow = 1.5f;

        // the spirit rises to her eye, and the camera follows it in
        Vector3 start = orb.transform.position;
        Vector3 spirit = eye + new Vector3(-1.2f, -0.35f, 0f);           // a little way off: it does not crowd her
        Vector2 closeUp = (Vector2)eye + new Vector2(-0.35f, 0f);         // framed between the two, nearer her eye
        const float zoomTime = 5.5f;
        // the camera goes with it, so it never leaves the middle, and only settles on the two of them as it arrives
        viewMove++;
        float wide = viewZoom;
        for (float t = 0f; t < zoomTime; t += Time.deltaTime)
        {
            float k = Smooth(t / zoomTime);
            Vector3 path = Vector3.Lerp(start, spirit, k) + new Vector3(0f, 0.8f * Mathf.Sin(k * Mathf.PI), 0f);
            orb.transform.position = path + new Vector3(Mathf.Sin(k * Mathf.PI * 2f) * 0.5f * (1f - k), 0f, 0f);
            viewFocus = Vector2.Lerp(path, closeUp, k * k * k);
            viewZoom = Mathf.Lerp(wide, 0.3f, k);
            yield return null;
        }

        // her eye softens, in the picture that is there: a warm light spreads over it and the cold goes out of her
        SpriteRenderer warm = NewSprite("Warm Light", Spirit.HaloSprite(), 45);
        warm.sharedMaterial = Own(unlit, warm);
        warm.transform.position = eye;
        StartCoroutine(MoveView(closeUp, 0.25f, 5f));
        float nextMote = 0f;
        for (float t = 0f; t < 4.2f; t += Time.deltaTime)
        {
            float k = Smooth(t / 4.2f);
            warm.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 3.4f, k);
            warm.color = new Color(1f, 0.86f, 0.6f, 0.45f * k);
            orb.glow = Mathf.Lerp(1.5f, 0.9f, k);
            nextMote -= Time.deltaTime;
            if (nextMote <= 0f) { Burst((Vector3)((Vector2)eye + Random.insideUnitCircle * 1.2f), 1, new Color(1f, 0.9f, 0.65f), 0.4f, 0.35f, 2f); nextMote = 0.09f; }
            yield return null;
        }
        // into the warm light, and then the dark
        Color light = new Color(1f, 0.94f, 0.82f, 1f);
        yield return Tween(2f, k => fade.color = new Color(light.r, light.g, light.b, Smooth(k)));
        Destroy(orb.gameObject);
        ShowCinema(0f);
        yield return new WaitForSeconds(0.7f);
        yield return Tween(2f, k => fade.color = Color.Lerp(light, Color.black, Smooth(k)));
        // black: back to the stage's own view before the ending takes over
        viewMove++;
        viewFocus = Vector2.zero; viewZoom = 1f;
        yield return new WaitForSeconds(0.6f);
    }

    // ------------------------------------------------------------------ helpers
    static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

    IEnumerator Tween(float seconds, System.Action<float> apply)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            apply(Mathf.Clamp01(t / seconds));
            yield return null;
        }
        apply(1f);
    }

    IEnumerator TurtleTo(Vector2 spot, float delay)
    {
        yield return new WaitForSeconds(delay * retreatSeconds);
        turtle.autoTarget = spot;
    }

    static void Rumble(float volume)
    {
        AudioClip rumble = Resources.Load<AudioClip>("Ambient/deep_rumble");
        if (rumble != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(rumble, volume);
    }

    void Burst(Vector3 at, int count, Color color, float speed, float size, float life)
    {
        for (int i = 0; i < count; i++)
        {
            SpriteRenderer r = NewSprite("Bit", Spirit.DotSprite(), 60);
            float s = size * Random.Range(0.08f, 0.2f);
            r.transform.position = at + (Vector3)(Random.insideUnitCircle * 0.3f);
            r.transform.localScale = new Vector3(s, s, 1f);
            Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(0.3f, 1f);
            Color c = Color.Lerp(color, Color.white, Random.Range(0f, 0.3f));
            r.color = c;
            bits.Add(new Bit { t = r.transform, r = r, v = dir * speed + Vector2.up * 1.2f, life = life * Random.Range(0.6f, 1.2f), grav = 3f, color = c });
        }
    }

    // ------------------------------------------------------------------ per frame
    void Update()
    {
        float t = Time.time - t0;
        fadeB = Mathf.Repeat(t, FrameSeconds * 2f) < FrameSeconds ? 0f : 1f;
        foreach (Sheet s in sheets) s.alpha = 1f;
        foreach (Sheet s in frameA) s.alpha = 1f - fadeB;
        for (int g = 0; g < frameB.Length; g++) if (frameB[g] != null) frameB[g].alpha = fadeB;
        foreach (Sheet s in beyondB) s.alpha = fadeB;
        foreach (Sheet s in sheets) s.Rebuild();
        if (hair != null) hair.Rebuild();

        // the canister's heartbeat: quicker as the time runs out. One beat: the rings light from the widest in, then it thumps.
        // It glows from the very start, under the hair, so the light round her hair is noticed before the canister is shown.
        float lit = Mathf.Max(Mathf.Clamp01(sigil), Mathf.Lerp(0.75f, 0.85f, Mathf.InverseLerp(0.6f, 1f, retreat)));
        beatPhase = Mathf.Repeat(beatPhase + Time.deltaTime * Mathf.Lerp(0.9f, 2.4f, urgency), 1f);
        beat = Mathf.Pow(1f - Mathf.Repeat(beatPhase - 0.75f, 1f), 3f);
        if (canister != null && canWash != null)
        {
            if (!striking) canister.transform.localScale = Vector3.one * (1f + 0.11f * beat * lit);
            float edge = ps * (1.5f + 1.5f * beat);
            for (int i = 0; i < canRim.Length; i++)
            {
                float a = i * Mathf.PI * 2f / canRim.Length;
                canRim[i].transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * edge;
                canRim[i].color = new Color(CanRed.r, CanRed.g, CanRed.b, (striking ? 1f : 0.6f + 0.4f * beat) * lit);
            }
            canWash.color = new Color(1f, 0.72f, 0.72f, striking ? Mathf.Clamp01((sigil - 1f) * 1.3f + 0.15f) : (0.06f + 0.4f * beat) * lit);
        }

        // the glow, its texture and the three rings in it
        if (rings[0] != null)
        {
            float a = Mathf.Clamp01(sigil);                               // the rings and ticks wake only when the QTE starts, and go out with it
            sigilOuter.transform.localScale = Vector3.one * 3.1f;
            sigilOuter.transform.rotation = Quaternion.Euler(0f, 0f, t * 6f);
            sigilInner.transform.localScale = Vector3.one * 2.4f * (1f + 0.04f * beat);
            sigilInner.transform.rotation = Quaternion.Euler(0f, 0f, -t * 9f);
            sigilOuter.color = new Color(CanPale.r, CanPale.g, CanPale.b, (0.16f + 0.1f * beat) * a);
            sigilInner.color = new Color(CanPale.r, CanPale.g, CanPale.b, (0.12f + 0.1f * beat) * a);
            for (int i = 0; i < rings.Length; i++)
            {
                float since = Mathf.Repeat(beatPhase - i * 0.25f, 1f);                 // beats since this ring was struck
                float struck = Mathf.Pow(Mathf.Clamp01(1f - since / 0.5f), 2f);
                rings[i].transform.localScale = Vector3.one * (1f + 0.04f * struck);
                rings[i].color = new Color(CanPale.r, CanPale.g, CanPale.b, (0.07f + 0.45f * struck) * a);
            }
            if (canisterGlow != null && !striking)
            {
                canisterGlow.transform.localScale = Vector3.one * (2.5f + 0.4f * beat);
                canisterGlow.color = new Color(CanRed.r, CanRed.g, CanRed.b, (0.45f + 0.3f * beat) * lit);
            }
            // sparkles lift off it while it glows
            if (a > 0.5f && Random.value < 0.25f && canister != null) Burst(canister.transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 0.3f, 0f), 1, CanPale, 0.8f, 0.5f, 1.3f);
        }

        DriftLoose(t);

        // particles
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.age += Time.deltaTime;
            if (b.age >= b.life || b.t == null) { if (b.t != null) Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
            b.v.y -= b.grav * Time.deltaTime * 0.35f;
            b.v *= 1f - 1.2f * Time.deltaTime;
            b.t.position += (Vector3)(b.v * Time.deltaTime);
            b.r.color = new Color(b.color.r, b.color.g, b.color.b, b.color.a * (1f - b.age / b.life));
        }
    }

    void LateUpdate()
    {
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.1f);
        if (cam == null || baseSize <= 0f) return;
        // The framing, kept inside the picture (nothing is drawn past its edges, but for the dash close-up's lean).
        float h = baseSize * viewZoom * (1f - punch), w = h * cam.aspect;
        float roomX = Mathf.Max(0f, baseSize * cam.aspect - w), roomY = Mathf.Max(0f, baseSize - h);
        Vector3 jolt = shake > 0f ? (Vector3)(Random.insideUnitCircle * shake * 0.32f * viewZoom) : Vector3.zero;
        cam.orthographicSize = h;
        cam.transform.position = new Vector3(Mathf.Clamp(viewFocus.x, -roomX, roomX + lean), Mathf.Clamp(viewFocus.y, -roomY, roomY), -10f) + jolt;
    }

    void OnDestroy()
    {
        if (cam == null || baseSize <= 0f) return;
        cam.orthographicSize = baseSize;
        cam.transform.position = new Vector3(0f, 0f, -10f);
    }

    // ------------------------------------------------------------------ generated pictures
    // A soft round haze, white (so it takes exactly the colour it is given), 2 units across.
    static Sprite MakeHalo()
    {
        const int N = 64;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (N * 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2.3f)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 32f);
    }

    // Twelve tick marks (outer), or a dashed circle with a diamond in it (inner), in pixels; one unit across.
    static Sprite MakeSigil(bool outer)
    {
        const int N = 96;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32 clear = new Color32(0, 0, 0, 0), on = new Color32(255, 255, 255, 255);
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f;
                bool lit;
                if (outer)
                {
                    int tick = Mathf.RoundToInt(ang / 30f);
                    float off = Mathf.Abs(ang - tick * 30f) * d * Mathf.Deg2Rad;      // distance along the circle from the tick
                    lit = d >= 36f && d < 45f && off < (tick % 3 == 0 ? 2.6f : 1.4f);
                }
                else
                {
                    bool dashed = d >= 41f && d <= 43f && ((int)(ang / 7.5f)) % 2 == 0;
                    float manhattan = Mathf.Abs(dx) + Mathf.Abs(dy);
                    lit = dashed || (manhattan >= 28f && manhattan <= 30.5f);
                }
                tex.SetPixel(x, y, lit ? on : clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    // A plain pixel ring, `n` pixels across, drawn `units` world units wide.
    static Sprite MakeRing(int n = 64, float thick = 2.5f, float units = 1f)
    {
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (n - 1) * 0.5f, edge = c + 0.4f;              // a touch past the centre line: no lone pixel at the four ends
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                tex.SetPixel(x, y, d <= edge && d > edge - thick ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / units);
    }
}
