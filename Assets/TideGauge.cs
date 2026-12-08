using UnityEngine;
using UnityEngine.UI;

// The health bar, redrawn as a tide gauge: a porthole with a beating heart (showing the animal you are
// right now: fish, seabird or turtle), joined to a glass tube of red water.
//   - Each beat: the heart and the animal thump together (squash and stretch), a ring spreads in the
//     porthole, a glow swells behind it and a pulse runs down the tube to bump the starfish.
//   - A hit: everything jolts and flashes, drops burst out, and a pale wash drains after the water.
//   - Healing: a green pop with rising plus signs. Hunger: an orange flash. Low health: a racing heart,
//     a red glow and a flashing glass.
// With a shield (the Oceanus fight) a second, thin blue tube runs underneath.
// Drawn pixel by pixel into small textures. HPBar adds it to itself; Enabled = false shows the old bar.
public class TideGauge : MonoBehaviour
{
    public static bool Enabled = true;

    const int W = 104, H = 34;
    public const int HeartSize = 34;               // the heart's own picture, so it can scale as one piece
    const float CentreX = 17f, CentreY = 17f;      // the porthole, in gauge pixels from the top left

    [Tooltip("How hard the heart thumps (0 = still).")]
    public float beatPunch = 0.22f;

    public System.Func<float> health;              // 0..1
    public System.Func<float> shield;              // 0..1, or null for none
    public Component owner;                        // whose health: decides the animal in the heart
    char[][] animal;

    Texture2D texture, heartTexture, glowTexture;
    Color32[] px, heartPx;
    RawImage view, heart, glow;
    float shown = -1f, pale, paleWait, healed, hurt, slosh, shieldShown, hunger;
    float beat, last, sinceBeat = 10f, sinceSecond = 10f;
    int lastStep = -1;

    class Spark
    {
        public RawImage a, b;                      // b: the upright of a plus sign
        public Vector2 at, velocity;               // gauge pixels from the porthole, y up
        public float age = 10f, life = 1f, size, gravity;
        public Color color;
    }
    readonly Spark[] sparks = new Spark[36];
    int nextSpark;

    // A hunger tick (HPBar calls this): an orange flash that fades.
    public Color hungerColor = new Color(1f, 0.55f, 0.45f, 1f);
    public void Hunger(float strength) => hunger = Mathf.Clamp01(strength);

    static readonly Color32 Ink = new Color32(32, 34, 189, 255);
    static readonly Color32 Rim = new Color32(150, 228, 232, 255);
    static readonly Color32 RimDark = new Color32(84, 150, 200, 255);
    static readonly Color32 Deep = new Color32(16, 18, 66, 255);
    static readonly Color32 Deeper = new Color32(24, 28, 92, 255);

    // Fills `holder` with a gauge that reads these.
    public static TideGauge Create(RectTransform holder, System.Func<float> health, System.Func<float> shield = null)
    {
        GameObject go = new GameObject("Tide Gauge", typeof(RectTransform));
        go.transform.SetParent(holder, false);
        RectTransform r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        TideGauge g = go.AddComponent<TideGauge>();
        g.health = health;
        g.shield = shield;
        return g;
    }

