using UnityEngine;
using UnityEngine.UI;

// The health bar, redrawn as a tide gauge: a porthole with a beating heart, joined to a glass tube of
// red water. The water's surface sloshes, bubbles rise through it, a hit leaves a pale wash that drains
// after it, healing flashes green, and low health makes the heart race and the glass flash. A starfish
// holds the far end. With a shield (the Oceanus fight) a second, thin blue tube runs underneath.
// Drawn pixel by pixel into a small texture. HPBar adds it to itself; Enabled = false shows the old bar.
public class TideGauge : MonoBehaviour
{
    public static bool Enabled = true;

    const int W = 104, H = 34;

    public System.Func<float> health;              // 0..1
    public System.Func<float> shield;              // 0..1, or null for none

    Texture2D texture;
    Color32[] px;
    RawImage view;
    float shown = -1f, pale, paleWait, healed, hurt, slosh, shieldShown;
    float beat;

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
        texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[W * H];
        view = gameObject.AddComponent<RawImage>();
        view.raycastTarget = false;
        view.texture = texture;
    }

    void OnDestroy()
    {
        if (texture != null) Destroy(texture);
    }

    void LateUpdate()
    {
        if (health == null) return;
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        float f = Mathf.Clamp01(health());
        if (shown < 0f) { shown = pale = f; }
        if (f < shown - 0.001f) { hurt = 1f; paleWait = 0.45f; slosh = 1f; }
        else if (f > shown + 0.001f) { healed = 1f; slosh = Mathf.Max(slosh, 0.7f); }
        shown = f < shown ? f : Mathf.MoveTowards(shown, f, 0.9f * dt);        // falls at once, rises smoothly
        paleWait -= dt;
        if (pale < shown) pale = shown;
        else if (paleWait <= 0f) pale = Mathf.MoveTowards(pale, shown, 0.55f * dt);
        hurt = Mathf.MoveTowards(hurt, 0f, 2.6f * dt);
        healed = Mathf.MoveTowards(healed, 0f, 2f * dt);
        slosh = Mathf.MoveTowards(slosh, 0f, 0.9f * dt);
        if (shield != null) shieldShown = Mathf.MoveTowards(shieldShown, Mathf.Clamp01(shield()), 1.8f * dt);
        bool low = f < 0.3f && f > 0f;
        beat += dt * (low ? 2.6f : 1.1f);
        Draw(now, low);
        texture.SetPixels32(px);
        texture.Apply();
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

    // How far a point is inside a capsule lying flat from x0 to x1 (negative = outside).
    static float Inside(float x, float y, float x0, float x1, float cy, float r)
    {
        float cx = Mathf.Clamp(x, x0 + r, x1 - r);
        return r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
    }

    void Tube(float x0, float x1, float cy, float r, float level, float paleLevel, Color top, Color bottom, float now, bool flash, float stir)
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

    void Draw(float now, bool low)
    {
        System.Array.Clear(px, 0, px.Length);
        bool two = shield != null;
        float cy = two ? 13.5f : 17f;
        Tube(24f, 98f, cy, two ? 8f : 8.5f, shown, pale, new Color(1f, 0.52f, 0.62f), new Color(0.74f, 0.16f, 0.42f), now, low, slosh);
        if (two) Tube(24f, 86f, 25.5f, 5f, shieldShown, shieldShown, new Color(0.7f, 0.94f, 1f), new Color(0.24f, 0.56f, 0.96f), now, false, 0f);

        // The porthole.
        const float px0 = 17f, py0 = 17f;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < 36; x++)
            {
                float dx = x + 0.5f - px0, dy = y + 0.5f - py0, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 16.4f) continue;
                if (d > 14.6f) Set(x, y, Ink);
                else if (d > 11.8f) Set(x, y, dy + dx * 0.4f < 0f ? Rim : RimDark);
                else if (d > 10.6f) Set(x, y, Ink);
                else Set(x, y, dy < -2f ? Deeper : Deep);
            }
        foreach (Vector2Int bolt in new[] { new Vector2Int(17, 4), new Vector2Int(17, 30), new Vector2Int(4, 17), new Vector2Int(30, 17) })
        {
            Set(bolt.x, bolt.y, Ink); Set(bolt.x - 1, bolt.y, Color.white);
        }

        // The heart, beating: it swells for a moment on each beat.
        float pulse = Mathf.Repeat(beat, 1f);
        float size = 1f + (pulse < 0.12f || (pulse > 0.2f && pulse < 0.3f) ? 0.16f : 0f) + hurt * 0.18f;
        Color fill = hurt > 0.5f ? Color.white : healed > 0.4f ? new Color(0.6f, 1f, 0.75f) : Color.Lerp(new Color(0.55f, 0.42f, 0.66f), new Color(1f, 0.38f, 0.56f), Mathf.Clamp01(shown * 2.2f));
        for (int y = 6; y < 29; y++)
            for (int x = 6; x < 29; x++)
            {
                float u = (x + 0.5f - px0) / (7.4f * size), v = -(y + 0.5f - py0 - 0.6f) / (7.4f * size);
                float k = u * u + v * v - 0.62f;
                float heart = k * k * k - u * u * v * v * v;
                if (heart > 0f) continue;
                Color c = v < -0.25f ? Color.Lerp(fill, new Color(0.45f, 0.08f, 0.35f), 0.35f) : fill;
                if ((u + 0.38f) * (u + 0.38f) + (v - 0.32f) * (v - 0.32f) < 0.035f) c = Color.white;
                Set(x, y, c);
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
        int sx = 93, sy = (int)cy - 4 + Mathf.RoundToInt(Mathf.Sin(now * 1.7f) * 0.6f);
        for (int y = 0; y < star.Length; y++)
            for (int x = 0; x < star[y].Length; x++)
            {
                char c = star[y][x];
                if (c == '#') Set(sx + x, sy + y, Ink);
                else if (c == 'o') Set(sx + x, sy + y, new Color32(255, 158, 92, 255));
                else if (c == 'y') Set(sx + x, sy + y, new Color32(255, 214, 140, 255));
            }
    }
}
