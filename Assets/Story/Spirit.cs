using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// The main character's soul in its true form: a small golden flame with two dark eyes. It is what turned the
// fish into a bird (NetFinale), what leaves the bird when it dies, and what the whale carries down.
// It glows in the dark: a soft halo, a faint four-pointed star, a few little + twinkles, and (where the scene is lit) a warm point light that
// really lights whatever is near it. Drawn unlit so the dark never dims it.
public class Spirit : MonoBehaviour
{
    static Sprite bodySprite, haloSprite, bubbleSprite;

    [Tooltip("0 = unseen, 1 = glowing, above 1 = blazing (the deeper it is, the brighter).")]
    public float glow = 1f;
    public bool bob = true;
    [Tooltip("Scales the whole spirit (it grows out of the bird).")]
    public float size = 1f;
    public Light2D pointLight;
    SpriteRenderer body, halo, star;
    Transform visual;
    readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
    readonly List<Vector3> sparkVel = new List<Vector3>();
    readonly List<float> sparkAge = new List<float>();
    float spawn, seed, flash;
    const int Sparks = 5;
    const float SparkLife = 1.4f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { bodySprite = faceSprite = haloSprite = starSprite = bubbleSprite = dotSprite = portraitSprite = null; plusSprites = null; }

    public static readonly Color Gold = new Color(1f, 0.8f, 0.3f, 1f);
    public const float OnWhale = 0.6f;     // its size beside the whale (whales are huge): the ending, the journey and the talk

    // ---- pictures (also used by UI code)
    // The soul is a plain glowing circle. Only once the main character has woken does it show what makes him him:
    // closed eyes and a plus-shaped mole (FaceSprite).
    public static Sprite BodySprite() => bodySprite != null ? bodySprite : bodySprite = Orb(false);
    public static Sprite FaceSprite() => faceSprite != null ? faceSprite : faceSprite = Orb(true);
    static Sprite faceSprite;