    void Awake()
    {
        // Back to front: the glow behind the porthole, the gauge, the heart, the flying bits.
        glowTexture = new Texture2D(48, 48, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var soft = new Color32[48 * 48];
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(24f, 24f)) / 24f;
                soft[y * 48 + x] = new Color32(255, 255, 255, (byte)(255f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d)))));
            }
        glowTexture.SetPixels32(soft);
        glowTexture.Apply();
        glow = Layer("Glow", glowTexture);

        texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        view = Layer("Gauge", texture);
        view.rectTransform.anchorMin = Vector2.zero; view.rectTransform.anchorMax = Vector2.one;
        view.rectTransform.offsetMin = view.rectTransform.offsetMax = Vector2.zero;

        heartTexture = new Texture2D(HeartSize, HeartSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        heartPx = new Color32[HeartSize * HeartSize];
        heart = Layer("Heart", heartTexture);

        for (int i = 0; i < sparks.Length; i++)
        {
            Spark p = sparks[i] = new Spark { a = Layer("Spark", Texture2D.whiteTexture), b = Layer("Spark", Texture2D.whiteTexture) };
            p.a.enabled = p.b.enabled = false;
        }
    }

    RawImage Layer(string name, Texture picture)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        RawImage image = go.AddComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = picture;
        return image;
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
        if (heartTexture != null) Destroy(heartTexture);
        if (glowTexture != null) Destroy(glowTexture);
    }

    // One thump: a fast rise, then it settles. t is seconds since it started.
    static float Thump(float t) => t < 0f ? 0f : t < 0.06f ? t / 0.06f : Mathf.Exp(-(t - 0.06f) * 11f);

    void LateUpdate()
    {
        if (health == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), now = Time.unscaledTime;
        float f = Mathf.Clamp01(health());
        if (shown < 0f) { shown = pale = last = f; }
        if (f < shown - 0.001f) { hurt = 1f; paleWait = 0.45f; slosh = 1f; }
        else if (f > shown + 0.001f) { healed = Mathf.Max(healed, 0.6f); slosh = Mathf.Max(slosh, 0.7f); }
        if (f < last - 0.004f) HitBurst(last, f);
        else if (f > last + 0.004f) { healed = 1f; HealBurst(); }
        last = f;
        shown = f < shown ? f : Mathf.MoveTowards(shown, f, 0.9f * dt);        // falls at once, rises smoothly
        paleWait -= dt;
        if (pale < shown) pale = shown;
        else if (paleWait <= 0f) pale = Mathf.MoveTowards(pale, shown, 0.55f * dt);
        hurt = Mathf.MoveTowards(hurt, 0f, 2.6f * dt);
        healed = Mathf.MoveTowards(healed, 0f, 2f * dt);
        slosh = Mathf.MoveTowards(slosh, 0f, 0.9f * dt);
        hunger = Mathf.MoveTowards(hunger, 0f, 2.4f * dt);
        if (shield != null) shieldShown = Mathf.MoveTowards(shieldShown, Mathf.Clamp01(shield()), 1.8f * dt);
        bool low = f < 0.3f && f > 0f;
        dead = f <= 0.001f;

        // The heartbeat: "lub-dub" at the start of each cycle.
        float rate = low ? 2.1f : 1.05f;
        sinceBeat += dt; sinceSecond += dt;
        if (f > 0f)
        {
            beat += dt * rate;
            int step = Mathf.FloorToInt(beat) * 2 + (Mathf.Repeat(beat, 1f) >= 0.22f ? 1 : 0);
            if (step != lastStep)
            {
                lastStep = step;
                if (step % 2 == 0) sinceBeat = 0f; else sinceSecond = 0f;
            }
        }
        float kick = Mathf.Min(1.2f, Thump(sinceBeat) + 0.65f * Thump(sinceSecond));

        Draw(now, low, kick);
        texture.SetPixels32(px);
        texture.Apply();
        DrawHeart();
        heartTexture.SetPixels32(heartPx);
        heartTexture.Apply();
        Move(now, dt, low, kick);
    }

    // Where the heart, glow and sparks are and how big: all in gauge pixels, so they stay with the picture.
    void Move(float now, float dt, bool low, float kick)
    {
        RectTransform own = (RectTransform)transform;
        own.pivot = new Vector2(CentreX / W, 1f - CentreY / H);
        own.localScale = Vector3.one * (1f + 0.09f * hurt * hurt + 0.04f * healed * healed);
        Vector2 unit = new Vector2(own.rect.width / W, own.rect.height / H);

        float punch = beatPunch * (low ? 1.35f : 1f);
        float size = 1f + punch * kick + 0.3f * hurt * hurt + 0.22f * healed * healed + 0.14f * hunger;
        // Squash and stretch: wide on the way up, tall as it springs back.
        float wobble = Mathf.Sin(sinceBeat * 34f) * Mathf.Exp(-sinceBeat * 9f) * 0.09f + Mathf.Sin(now * 38f) * hurt * 0.16f;
        Place(heart.rectTransform, Vector2.zero, new Vector2(HeartSize, HeartSize), unit);
        heart.rectTransform.localScale = new Vector3(size * (1f + wobble), size * (1f - wobble), 1f);
        float shake = Mathf.Sin(now * 55f) * 16f * hurt + (low ? Mathf.Sin(now * 31f) * 3f * (1f - Mathf.Clamp01(sinceBeat * 2f)) : 0f);
        heart.rectTransform.localRotation = Quaternion.Euler(0f, 0f, shake);

        Color tint = Color.Lerp(Color.white, hungerColor, hunger);
        view.color = tint; heart.color = tint;

        Color halo = new Color(1f, 0.5f, 0.7f, 0.5f * kick);
        if (low) halo = new Color(1f, 0.16f, 0.3f, 0.3f + 0.6f * kick);
        if (healed > 0.05f) halo = Color.Lerp(halo, new Color(0.5f, 1f, 0.72f, 0.9f), healed);
        if (hunger > 0.05f) halo = Color.Lerp(halo, new Color(1f, 0.66f, 0.3f, 0.85f), hunger);
        if (hurt > 0.05f) halo = Color.Lerp(halo, new Color(1f, 0.95f, 0.95f, 0.95f), hurt);
        if (shown <= 0.02f) halo.a = 0f;
        glow.color = halo;
        float wide = 46f + 9f * kick + 10f * hurt;
        Place(glow.rectTransform, Vector2.zero, new Vector2(wide, wide), unit);

        foreach (Spark p in sparks)
        {
            if (p.age >= p.life) { p.a.enabled = p.b.enabled = false; continue; }
            p.age += dt;
            p.velocity.y -= p.gravity * dt;
            p.at += p.velocity * dt;
            Color c = p.color; c.a *= Mathf.Clamp01((p.life - p.age) / (p.life * 0.4f));
            bool plus = p.gravity < 0f;
            p.a.enabled = true; p.a.color = c;
            Place(p.a.rectTransform, p.at, plus ? new Vector2(p.size * 3f, p.size) : new Vector2(p.size, p.size), unit);
            p.b.enabled = plus; p.b.color = c;
            if (plus) Place(p.b.rectTransform, p.at, new Vector2(p.size, p.size * 3f), unit);
        }
    }

    static void Place(RectTransform r, Vector2 at, Vector2 size, Vector2 unit)
    {
        r.anchorMin = r.anchorMax = new Vector2(CentreX / W, 1f - CentreY / H);
        r.anchoredPosition = Vector2.Scale(at, unit);
        r.sizeDelta = Vector2.Scale(size, unit);
    }

    void Throw(Vector2 at, Vector2 velocity, float size, float life, float gravity, Color color)
    {
        Spark p = sparks[nextSpark];
        nextSpark = (nextSpark + 1) % sparks.Length;
        p.at = at; p.velocity = velocity; p.size = size; p.life = life; p.gravity = gravity; p.color = color; p.age = 0f;
    }

    // Drops fly out of the heart, and some spill from the water that was just lost.
    void HitBurst(float from, float to)
    {
        int count = Mathf.Clamp(Mathf.RoundToInt((from - to) * 90f), 4, 16);
        for (int i = 0; i < count; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Throw(way * 8f, way * Random.Range(22f, 46f) + Vector2.up * 12f, Random.Range(1f, 2.4f), Random.Range(0.4f, 0.75f), 80f,
                  i % 3 == 0 ? Color.white : new Color(1f, 0.38f, 0.58f));
        }
        float y = shield != null ? CentreY - 13.5f : 0f;
        for (int i = 0; i < count / 2; i++)
        {
            float x = Mathf.Lerp(28f, 95f, Mathf.Lerp(to, from, Random.value)) - CentreX;
            Throw(new Vector2(x, y + Random.Range(-4f, 4f)), new Vector2(Random.Range(-8f, 8f), Random.Range(6f, 22f)), Random.Range(1f, 2f),
                  Random.Range(0.45f, 0.7f), 90f, new Color(1f, 0.7f, 0.8f));
        }
    }

    void HealBurst()
    {
        for (int i = 0; i < 5; i++)
            Throw(new Vector2(Random.Range(-12f, 14f), Random.Range(-8f, 4f)), new Vector2(Random.Range(-3f, 3f), Random.Range(10f, 18f)),
                  Random.Range(0.8f, 1.4f), Random.Range(0.55f, 0.9f), -8f, new Color(0.62f, 1f, 0.74f));
    }

    void Set(int x, int y, Color32 c)
    {
        if (x >= 0 && x < W && y >= 0 && y < H) px[(H - 1 - y) * W + x] = c;       // y counted from the top
    }

    void Blend(int x, int y, Color c)
    {
        if (x < 0 || x >= W || y < 0 || y >= H) return;
        int i = (H - 1 - y) * W + x;
        Color under = px[i];
        Color mixed = Color.Lerp(under, c, c.a);
        mixed.a = Mathf.Max(under.a, c.a);
        px[i] = mixed;
    }

    // Little pictures, facing the way the animal swims or flies.
    static readonly string[] FishShape =          // the butterflyfish, eyes closed (the eye is a flat line)
    {
        "....kkkk.....",
        "k..kowwokk...",
        "kk.kowwowwkk.",
        "kokkowwowkkwk",
        "koooowwowwwyk",
        "kokkowwowwwk.",
        "kk.kowwowwk..",
        "k...kowwkk...",
        ".....kkk.....",
    };
    static readonly string[] BirdShape =          // the seabird, wings up
    {
        ".kk......kk..",
        ".kgk....kgk..",
        "..kwk..kwk...",
        "...kwkkwwkk..",
        "....kwwwwwkk.",
        "kkkkkwwwwwyyk",
        ".kwwwwwwwkkk.",
        "..kkkwwwkk...",
        ".....kkk.....",
    };
    static readonly string[] TurtleShape =       // a turtle from the side: domed shell, head out ahead, flippers
    {
        "...bbbb......",
        ".bbpbbpbb....",
        ".bpbppbpb.mmm",
        "bpbbbbbbpbmkm",
        "bbppbbppbbmmm",
        "ppppppppppm..",
        ".mm....mm....",
        "mm....mm.....",
    };

    static readonly string[] SharkShape =         // the shark, for the stage select's first stage
    {
        "....gg.......",
        "g....ggg.....",
        "gg...gggg....",
        ".g.ggggggggg.",
        ".gggggggggkgg",
        ".ggwwwwwwwwww",
        "gg..wwwkwkwk.",
        "g....gg......",
    };

    // The animal that stands for a story stage (the stage select puts it on a heart like this one).
    public static char[][] StageAnimal(string stage) => Outlined(stage == SceneFlow.Chase ? SharkShape
                                                                : stage == SceneFlow.Bird ? BirdShape
                                                                : stage == SceneFlow.Oceanus ? TurtleShape : FishShape);

    // The picture for whoever this is, with a blue outline all the way round.
    static char[][] AnimalOf(Component who)
    {
        if (who == null) return null;
        string[] shape = who.GetComponent<TurtleController>() != null ? TurtleShape
                       : who.GetComponent<BirdController>() != null ? BirdShape
                       : who.GetComponent<PlayerMovement>() != null || who.GetComponent<PlayerMovement_chase>() != null ? FishShape : null;
        return shape == null ? null : Outlined(shape);
    }

    static readonly string[] SkullShape =         // when it has died
    {
        "...wwwwwww...",
        "..wwwwwwwww..",
        ".wwwwwwwwwww.",
        ".wkkkwwwkkkw.",
        ".wkkkwwwkkkw.",
        ".wwwwwkwwwww.",
        "..wwwwwwwww..",
        "...wkwkwkw...",
        "...wwwwwww...",
    };
    static readonly string[] FishSkullShape =     // a fishbone: skull, spine and tail
    {
        "......w.wwww.",
        "w....w.wwwwww",
        "ww..wwwwwkkww",
        ".wwwwwwwwkkww",
        "ww..wwwwwwwwk",
        "w....w.wkwkw.",
        "......w.wwww.",
    };
    static readonly string[] BirdSkullShape =     // a long beak
    {
        "...wwwww.....",
        "..wwwwwww....",
        ".wwwwkkwwww..",
        ".wwwwkkwwwwww",
        ".wwwwwwwwwwk.",
        "..wwwwwwwwk..",
        "...wkwkw.....",
    };
    static readonly string[] TurtleSkullShape =   // broad, with a hooked beak
    {
        "...wwwwwww...",
        "..wwwwwwwww..",
        ".wwwwwwwwwww.",
        ".wkkkwwwkkkw.",
        ".wkkkwwwkkkw.",
        ".wwwwwkwwwww.",
        "..wwwwwwwww..",
        "...wwkkkww...",
        "....wwwww....",
    };
    char[][] skull;
    bool dead;

    // The skull of whoever this is.
    static char[][] SkullOf(Component who)
    {
        string[] shape = who == null ? SkullShape
                       : who.GetComponent<TurtleController>() != null ? TurtleSkullShape
                       : who.GetComponent<BirdController>() != null ? BirdSkullShape
                       : who.GetComponent<PlayerMovement>() != null || who.GetComponent<PlayerMovement_chase>() != null ? FishSkullShape : SkullShape;
        return Outlined(shape);
    }

    // A picture with the blue outline all the way round.
    static char[][] Outlined(string[] shape)
    {
        int w = shape[0].Length + 2, h = shape.Length + 2;
        bool Painted(int x, int y) => x > 0 && x < w - 1 && y > 0 && y < h - 1 && shape[y - 1][x - 1] != '.' && shape[y - 1][x - 1] != 'k';
        var lined = new char[h][];
        for (int y = 0; y < h; y++)
        {
            lined[y] = new char[w];
            for (int x = 0; x < w; x++)
            {
                char c = x > 0 && x < w - 1 && y > 0 && y < h - 1 ? shape[y - 1][x - 1] : '.';
                if (c == '.' && (Painted(x - 1, y) || Painted(x + 1, y) || Painted(x, y - 1) || Painted(x, y + 1))) c = 'k';
                lined[y][x] = c;
            }
        }
        return lined;
    }

    // How far a point is inside a capsule lying flat from x0 to x1 (negative = outside).
    static float Inside(float x, float y, float x0, float x1, float cy, float r)
    {
        float cx = Mathf.Clamp(x, x0 + r, x1 - r);
        return r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
    }

    // surge: how far along the tube the last heartbeat's pulse has run (outside 0..1: none).
    void Tube(float x0, float x1, float cy, float r, float level, float paleLevel, Color top, Color bottom, float now, bool flash, float stir,
              float surge = -1f)
    {
        float from = x0 + 4f, to = x1 - 3f;
        for (int y = (int)(cy - r) - 1; y <= (int)(cy + r) + 1; y++)
            for (int x = (int)x0; x <= (int)x1 + 1; x++)
            {
                float d = Inside(x + 0.5f, y + 0.5f, x0, x1, cy, r);
                if (d < 0f) continue;
                if (d < 1.5f)                                                    // the glass's blue outline
                {
                    Set(x, y, flash && Mathf.Sin(now * 12f) > 0f ? new Color32(255, 120, 150, 255) : Ink);
                    continue;
                }
                if (d < 2.4f) { Set(x, y, y < cy ? Rim : RimDark); continue; }
                float v = Mathf.Clamp01((y - (cy - r + 2.4f)) / Mathf.Max(1f, (r - 2.4f) * 2f));    // 0 top .. 1 bottom
                Color32 back = v < 0.35f ? Deeper : Deep;
                // The water, with a surface that leans and ripples.
                float wave = Mathf.Sin(y * 0.75f - now * 5.5f) * (0.7f + stir * 2.2f);
                float edge = Mathf.Lerp(from, to, level) + (level > 0.995f ? 3f : wave);
                float edgePale = Mathf.Lerp(from, to, paleLevel) + wave * 0.5f;
                if (level > 0.001f && x < edge)
                {
                    Color water = Color.Lerp(top, bottom, v);
                    if (x >= edge - 1.4f) water = Color.Lerp(water, Color.white, 0.55f);                    // the surface
                    else if (((x + (int)(now * 6f)) % 17) < 3 && v > 0.55f) water = Color.Lerp(water, Color.white, 0.1f);
                    float near = surge >= 0f && surge <= 1f ? Mathf.Clamp01(1f - Mathf.Abs(x - Mathf.Lerp(from, to, surge)) / 6f) : 0f;
                    if (near > 0f) water = Color.Lerp(water, Color.white, near * 0.5f * (1f - surge * 0.5f));
                    if (healed > 0f) water = Color.Lerp(water, new Color(0.55f, 1f, 0.7f), healed * 0.7f);
                    Set(x, y, water);
                }
                else if (paleLevel > level && x < edgePale) Set(x, y, Color.Lerp(back, new Color(1f, 0.86f, 0.9f), 0.85f));
                else Set(x, y, back);
            }
        // Bubbles rising through the water.
        float depth = (r - 3f) * 2f;
        if (depth > 3f)
            for (int i = 0; i < 7; i++)
            {
                float u = Mathf.Repeat(i * 0.173f + now * (0.02f + 0.006f * i), 1f);
                float bx = Mathf.Lerp(from + 2f, to, u);
                if (bx > Mathf.Lerp(from, to, level) - 3f) continue;
                float by = cy + depth * 0.5f - Mathf.Repeat(i * 3.7f + now * (3f + i % 3), depth);
                Blend((int)bx, (int)by, new Color(1f, 1f, 1f, 0.75f));
                if (i % 3 == 0) Blend((int)bx + 1, (int)by, new Color(1f, 1f, 1f, 0.4f));
            }
        // Light on the glass.
        for (int x = (int)(x0 + r); x < (int)(x1 - r); x++)
            Blend(x, (int)(cy - r + 3.4f), new Color(1f, 1f, 1f, x % 23 < 19 ? 0.42f : 0.12f));
    }

    void Draw(float now, bool low, float kick)
    {
        System.Array.Clear(px, 0, px.Length);
        bool two = shield != null;
        float cy = two ? 13.5f : 17f;
        float surge = sinceBeat * 1.9f;
        Tube(24f, 98f, cy, two ? 8f : 8.5f, shown, pale, new Color(1f, 0.52f, 0.62f), new Color(0.74f, 0.16f, 0.42f), now, low,
             slosh + 0.22f * kick, shown > 0.02f ? surge : -1f);
        if (two) Tube(24f, 86f, 25.5f, 5f, shieldShown, shieldShown, new Color(0.7f, 0.94f, 1f), new Color(0.24f, 0.56f, 0.96f), now, false, 0f);

        // The porthole. Its rim blushes on each beat, and a ring spreads inside it.
        Color rim = Color.Lerp(Rim, new Color(1f, 0.72f, 0.86f), kick * 0.75f);
        Color rimDark = Color.Lerp(RimDark, new Color(0.86f, 0.42f, 0.72f), kick * 0.75f);
        float ring = 8f + sinceBeat * 18f, ringFade = shown > 0.02f ? Mathf.Clamp01(1f - sinceBeat * 3.4f) : 0f;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < 36; x++)
            {
                float dx = x + 0.5f - CentreX, dy = y + 0.5f - CentreY, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 16.4f) continue;
                if (d > 14.6f) Set(x, y, Ink);
                else if (d > 13.2f) Set(x, y, dy + dx * 0.4f < 0f ? rim : rimDark);
                else if (d > 12.2f) Set(x, y, Ink);
                else
                {
                    Set(x, y, dy < -2f ? Deeper : Deep);
                    if (ringFade > 0f && Mathf.Abs(d - ring) < 1.1f) Blend(x, y, new Color(1f, 0.6f, 0.8f, ringFade * 0.9f));
                }
            }
        foreach (Vector2Int bolt in new[] { new Vector2Int(17, 4), new Vector2Int(17, 30), new Vector2Int(4, 17), new Vector2Int(30, 17) })
        {
            Set(bolt.x, bolt.y, Ink); Set(bolt.x - 1, bolt.y, Color.white);
        }

        // The starfish holding the end of the tube.
        string[] star =
        {
            "....##....",
            "....#o#...",
            "...#oo#...",
            "####oo####",
            "#ooooooyo#",
            ".#ooyyoo#.",
            "..#oooo#..",
            ".#oo##oo#.",
            ".#o#..#o#.",
            ".##....##.",
        };
        float bump = shown > 0.02f ? Mathf.Clamp01(1f - Mathf.Abs(sinceBeat * 1.9f - 1.12f) / 0.22f) : 0f;      // the pulse arrives
        int sx = 93 + Mathf.RoundToInt(bump * 1.5f), sy = (int)cy - 4 + Mathf.RoundToInt(Mathf.Sin(now * 1.7f) * 0.6f - bump * 2f);
        for (int y = 0; y < star.Length; y++)
            for (int x = 0; x < star[y].Length; x++)
            {
                char c = star[y][x];
                if (c == '#') Set(sx + x, sy + y, Ink);
                else if (c == 'o') Set(sx + x, sy + y, new Color32(255, 158, 92, 255));
                else if (c == 'y') Set(sx + x, sy + y, new Color32(255, 214, 140, 255));
            }
    }

    // The heart with the animal on it: one picture, so they beat together. Move() scales it.
    void DrawHeart()
    {
        if (animal == null) animal = AnimalOf(owner);
        Color fill = hurt > 0.55f ? Color.white : healed > 0.4f ? new Color(0.85f, 1f, 0.92f) : Color.Lerp(new Color(0.55f, 0.42f, 0.66f), new Color(1f, 0.38f, 0.56f), Mathf.Clamp01(shown * 2.2f));
        // The animal's own skull once it has died.
        if (dead && skull == null) skull = SkullOf(owner);
        PaintHeart(heartPx, dead ? skull : animal, fill, shown <= 0.02f && !dead);
    }

    // Paints a heart with a picture on it into a HeartSize x HeartSize buffer (bottom row first).
    // heart off = just the picture (the stage select's open stages).
    public static void PaintHeart(Color32[] heartPx, char[][] icon, Color fill, bool washedOut, bool heart = true)
    {
        System.Array.Clear(heartPx, 0, heartPx.Length);
        const float middle = HeartSize * 0.5f, reach = 10.3f;       // roomy enough to show round the animal
        bool Within(int x, int y)
        {
            float u = (x + 0.5f - middle) / reach, v = -(y + 0.5f - middle - 0.4f) / reach;
            float k = u * u + v * v - 0.62f;
            return k * k * k - u * u * v * v * v <= 0f;
        }
        for (int y = 0; y < HeartSize; y++)
            for (int x = 0; x < HeartSize; x++)
            {
                if (!heart || !Within(x, y)) continue;
                float u = (x + 0.5f - middle) / reach, v = -(y + 0.5f - middle - 0.4f) / reach;
                Color c = v < -0.25f ? Color.Lerp(fill, new Color(0.45f, 0.08f, 0.35f), 0.35f) : fill;
                if ((u + 0.62f) * (u + 0.62f) + (v - 0.4f) * (v - 0.4f) < 0.022f) c = Color.white;       // a glint
                if (!Within(x - 1, y) || !Within(x + 1, y) || !Within(x, y - 1) || !Within(x, y + 1)) c = Ink;
                heartPx[(HeartSize - 1 - y) * HeartSize + x] = c;
            }
        if (icon == null) return;
        int ax = (HeartSize - icon[0].Length) / 2, ay = (HeartSize - icon.Length) / 2 - 1;
        for (int y = 0; y < icon.Length; y++)
            for (int x = 0; x < icon[y].Length; x++)
            {
                Color32 c;
                switch (icon[y][x])
                {
                    case 'k': c = Ink; break;                                  // blue outline
                    case 'w': c = new Color32(255, 252, 244, 255); break;
                    case 'o': c = new Color32(255, 150, 52, 255); break;
                    case 'y': c = new Color32(255, 214, 84, 255); break;
                    case 'g': c = new Color32(140, 154, 190, 255); break;
                    case 'b': c = new Color32(52, 76, 150, 255); break;       // the turtle's shell,
                    case 'm': c = new Color32(130, 176, 226, 255); break;     // skin
                    case 'p': c = new Color32(184, 206, 240, 255); break;     // and the pale pattern and belly
                    default: continue;
                }
                if (washedOut) c = Color.Lerp(c, new Color(0.5f, 0.46f, 0.66f), 0.6f);
                heartPx[(HeartSize - 1 - (ay + y)) * HeartSize + ax + x] = c;
            }
    }
}
