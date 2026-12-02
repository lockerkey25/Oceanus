using UnityEngine;
using UnityEngine.UI;

// Oceanus's bar, top centre: how much trash is still caught in her hair. A sister of the player's tide
// gauge (TideGauge): a long, slim glass tube with a blue outline, here full of blue water, with no
// portrait and a starfish at each end. It empties like any health bar, towards the left.
//   - It drops in and fills from the left when the fight starts.
//   - The water's surface ripples, bubbles drift along, and a slow pulse runs to the right-hand starfish.
//   - A piece freed: the bar jolts and flashes, drops fly off the surface and a pale wash drains after
//     the water. Near the end the pulse quickens.
//   - The tab under it carries her name and which phase this is (the glass stays clear, so the last
//     drop can be seen).
// Drawn pixel by pixel. Enabled = false shows the old "KNOTS 3/12" count instead.
public class BossBar : MonoBehaviour
{
    public static bool Enabled = true;

    // How high a knot may sit (world units) at this distance from the middle, so the bar and its tab
    // don't cover it. `otherwise`: the usual limit.
    public static float KnotCeiling(float x, float otherwise)
    {
        float k = OceanusStage.WorldScale;            // the numbers are for the original view (half-height 5)
        x = Mathf.Abs(x) / k;
        return x < 2.6f ? Mathf.Min(otherwise, 3.45f * k) : x < 5.75f ? Mathf.Min(otherwise, 3.8f * k) : otherwise;
    }

    const int W = 280, H = 16;                    // art pixels; 4 screen pixels each, like the tide gauge
    const float Scale = 4f;
    const float X0 = 10f, X1 = W - 10f, Cy = 8f, R = 6.5f;
    const float From = X0 + 4f, To = X1 - 3f;     // where the water runs

    public System.Func<float> amount;             // 0..1 left

    Texture2D texture, glowTexture;
    Color32[] px;
    RawImage view, glow;
    RectTransform body, tab;
    bool atBottom;                      // along the bottom of the screen (the player's bar is at the top left)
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

    public static BossBar Create(Transform canvas, System.Func<float> amount, string name, int phase, int phases, bool atBottom = false)
    {
        RectTransform r = UIKit.Rect("Boss Bar", canvas);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, atBottom ? 0f : 1f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(W * Scale, H * Scale);
        r.anchoredPosition = new Vector2(0f, atBottom ? 8f + H * Scale * 0.5f : -(8f + H * Scale * 0.5f));
        BossBar bar = r.gameObject.AddComponent<BossBar>();
        bar.atBottom = atBottom;
        bar.amount = amount;
        bar.Build(name + " - PHASE " + phase + " / " + phases);
        return bar;
    }

