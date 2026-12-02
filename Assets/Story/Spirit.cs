using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// The main character's soul in its true form: a small golden flame with two dark eyes. It is what turned the
// fish into a bird (NetFinale), what leaves the bird when it dies, and what the whale carries down.
// It glows in the dark: a soft halo, sparks drifting up, and (where the scene is lit) a warm point light that
// really lights whatever is near it. Drawn unlit so the dark never dims it.
public class Spirit : MonoBehaviour
{
    static Sprite bodySprite, haloSprite, bubbleSprite;

    [Tooltip("0 = unseen, 1 = glowing, above 1 = blazing (the deeper it is, the brighter).")]
    public float glow = 1f;
    public bool bob = true;
    [Tooltip("A dark blue edge round the body, for bright daylight where the pale gold would vanish. 0 = none.")]
    public float rim = 0f;
    [Tooltip("Scales the whole spirit (it grows out of the bird).")]
    public float size = 1f;
    public Light2D pointLight;
    SpriteRenderer body, halo, rimR;
    Transform visual;
    readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
    readonly List<Vector3> sparkVel = new List<Vector3>();
    readonly List<float> sparkAge = new List<float>();
    float spawn, seed, flash;
    const int Sparks = 14;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { bodySprite = faceSprite = haloSprite = bubbleSprite = null; }

    public static readonly Color Gold = new Color(1f, 0.8f, 0.3f, 1f);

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
        Color core = new Color(1f, 0.97f, 0.76f, 1f), gold = new Color(1f, 0.82f, 0.4f, 1f);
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

    static Material unlit;
    static Material Unlit()
    {
        if (unlit != null) return unlit;
        Shader s = Shader.Find("Sprites/Default");
        if (s != null) unlit = new Material(s);
        return unlit;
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
        body = new GameObject("Body").AddComponent<SpriteRenderer>();
        body.transform.SetParent(visual, false);
        body.sprite = BodySprite();
        rimR = new GameObject("Rim").AddComponent<SpriteRenderer>();
        rimR.transform.SetParent(visual, false);
        rimR.sprite = BodySprite();
        Material m = Unlit();
        foreach (SpriteRenderer r in new[] { halo, body, rimR })
        {
            if (m != null) r.sharedMaterial = m;
            r.sortingLayerName = layer;
        }
        halo.sortingOrder = order - 30;   // (lower than it looks: right behind the body it somehow drew over it)
        body.sortingOrder = order;
        rimR.sortingOrder = order - 1;
        Sprite dot = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        for (int i = 0; i < Sparks; i++)
        {
            SpriteRenderer sp = new GameObject("Spark").AddComponent<SpriteRenderer>();
            sp.transform.SetParent(transform, false);
            sp.sprite = dot;
            if (m != null) sp.sharedMaterial = m;
            sp.sortingLayerName = layer;
            sp.sortingOrder = order + 1;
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
            int[] layers = new int[SortingLayer.layers.Length];
            for (int i = 0; i < layers.Length; i++) layers[i] = SortingLayer.layers[i].id;
            pointLight.targetSortingLayers = layers;
        }
    }

    // The main character has woken: the circle shows his closed eyes and his plus-shaped mole, with a flash.
    public void Awaken()
    {
        if (body == null) return;
        body.sprite = FaceSprite();
        flash = 1f;
    }

    void Update()
    {
        if (visual == null) return;
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.4f);
        float t = Time.time + seed;
        float g = Mathf.Max(0f, glow);
        if (bob) visual.localPosition = new Vector3(Mathf.Sin(t * 0.9f) * 0.05f, Mathf.Sin(t * 1.6f) * 0.09f, 0f);
        float pulse = 0.92f + 0.08f * Mathf.Sin(t * 3.1f);
        float a = Mathf.Clamp01(g * 1.4f);
        body.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g * 2f));
        halo.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.2f * g + flash * 0.4f));
        halo.transform.localScale = Vector3.one * (0.75f + 0.5f * Mathf.Min(g, 1.6f) + flash * 0.6f) * size;
        body.transform.localScale = Vector3.one * 0.85f * size;
        rimR.sprite = body.sprite;
        rimR.transform.localScale = Vector3.one * 1.3f * 0.85f * size;
        rimR.color = new Color(0.1f, 0.14f, 0.6f, Mathf.Clamp01(rim) * Mathf.Clamp01(g * 2f));
        if (pointLight != null)
        {
            pointLight.intensity = 1.3f * g * pulse;
            pointLight.pointLightOuterRadius = 2.2f + 2.4f * Mathf.Min(g, 1.6f);      // it lights only the part of the whale near it
        }
        // sparks drift up off it
        spawn += Time.deltaTime * 7f * a;
        float dt = Time.deltaTime;
        for (int i = 0; i < sparks.Count; i++)
        {
            SpriteRenderer sp = sparks[i];
            if (sparkAge[i] < 1.1f)
            {
                sparkAge[i] += dt;
                sp.transform.position += sparkVel[i] * dt;
                float k = sparkAge[i] / 1.1f;
                sp.color = new Color(1f, 0.85f, 0.4f, (1f - k) * a);
                if (k >= 1f) sp.enabled = false;
            }
            else if (spawn >= 1f)
            {
                spawn -= 1f;
                sparkAge[i] = 0f;
                sp.enabled = true;
                sp.transform.position = transform.position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.5f, 0.4f), 0f);
                float size = 0.042f;     // one spirit pixel
                sp.transform.localScale = new Vector3(size, size, 1f);
                sparkVel[i] = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(0.25f, 0.6f), 0f);
            }
        }
    }

    void OnDestroy()
    {
        if (pointLight != null) Destroy(pointLight.gameObject);
    }
}
