using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

// The opening, in the shot of Oceanus's eyes: the canister's shadow sinks into view from above and down past her face,
// tipped over like the one in the main menu, trailing bubbles. When her eyes open, their light catches its edges.
// (Deep under water: no surface, no splash.)
// Drawn in code over the video's picture (so it keeps the picture's size and fades with it), from the shape of
// Resources/Goal/canister.png. Places are in the video's own pixels (1280 x 720, from the top left).
public class CanisterShadow : MonoBehaviour
{
    const float W = 1280f, H = 720f;
    const float Hidden = -135f;      // its centre, still wholly behind the top bar
    const float EyesOpen = 2.5f;     // seconds after it starts down
    const int ArtTall = 80;          // the canister's art pixels, top to bottom

    static readonly Color Light = new Color(0.62f, 0.82f, 1f, 1f);

    class Bit
    {
        public RectTransform rt;
        public RawImage image;
        public Vector2 at, velocity;
        public float age, life, size, alpha, phase;
    }

    VideoPlayer video;
    RawImage picture;
    CanvasGroup group;
    float startAt, tall, tilt, dark;

    RawImage can, canLight, glow;
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Texture2D> made = new List<Texture2D>();
    Texture2D bubble;
    float canWide;                   // width over height of the canister's shape
    float clock = -1f;               // seconds since it started down (below 0: not yet)
    float trail;

    // startAt: the video's time when it starts down. height: of the picture's height. lean: degrees, top to the left.
    public static void Create(RawImage picture, VideoPlayer video, float startAt, float height, float lean, float shadow)
    {
        if (picture == null || video == null || startAt <= 0f) return;
        RectTransform root = UIKit.Rect("Canister Shadow", picture.transform);
        UIKit.Stretch(root);
        CanisterShadow s = root.gameObject.AddComponent<CanisterShadow>();
        s.picture = picture;
        s.video = video;
        s.startAt = startAt;
        s.tall = height * H;
        s.tilt = lean;
        s.dark = shadow;
        s.Build(root);
    }

    void Build(RectTransform root)
    {
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        Texture2D shape = null, lit = null;
        Texture2D source = Resources.Load<Texture2D>("Goal/canister");
        if (source != null) CanisterArt(source, out shape, out lit);
        if (shape == null) { enabled = false; return; }

        Texture2D soft = Make(64, 64, FilterMode.Bilinear, (x, y) =>
        {
            float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
            float a = Mathf.Clamp01(1f - r);
            return new Color(1f, 1f, 1f, a * a);
        });
        bubble = Make(8, 8, FilterMode.Point, (x, y) =>
        {
            float r = new Vector2(x - 3.5f, y - 3.5f).magnitude;
            if (x == 2 && y == 5) return Color.white;                       // the glint
            if (r > 4f) return Color.clear;
            return new Color(1f, 1f, 1f, r > 2.6f ? 0.9f : 0.18f);
        });

        glow = Layer("Glow", soft);
        can = Layer("Shadow", shape);
        canLight = Layer("Eye Light", lit);
    }

