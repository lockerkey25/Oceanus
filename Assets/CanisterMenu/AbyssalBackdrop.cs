using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The scene behind the canister main menu: a deep, dreamy underwater garden in the spirit of
// "Abyssal Garden" (github.com/Noniv/abyssal-garden), rebuilt as layered pixel art. As there,
// everything is generated in code (no art files), and depth comes from fog: the further away a
// thing is, the more it takes the colour of the water around it.
//   Style     : the game's own look, so the menu matches the stages: the cerulean water bands of the
//               Reef and the shark chase, the Reef's teal rock with a sand lip and navy outline on the
//               sea bed, the game's seaweed greens, and the real coral and seaweed sprites.
//   Water     : cerulean, bright at the surface and dark below. The rippling surface is seen from
//               below along the top.
//   Light     : slanted sunbeams from the surface that slowly breathe, and a web of caustics
//               shimmering on the sea bed.
//   Far       : rock walls, a giant stone whale tail, a distant arch.
//   Middle    : a rock arch, floating boulders, a sunken ship with broken masts, a far kelp forest.
//   Near      : the sea bed (Reef rock and sand) with boulders, the game's corals and seaweed standing
//               on it, and tall kelp that sways, with gold and green specks that sparkle.
//   Life      : manta rays gliding past, schools of small fish, rising bubbles, drifting specks.
//   Finish    : a soft dark vignette. The layers shift a little with the mouse (parallax).
// Open Water (the default now) is a different, emptier scene, after the reference menu the team
// picked: nothing but deep blue water lit from above the middle of the screen, long sunbeams fanning
// down, and junk drifting and slowly tumbling in the void around the can (barrels, bottles, cans,
// planks, tyres), fading into the blue with distance. Untick Open Water for the sea-bed scene above.
// It follows the camera, so it always fills the screen. CanisterMenu adds it; nothing is saved in
// the scene. All sizes are in a 640 x 360 pixel grid that is scaled up to the screen.
[DefaultExecutionOrder(1000)]   // after the menu camera has drifted this frame, so the backdrop never trails it
public class AbyssalBackdrop : MonoBehaviour
{
    [Header("Drawing order (everything here is drawn from Base Order to Base Order + 28)")]
    public string sortingLayer = "Default";
    public int baseOrder = 10;

    [Header("Scene")]
    [Tooltip("On: empty deep water lit from above with drifting junk (like the reference menu). Off: the sea-bed scene with the wreck, arch and kelp.")]
    public bool openWater = true;
    [Tooltip("Pieces of junk drifting in the open water.")]
    public int debrisCount = 16;

    [Header("Motion")]
    [Tooltip("How far the layers shift with the mouse (0 = none).")]
    public float mouseParallax = 0.018f;
    public float kelpSway = 2.6f;        // degrees
    [Tooltip("The old flat pixel sunbeams. Off: Depth FX draws animated god rays (shader) instead.")]
    public bool pixelRays = false;
    [Tooltip("Lightens the water colour (0 = the original deep blue). The canister menu sets it.")]
    [Range(0f, 1f)] public float lighten = 0f;
    static readonly Color LightWater = new Color(0.28f, 0.72f, 0.90f);   // 48b8e6
    static Color[] Bands = CoralBands;   // this menu version's water (MenuLook)
    public float raySpeed = 0.35f;
    [Range(0f, 1f)] public float rayStrength = 0.24f;
    [Range(0f, 1f)] public float causticStrength = 0.32f;
    public int mantas = 2;
    public int schools = 3;
    public int snowSpecks = 70;
    [Range(0f, 1f)] public float vignette = 0.3f;

    // ------------------------------------------------------------------ palette (from the reference's water / grotto / sun colours)
    // Water bands from the surface down: the shark chase's ocean art, then the Reef's deep-water backdrop.
    static Color[] CoralBands => new[]
    {
        Hex(0x0c96cc), Hex(0x067ea8), Hex(0x0670a0), Hex(0x056192), Hex(0x055380),
        Hex(0x04466e), Hex(0x043a5e), Hex(0x032f4e), Hex(0x032641), Hex(0x021d33),
    };
    static readonly Color Top = Hex(0x9ce4fc), Rock = Hex(0x0b1f2a);                       // surface light, Reef rock shadow
    static readonly Color RockDark = Hex(0x1c4353), RockBody = Hex(0x235d72), RockLight = Hex(0x326c81), Outline = Hex(0x0e2236);
    static readonly Color SandLight = Hex(0xffe2a6), Sand = Hex(0xf4c886), SandDark = Hex(0xdba468), SandEdge = Hex(0x7a5a3a);

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

    const int W = 640, H = 360;
    const float Aspect = W / (float)H;

    Camera cam;
    Transform root;
    readonly List<Layer> layers = new List<Layer>();
    readonly List<Beam> rays = new List<Beam>();
    readonly List<Strand> strands = new List<Strand>();
    readonly List<Twinkle> twinkles = new List<Twinkle>();
    readonly List<Swimmer> swimmers = new List<Swimmer>();
    readonly List<Speck> specks = new List<Speck>();
    readonly List<SpriteRenderer> caustics = new List<SpriteRenderer>();
    Sprite dot, bubbleSprite;
    float[] hMid, hNear;
    bool[] nearMask;

    static bool open;   // which scene Water() should colour for
    readonly List<Debris> debris = new List<Debris>();
    class Debris { public Transform t; public SpriteRenderer r; public Vector2 pos, vel; public float spin, angle, k; }

    class Layer { public Transform t; public float depth; public Vector3 home; public bool placed; }
    class Beam { public SpriteRenderer r; public float baseA, phase, speed, x; }
    class Strand { public Transform t; public float phase, amount; }
    class Twinkle { public SpriteRenderer r; public Color c; public float phase, speed; }
    class Swimmer { public Transform t; public SpriteRenderer r; public float speed, y, phase, k, flap; public bool manta; public Vector2 off; public Swimmer lead; }
    class Speck { public Transform t; public SpriteRenderer r; public Vector2 v; public float a, life, max; public bool bubble; }