    static Sprite Orb(bool face)
    {
        // A small soft circle of pixels: no outline, the edge just thins out in steps.
        const int N = 11;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color core = new Color(1f, 0.86f, 0.42f, 1f), gold = new Color(1f, 0.62f, 0.16f, 1f);       // an orange-yellow ball: it stays defined against its own glow
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                Color px = Color.clear;
                if (d <= 5.4f)
                {
                    Color col = Color.Lerp(core, gold, Mathf.Clamp01(d / 5f));
                    col.a = d < 3.5f ? 1f : d < 4.5f ? 0.72f : 0.38f;
                    px = col;
                }
                tex.SetPixel(x, y, px);
            }
        if (face)
        {
            // closed eyes, just two dashes, and the plus-shaped mole low on the right cheek
            Color ink = new Color(0.36f, 0.2f, 0.08f, 1f), mole = new Color(0.8f, 0.34f, 0.14f, 1f);
            foreach (int ex in new[] { 2, 6 }) { tex.SetPixel(ex, 6, ink); tex.SetPixel(ex + 1, 6, ink); }
            tex.SetPixel(8, 3, mole); tex.SetPixel(7, 3, mole); tex.SetPixel(9, 3, mole); tex.SetPixel(8, 2, mole); tex.SetPixel(8, 4, mole);
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 24f);        // 0.46 units across
    }

    // The one place he is drawn solid, ringed in the ink blue: the little portrait under the "YOU" name plate.
    // The same face, every pixel fully opaque. 13 pixels with the ring.
    static Sprite portraitSprite;
    public static Sprite PortraitSprite()
    {
        if (portraitSprite != null) return portraitSprite;
        Texture2D face = FaceSprite().texture;
        const int N = 13;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        bool In(int x, int y) => x >= 0 && y >= 0 && x < 11 && y < 11 && face.GetPixel(x, y).a > 0f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int fx = x - 1, fy = y - 1;
                Color px = Color.clear;
                if (In(fx, fy)) { px = face.GetPixel(fx, fy); px.a = 1f; }
                else if (In(fx - 1, fy) || In(fx + 1, fy) || In(fx, fy - 1) || In(fx, fy + 1)) px = UIKit.Ink;
                tex.SetPixel(x, y, px);
            }
        tex.Apply();
        return portraitSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 24f);
    }

    // A small round speck, one unit across with a softened rim: for particles, which look like grit as squares.
    static Sprite dotSprite;
    public static Sprite DotSprite()
    {
        if (dotSprite != null) return dotSprite;
        const int N = 32;
        // with mipmaps: a speck only a few screen pixels wide stays round instead of coming out square
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (N * 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 2.5f)));
            }
        tex.Apply();
        return dotSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N);
    }

    // The little "+" twinkles round the spirit, in its own pixels: a dot, a small plus, a big plus. One twinkle plays
    // them up and back down (TwinkleFrame).
    static Sprite[] plusSprites;
    public static Sprite[] PlusSprites()
    {
        if (plusSprites != null && plusSprites[0] != null) return plusSprites;
        // all three in one picture, side by side: twinkles drawn together then can't take one another's texture
        Texture2D tex = new Texture2D(15, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int arm = 0; arm < 3; arm++)
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                {
                    int dx = Mathf.Abs(x - 2), dy = Mathf.Abs(y - 2);
                    bool on = (dx == 0 && dy <= arm) || (dy == 0 && dx <= arm);
                    tex.SetPixel(arm * 5 + x, y, new Color(1f, 1f, 1f, on ? (dx + dy == 2 ? 0.55f : 1f) : 0f));     // the tips are fainter
                }
        tex.Apply();
        plusSprites = new Sprite[3];
        for (int arm = 0; arm < 3; arm++)
            plusSprites[arm] = Sprite.Create(tex, new Rect(arm * 5, 0, 5, 5), new Vector2(0.5f, 0.5f), 24f, 0, SpriteMeshType.FullRect);
        return plusSprites;
    }

    // Which of them shows `k` (0..1) of the way through a twinkle: dot, small, big, small, dot.
    public static int TwinkleFrame(float k) => k < 0.15f || k > 0.85f ? 0 : k < 0.32f || k > 0.68f ? 1 : 2;

    // The big four-pointed star (+) over the round glow, its sides curving in, round a soft heart. 2 units across.
    static Sprite starSprite;
    public static Sprite StarSprite()
    {
        if (starSprite != null) return starSprite;
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = Mathf.Abs(x - c) / (N * 0.5f), dy = Mathf.Abs(y - c) / (N * 0.5f);
                float star = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);                     // 1 on the star's edge: far along the axes, close in between
                float arms = Mathf.Pow(Mathf.Clamp01(1f - star * star), 1.1f);
                float heart = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / 0.42f), 2f) * 0.75f;
                tex.SetPixel(x, y, new Color(1f, 0.88f, 0.5f, 1f - (1f - arms) * (1f - heart)));
            }
        tex.Apply();
        return starSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 64f);
    }

    // The big star is never still: its two pairs of arms lengthen and draw in by turns, it rocks a little, and
    // every few seconds it glints.
    public static void StarPose(float t, out Vector3 stretch, out Quaternion turn, out float shine)
    {
        float breathe = Mathf.Sin(t * 2.2f);
        float glint = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.9f + 1f)), 10f);
        stretch = new Vector3(1f + 0.18f * breathe + 0.3f * glint, 1f - 0.18f * breathe + 0.3f * glint, 1f);
        turn = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f) * 10f);
        shine = 0.9f + 0.12f * Mathf.Sin(t * 5.3f) + 0.6f * glint;
    }

    public static Sprite HaloSprite()
    {
        if (haloSprite != null) return haloSprite;
        // The glow is continuous (smooth), not stepped: bright in the middle, falling off softly.
        const int N = 64;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (N * 0.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.3f);
                tex.SetPixel(x, y, new Color(1f, 0.88f, 0.5f, a));
            }
        tex.Apply();
        return haloSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 32f);          // 2 units
    }

    // A small speech bubble with a tail at its lower left: white, outlined in the ink blue (the "!" bubble's look).
    public static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int W = 26, H = 19;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color ink = new Color(32f / 255f, 34f / 255f, 189f / 255f, 1f), fill = new Color(0.97f, 0.97f, 1f, 1f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) tex.SetPixel(x, y, Color.clear);
        int top = H - 1, bottom = 5;                                          // the body spans y 5..18, the tail hangs below
        for (int y = bottom; y <= top; y++)
            for (int x = 0; x < W; x++)
            {
                bool corner = (x == 0 || x == W - 1) && (y == bottom || y == top);
                bool corner2 = (x <= 1 || x >= W - 2) && (y == bottom || y == top) || ((x == 0 || x == W - 1) && (y == bottom + 1 || y == top - 1));
                if (corner2) continue;
                bool rim = x == 0 || x == W - 1 || y == bottom || y == top || (x == 1 && (y == bottom + 1 || y == top - 1)) || (x == W - 2 && (y == bottom + 1 || y == top - 1));
                tex.SetPixel(x, y, rim ? ink : fill);
            }
        // the tail: three steps down and to the left
        int[,] tail = { { 5, 4, 0 }, { 6, 4, 0 }, { 4, 3, 1 }, { 5, 3, 0 }, { 3, 2, 1 }, { 4, 2, 0 }, { 3, 1, 1 } };
        for (int i = 0; i < tail.GetLength(0); i++) tex.SetPixel(tail[i, 0], tail[i, 1], tail[i, 2] == 1 ? ink : fill);
        for (int x = 5; x <= 8; x++) tex.SetPixel(x, bottom, x == 5 || x == 8 ? ink : fill);     // the opening
        tex.Apply();
        return bubbleSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.15f, 0.2f), 6f);
    }

    // One material each for the glow, the ball, the twinkles and the star. Sharing one, they were drawn in one go with the
    // first one's picture: the ball came out as a blob of glow, and the twinkles as tiny copies of his face.
    static readonly Material[] unlit = new Material[4];
    static Material Unlit(int part)
    {
        if (unlit[part] != null) return unlit[part];
        Shader s = Shader.Find("Sprites/Default");
        if (s != null) unlit[part] = new Material(s);
        return unlit[part];
    }

    // ---- in the world
    public static Spirit Create(Vector3 position, string sortingLayer, int order, bool withLight)
    {
        Spirit s = new GameObject("Spirit").AddComponent<Spirit>();
        s.transform.position = position;
        s.Build(sortingLayer, order, withLight);
        return s;
    }

    void Build(string layer, int order, bool withLight)
    {
        seed = Random.value * 10f;
        visual = new GameObject("Spirit Visual").transform;
        visual.SetParent(transform, false);
        halo = new GameObject("Halo").AddComponent<SpriteRenderer>();
        halo.transform.SetParent(visual, false);
        halo.sprite = HaloSprite();
        star = new GameObject("Star").AddComponent<SpriteRenderer>();
        star.transform.SetParent(visual, false);
        star.sprite = StarSprite();
        body = new GameObject("Body").AddComponent<SpriteRenderer>();
        body.transform.SetParent(visual, false);
        body.sprite = BodySprite();
        // The glow also goes in a different sorting layer from the face, so it is always under it. `layer` is where the spirit belongs: the face takes the next one
        // up, or, if there is none, the glow takes the one below.
        string glowLayer = layer, faceLayer = layer;
        SortingLayer[] all = SortingLayer.layers;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].name != layer) continue;
            if (i + 1 < all.Length) faceLayer = all[i + 1].name;
            else if (i > 0) glowLayer = all[i - 1].name;
        }
        Material haloMat = Unlit(0), bodyMat = Unlit(1), sparkMat = Unlit(2), starMat = Unlit(3);
        if (haloMat != null) halo.sharedMaterial = haloMat;
        if (bodyMat != null) body.sharedMaterial = bodyMat;
        if (starMat != null) star.sharedMaterial = starMat;
        const int Lift = 4900;
        halo.sortingLayerName = glowLayer;
        halo.sortingOrder = order - 30;
        star.sortingLayerName = glowLayer;
        star.sortingOrder = order - 29;
        body.sortingLayerName = faceLayer;
        body.sortingOrder = order + Lift;
        for (int i = 0; i < Sparks; i++)
        {
            SpriteRenderer sp = new GameObject("Spark").AddComponent<SpriteRenderer>();
            sp.transform.SetParent(transform, false);
            sp.sprite = PlusSprites()[0];
            if (sparkMat != null) sp.sharedMaterial = sparkMat;
            sp.sortingLayerName = faceLayer;
            sp.sortingOrder = order + Lift + 1;
            sp.enabled = false;
            sparks.Add(sp); sparkVel.Add(Vector3.zero); sparkAge.Add(9f);
        }
        if (withLight)
        {
            pointLight = new GameObject("Spirit Light").AddComponent<Light2D>();
            pointLight.transform.SetParent(transform, false);
            pointLight.lightType = Light2D.LightType.Point;
            pointLight.color = new Color(1f, 0.8f, 0.4f, 1f);
            pointLight.pointLightInnerRadius = 0.4f;
            pointLight.pointLightOuterRadius = 7f;
            pointLight.falloffIntensity = 0.6f;
            pointLight.intensity = 0f;
            SetNormalMapDistance(pointLight, 0.9f);      // held a little in front of the picture, so a normal map is lit (the whale)
            int[] layers = new int[SortingLayer.layers.Length];
            for (int i = 0; i < layers.Length; i++) layers[i] = SortingLayer.layers[i].id;
            pointLight.targetSortingLayers = layers;
        }
    }

    // How far in front of the picture the light is held. It has no public setter, so it is set on the field
    // (0 would light only the edges of a normal-mapped sprite).
    static void SetNormalMapDistance(Light2D light, float distance)
    {
        foreach (string name in new[] { "m_PointLightDistance", "m_NormalMapDistance" })
        {
            System.Reflection.FieldInfo f = typeof(Light2D).GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) { f.SetValue(light, distance); return; }
        }
    }
    // The main character has woken: the circle shows his closed eyes and his plus-shaped mole, with a flash.
    public void Awaken(bool withFlash = true)
    {
        if (body == null) return;
        body.sprite = FaceSprite();
        flash = withFlash ? 1f : 0f;
    }

    // Late, so that one made in the middle of a frame (a coroutine) has taken its size and glow before it is first drawn;
    // from Update it showed for one frame huge and fully bright.
    void LateUpdate()
    {
        if (visual == null) return;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.4f);
        float t = Time.time + seed;
        float g = Mathf.Max(0f, glow);
        if (bob) visual.localPosition = new Vector3(Mathf.Sin(t * 0.9f) * 0.05f, Mathf.Sin(t * 1.6f) * 0.09f, 0f) * Mathf.Min(1f, size);
        float pulse = 0.92f + 0.08f * Mathf.Sin(t * 3.1f);
        float a = Mathf.Clamp01(g * 1.4f);
        body.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g * 2f));
        halo.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f * g + flash * 0.4f));       // a soft glow, never strong enough to swallow the ball
        halo.transform.localScale = Vector3.one * (0.5f + 0.25f * Mathf.Min(g, 1.6f) + flash * 0.5f) * size;
        StarPose(t, out Vector3 stretch, out Quaternion turn, out float shine);
        star.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.32f * g * shine + flash * 0.4f));     // faint: it shines out past the round glow
        star.transform.localScale = stretch * ((0.7f + 0.3f * Mathf.Min(g, 1.6f) + flash * 0.5f) * size);
        star.transform.localRotation = turn;
        body.transform.localScale = Vector3.one * 0.85f * size;
        if (pointLight != null)
        {
            pointLight.intensity = 1.3f * g * pulse;
            pointLight.pointLightOuterRadius = 1.9f + 2.0f * Mathf.Min(g, 1.6f);      // it lights only the part of the whale near it
        }
        // faint "+" twinkles round it, each opening and closing as it drifts up
        spawn = Mathf.Min(2f, spawn + Time.deltaTime * 3f * a);
        float dt = Time.deltaTime;
        for (int i = 0; i < sparks.Count; i++)
        {
            SpriteRenderer sp = sparks[i];
            if (sparkAge[i] < SparkLife)
            {
                sparkAge[i] += dt;
                sp.transform.position += sparkVel[i] * dt;
                float k = Mathf.Clamp01(sparkAge[i] / SparkLife);
                sp.sprite = PlusSprites()[TwinkleFrame(k)];
                sp.color = new Color(1f, 0.86f, 0.48f, 0.55f * Mathf.Sin(k * Mathf.PI) * a);
                sp.transform.localScale = Vector3.one * 0.55f * Mathf.Max(0.8f, size);          // smaller pixels than the face's (never under a screen pixel or two)
                if (k >= 1f) sp.enabled = false;
            }
            else if (spawn >= 1f)
            {
                spawn -= 1f;
                sparkAge[i] = 0f;
                sp.enabled = true;
                sp.color = Color.clear;
                float angle = Random.value * Mathf.PI * 2f, reach = Random.Range(0.3f, 0.75f) * size;     // clear of the face
                sp.transform.position = transform.position + new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach, 0f);
                sparkVel[i] = new Vector3(Random.Range(-0.05f, 0.05f), Random.Range(0.05f, 0.18f), 0f);
            }
        }
    }

    void OnDestroy()
    {
        if (pointLight != null) Destroy(pointLight.gameObject);
    }
}