    // The shadow (darker where the canister has its ribs) and the light her eyes lay on it (its edges and ribs).
    void CanisterArt(Texture2D source, out Texture2D shape, out Texture2D lit)
    {
        shape = lit = null;
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture was = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        Texture2D copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
        RenderTexture.active = was;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = copy.GetPixels32();
        int sw = copy.width, sh = copy.height;
        Destroy(copy);

        int x0 = sw, x1 = -1, y0 = sh, y1 = -1;
        for (int y = 0; y < sh; y++)
            for (int x = 0; x < sw; x++)
                if (px[y * sw + x].a > 127)
                {
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                }
        if (x1 < x0) return;

        float bw = x1 - x0 + 1, bh = y1 - y0 + 1;
        int h = ArtTall, w = Mathf.Max(4, Mathf.RoundToInt(ArtTall * bw / bh));
        canWide = bw / bh;
        bool[] inside = new bool[w * h], rib = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int solid = 0, blue = 0;
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++)
                    {
                        int sx = x0 + Mathf.Min((int)bw - 1, (int)((x + (i + 0.5f) / 3f) / w * bw));
                        int sy = y0 + Mathf.Min((int)bh - 1, (int)((y + (j + 0.5f) / 3f) / h * bh));
                        Color32 c = px[sy * sw + sx];
                        if (c.a <= 127) continue;
                        solid++;
                        if (c.b > 120 && c.b > c.r * 1.5f) blue++;
                    }
                inside[y * w + x] = solid >= 5;
                rib[y * w + x] = blue >= 3;
            }

        bool In(int x, int y) => x >= 0 && x < w && y >= 0 && y < h && inside[y * w + x];
        shape = Make(w, h, FilterMode.Point, (x, y) =>
            In(x, y) ? new Color(0.004f, 0.012f, 0.045f, rib[y * w + x] ? 1f : 0.78f) : Color.clear);
        lit = Make(w, h, FilterMode.Point, (x, y) =>
        {
            if (!In(x, y)) return Color.clear;
            int side = 0;                                                   // art pixels in from the nearer side
            while (side < 6 && In(x - side - 1, y) && In(x + side + 1, y)) side++;
            float a = side < 2 ? 0.95f : side < 4 ? 0.5f : side < 6 ? 0.22f : 0.06f;
            if (!In(x, y + 1) || !In(x, y + 2)) a = Mathf.Max(a, 0.75f);    // the top edge
            if (rib[y * w + x]) a = Mathf.Max(a, 0.38f);
            return new Color(1f, 1f, 1f, a * Mathf.Lerp(0.65f, 1f, y / (float)h));
        });
    }

    Texture2D Make(int w, int h, FilterMode filter, System.Func<int, int, Color> paint)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
        Color[] c = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) c[y * w + x] = paint(x, y);
        t.SetPixels(c);
        t.Apply();
        made.Add(t);
        return t;
    }

    RawImage Layer(string name, Texture2D texture)
    {
        RectTransform r = UIKit.Rect(name, transform);
        RawImage image = r.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        image.color = Color.clear;
        return image;
    }

    // Centre and size in video pixels.
    void Place(RectTransform r, Vector2 at, Vector2 size)
    {
        float unit = ((RectTransform)transform).rect.width / W;
        r.anchorMin = r.anchorMax = new Vector2(at.x / W, 1f - at.y / H);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = size * unit;
    }

    void Update()
    {
        if (picture != null) group.alpha = picture.color.r * picture.color.a;     // it sinks into black with the picture

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (clock < 0f)
        {
            if (video == null || video.time < startAt) return;
            clock = 0f;
        }
        else clock += dt;

        // heavy and slow: it comes down into view and the water holds it back
        float y = Hidden + 600f * (1f - Mathf.Exp(-clock / 2.1f)) + 14f * clock;
        Vector2 at = new Vector2(W * 0.5f + 20f * Mathf.Sin(clock * 0.7f), y);
        float lean = tilt + 6f * Mathf.Sin(clock * 0.9f);
        Vector2 size = new Vector2(tall * canWide, tall);

        Place(can.rectTransform, at, size);
        Place(canLight.rectTransform, at, size);
        can.rectTransform.localRotation = canLight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, lean);
        can.color = new Color(1f, 1f, 1f, dark);

        float eyes = Mathf.SmoothStep(0f, 1f, (clock - EyesOpen) / 0.8f);
        float breath = 1f + 0.07f * Mathf.Sin(clock * 3.1f);
        canLight.color = Tint(Light, Mathf.Lerp(0.11f, 0.8f * breath, eyes));      // (a faint edge before, from the water)
        Place(glow.rectTransform, at, Vector2.one * tall * 1.7f);
        glow.color = Tint(Light, 0.1f * eyes * breath);

        trail -= dt;
        if (trail <= 0f)
        {
            trail = Random.Range(0.07f, 0.15f) * (1f + clock * 0.2f);              // fewer as the trapped air runs out
            Vector2 up = new Vector2(-Mathf.Sin(lean * Mathf.Deg2Rad), -Mathf.Cos(lean * Mathf.Deg2Rad));
            Vector2 top = at + up * tall * 0.46f + new Vector2(-up.y, up.x) * Random.Range(-0.5f, 0.5f) * size.x;
            Add(top, new Vector2(Random.Range(-18f, 18f), Random.Range(-60f, -15f)),
                Random.Range(1.2f, 2.4f), Random.Range(7f, 20f), 0.5f);
        }
        MoveBubbles(dt, eyes);
    }

    static Color Tint(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

    void Add(Vector2 at, Vector2 velocity, float life, float size, float alpha)
    {
        RawImage image = Layer("Bubble", bubble);
        bits.Add(new Bit { rt = image.rectTransform, image = image, at = at, velocity = velocity, life = life,
                           size = size, alpha = alpha, phase = Random.value * 6.3f });
    }

    void MoveBubbles(float dt, float eyes)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.age += dt;
            if (b.age >= b.life)
            {
                Destroy(b.rt.gameObject);
                bits.RemoveAt(i);
                continue;
            }
            b.velocity *= Mathf.Exp(-2.6f * dt);                 // water drag
            b.velocity.y -= 110f * dt;                           // air rises
            b.at += (b.velocity + new Vector2(Mathf.Sin(b.age * 7f + b.phase) * 14f, 0f)) * dt;
            float k = b.age / b.life;
            Place(b.rt, b.at, Vector2.one * b.size);
            b.image.color = Tint(Light, b.alpha * (1f - k * k) * Mathf.Lerp(0.75f, 1f, eyes));
        }
    }

    void OnDestroy()
    {
        foreach (Texture2D t in made)
            if (t != null) Destroy(t);
        made.Clear();
    }
}