    // ------------------------------------------------------------------ maths
    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    static float VNoise(float x, float y, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), fx);
        float b = Mathf.Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static float Fbm(float x, float y, int seed) =>
        0.55f * VNoise(x, y, seed) + 0.3f * VNoise(x * 2.1f, y * 2.1f, seed + 1) + 0.15f * VNoise(x * 4.3f, y * 4.3f, seed + 2);

    // 0 below a, 1 above b (also works with a > b, falling instead of rising).
    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // Water colour at a point of the screen (u, v from 0 to 1, v = 0 at the bottom).
    // Open water: how deep the colour is at a point, 0 under the light (top middle) to 1 in the far corners.
    static float RadialDepth(float u, float v)
    {
        float dx = (u - 0.5f) * 1.35f, dy = 1.10f - v;
        return Smooth(0.10f, 1.25f, Mathf.Sqrt(dx * dx + dy * dy)) * 0.72f;   // stays in the brighter blues of the stages; the darkest bands are left out
    }

    static Color Water(float u, float v) => Band(open ? RadialDepth(u, v) : 1f - v);

    // Colour of the water band at a depth from 0 (lightest) to 1 (darkest).
    static Color Band(float depth)
    {
        float t = Mathf.Clamp01(depth) * (Bands.Length - 1);
        int i = Mathf.Min((int)t, Bands.Length - 2);
        Color c = Color.Lerp(Bands[i], Bands[i + 1], t - i);
        c.a = 1f;
        return c;
    }

    // Colour of something at depth k (0 = lost in the water, 1 = right in front of you).
    static Color Fogged(float u, float v, float k) => Color.Lerp(Water(u, v), Rock, k);

    // ------------------------------------------------------------------ little raster kit (masks, v up)
    static void FillPolygon(bool[] m, Vector2[] uv, bool value = true)
    {
        int n = uv.Length;
        var xs = new List<float>();
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector2 p in uv) { minY = Mathf.Min(minY, p.y * H); maxY = Mathf.Max(maxY, p.y * H); }
        for (int y = Mathf.Max(0, Mathf.FloorToInt(minY)); y <= Mathf.Min(H - 1, Mathf.CeilToInt(maxY)); y++)
        {
            float sy = y + 0.5f;
            xs.Clear();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = uv[i], b = uv[(i + 1) % n];
                float ay = a.y * H, by = b.y * H;
                if ((ay <= sy && by > sy) || (by <= sy && ay > sy))
                    xs.Add(Mathf.Lerp(a.x * W, b.x * W, (sy - ay) / (by - ay)));
            }
            xs.Sort();
            for (int i = 0; i + 1 < xs.Count; i += 2)
                for (int x = Mathf.Max(0, Mathf.CeilToInt(xs[i] - 0.5f)); x <= Mathf.Min(W - 1, Mathf.FloorToInt(xs[i + 1] - 0.5f)); x++)
                    m[y * W + x] = value;
        }
    }

    static void FillEllipse(bool[] m, float cu, float cv, float ru, float rv, bool value = true)
    {
        int x0 = Mathf.Max(0, (int)((cu - ru) * W)), x1 = Mathf.Min(W - 1, (int)((cu + ru) * W) + 1);
        int y0 = Mathf.Max(0, (int)((cv - rv) * H)), y1 = Mathf.Min(H - 1, (int)((cv + rv) * H) + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = ((x + 0.5f) / W - cu) / ru, dy = ((y + 0.5f) / H - cv) / rv;
                if (dx * dx + dy * dy <= 1f) m[y * W + x] = value;
            }
    }

    static void Line(bool[] m, Vector2 a, Vector2 b, float widthPx)
    {
        Vector2 pa = new Vector2(a.x * W, a.y * H), pb = new Vector2(b.x * W, b.y * H);
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(pa, pb)));
        float r = widthPx * 0.5f;
        for (int s = 0; s <= steps; s++)
        {
            Vector2 p = Vector2.Lerp(pa, pb, s / (float)steps);
            for (int y = Mathf.Max(0, (int)(p.y - r)); y <= Mathf.Min(H - 1, (int)(p.y + r)); y++)
                for (int x = Mathf.Max(0, (int)(p.x - r)); x <= Mathf.Min(W - 1, (int)(p.x + r)); x++)
                    m[y * W + x] = true;
        }
    }

    static void Terrain(bool[] m, float[] height)
    {
        for (int x = 0; x < W; x++)
        {
            int top = Mathf.Clamp((int)(height[x] * H), 0, H);
            for (int y = 0; y < top; y++) m[y * W + x] = true;
        }
    }

    static Vector2 V(float u, float v) => new Vector2(u, v);

    // A fogged silhouette from a mask: the water's own colour pulled towards dark rock by k, a light
    // edge on top (light comes from above), and flat darker patches for texture.
    Sprite Shade(bool[] m, float k, float rim, int seed, float lift = 0f)
    {
        Color32[] px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (!m[i]) { px[i] = new Color32(0, 0, 0, 0); continue; }
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                Color water = Water(u, v);
                Color col = Color.Lerp(water, Rock, k) + new Color(lift * 0.3f, lift * 0.8f, lift, 0f);
                bool e1 = y + 1 >= H || !m[i + W];
                bool e3 = !e1 && (y + 3 >= H || !m[i + 3 * W]);
                Color light = Color.Lerp(water, Top, 0.35f);
                if (e1) col = Color.Lerp(col, light, rim);
                else if (e3) col = Color.Lerp(col, light, rim * 0.4f);
                else if (VNoise(u * 40f, v * 30f, 20 + seed) > 0.62f) col *= 0.86f;
                col.a = 1f;
                px[i] = col;
            }
        return MakeSprite(px, W, H, new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeSprite(Color32[] px, int w, int h, Vector2 pivot, FilterMode filter = FilterMode.Point)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px); t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), pivot, H, 0, SpriteMeshType.FullRect);   // 360 px = 1 unit = the screen height
    }

    SpriteRenderer Add(string name, Sprite s, int order, float depth, Transform parent = null)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent != null ? parent : root, false);
        SpriteRenderer r = LitSprites.Apply(g.AddComponent<SpriteRenderer>());   // lit: reacts to 2D lights
        r.sprite = s; r.sortingLayerName = sortingLayer; r.sortingOrder = baseOrder + order * 2;   // steps of two leave room for a detail on top
        if (parent == null && depth > 0f) layers.Add(new Layer { t = g.transform, depth = depth });
        return r;
    }

    // Screen (u, v) to the root's own units: the screen is 1 unit tall and 16/9 wide, centred.
    static Vector3 L(float u, float v) => new Vector3((u - 0.5f) * Aspect, v - 0.5f, 0f);

    // ------------------------------------------------------------------ build
    void OnEnable()
    {
        cam = Camera.main;
        if (cam == null) { enabled = false; return; }
        CanisterMenu can = GetComponent<CanisterMenu>();
        if (can != null) { sortingLayer = can.sortingLayer; baseOrder = can.sortingOrder - 30; }   // everything behind the can
        if (can != null && can.aquarium) { debrisCount = 0; snowSpecks = 0; }
        if (can != null) lighten = can.backgroundLighten;   // the aquarium brings the game's own fish and trash
        MenuLook.Palette look = can != null ? can.Palette : null;
        Bands = look != null ? look.bands : CoralBands;
        if (look != null) lighten = 0f;   // those bands are already the final colours
        // Not a child of this object: CanisterMenu clears its own children when it is switched off.
        root = new GameObject("Abyssal Backdrop").transform;
        dot = MakeSprite(new[] { new Color32(255, 255, 255, 255) }, 1, 1, new Vector2(0.5f, 0.5f));
        bubbleSprite = MakeBubble();

        open = openWater;
        if (openWater)
        {
            BuildWater();
            if (pixelRays) BuildRays(1, 5, rayStrength * 1.2f, 0.2f);
            BuildDebris();
            BuildSpecks();
            BuildVignette();
            Follow();
            return;
        }
        BuildWater();
        if (pixelRays) BuildRays(1, 5, rayStrength, 0.2f);
        BuildFar();
        BuildSwimmers();
        BuildMid();
        if (pixelRays) BuildRays(6, 11, rayStrength * 0.55f, 0.5f);
        BuildNear();
        BuildSpecks();
        BuildVignette();
        Follow();
    }

    void OnDisable()
    {
        if (root != null) Destroy(root.gameObject);
        debris.Clear();
        layers.Clear(); rays.Clear(); strands.Clear(); twinkles.Clear(); swimmers.Clear(); specks.Clear(); caustics.Clear();
    }

    // Water: flat colour bands with ragged edges (pixel art), and the bright rippling surface along the top.
    void BuildWater()
    {
        Color32[] px = new Color32[W * H];
        Color surf = Top;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                float depth = open ? RadialDepth(u, v) : 1f - v;
                float band = Mathf.Floor(depth * 30f + (VNoise(u * 60f, v * 34f, 3) - 0.5f) * 1.1f) / 30f + 0.5f / 30f;
                Color c = Color.Lerp(Band(band), LightWater, lighten * (0.6f + 0.4f * (1f - depth)));   // lighter near the light
                if (!open && VNoise(u * 26f + v * 6f, v * 40f, 9) > 0.52f) c = Color.Lerp(c, surf, Smooth(0.90f, 1f, v) * 0.55f);
                c.a = 1f;
                px[y * W + x] = c;
            }
        SpriteRenderer r = Add("Water", MakeSprite(px, W, H, new Vector2(0.5f, 0.5f)), 0, 0f);
        r.transform.localScale = new Vector3(1.08f, 1.08f, 1f);   // a little spare, so parallax never shows an edge
    }

    // Sunbeams: slanted, wider with depth, fading out; each breathes at its own pace.
    void BuildRays(int order, int seed, float strength, float depth)
    {
        const int RW = 48, RH = 160;
        Color32[] px = new Color32[RW * RH];
        for (int y = 0; y < RH; y++)
            for (int x = 0; x < RW; x++)
            {
                float t = 1f - (y + 0.5f) / RH;                         // 0 at the surface
                float dx = Mathf.Abs((x + 0.5f) / RW - 0.5f) * 2f / (0.45f + 0.55f * t);
                float a = Mathf.Pow(Mathf.Clamp01(1f - dx), 1.3f) * Mathf.Pow(1f - t, 1.2f);
                a = Mathf.Round(a * 6f) / 6f;                             // flat steps
                px[y * RW + x] = new Color(1f, 1f, 1f, a);
            }
        Sprite beam = MakeSprite(px, RW, RH, new Vector2(0.5f, 1f));
        Transform group = Add("Rays", null, order, depth).transform;
        System.Random rng = new System.Random(seed);
        for (int i = 0; i < 9; i++)
        {
            float x0 = Mathf.Lerp(-0.05f, 1f, (float)rng.NextDouble());
            float wid = Mathf.Lerp(0.025f, 0.09f, (float)rng.NextDouble());
            float slant = 0.30f + Mathf.Lerp(-0.05f, 0.05f, (float)rng.NextDouble());
            float len = Mathf.Lerp(0.75f, 1.15f, (float)rng.NextDouble());
            SpriteRenderer r = Add("Ray", beam, order, 0f, group);
            if (open) { x0 = Mathf.Lerp(0.22f, 0.78f, i / 8f) + (x0 - 0.5f) * 0.05f; len *= 1.25f; slant = (x0 - 0.5f) * 0.9f; }   // fanning out from the light
            r.transform.localPosition = L(x0, 1.02f);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan(slant) * Mathf.Rad2Deg);
            r.transform.localScale = new Vector3(wid * 3.6f * Aspect / (RW / (float)H), len / (RH / (float)H), 1f);
            rays.Add(new Beam { r = r, baseA = strength * Mathf.Lerp(0.5f, 1f, (float)rng.NextDouble()),
                               phase = (float)rng.NextDouble() * 6.28f, speed = Mathf.Lerp(0.6f, 1.4f, (float)rng.NextDouble()), x = r.transform.localPosition.x });
        }
    }

    // Far: tall walls at the sides, a stone whale tail, an arch. Almost the colour of the water.
    void BuildFar()
    {
        bool[] m = new bool[W * H];
        float cx = 0.665f, by = 0.30f;
        FillPolygon(m, new[] { V(cx - .030f, by), V(cx - .012f, by + .20f), V(cx + .012f, by + .20f), V(cx + .034f, by) });
        FillPolygon(m, new[] { V(cx, by + .17f), V(cx - .030f, by + .26f), V(cx - .085f, by + .305f), V(cx - .100f, by + .285f), V(cx - .060f, by + .235f), V(cx - .012f, by + .20f) });
        FillPolygon(m, new[] { V(cx, by + .17f), V(cx + .030f, by + .26f), V(cx + .085f, by + .305f), V(cx + .100f, by + .285f), V(cx + .060f, by + .235f), V(cx + .012f, by + .20f) });
        FillPolygon(m, new[] { V(.80f, .28f), V(.805f, .52f), V(.83f, .60f), V(.89f, .63f), V(.94f, .60f), V(.96f, .50f), V(.965f, .28f) });
        FillEllipse(m, 0.8825f, 0.36f, 0.0475f, 0.14f, false);
        float[] h = new float[W];
        for (int x = 0; x < W; x++)
        {
            float u = (x + 0.5f) / W;
            h[x] = 0.27f + 0.09f * Fbm(u * 3f, 0.3f, 31) + 0.035f * VNoise(u * 14f, 0.7f, 34)
                 + 0.50f * Mathf.Pow(Smooth(0.13f, 0f, u), 1.4f) + 0.42f * Mathf.Pow(Smooth(0.90f, 1f, u), 1.2f);
        }
        Terrain(m, h);
        Add("Far", Shade(m, 0.20f, 0.35f, 1), 2, 0.25f).transform.localScale = new Vector3(1.06f, 1.06f, 1f);
    }

    // Middle: the wreck, a rock arch, floating boulders, the sea bed they stand on, and the far kelp forest.
    void BuildMid()
    {
        bool[] m = new bool[W * H];
        // sunken ship, lying tilted on a rise
        float sx = 0.765f, sy = 0.285f, tilt = -9f * Mathf.Deg2Rad, ca = Mathf.Cos(tilt), sa = Mathf.Sin(tilt);
        Vector2 R(float x, float y) => new Vector2(sx + (x * ca - y * sa), sy + (x * sa + y * ca) * Aspect);
        FillPolygon(m, new[] { R(-.115f, .030f), R(-.100f, 0f), R(-.060f, -.016f), R(.050f, -.016f), R(.090f, .004f), R(.120f, .044f), R(.085f, .040f), R(.070f, .030f), R(-.070f, .030f), R(-.085f, .038f) });
        FillPolygon(m, new[] { R(-.115f, .030f), R(-.085f, .038f), R(-.085f, .056f), R(-.110f, .050f) });   // stern castle
        float[,] masts = { { -.045f, .135f, 4f }, { .020f, .160f, -3f }, { .070f, .085f, -14f } };          // the last one is broken
        for (int i = 0; i < 3; i++)
        {
            float a = masts[i, 2] * Mathf.Deg2Rad;
            Line(m, R(masts[i, 0], .028f), R(masts[i, 0] + Mathf.Sin(a) * masts[i, 1], .028f + Mathf.Cos(a) * masts[i, 1]), 3f);
        }
        Line(m, R(-.075f, .105f), R(-.012f, .112f), 2f);    // yards
        Line(m, R(-.012f, .128f), R(.052f, .120f), 2f);
        Line(m, R(.120f, .044f), R(.165f, .070f), 2f);      // bowsprit
        foreach (float rx in new[] { -.04f, -.01f, .02f, .05f })   // gaps between the ribs
            FillPolygon(m, new[] { R(rx, .004f), R(rx + .014f, .004f), R(rx + .014f, .022f), R(rx, .022f) }, false);
        // rock arch
        FillPolygon(m, new[] { V(.395f, .16f), V(.40f, .46f), V(.43f, .55f), V(.50f, .585f), V(.555f, .56f), V(.575f, .47f), V(.58f, .16f) });
        FillEllipse(m, 0.489f, 0.235f, 0.059f, 0.215f, false);
        // floating boulders: flat on top, pointed underneath
        float[,] b = { { .625f, .665f, .030f, .034f }, { .675f, .78f, .014f, .016f }, { .935f, .66f, .022f, .028f }, { .05f, .70f, .020f, .024f } };
        for (int bi = 0; bi < 4; bi++)
        {
            Vector2[] pts = new Vector2[14];
            for (int k = 0; k < 14; k++)
            {
                float a = k / 14f * 6.2832f, rr = 0.72f + 0.5f * Hash(k, bi, 77), s = Mathf.Sin(a);
                pts[k] = V(b[bi, 0] + Mathf.Cos(a) * b[bi, 2] * rr, b[bi, 1] + s * b[bi, 3] * rr * (s > 0f ? 0.8f : 1.25f));
            }
            FillPolygon(m, pts);
        }
        hMid = new float[W];
        for (int x = 0; x < W; x++)
        {
            float u = (x + 0.5f) / W;
            hMid[x] = 0.175f + 0.07f * Fbm(u * 5f, 1.3f, 41) + 0.02f * VNoise(u * 22f, 0.2f, 44)
                    + 0.20f * Smooth(0.10f, 0f, u) + 0.26f * Smooth(0.93f, 1f, u)
                    + 0.085f * Mathf.Exp(-Mathf.Pow((u - 0.77f) / 0.10f, 2f));
        }
        Terrain(m, hMid);

        // far kelp forest, standing on this bed, drawn just behind it
        Transform kelp = Add("Kelp (far)", null, 4, 0.5f).transform;
        kelp.localScale = new Vector3(1.05f, 1.05f, 1f);
        System.Random rng = new System.Random(8);
        for (int i = 0; i < 30; i++)
        {
            float u = Pick(rng, 0.40f, 0.62f, 0.86f, 0.99f, 0f, 0.13f);
            AddStrand(kelp, 4, u, hMid[Mathf.Clamp((int)(u * W), 0, W - 1)] - 0.01f, Mathf.Lerp(0.18f, 0.42f, (float)rng.NextDouble()), 0.42f, 100 + i, 1.6f, rng);
        }
        Add("Middle", Shade(m, 0.50f, 0.42f, 2), 5, 0.5f).transform.localScale = new Vector3(1.05f, 1.05f, 1f);
    }

    static float Pick(System.Random rng, float a0, float a1, float b0, float b1, float c0, float c1)
    {
        int which = rng.Next(3);
        float t = (float)rng.NextDouble();
        return which == 0 ? Mathf.Lerp(a0, a1, t) : which == 1 ? Mathf.Lerp(b0, b1, t) : Mathf.Lerp(c0, c1, t);
    }

    // One kelp strand: a wavy ribbon with pointed blades, in its own sprite so it can sway from its foot.
    void AddStrand(Transform parent, int order, float u, float baseV, float height, float k, int seed, float width, System.Random sparkRng)
    {
        System.Random r = new System.Random(seed);
        float ph = (float)r.NextDouble() * 6.28f;
        int n = Mathf.Max(8, (int)(height * H));
        int every = 11 + r.Next(5);
        const int TW = 56, C = TW / 2;
        Color32[] px = new Color32[TW * n];
        Color stem = Hex(0x1f5a24), blade = Hex(0x4a9a32);   // the game's seaweed greens, fogged by the water
        var sparkSpots = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Mathf.Max(1, n - 1);
            float off = Mathf.Sin(t * 4f + ph) * 6f * t + Mathf.Sin(t * 9f + ph * 2f) * 2f * t;
            float wdt = Mathf.Max(0.6f, width * (1f - 0.6f * t));
            float v = baseV + (i + 0.5f) / H;
            void Span(float xa, float xb, bool leaf)
            {
                int x0 = Mathf.Max(0, Mathf.RoundToInt(C + xa)), x1 = Mathf.Min(TW - 1, Mathf.RoundToInt(C + xb));
                for (int x = x0; x <= x1; x++)
                {
                    Color c = Color.Lerp(Water(u + (x - C) / (float)W, v), leaf ? blade : stem, k);
                    c.a = 1f; px[i * TW + x] = c;
                }
            }
            Span(off - wdt, off + wdt, false);
            int j = i % every;
            if (i > 8 && j < 8 && t < 0.97f)
            {
                int side = (i / every) % 2 == 0 ? 1 : -1;
                float reach = (3f + 7f * (1f - t)) * (j / 7f), thick = 2.4f * (1f - j / 8f) + 0.5f;
                float c0 = off + side * (wdt + reach);
                Span(c0 - thick, c0 + thick, true);
                if (j == 4) sparkSpots.Add(new Vector2(c0, i));
            }
        }
        SpriteRenderer sr = Add("Strand", MakeSprite(px, TW, n, new Vector2(0.5f, 0f)), order, 0f, parent);
        sr.transform.localPosition = L(u, baseV);
        strands.Add(new Strand { t = sr.transform, phase = ph, amount = Mathf.Lerp(0.6f, 1.2f, (float)r.NextDouble()) });

        // gold and green specks that sparkle on the leaves (they ride on the strand as it sways)
        foreach (Vector2 s in sparkSpots)
        {
            if (sparkRng.NextDouble() > 0.22) continue;
            SpriteRenderer sp = Add("Sparkle", dot, order, 0f, sr.transform);
            sp.sortingOrder += 1;                                  // just over its own strand, still behind the next layer
            sp.transform.localPosition = new Vector3(s.x / H, s.y / H, 0f);
            bool gold = sparkRng.Next(2) == 0;
            twinkles.Add(new Twinkle { r = sp, c = gold ? new Color(1f, .86f, .35f) : new Color(.55f, 1f, .55f),
                                       phase = (float)sparkRng.NextDouble() * 6.28f, speed = Mathf.Lerp(0.5f, 1.9f, (float)sparkRng.NextDouble()) });
        }
    }

    // Near: the sea bed (Reef rock and sand) with boulders; tall kelp; caustics; the game's corals and seaweed.
    void BuildNear()
    {
        bool[] m = new bool[W * H];
        float[,] rocks = { { .42f, .05f, .05f }, { .73f, .07f, .06f }, { .02f, .09f, .12f }, { .985f, .06f, .10f } };
        for (int i = 0; i < 4; i++) FillEllipse(m, rocks[i, 0], 0.06f, rocks[i, 1], rocks[i, 2]);
        hNear = new float[W];
        for (int x = 0; x < W; x++)
        {
            float u = (x + 0.5f) / W;
            hNear[x] = 0.095f + 0.07f * Fbm(u * 6f, 2.2f, 51) + 0.012f * VNoise(u * 40f, 0.9f, 54);
        }
        Terrain(m, hNear);
        nearMask = m;

        Transform kelp = Add("Kelp (near)", null, 8, 1f).transform;
        kelp.localScale = new Vector3(1.04f, 1.04f, 1f);
        System.Random kr = new System.Random(9);
        for (int i = 0; i < 16; i++)
        {
            float u = Pick(kr, 0.88f, 1f, 0f, 0.10f, 0.44f, 0.58f);
            AddStrand(kelp, 8, u, hNear[Mathf.Clamp((int)(u * W), 0, W - 1)] - 0.01f, Mathf.Lerp(0.25f, 0.62f, (float)kr.NextDouble()), 0.80f, 200 + i, 2.6f, kr);
        }

        SpriteRenderer bed = Add("Near", ShadeReef(m), 10, 1f);
        bed.transform.localScale = new Vector3(1.04f, 1.04f, 1f);

        // caustics: three different webs of light on the lit tops of the bed, cross-fading
        for (int c = 0; c < 3; c++)
        {
            int seed = 71 + c * 10;
            Color32[] px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!m[i] || (y + 14 < H && m[i + 14 * W])) continue;                 // only the top band of the bed
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float n = VNoise(u * 46f + 3f * VNoise(u * 9f, v * 9f, seed + 5), v * 60f + 3f * VNoise(u * 9f + 4f, v * 9f, seed + 6), seed);
                    if (Mathf.Abs(n - 0.5f) < 0.05f) px[i] = new Color(.55f, .90f, 1f, 1f);
                }
            SpriteRenderer cr = Add("Caustics", MakeSprite(px, W, H, new Vector2(0.5f, 0.5f)), 11, 0f, bed.transform);
            caustics.Add(cr);
        }

        BuildGameDecor(bed.transform);
    }

    // The sea bed in the Reef's style: teal rock in flat tones, a sand lip on every top that hangs
    // over in little drips, a navy outline. Dimmed a little, because it is deep here.
    Sprite ShadeReef(bool[] m)
    {
        Color32[] px = new Color32[W * H];
        int[] run = new int[W];                                   // how far below the top of the rock we are, per column
        for (int y = H - 1; y >= 0; y--)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (!m[i]) { run[x] = 0; continue; }
                run[x]++;
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                bool edge = x == 0 || x == W - 1 || y == H - 1 || !m[i - 1] || !m[i + 1] || !m[i + W] || (y > 0 && !m[i - W]);
                int sand = 6 + (Hash(x / 4, 0, 81) > 0.85f ? 7 : Hash(x / 4, 0, 81) > 0.6f ? 4 : 0);   // blocky drips
                int r = run[x];
                Color c;
                if (r <= sand) c = edge && r == 1 ? SandEdge : r <= 2 ? SandLight : r == sand ? SandDark : (Hash(x, y, 82) > 0.93f ? SandDark : Sand);
                else if (edge) c = Outline;
                else if (r <= sand + 3) c = RockDark;                                          // the lip's shadow
                else if (r <= sand + 10) c = RockLight;
                else c = r > 46 ? RockDark : (VNoise(u * 34f, v * 26f, 83) > 0.6f ? RockLight : RockBody);
                c = Color.Lerp(c * 0.82f, Water(u, v), 0.16f);                                 // deep water takes some colour away
                c.a = 1f;
                px[i] = c;
            }
        return MakeSprite(px, W, H, new Vector2(0.5f, 0.5f));
    }

    // The game's own corals and seaweed (the sprites of the old menu aquarium, which is still in the
    // scene, switched off) standing on the bed, tinted slightly by the water.
    void BuildGameDecor(Transform bed)
    {
        var corals = new List<Sprite>(); var weeds = new List<Sprite>();
        foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.sprite == null) continue;
            string n = sr.sprite.name.ToLowerInvariant();
            if (n.StartsWith("shelter") && !corals.Contains(sr.sprite)) corals.Add(sr.sprite);
            else if (n.StartsWith("seaweed") && !weeds.Contains(sr.sprite)) weeds.Add(sr.sprite);
        }
        // (coral?, across the screen, height as a share of the screen)
        float[,] spots = { { 1, .46f, .15f }, { 0, .555f, .11f }, { 1, .70f, .17f }, { 0, .635f, .10f }, { 1, .905f, .14f },
                           { 0, .82f, .12f }, { 0, .395f, .10f }, { 1, .055f, .13f }, { 0, .975f, .11f }, { 0, .125f, .09f } };
        Color tint = new Color(0.74f, 0.88f, 0.96f, 1f);
        for (int i = 0; i < spots.GetLength(0); i++)
        {
            List<Sprite> pool = spots[i, 0] > 0.5f ? corals : weeds;
            if (pool.Count == 0) continue;
            Sprite sp = pool[i % pool.Count];
            float u = spots[i, 1], v = hNear[Mathf.Clamp((int)(u * W), 0, W - 1)] - 0.014f;
            float scale = spots[i, 2] / Mathf.Max(0.01f, sp.bounds.size.y);
            SpriteRenderer r = Add("Game Decor", sp, 10, 0f, bed);
            r.sortingOrder += 1;                                   // on the bed, under the caustics
            r.color = tint;
            r.flipX = i % 3 == 1;
            r.transform.localScale = new Vector3(scale, scale, 1f);
            r.transform.localPosition = L(u, v) + new Vector3(-sp.bounds.center.x * scale * (r.flipX ? -1f : 1f), -sp.bounds.min.y * scale, 0f);
        }
    }

    // Manta rays and schools of small fish, far enough away to be half lost in the water.
    void BuildSwimmers()
    {
        // manta: a kite with wing tips and a long tail (white; tinted by the water it swims through)
        const int MW = 64, MH = 24;
        Vector2[] poly = { V(-1f, .05f), V(-.35f, .30f), V(.25f, .22f), V(.55f, .06f), V(1.9f, 0f), V(.55f, -.04f), V(.25f, -.20f), V(-.35f, -.30f), V(-1f, -.10f), V(-.55f, 0f) };
        Color32[] mp = new Color32[MW * MH];
        for (int y = 0; y < MH; y++)
            for (int x = 0; x < MW; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / MW * 2.9f - 1f, ((y + 0.5f) / MH - 0.5f) * 0.6f);
                if (Inside(poly, p)) mp[y * MW + x] = new Color32(255, 255, 255, 255);
            }
        Sprite manta = MakeSprite(mp, MW, MH, new Vector2(1f / 2.9f, 0.5f));
        Color32[] fp = new Color32[6 * 3];
        foreach (int i in new[] { 2, 3, 6, 7, 8, 9, 10, 14, 15 }) fp[i] = new Color32(255, 255, 255, 255);
        Sprite fish = MakeSprite(fp, 6, 3, new Vector2(0.5f, 0.5f));

        System.Random rng = new System.Random(12);
        Transform group = Add("Swimmers", null, 3, 0.3f).transform;
        for (int i = 0; i < mantas; i++)
        {
            SpriteRenderer r = Add("Manta", manta, 3, 0f, group);
            float size = i == 0 ? 0.9f : 0.6f;
            r.transform.localScale = new Vector3(size, size, 1f);
            swimmers.Add(new Swimmer { t = r.transform, r = r, manta = true, speed = (i % 2 == 0 ? -1f : 1f) * Mathf.Lerp(0.018f, 0.03f, (float)rng.NextDouble()),
                                       y = i == 0 ? 0.80f : 0.70f, phase = (float)rng.NextDouble() * 6.28f, k = i == 0 ? 0.25f : 0.18f,
                                       off = new Vector2((float)rng.NextDouble(), 0f) });
        }
        for (int s = 0; s < schools; s++)
        {
            float dir = s % 2 == 0 ? 1f : -1f, speed = dir * Mathf.Lerp(0.02f, 0.04f, (float)rng.NextDouble());
            float y = Mathf.Lerp(0.45f, 0.68f, (float)rng.NextDouble()), start = (float)rng.NextDouble();
            float k = Mathf.Lerp(0.28f, 0.38f, (float)rng.NextDouble());
            int count = 14 + rng.Next(14);
            for (int i = 0; i < count; i++)
            {
                SpriteRenderer r = Add("Fish", fish, 3, 0f, group);
                swimmers.Add(new Swimmer { t = r.transform, r = r, speed = speed, y = y, k = k, phase = (float)rng.NextDouble() * 6.28f,
                                           off = new Vector2(start + Gauss(rng) * 0.035f, Gauss(rng) * 0.03f) });
            }
        }
    }

    static float Gauss(System.Random r) => ((float)(r.NextDouble() + r.NextDouble() + r.NextDouble()) - 1.5f) / 0.5f * 0.6f;

    static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
        return c;
    }

    // Junk adrift in the open water: each piece is a small two-tone silhouette that takes the colour of
    // the water it is in (far ones nearly vanish), drifts very slowly and tumbles.
    void BuildDebris()
    {
        Sprite[] kinds = { DebrisSprite(0), DebrisSprite(1), DebrisSprite(2), DebrisSprite(3), DebrisSprite(4), DebrisSprite(5) };
        System.Random rng = new System.Random(21);
        Transform group = Add("Debris", null, 3, 0.6f).transform;
        for (int i = 0; i < debrisCount; i++)
        {
            float near = (float)rng.NextDouble();                          // 0 far .. 1 near
            SpriteRenderer r = Add("Junk", kinds[rng.Next(kinds.Length)], 3, 0f, group);
            float size = Mathf.Lerp(0.7f, 2.4f, near * near);
            r.transform.localScale = new Vector3(size, size, 1f);
            Vector2 pos;
            do pos = new Vector2((float)rng.NextDouble() * 1.1f - 0.05f, (float)rng.NextDouble() * 1.1f - 0.05f);
            while (Mathf.Abs(pos.x - 0.5f) < 0.17f && Mathf.Abs(pos.y - 0.5f) < 0.30f && near > 0.5f);   // big pieces start clear of the can
            debris.Add(new Debris
            {
                t = r.transform, r = r, pos = pos, k = Mathf.Lerp(0.12f, 0.75f, near),
                vel = new Vector2(Mathf.Lerp(-0.006f, 0.006f, (float)rng.NextDouble()), Mathf.Lerp(-0.002f, 0.005f, (float)rng.NextDouble())) * (0.5f + near),
                spin = Mathf.Lerp(-9f, 9f, (float)rng.NextDouble()), angle = (float)rng.NextDouble() * 360f,
            });
        }
    }

    // 0 barrel, 1 bottle, 2 tin can, 3 plank, 4 tyre, 5 chunk. White with grey details, tinted by the water.
    static Sprite DebrisSprite(int kind)
    {
        int w = kind == 0 ? 14 : kind == 1 ? 8 : kind == 2 ? 10 : kind == 3 ? 26 : kind == 4 ? 16 : 11;
        int h = kind == 0 ? 20 : kind == 1 ? 20 : kind == 2 ? 12 : kind == 3 ? 5 : kind == 4 ? 16 : 9;
        Color32[] px = new Color32[w * h];
        Color32 full = new Color32(255, 255, 255, 255), dim = new Color32(190, 190, 190, 255);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool inside, detail = false;
                float cx = (x + 0.5f) / w - 0.5f, cy = (y + 0.5f) / h - 0.5f;
                switch (kind)
                {
                    case 0: inside = !((x == 0 || x == w - 1) && (y == 0 || y == h - 1)); detail = y == 3 || y == 9 || y == 10 || y == 16 || x >= w - 3; break;
                    case 1: inside = y < 13 ? true : y < 15 ? x >= 1 && x <= 6 : x >= 2 && x <= 5; detail = y == 19 || y == 18 || x >= 6; break;
                    case 2: inside = true; detail = y == 0 || y == h - 1 || y == h - 2 || x >= w - 3; break;
                    case 3: inside = !(x > 21 && y > 2 && (x + y) % 2 == 0); detail = y == 0 || x % 9 == 4; break;
                    case 4: { float d = Mathf.Sqrt(cx * cx + cy * cy) * 2f; inside = d <= 1f && d > 0.45f; detail = d > 0.8f && cx > 0f; break; }
                    default: inside = cx * cx * 3.2f + cy * cy * 3.6f < 0.8f + 0.5f * Hash(x / 2, y / 2, 91) - 0.3f; detail = cy < -0.1f; break;
                }
                if (inside) px[y * w + x] = detail ? dim : full;
            }
        return MakeSprite(px, w, h, new Vector2(0.5f, 0.5f));
    }

    // Drifting specks and bubbles rising from the bed.
    void BuildSpecks()
    {
        System.Random rng = new System.Random(2);
        Transform group = Add("Specks", null, 13, 0.9f).transform;
        for (int i = 0; i < snowSpecks; i++)
        {
            SpriteRenderer r = Add("Speck", dot, 13, 0f, group);
            r.transform.localPosition = L((float)rng.NextDouble(), (float)rng.NextDouble());
            specks.Add(new Speck { t = r.transform, r = r, a = Mathf.Lerp(0.15f, 0.5f, (float)rng.NextDouble()),
                                   v = new Vector2(Mathf.Lerp(-0.012f, 0.004f, (float)rng.NextDouble()), Mathf.Lerp(0.003f, 0.014f, (float)rng.NextDouble())) });
        }
        for (int i = 0; i < 14; i++)
        {
            SpriteRenderer r = Add("Bubble", bubbleSprite, 13, 0f, group);
            Speck s = new Speck { t = r.transform, r = r, bubble = true };
            ResetBubble(s, rng, true);
            specks.Add(s);
        }
    }

    static readonly float[] BubbleColumns = { 0.46f, 0.70f, 0.92f };
    System.Random bubbleRng = new System.Random(3);

    void ResetBubble(Speck s, System.Random rng, bool anywhere)
    {
        float u = BubbleColumns[rng.Next(BubbleColumns.Length)] + Mathf.Lerp(-0.012f, 0.012f, (float)rng.NextDouble());
        float v0 = hNear != null && !open ? hNear[Mathf.Clamp((int)(u * W), 0, W - 1)] : -0.05f;   // open water: from below the screen
        s.max = Mathf.Lerp(7f, 13f, (float)rng.NextDouble());
        s.life = anywhere ? (float)rng.NextDouble() * s.max : 0f;
        s.v = new Vector2(0f, Mathf.Lerp(0.05f, 0.09f, (float)rng.NextDouble()));
        s.a = Mathf.Lerp(0.5f, 0.9f, (float)rng.NextDouble());
        s.t.localPosition = L(u, v0 + s.v.y * s.life);
        float size = rng.Next(2) == 0 ? 1f : 0.6f;
        s.t.localScale = new Vector3(size, size, 1f);
    }

    static Sprite MakeBubble()
    {
        const int S = 7;
        Color32[] px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(3f, 3f));
                if (d <= 3.3f && d > 2.3f) px[y * S + x] = new Color32(200, 240, 255, 220);
                else if (d <= 2.3f) px[y * S + x] = new Color32(200, 240, 255, 40);
            }
        px[4 * S + 2] = new Color32(255, 255, 255, 255);
        return MakeSprite(px, S, S, new Vector2(0.5f, 0.5f));
    }

    void BuildVignette()
    {
        const int VW = 64, VH = 36;
        Color32[] px = new Color32[VW * VH];
        for (int y = 0; y < VH; y++)
            for (int x = 0; x < VW; x++)
            {
                float qx = (x + 0.5f) / VW - 0.5f, qy = (y + 0.5f) / VH - 0.5f;
                px[y * VW + x] = new Color(0f, 0.01f, 0.03f, Mathf.Clamp((qx * qx + qy * qy) * 1.5f, 0f, 0.6f) * (vignette / 0.6f));
            }
        Texture2D t = new Texture2D(VW, VH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px); t.Apply();
        Sprite s = Sprite.Create(t, new Rect(0, 0, VW, VH), new Vector2(0.5f, 0.5f), VH, 0, SpriteMeshType.FullRect);
        Add("Vignette", s, 14, 0f).transform.localScale = new Vector3(1.02f, 1.02f, 1f);
    }

    // ------------------------------------------------------------------ every frame
    void Follow()
    {
        Vector3 c = cam.transform.position;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        float s = Mathf.Max(h, w / Aspect);                 // always covers the screen, also on wide windows
        root.position = new Vector3(c.x, c.y, 0f);
        root.localScale = new Vector3(s, s, 1f);
    }

    void LateUpdate()
    {
        if (root == null || cam == null) return;
        Follow();
        float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;

        // parallax with the mouse: near things move more
        Vector2 mo = Vector2.zero;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouseParallax > 0f)
        {
            Vector2 mp = mouse.position.ReadValue();
            mo = new Vector2(Mathf.Clamp01(mp.x / Mathf.Max(1, Screen.width)) - 0.5f, Mathf.Clamp01(mp.y / Mathf.Max(1, Screen.height)) - 0.5f);
        }
        foreach (Layer l in layers)
        {
            if (!l.placed) { l.home = l.t.localPosition; l.placed = true; }
            Vector3 target = l.home + new Vector3(-mo.x * mouseParallax * l.depth * 2f, -mo.y * mouseParallax * l.depth, 0f);
            l.t.localPosition = Vector3.Lerp(l.t.localPosition, target, 1f - Mathf.Exp(-4f * dt));
        }

        foreach (Beam r in rays)
        {
            float a = r.baseA * (0.55f + 0.45f * Mathf.Sin(now * raySpeed * r.speed + r.phase));
            r.r.color = new Color(.80f, .97f, 1f, Mathf.Max(0f, a));
            Vector3 p = r.r.transform.localPosition;
            p.x = r.x + Mathf.Sin(now * 0.07f * r.speed + r.phase) * 0.03f;
            r.r.transform.localPosition = p;
        }

        foreach (Strand s in strands)
            s.t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.55f + s.phase) * kelpSway * s.amount
                                                         + Mathf.Sin(now * 0.23f + s.phase * 2f) * kelpSway * 0.4f);

        foreach (Twinkle t in twinkles)
        {
            Color c = t.c;
            c.a = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(now * t.speed * 2f + t.phase), 5f) * 0.9f + 0.1f;   // mostly dim, with short glints
            t.r.color = c;
        }

        for (int i = 0; i < caustics.Count; i++)
        {
            float a = Mathf.Max(0f, Mathf.Sin(now * 0.9f + i * 2.094f));
            caustics[i].color = new Color(1f, 1f, 1f, a * causticStrength);
            caustics[i].transform.localPosition = new Vector3(Mathf.Sin(now * 0.3f + i) * 2f / H, 0f, 0f);
        }

        foreach (Swimmer s in swimmers)
        {
            float span = 1.3f;                                                   // swims across and comes back round
            float u = Mathf.Repeat(s.off.x + now * s.speed + 0.15f, span) - 0.15f;
            if (s.speed < 0f) u = 1f - (Mathf.Repeat(s.off.x - now * s.speed + 0.15f, span) - 0.15f);
            float v = s.y + s.off.y + Mathf.Sin(now * 0.4f + s.phase) * (s.manta ? 0.02f : 0.006f);
            s.t.localPosition = L(u, v);
            float dir = s.speed >= 0f ? 1f : -1f;
            Vector3 sc = s.t.localScale;
            float size = Mathf.Abs(sc.x);
            s.t.localScale = s.manta ? new Vector3(-dir * size, size * 0.55f * (0.75f + 0.35f * Mathf.Sin(now * 1.6f + s.phase)), 1f)   // nose first, slow wing beats
                                     : new Vector3(dir * size, sc.y, 1f);
            Color c = Fogged(Mathf.Clamp01(u), Mathf.Clamp01(v), s.k);
            s.r.color = c;
        }

        foreach (Debris d in debris)
        {
            d.pos += d.vel * dt;
            if (d.pos.x < -0.12f) d.pos.x = 1.12f; else if (d.pos.x > 1.12f) d.pos.x = -0.12f;
            if (d.pos.y < -0.12f) d.pos.y = 1.12f; else if (d.pos.y > 1.12f) d.pos.y = -0.12f;
            d.angle += d.spin * dt;
            d.t.localPosition = L(d.pos.x, d.pos.y);
            d.t.localRotation = Quaternion.Euler(0f, 0f, d.angle);
            d.r.color = Fogged(Mathf.Clamp01(d.pos.x), Mathf.Clamp01(d.pos.y), d.k);
        }

        foreach (Speck s in specks)
        {
            Vector3 p = s.t.localPosition;
            if (s.bubble)
            {
                s.life += dt;
                p += new Vector3(Mathf.Sin(now * 2.2f + s.max) * 0.004f * dt * 4f, s.v.y * dt, 0f);
                float fade = Mathf.Clamp01(s.life / 0.6f) * Mathf.Clamp01((s.max - s.life) / 1.5f);
                s.r.color = new Color(1f, 1f, 1f, s.a * fade);
                if (s.life >= s.max || p.y > 0.5f) { ResetBubble(s, bubbleRng, false); continue; }
            }
            else
            {
                p += new Vector3(s.v.x * dt, s.v.y * dt, 0f);
                if (p.y > 0.52f) p.y = -0.52f;
                if (p.x < -Aspect * 0.52f) p.x = Aspect * 0.52f;
                if (p.x > Aspect * 0.52f) p.x = -Aspect * 0.52f;
                s.r.color = new Color(.85f, .97f, 1f, s.a * (0.6f + 0.4f * Mathf.Sin(now * 0.8f + p.x * 9f)));
            }
            s.t.localPosition = p;
        }
    }
}
