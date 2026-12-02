using UnityEngine;

// The ship that hauls the net in, at the Reef's ending. A stand-in drawn in code, until there is art:
// drop a picture at Resources/Nets/ship.png (bow pointing right) and it is used instead. Tell it where
// the crane's tip is (a share of the picture's width and height from its middle, at the waterline) with
// CraneFromMiddle if it isn't over the left end.
public class FishingShip : MonoBehaviour
{
    const float Length = 6.4f;                       // world units, whichever picture it is
    const float Waterline = 0.12f;                   // how far up the picture the water reaches (0 = its bottom)

    SpriteRenderer view;
    Texture2D made;
    Sprite sprite;
    Vector2 craneLocal;                              // from the waterline, world units
    float bobPhase;
    float surfaceY;
    // How fast it steams (units per second, to the right). Set it to send it away.
    [System.NonSerialized] public float velocity;

    // Where the net's ropes are made fast: the end of the crane.
    public Vector2 CraneTip => transform.TransformPoint(craneLocal);

    public static FishingShip Create(Vector2 waterline)
    {
        FishingShip s = new GameObject("Fishing Ship").AddComponent<FishingShip>();
        s.Build(waterline);
        return s;
    }

    void Build(Vector2 waterline)
    {
        surfaceY = waterline.y;
        transform.position = waterline;
        Texture2D art = Resources.Load<Texture2D>("Nets/ship");
        if (art != null)
        {
            art.filterMode = FilterMode.Point;
            float ppu = art.width / Length;
            sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, Waterline), ppu, 0, SpriteMeshType.FullRect);
            craneLocal = new Vector2(-0.42f * Length, 0.4f * art.height / ppu);        // over the left end, about half way up
        }
        else
        {
            made = Placeholder(out Vector2 tipPixels);
            const float ppu = 18f;
            sprite = Sprite.Create(made, new Rect(0, 0, made.width, made.height), new Vector2(0.5f, Waterline), ppu, 0, SpriteMeshType.FullRect);
            craneLocal = new Vector2((tipPixels.x - made.width * 0.5f) / ppu, (tipPixels.y - made.height * Waterline) / ppu);
        }
        view = LitSprites.Apply(gameObject.AddComponent<SpriteRenderer>());
        view.sprite = sprite;
        view.sortingLayerName = "Default";
        view.sortingOrder = 15;
        bobPhase = Random.value * 6.28f;
    }

    void Update()
    {
        float t = Time.time + bobPhase;
        Vector3 p = transform.position;
        p.x += velocity * Time.deltaTime;
        p.y = surfaceY + Mathf.Sin(t * 1.5f) * 0.05f;
        transform.position = p;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.1f) * 0.9f);
    }

    void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (made != null) Destroy(made);
    }

    // ------------------------------------------------------------------ the stand-in
    static Texture2D Placeholder(out Vector2 craneTip)
    {
        const int W = 116, H = 58;
        var px = new Color32[W * H];
        var steel = new Color32(70, 84, 124, 255);
        var dark = new Color32(46, 54, 88, 255);
        var white = new Color32(236, 240, 250, 255);
        var red = new Color32(196, 70, 60, 255);
        var orange = new Color32(236, 126, 44, 255);
        var ink = new Color32(32, 34, 189, 255);

        void Fill(int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (x >= 0 && x < W && y >= 0 && y < H) px[y * W + x] = c;
        }
        void Beam(int x0, int y0, int x1, int y1, int thick, Color32 c)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2;
            for (int i = 0; i <= steps; i++)
            {
                float k = steps == 0 ? 0f : i / (float)steps;
                Fill(Mathf.RoundToInt(Mathf.Lerp(x0, x1, k)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, k)),
                     Mathf.RoundToInt(Mathf.Lerp(x0, x1, k)) + thick - 1, Mathf.RoundToInt(Mathf.Lerp(y0, y1, k)) + thick - 1, c);
            }
        }

        // The hull: square at the stern (left), raked at the bow (right), with a red band at the waterline and a pale rail.
        for (int y = 3; y <= 24; y++)
        {
            float low = (24 - y) / 21f;                              // 0 at the deck, 1 at the keel
            int x0 = 10 + Mathf.RoundToInt(low * 8f), x1 = 104 - Mathf.RoundToInt(low * 20f);
            Fill(x0, y, x1, y, y >= 22 ? (Color32)new Color32(200, 206, 224, 255) : y >= 5 && y <= 8 ? red : steel);
        }
        // Wheelhouse, funnel and mast.
        Fill(62, 25, 92, 42, white);
        Fill(66, 32, 70, 37, ink); Fill(74, 32, 78, 37, ink); Fill(82, 32, 86, 37, ink);
        Fill(60, 43, 94, 45, dark);
        Fill(76, 46, 86, 56, orange); Fill(76, 51, 86, 53, ink);
        Fill(52, 25, 54, 52, dark);
        // The crane: a post at the stern and a boom reaching out over the water, with a block at its end.
        Fill(24, 25, 29, 46, dark);
        Beam(26, 45, 5, 34, 3, dark);
        Fill(3, 29, 7, 33, steel);
        craneTip = new Vector2(5f, 28f);
        // Blue outline all the way round, like the rest.
        var outline = (Color32[])px.Clone();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (px[y * W + x].a == 0 && ((x > 0 && px[y * W + x - 1].a > 0) || (x < W - 1 && px[y * W + x + 1].a > 0) ||
                                             (y > 0 && px[(y - 1) * W + x].a > 0) || (y < H - 1 && px[(y + 1) * W + x].a > 0)))
                    outline[y * W + x] = ink;
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(outline);
        t.Apply();
        return t;
    }
}