    void Build(string tabWords)
    {
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        body = (RectTransform)transform;

        glowTexture = new Texture2D(192, 20, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var soft = new Color32[192 * 20];
        for (int y = 0; y < 20; y++)
            for (int x = 0; x < 192; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, 12f, 180f);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, 10f)) / 10f;
                soft[y * 192 + x] = new Color32(255, 255, 255, (byte)(255f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, d)))));
            }
        glowTexture.SetPixels32(soft);
        glowTexture.Apply();
        glow = Layer("Glow", glowTexture);
        Fill(glow.rectTransform, new Vector2(30f, 22f));

        texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        view = Layer("Tube", texture);
        Fill(view.rectTransform, Vector2.zero);

        Image face = UIKit.Box("Phase", transform, new Vector2(440f, 34f), Vector2.zero, UIKit.Navy, 4f, out Image border);
        tab = border.rectTransform;
        tab.anchorMin = tab.anchorMax = new Vector2(0.5f, atBottom ? 1f : 0f);       // hangs below a top bar, stands on a bottom one
        tab.pivot = new Vector2(0.5f, atBottom ? 0f : 1f);
        tab.anchoredPosition = new Vector2(0f, atBottom ? -6f : 6f);
        Text words = UIKit.Text("Words", face.rectTransform, tabWords, 18, new Color(0.75f, 0.92f, 1f));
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
            // Fills from the left.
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
        float rest = atBottom ? 8f + H * Scale * 0.5f : -(8f + H * Scale * 0.5f);
        body.anchoredPosition = new Vector2(Mathf.Sin(now * 57f) * 14f * hurt * hurt, Mathf.LerpUnclamped(atBottom ? -100f : 100f, rest, landed));
        float throb = Mathf.Exp(-sinceBeat * 8f) * (low ? 0.035f : 0.015f);
        body.localScale = new Vector3(1f + throb * 0.5f + 0.04f * hurt * hurt, 1f + throb * 2f + 0.3f * hurt * hurt, 1f);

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

    // Drops fly from the stretch of water that was just lost.
    void Burst(float from, float to)
    {
        for (int i = 0; i < 18; i++)
        {
            Spark p = sparks[nextSpark];
            nextSpark = (nextSpark + 1) % sparks.Length;
            p.at = new Vector2(Mathf.Lerp(From, To, Mathf.Lerp(to, from, Random.value)) - W * 0.5f, Random.Range(-4f, 4f));
            p.velocity = new Vector2(Random.Range(-8f, 26f), Random.Range(4f, 30f));
            p.size = Random.Range(1f, 2.2f);
            p.life = Random.Range(0.45f, 0.8f);
            p.color = i % 3 == 0 ? Color.white : new Color(0.55f, 0.85f, 1f);
            p.age = 0f;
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
        float surge = sinceBeat * 1.9f;                        // how far along the last pulse has run
        float reach = Mathf.Lerp(From, To, surge);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float cx = Mathf.Clamp(fx, X0 + R, X1 - R);
                float d = R - Mathf.Sqrt((fx - cx) * (fx - cx) + (fy - Cy) * (fy - Cy));
                if (d < 0f) continue;
                if (d < 1.4f) { Set(x, y, hurt > 0.5f ? (Color32)Color.white : Ink); continue; }
                if (d < 2.3f) { Set(x, y, fy < Cy ? Rim : RimDark); continue; }

                float v = Mathf.Clamp01((fy - (Cy - R + 2.3f)) / ((R - 2.3f) * 2f));          // 0 top .. 1 bottom
                Color32 empty = v < 0.35f ? Deeper : Deep;
                // The water, with a surface that leans and ripples.
                float wave = Mathf.Sin(y * 0.9f - now * 5.5f) * (0.8f + hurt * 2.4f);
                float edge = Mathf.Lerp(From, To, shown) + (shown > 0.995f ? 4f : wave);
                if (shown > 0.001f && fx < edge)
                {
                    Color water = Color.Lerp(Top, Bottom, v);
                    if (fx >= edge - 1.4f) water = Color.Lerp(water, Color.white, 0.6f);                    // the surface
                    else if (Mathf.Repeat(fx + now * 6f, 17f) < 3f && v > 0.55f) water = Color.Lerp(water, Color.white, 0.12f);
                    if (surge <= 1f) water = Color.Lerp(water, Color.white, Mathf.Clamp01(1f - Mathf.Abs(fx - reach) / 8f) * 0.45f * (1f - surge * 0.5f));
                    if (hurt > 0f) water = Color.Lerp(water, Color.white, hurt * 0.55f);
                    Set(x, y, water);
                }
                else if (pale > shown && fx < Mathf.Lerp(From, To, pale) + wave * 0.5f) Set(x, y, Color.Lerp(empty, new Color(0.92f, 0.96f, 1f), 0.9f));
                else Set(x, y, empty);
            }

        // Bubbles drifting along in the water.
        for (int i = 0; i < 9; i++)
        {
            float u = Mathf.Repeat(i * 0.117f + now * (0.012f + 0.003f * i), 1f);
            float bx = Mathf.Lerp(From + 2f, To, u);
            if (bx > Mathf.Lerp(From, To, shown) - 3f) continue;
            int by = (int)(Cy + 3f - Mathf.Repeat(i * 2.3f + now * (2f + i % 3), 6f));
            for (int k = 0; k < 7; k++)                                     // a tiny wave (a squiggle) instead of a speck, still faint
                Blend((int)bx + k, by + Mathf.RoundToInt(Mathf.Sin((k + now * 3f + i) * 1.1f) * 1.2f), new Color(1f, 1f, 1f, 0.3f));
        }
        // Light on the glass.
        for (int x = (int)(X0 + R); x < (int)(X1 - R); x++)
            Blend(x, (int)(Cy - R + 2.6f + Mathf.Sin(x * 0.16f + now * 1.4f) * 1.1f), new Color(1f, 1f, 1f, 0.32f));      // a wavy line of light, not dashes

        // A starfish holding each end; the right-hand one is bumped as the pulse arrives.
        float bob = Mathf.Sin(now * 1.7f) * 0.6f;
        float bump = shown > 0.02f ? Mathf.Clamp01(1f - Mathf.Abs(surge - 1.08f) / 0.2f) : 0f;
        for (int side = 0; side < 2; side++)
        {
            float push = side == 1 ? bump : 0f;
            int sx = 3 - Mathf.RoundToInt(push * 1.5f), sy = (int)Cy - 5 + Mathf.RoundToInt(bob - push * 2f);
            for (int y = 0; y < Starfish.Length; y++)
                for (int x = 0; x < Starfish[y].Length; x++)
                {
                    char c = Starfish[y][x];
                    if (c == '.') continue;
                    Color32 colour = c == '#' ? Ink : c == 'o' ? new Color32(255, 158, 92, 255) : new Color32(255, 214, 140, 255);
                    Set(side == 0 ? sx + x : W - 1 - (sx + x), sy + y, colour);
                }
        }
    }
}
