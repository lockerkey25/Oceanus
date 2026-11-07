using System.Collections.Generic;
using UnityEngine;

// A bump of sand rising from the floor of the shark chase: solid, drawn in the floor's own colours
// (body, pale top edge, cream veins) so it reads as part of the terrain. It is not coral at all.
// ChaseLevel places some of these as obstacles. The shapes are drawn in code (a few variants), so
// there is no art to maintain; to use art instead, replace Make() with your sprite.
public static class ChaseSandMound
{
    public class Shape
    {
        public Sprite sprite;
        public Vector2[] outline;    // the top edge in sprite units (pivot bottom centre), for the collider
        public float width, height;  // in world units at scale 1
    }

    const int Ppu = 32;
    // Sampled from Assets/Chase/ground_strip.png.
    static readonly Color32 Body = new Color32(166, 172, 157, 255);
    static readonly Color32 Edge = new Color32(214, 214, 200, 255);
    static readonly Color32 Vein = new Color32(240, 208, 184, 255);

    private static readonly List<Shape> variants = new List<Shape>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { variants.Clear(); }

    // One of a handful of shapes, picked at random (they are built the first time they are needed).
    public static Shape Random(System.Random rng)
    {
        if (variants.Count < 6) variants.Add(Build(variants.Count + 1));
        return variants[rng.Next(variants.Count)];
    }

    static Shape Build(int seed)
    {
        System.Random rng = new System.Random(seed * 7919);
        int w = rng.Next(38, 58), h = rng.Next(22, 34);
        float centre = (w - 1) * 0.5f;
        float lean = (rng.Next(-25, 26)) / 100f;          // lopsided hump
        float roundness = 2f + (float)rng.NextDouble() * 1.4f;
        int[] top = new int[w];
        for (int x = 0; x < w; x++)
        {
            float u = (x - centre) / centre + lean * 0.3f;
            float hump = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(u), roundness)), 0.55f);
            int noise = (x % 7 == 3 || x % 11 == 5) ? 1 : 0;
            top[x] = Mathf.Clamp(Mathf.RoundToInt(h * hump) - noise, 0, h);
        }

        Color32[] px = new Color32[w * h];                 // transparent
        for (int x = 0; x < w; x++)
            for (int y = 0; y < top[x]; y++)
                px[y * w + x] = y >= top[x] - 2 ? Edge : Body;   // pale top edge like the floor

        // A few cream veins, like the cracks in the floor art.
        for (int v = 0; v < 3; v++)
        {
            int x = rng.Next(4, w - 4), y = rng.Next(3, Mathf.Max(4, h / 2));
            int dir = rng.Next(0, 2) == 0 ? 1 : -1, len = rng.Next(5, 10);
            for (int i = 0; i < len; i++)
            {
                int vx = x + i, vy = y + (i / 2) * dir;
                if (vx < 0 || vx >= w || vy < 0 || vy >= top[Mathf.Clamp(vx, 0, w - 1)] - 3) break;
                px[vy * w + vx] = Vein;
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Sand Mound (generated)" };
        tex.SetPixels32(px);
        tex.Apply();

        var outline = new List<Vector2>();
        outline.Add(new Vector2(-w * 0.5f / Ppu, 0f));
        for (int x = 0; x < w; x += 2)
            outline.Add(new Vector2((x + 0.5f - w * 0.5f) / Ppu, top[x] / (float)Ppu));
        outline.Add(new Vector2((w - 0.5f - w * 0.5f) / Ppu, top[w - 1] / (float)Ppu));
        outline.Add(new Vector2(w * 0.5f / Ppu, 0f));

        return new Shape
        {
            sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), Ppu),
            outline = outline.ToArray(),
            width = w / (float)Ppu,
            height = h / (float)Ppu,
        };
    }
}
