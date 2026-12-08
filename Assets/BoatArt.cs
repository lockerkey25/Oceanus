using UnityEngine;

// The boats seen far off on the surface, smallest to biggest: a skiff, a trawler, a factory trawler and a
// supertrawler (Resources/Boats/far_*, bows to the right, drawn small and washed toward the sky, hull above the
// water only).
public static class BoatArt
{
    public const int Count = 4, Super = 3;
    static readonly string[] Files = { "Boats/far_skiff", "Boats/far_trawler", "Boats/far_factory", "Boats/far_super" };

    static readonly Sprite[] cache = new Sprite[Count];

    static readonly System.Collections.Generic.Dictionary<int, Sprite> soft = new System.Collections.Generic.Dictionary<int, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { System.Array.Clear(cache, 0, Count); soft.Clear(); }

    // The same, out of focus: `blur` is how far it smears, in the art's own pixels (depth blur for the distance).
    // Made once for each amount, at three times the size so a fraction of a pixel shows.
    public static Sprite Get(int boat, float blur)
    {
        const int Up = 3;
        int radius = Mathf.Clamp(Mathf.RoundToInt(blur * Up), 0, 5);
        if (radius == 0) return Get(boat);
        int key = boat * 16 + radius;
        if (soft.TryGetValue(key, out Sprite made)) return made;
        Texture2D art = Resources.Load<Texture2D>(Files[boat]);
        if (art == null || !art.isReadable) return Get(boat);

        int pad = radius * 2, w = art.width * Up + pad * 2, h = art.height * Up + pad * 2;
        Color32[] from = art.GetPixels32();
        var px = new Vector4[w * h];                           // colour already weighed by alpha, so edges don't darken
        for (int y = 0; y < art.height * Up; y++)
            for (int x = 0; x < art.width * Up; x++)
            {
                Color c = from[(y / Up) * art.width + x / Up];
                px[(y + pad) * w + x + pad] = new Vector4(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
            }
        var other = new Vector4[w * h];
        for (int pass = 0; pass < 2; pass++)                   // twice over: close to a lens's soft spot
        {
            Smear(px, other, w, h, 1, w, radius);
            Smear(other, px, h, w, w, 1, radius);
        }
        var done = new Color32[w * h];
        for (int i = 0; i < done.Length; i++)
        {
            Vector4 v = px[i];
            done[i] = v.w > 0.002f ? (Color32)new Color(v.x / v.w, v.y / v.w, v.z / v.w, v.w) : new Color32(0, 0, 0, 0);
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(done);
        t.Apply();
        return soft[key] = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, pad / (float)h), art.width * Up, 0, SpriteMeshType.FullRect);
    }

    // A running average along lines of `length` pixels spaced `step` apart.
    static void Smear(Vector4[] from, Vector4[] to, int length, int lines, int step, int line, int radius)
    {
        for (int l = 0; l < lines; l++)
        {
            int start = l * line;
            for (int i = 0; i < length; i++)
            {
                Vector4 sum = Vector4.zero;
                for (int k = -radius; k <= radius; k++) sum += from[start + Mathf.Clamp(i + k, 0, length - 1) * step];
                to[start + i * step] = sum / (radius * 2 + 1);
            }
        }
    }

    // The art's width in pixels.
    public static int Width(int boat) => Get(boat) != null ? Get(boat).texture.width : 1;

    // One world unit long, standing on its waterline: scale it by the length wanted.
    public static Sprite Get(int boat)
    {
        if (cache[boat] != null) return cache[boat];
        Texture2D t = Resources.Load<Texture2D>(Files[boat]);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return cache[boat] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0f), t.width, 0, SpriteMeshType.FullRect);
    }
}
