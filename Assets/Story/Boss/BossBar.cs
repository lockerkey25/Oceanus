using UnityEngine;
using UnityEngine.UI;

// Oceanus's bar, top centre: how much trash is still caught in her hair. A sister of the player's tide
// gauge (TideGauge): a glass tube with a blue outline, here full of blue water, with no portrait, the same
// on both sides, and notched once per piece of trash.
//   - It drops in and fills from the middle outwards when the fight starts.
//   - Water ripples at both ends, bubbles drift out, and a slow pulse runs from the middle to the
//     starfish at either end.
//   - A piece freed: the bar jolts and flashes, drops fly off both ends and a pale wash drains after
//     the water. Near the end the pulse quickens.
//   - Her name sits in the glass; the tab under it says which phase this is.
// Drawn pixel by pixel. Enabled = false shows the old "KNOTS 3/12" count instead.
public class BossBar : MonoBehaviour
{
    public static bool Enabled = true;
    // Half the width it covers, in world units, with room for a knot: knots under it are kept lower.
    public const float HalfWidthWorld = 4.2f;

    const int W = 200, H = 26;                    // art pixels; 4 screen pixels each, like the tide gauge
    const float Scale = 4f;
    const float X0 = 10f, X1 = W - 10f, Cy = 13f, R = 10f;

    public System.Func<float> amount;             // 0..1 left
    int pieces = 12;

    Texture2D texture, glowTexture;
    Color32[] px;
    RawImage view, glow;
    RectTransform body, tab;
    CanvasGroup group;
    float shown, pale, paleWait, hurt, last, beat, sinceBeat = 10f, intro = -1f, gone;

    class Spark { public RawImage image; public Vector2 at, velocity; public float age = 10f, life = 1f, size; public Color color; }
    readonly Spark[] sparks = new Spark[32];
    int nextSpark;

    static readonly Color32 Ink = new Color32(32, 34, 189, 255);
    static readonly Color32 Rim = new Color32(150, 228, 232, 255);
    static readonly Color32 RimDark = new Color32(84, 150, 200, 255);
    static readonly Color32 Deep = new Color32(16, 18, 66, 255);
    static readonly Color32 Deeper = new Color32(24, 28, 92, 255);
    static readonly Color Top = new Color(0.62f, 0.92f, 1f), Bottom = new Color(0.14f, 0.34f, 0.92f);

    public static BossBar Create(Transform canvas, System.Func<float> amount, int pieces, string name, int phase, int phases)
    {
        RectTransform r = UIKit.Rect("Boss Bar", canvas);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(W * Scale, H * Scale);
        r.anchoredPosition = new Vector2(0f, -(8f + H * Scale * 0.5f));
        BossBar bar = r.gameObject.AddComponent<BossBar>();
        bar.amount = amount;
        bar.pieces = Mathf.Max(1, pieces);
        bar.Build(name, "PHASE " + phase + " / " + phases);
        return bar;
    }

