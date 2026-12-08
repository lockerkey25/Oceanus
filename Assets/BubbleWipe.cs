using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A screen-covering field of big pixel bubbles used as a scene transition.
//   Cover  : bubbles swell across the screen from left to right until it is all blue.
//   Reveal : the bubbles pop from left to right and show what is behind them.
// It lives across scene loads (DontDestroyOnLoad), so the chase can cover the screen,
// load the Reef, and the Reef can reveal it again with no black gap in between.
public class BubbleWipe : MonoBehaviour
{
    // ---- look (change these to restyle) ----
    public static Color fillColor = new Color(0.2f, 0.52f, 0.86f, 1f);
    public static Color backdropColor = new Color(0.2f, 0.52f, 0.86f, 1f);
    public static Color rimColor = new Color(0.82f, 0.94f, 1f, 1f);
    const int Columns = 13;
    const int Rows = 8;
    const float RefW = 1920f;
    const float RefH = 1080f;

    private static BubbleWipe instance;
    private Image backdrop;
    private RectTransform frame, barTop, barBottom;
    private float barHeight;
    private RectTransform[] bubbles;
    private float[] delays;       // 0..1, when each bubble starts (left to right)
    private float[] sizes;
    private float progress;       // 0 = clear, 1 = covered

    public static BubbleWipe Get()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("Bubble Wipe");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BubbleWipe>();
        instance.Build();
        return instance;
    }

    public static bool Exists => instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { instance = null; cachedSprite = null; }  // domain reload is off; the old object died with the scene

    void Build()
    {
        Canvas canvas = UIKit.NewCanvas("Canvas", 900, transform);
        canvas.pixelPerfect = false;
        // The bubbles live in a frame that is clipped to the area between the cinematic bars,
        // so they never spill onto the black borders.
        frame = UIKit.Rect("Frame", canvas.transform);
        frame.gameObject.AddComponent<RectMask2D>();
        UIKit.Stretch(frame);
        barTop = MakeBar("Bar Top", canvas.transform, true);
        barBottom = MakeBar("Bar Bottom", canvas.transform, false);
        backdrop = UIKit.Image("Backdrop", frame, backdropColor);
        UIKit.Stretch(backdrop.rectTransform);
        backdrop.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, 0f);

        Sprite sprite = MakeBubbleSprite();
        System.Random rng = new System.Random(7);   // same layout every time
        bubbles = new RectTransform[Columns * Rows];
        delays = new float[bubbles.Length];
        sizes = new float[bubbles.Length];
        float cellW = (RefW + 240f) / (Columns - 1);
        float cellH = (RefH + 240f) / (Rows - 1);
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                int i = r * Columns + c;
                float x = -120f + c * cellW + ((float)rng.NextDouble() - 0.5f) * cellW * 0.6f;
                float y = -120f + r * cellH + ((float)rng.NextDouble() - 0.5f) * cellH * 0.6f;
                float size = 300f + (float)rng.NextDouble() * 200f;   // diameter in reference pixels
                Image img = UIKit.Image("Bubble", frame, Color.white);
                img.sprite = sprite;
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);   // laid out around the centre
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(x - RefW * 0.5f, y - RefH * 0.5f);
                rt.localScale = Vector3.zero;
                bubbles[i] = rt;
                sizes[i] = size;
                // Left to right, with a little randomness so it feels like foam, not a curtain.
                delays[i] = Mathf.Clamp01(((x + 120f) / (RefW + 240f)) * 0.72f + (float)rng.NextDouble() * 0.18f);
            }
        }
        Apply(0f);
    }

    RectTransform MakeBar(string name, Transform parent, bool top)
    {
        Image bar = UIKit.Image(name, parent, Color.black);
        RectTransform r = bar.rectTransform;
        float y = top ? 1f : 0f;
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.anchoredPosition = Vector2.zero;
        return r;
    }

    // Black cinematic bars (reference pixels, 1080 tall). The bubbles stay between them.
    // Set this to the bar height already on screen so the wipe lines up with it.
    public void SetBars(float height)
    {
        barHeight = Mathf.Max(0f, height);
        ApplyBars(barHeight);
    }

    void ApplyBars(float h)
    {
        barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, h);
        frame.offsetMin = new Vector2(0f, h);
        frame.offsetMax = new Vector2(0f, -h);
    }

    // Pixel-art bubble: filled disc, light rim and a couple of shine pixels.
    static Sprite cachedSprite;
    public static Sprite MakeBubbleSprite()
    {
        if (cachedSprite == null) cachedSprite = BuildBubbleSprite();
        return cachedSprite;
    }

    static Sprite BuildBubbleSprite()
    {
        const int n = 40;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color clear = new Color(0, 0, 0, 0);
        float c = (n - 1) * 0.5f;
        float radius = n * 0.5f - 0.5f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                Color col = clear;
                if (d <= radius)
                    col = d > radius - 2.2f ? rimColor : fillColor;
                tex.SetPixel(x, y, col);
            }
        }
        // Shine, upper left.
        for (int k = 0; k < 7; k++) tex.SetPixel(9 + k, 29, rimColor);
        for (int k = 0; k < 5; k++) tex.SetPixel(8, 25 + k, rimColor);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // 0 = every bubble gone, 1 = all full size. Each bubble starts at its own delay (left to
    // right). Playing this backwards for the reveal makes each bubble swell a touch and
    // then pop, because the swell-in overshoots.
    void Apply(float p)
    {
        progress = p;
        const float span = 0.28f;   // how much of the timeline one bubble's animation takes
        for (int i = 0; i < bubbles.Length; i++)
        {
            float local = Mathf.Clamp01((p - delays[i] * (1f - span)) / span);
            bubbles[i].localScale = Vector3.one * EaseOutBack(local);
        }
        // The flat blue behind fills the gaps between bubbles near the end.
        float a = Mathf.Clamp01((p - 0.55f) / 0.4f);
        backdrop.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, a);
    }

    static float EaseOutBack(float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        const float c1 = 1.9f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    // Instantly fully covered (used when a scene starts under the wipe).
    public void SetCovered()
    {
        Apply(1f);
        for (int i = 0; i < bubbles.Length; i++) bubbles[i].localScale = Vector3.one;
        backdrop.color = backdropColor;
    }

    // One frame of wipe time. Capped, so the long frame right after a scene loads can't jump past the bubbles.
    static float Step() => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    public IEnumerator Cover(float seconds)
    {
        AudioManager.Sfx("splash_in", 0.9f, 0.05f);
        float nextPop = 0f;
        for (float t = 0f; t < seconds; t += Step())
        {
            float p = t / seconds;
            Apply(p);
            if (t >= nextPop) { AudioManager.Sfx("ui_hover", 0.3f, 0.3f, 0.03f); nextPop = t + 0.07f; }
            yield return null;
        }
        SetCovered();
    }

    // keepBars: leave the bars up when the bubbles are gone (the caller draws its own bars).
    // Otherwise they slide away together with the bubbles.
    public IEnumerator Reveal(float seconds, bool keepBars = false)
    {
        AudioManager.Sfx("splash_out", 0.8f, 0.05f);
        float nextPop = 0f;
        for (float t = 0f; t < seconds; t += Step())
        {
            Apply(1f - t / seconds);
            if (!keepBars) ApplyBars(barHeight * (1f - Mathf.SmoothStep(0f, 1f, t / seconds)));
            if (t >= nextPop) { AudioManager.Sfx("ui_select", 0.22f, 0.35f, 0.03f); nextPop = t + 0.06f; }
            yield return null;
        }
        Apply(0f);
        Destroy(gameObject);
        instance = null;
    }
}