    void Build(string name, string phaseWords)
    {
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        body = (RectTransform)transform;

        glowTexture = new Texture2D(96, 24, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var soft = new Color32[96 * 24];
        for (int y = 0; y < 24; y++)
            for (int x = 0; x < 96; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, 14f, 82f);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, 12f)) / 12f;
                soft[y * 96 + x] = new Color32(255, 255, 255, (byte)(255f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, d)))));
            }
        glowTexture.SetPixels32(soft);
        glowTexture.Apply();
        glow = Layer("Glow", glowTexture);
        Fill(glow.rectTransform, new Vector2(46f, 30f));

        texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        view = Layer("Tube", texture);
        Fill(view.rectTransform, Vector2.zero);

        Text title = UIKit.Text("Name", transform, name, 28, Color.white);
        UIKit.Stretch(title.rectTransform);
        Edge(title, 3f);

        Image face = UIKit.Box("Phase", transform, new Vector2(230f, 38f), Vector2.zero, UIKit.Navy, 4f, out Image border);
        tab = border.rectTransform;
        tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0f);
        tab.pivot = new Vector2(0.5f, 1f);
        tab.anchoredPosition = new Vector2(0f, 8f);
        Text words = UIKit.Text("Words", face.rectTransform, phaseWords, 18, new Color(0.7f, 0.9f, 1f));
        UIKit.Stretch(words.rectTransform);

        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i] = new Spark { image = Layer("Spark", Texture2D.whiteTexture) };
            sparks[i].image.enabled = false;
        }
    }

    // It comes in (the fight has begun).
    public void Appear()
    {
        if (intro < 0f) intro = 0f;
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

    static void Fill(RectTransform r, Vector2 spill)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = -spill; r.offsetMax = spill;
    }

    static void Edge(Text t, float width)
    {
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(width, -width);
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
        if (glowTexture != null) Destroy(glowTexture);
    }

    void LateUpdate()
    {
        if (amount == null || intro < 0f) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), now = Time.unscaledTime;
        float f = Mathf.Clamp01(amount());
        intro += dt;
        bool filling = intro < 1.5f;
        if (filling)
        {
            // Fills from the middle outwards.
            shown = pale = f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1.35f, intro));
            last = f;
        }
        else
        {
            if (f < last - 0.001f) { hurt = 1f; paleWait = 0.55f; Burst(last, f); sinceBeat = 0f; beat = 0f; }
            last = f;
            shown = f < shown ? f : Mathf.MoveTowards(shown, f, 0.9f * dt);
            paleWait -= dt;
            if (pale < shown) pale = shown;
            else if (paleWait <= 0f) pale = Mathf.MoveTowards(pale, shown, 0.3f * dt);
        }
        hurt = Mathf.MoveTowards(hurt, 0f, 2.2f * dt);
        bool low = f > 0f && f <= 0.26f;
        sinceBeat += dt;
        beat += dt * (low ? 1.7f : 0.7f);
        if (beat >= 1f) { beat -= 1f; sinceBeat = 0f; }

        // Gone once the last piece is out and has been seen to go.
        if (f <= 0f && !filling) gone += dt;
        float drop = Mathf.Clamp01(intro / 0.45f);
        group.alpha = Mathf.Clamp01(drop * 1.4f) * (1f - Mathf.Clamp01((gone - 1.2f) / 0.8f));

        Draw(now, low);
        texture.SetPixels32(px);
        texture.Apply();

        // Drops in with a little overshoot; jolts when hit.
        float back = drop - 1f;
        float landed = 1f + back * back * (2.7f * back + 1.7f);
        float rest = -(8f + H * Scale * 0.5f);
        body.anchoredPosition = new Vector2(Mathf.Sin(now * 57f) * 12f * hurt * hurt, Mathf.LerpUnclamped(110f, rest, landed));
        float throb = Mathf.Exp(-sinceBeat * 8f) * (low ? 0.035f : 0.015f);
        body.localScale = new Vector3(1f + throb + 0.07f * hurt * hurt, 1f + throb * 1.6f + 0.18f * hurt * hurt, 1f);

        Color halo = new Color(0.45f, 0.78f, 1f, (low ? 0.34f : 0.18f) + Mathf.Exp(-sinceBeat * 4f) * (low ? 0.45f : 0.22f));
        if (hurt > 0.05f) halo = Color.Lerp(halo, new Color(1f, 1f, 1f, 0.9f), hurt);
        glow.color = halo;
        tab.localScale = Vector3.one * (1f + Mathf.Exp(-sinceBeat * 7f) * 0.04f);

        foreach (Spark p in sparks)
        {
            if (p.age >= p.life) { p.image.enabled = false; continue; }
            p.age += dt;
            p.velocity.y -= 80f * dt;
            p.at += p.velocity * dt;
            Color c = p.color; c.a *= Mathf.Clamp01((p.life - p.age) / (p.life * 0.4f));
            p.image.enabled = true;
            p.image.color = c;
            RectTransform r = p.image.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = p.at * Scale;
            r.sizeDelta = Vector2.one * p.size * Scale;
        }
    }

    // Drops fly from both ends of the water, mirrored.
    void Burst(float from, float to)
    {
        float half = (X1 - X0) * 0.5f - 4f;
        for (int i = 0; i < 12; i++)
        {
            float dx = half * Mathf.Lerp(to, from, Random.value), y = Random.Range(-6f, 6f);
            var velocity = new Vector2(Random.Range(-6f, 28f), Random.Range(4f, 32f));
            float size = Random.Range(1f, 2.3f), life = Random.Range(0.45f, 0.8f);
            Color c = i % 3 == 0 ? Color.white : new Color(0.55f, 0.85f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Spark p = sparks[nextSpark];
                nextSpark = (nextSpark + 1) % sparks.Length;
                p.at = new Vector2(side * dx, y);
                p.velocity = new Vector2(side * velocity.x, velocity.y);
                p.size = size; p.life = life; p.color = c; p.age = 0f;
            }
        }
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

    static readonly string[] Starfish =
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

    void Draw(float now, bool low)
    {
        System.Array.Clear(px, 0, px.Length);
        const float mid = W * 0.5f;
        float half = (X1 - X0) * 0.5f - 4f;                    // the water's reach either side of the middle
        float surge = sinceBeat * 1.9f;                        // how far out the last pulse has run
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float cx = Mathf.Clamp(fx, X0 + R, X1 - R);
                float d = R - Mathf.Sqrt((fx - cx) * (fx - cx) + (fy - Cy) * (fy - Cy));
                if (d < 0f) continue;
                if (d < 1.5f) { Set(x, y, hurt > 0.5f ? (Color32)Color.white : Ink); continue; }
                if (d < 2.4f) { Set(x, y, fy < Cy ? Rim : RimDark); continue; }

                float dx = Mathf.Abs(fx - mid);                // everything inside is measured from the middle
                float v = Mathf.Clamp01((fy - (Cy - R + 2.4f)) / ((R - 2.4f) * 2f));          // 0 top .. 1 bottom
                Color32 empty = v < 0.35f ? Deeper : Deep;
                float wave = Mathf.Sin(y * 0.75f - now * 5.5f) * (0.7f + hurt * 2.4f);
                float edge = half * shown + (shown > 0.995f ? 4f : wave);
                if (shown > 0.001f && dx < edge)
                {
                    Color water = Color.Lerp(Top, Bottom, v);
                    if (dx >= edge - 1.4f) water = Color.Lerp(water, Color.white, 0.6f);                    // the surface
                    else if (Mathf.Repeat(dx - now * 6f, 17f) < 3f && v > 0.55f) water = Color.Lerp(water, Color.white, 0.12f);
                    if (surge <= 1f) water = Color.Lerp(water, Color.white, Mathf.Clamp01(1f - Mathf.Abs(dx - surge * half) / 7f) * 0.45f * (1f - surge * 0.5f));
                    if (hurt > 0f) water = Color.Lerp(water, Color.white, hurt * 0.55f);
                    Set(x, y, water);
                }
                else if (pale > shown && dx < half * pale + wave * 0.5f) Set(x, y, Color.Lerp(empty, new Color(0.92f, 0.96f, 1f), 0.9f));
                else Set(x, y, empty);

                // A notch at the top and bottom of the glass for each piece of trash.
                int notch = Mathf.RoundToInt(dx / half * pieces);
                if (notch > 0 && notch < pieces && Mathf.Abs(dx - notch * half / pieces) < 0.5f && (v < 0.2f || v > 0.8f))
                    Blend(x, y, new Color(0.1f, 0.12f, 0.6f, 0.8f));
            }

        // Bubbles drifting out from the middle, in pairs.
        float depth = (R - 3f) * 2f;
        for (int i = 0; i < 6; i++)
        {
            float u = Mathf.Repeat(i * 0.173f + now * (0.03f + 0.008f * i), 1f);
            float dist = u * (half - 3f);
            if (dist > half * shown - 3f) continue;
            int by = (int)(Cy + depth * 0.5f - Mathf.Repeat(i * 3.7f + now * (3f + i % 3), depth));
            Blend((int)(mid + dist), by, new Color(1f, 1f, 1f, 0.7f));
            Blend(W - 1 - (int)(mid + dist), by, new Color(1f, 1f, 1f, 0.7f));
        }
        // Light on the glass.
        for (int x = (int)(X0 + R); x < W - (int)(X0 + R); x++)
            Blend(x, (int)(Cy - R + 3.4f), new Color(1f, 1f, 1f, Mathf.Abs(x + 0.5f - mid) % 23f < 19f ? 0.4f : 0.12f));

        // A starfish holding each end, bumped as the pulse arrives.
        float bump = Mathf.Clamp01(1f - Mathf.Abs(surge - 1.1f) / 0.22f);
        int sx = 3 - Mathf.RoundToInt(bump * 1.5f), sy = (int)Cy - 4 + Mathf.RoundToInt(Mathf.Sin(now * 1.7f) * 0.6f - bump * 2f);
        for (int y = 0; y < Starfish.Length; y++)
            for (int x = 0; x < Starfish[y].Length; x++)
            {
                char c = Starfish[y][x];
                if (c == '.') continue;
                Color32 colour = c == '#' ? Ink : c == 'o' ? new Color32(255, 158, 92, 255) : new Color32(255, 214, 140, 255);
                Set(sx + x, sy + y, colour);
                Set(W - 1 - (sx + x), sy + y, colour);
            }
    }
}
