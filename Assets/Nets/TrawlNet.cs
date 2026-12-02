using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.U2D;

// The big industrial fishing net of the Reef's ending, standing in the water like everything else. It
// starts as a heavy sheet that covers the whole screen (floats along its top, a chain of weights along its
// bottom), then is gathered up, rolled in from the sides and the foot, into a bag round the fish, and hauled
// up by two ropes (to a ship's crane, if there is one: `hoistAt`). Drawn in code. NetFinale makes it, tells it
// what the screen covers (Cover) and moves it with Shape(), once a frame.
public class TrawlNet : MonoBehaviour
{
    const int Cols = 30, Rows = 20;
    const float Ppu = 40f;
    const float OpenHalf = 6.6f, OpenTall = 7.6f;                // the sheet: half width and height it is drawn for (world units)
    const float Half = 1.35f, Tall = 2.5f;                       // the bag: half width, height
    const float Belly = 0.38f;                                   // how far up the bag the fish rests
    const int Weights = 12, Floats = 12;

    static readonly Color Rope = new Color(0.84f, 0.68f, 0.42f, 1f);
    static readonly Color Edge = new Color(0.125f, 0.133f, 0.74f, 1f);

    Texture2D mesh, weight, buoy;
    SpriteRenderer view;
    readonly Sprite[] buffers = new Sprite[2];
    Sprite weightSprite, buoySprite;
    Vector2[] grid, uv;
    Vector3[] moved, world;
    int back;
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    readonly List<Vector3[]> paths = new List<Vector3[]>();
    readonly SpriteRenderer[] weights = new SpriteRenderer[Weights], floats = new SpriteRenderer[Floats];
    Material ropeMaterial;
    Vector2 coverCentre;
    Vector2 coverHalf = new Vector2(OpenHalf, OpenTall * 0.5f);

    // Where the hauling ropes end (a ship's crane). Null: they run up out of sight.
    [System.NonSerialized] public System.Func<Vector2> hoistAt;

    public static TrawlNet Create()
    {
        TrawlNet net = new GameObject("Trawl Net").AddComponent<TrawlNet>();
        net.Build();
        return net;
    }

    // What the open sheet must cover: the centre and half size of the screen's view (it adds a margin).
    public void Cover(Vector2 centre, Vector2 half)
    {
        coverCentre = centre;
        coverHalf = half + new Vector2(0.9f, 0.9f);
    }

    void Build()
    {
        // The netting: heavy diamond cords with fat knots where they cross, outlined like the small nets.
        int w = Mathf.RoundToInt(OpenHalf * 2f * Ppu), h = Mathf.RoundToInt(OpenTall * Ppu);
        const int cell = 18;
        mesh = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var cord = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = (x + y) % cell, b = (x - y + cell * 64) % cell;
                bool knot = (a <= 3 || a >= cell - 2) && (b <= 3 || b >= cell - 2);
                cord[y * w + x] = a < 3 || b < 3 || knot;
                if (cord[y * w + x]) px[y * w + x] = knot ? new Color32(240, 214, 160, 255) : (Color32)Rope;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (!cord[y * w + x] && ((x > 0 && cord[y * w + x - 1]) || (x < w - 1 && cord[y * w + x + 1]) ||
                                         (y > 0 && cord[(y - 1) * w + x]) || (y < h - 1 && cord[(y + 1) * w + x])))
                    px[y * w + x] = Edge;
        mesh.SetPixels32(px);
        mesh.Apply(true);

        grid = new Vector2[(Cols + 1) * (Rows + 1)];
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
                grid[y * (Cols + 1) + x] = new Vector2(w * (float)x / Cols, h * (float)y / Rows);
        var tris = new ushort[Cols * Rows * 6];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int a = y * (Cols + 1) + x, t = (y * Cols + x) * 6;
                tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + Cols + 1); tris[t + 2] = (ushort)(a + 1);
                tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + Cols + 1); tris[t + 5] = (ushort)(a + Cols + 2);
            }
        for (int i = 0; i < 2; i++)
        {
            buffers[i] = Sprite.Create(mesh, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
            buffers[i].OverrideGeometry(grid, tris);
        }
        uv = buffers[0].uv;
        moved = new Vector3[grid.Length];
        world = new Vector3[grid.Length];
        view = LitSprites.Apply(gameObject.AddComponent<SpriteRenderer>());
        view.sprite = buffers[0];
        view.sortingLayerName = "Default";
        view.sortingOrder = 20;

        ropeMaterial = new Material(Shader.Find("Sprites/Default"));
        // The foot rope, the two sides, the head rope, and the two hauling ropes.
        AddRope(Cols + 1, 0.13f);
        AddRope(Rows + 1, 0.085f);
        AddRope(Rows + 1, 0.085f);
        AddRope(Cols + 1, 0.11f);
        AddRope(12, 0.09f);
        AddRope(12, 0.09f);

        // Lead weights along the foot, floats along the head.
        weight = Disc(9, new Color(0.72f, 0.76f, 0.86f), new Color(0.4f, 0.43f, 0.56f));
        weightSprite = Sprite.Create(weight, new Rect(0, 0, 9, 9), new Vector2(0.5f, 0.5f), Ppu);
        buoy = Disc(11, new Color(1f, 0.82f, 0.55f), new Color(1f, 0.55f, 0.18f));
        buoySprite = Sprite.Create(buoy, new Rect(0, 0, 11, 11), new Vector2(0.5f, 0.5f), Ppu);
        for (int i = 0; i < Weights; i++) weights[i] = Piece("Weight", weightSprite, 23);
        for (int i = 0; i < Floats; i++) floats[i] = Piece("Float", buoySprite, 24);
    }

    SpriteRenderer Piece(string name, Sprite sprite, int order)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject(name).AddComponent<SpriteRenderer>());
        r.transform.SetParent(transform, false);
        r.sprite = sprite;
        r.sortingLayerName = "Default";
        r.sortingOrder = order;
        return r;
    }

    // A round pixel bead: blue outline, a light patch top left.
    static Texture2D Disc(int n, Color light, Color body)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                t.SetPixel(x, y, d > r ? Color.clear : d > r - 1.3f ? Edge : x < n / 2 - 1 && y > n / 2 ? light : body);
            }
        t.Apply();
        return t;
    }

    // A rope: a tan line over a wider blue one, so it is outlined.
    void AddRope(int points, float width)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            LineRenderer line = new GameObject("Rope").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.useWorldSpace = true;
            line.sharedMaterial = ropeMaterial;
            line.positionCount = points;
            line.startWidth = line.endWidth = pass == 0 ? width + 0.06f : width;
            line.startColor = line.endColor = pass == 0 ? Edge : Rope;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.sortingLayerName = "Default";
            line.sortingOrder = 21 + pass;
            lines.Add(line);
        }
        paths.Add(new Vector3[points]);
    }

    // fish: where the catch is. closed: 0 the sheet over the screen, 1 a bag round the fish. jolt: how hard it
    // is shaking. ropesTo: the height the hauling ropes run up to. fade: 1 solid, 0 gone.
    public void Shape(Vector2 fish, float closed, float jolt, float ropesTo, float fade)
    {
        float now = Time.time;
        // The mesh sits where the net is (its picture's bounds, used to decide whether it is on screen, stay
        // round the object); the points below are worked out in world positions and shifted to it.
        Vector2 anchor = Vector2.Lerp(coverCentre, fish, Mathf.Clamp01(closed));
        transform.position = anchor;
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
            {
                float u = x / (float)Cols * 2f - 1f, v = y / (float)Rows;
                // The sheet: all the screen, hanging a little slack and moving in the water.
                Vector2 open = coverCentre + new Vector2(u * coverHalf.x, Mathf.Lerp(-coverHalf.y, coverHalf.y, v) - (1f - u * u) * 0.4f * (1f - v)
                                                         + Mathf.Sin(u * 3f + now * 2f) * 0.1f);
                // The bag: round at the bottom, widest a little under half way, drawn in at the mouth.
                float bag = v < 0.4f ? Mathf.Lerp(0.5f, 1f, Mathf.Sin(v / 0.4f * Mathf.PI * 0.5f))
                                     : Mathf.Lerp(1f, 0.14f, Mathf.SmoothStep(0f, 1f, (v - 0.4f) / 0.6f));
                Vector2 shut = fish + new Vector2(u * Half * bag, v * Tall - (1f - u * u) * 0.34f * (1f - v) - Tall * Belly);
                // Gathered unevenly, the foot first: it is rolled up from below and from the sides.
                float late = Mathf.Clamp01(closed * 1.35f - v * 0.35f);
                Vector2 p = Vector2.Lerp(open, shut, Mathf.SmoothStep(0f, 1f, late));
                // The water works it, and a struggle shakes it.
                p.x += Mathf.Sin(now * 2.1f + v * 4f) * 0.05f * (1f - v * 0.6f) + Mathf.Sin(now * 43f + v * 7f) * 0.11f * jolt * (1f - v);
                p.y += Mathf.Sin(now * 3.1f + u * 5f) * 0.03f + Mathf.Cos(now * 37f + u * 6f) * 0.09f * jolt * (1f - v);
                world[y * (Cols + 1) + x] = p;
                moved[y * (Cols + 1) + x] = p - anchor;
            }
        back = 1 - back;
        var positions = new NativeArray<Vector3>(moved, Allocator.Temp);
        var rest = new NativeArray<Vector2>(uv, Allocator.Temp);
        SpriteMesh.Bend(buffers[back], positions, rest);
        positions.Dispose();
        rest.Dispose();
        view.sprite = buffers[back];
        view.color = new Color(1f, 1f, 1f, fade);

        Vector3 At(int x, int y) => world[y * (Cols + 1) + x];
        for (int x = 0; x <= Cols; x++) { paths[0][x] = At(x, 0); paths[3][x] = At(x, Rows); }
        for (int y = 0; y <= Rows; y++) { paths[1][y] = At(0, y); paths[2][y] = At(Cols, y); }
        for (int side = 0; side < 2; side++)
        {
            Vector3 from = At(side == 0 ? 0 : Cols, Rows);
            Vector3 to = hoistAt != null ? (Vector3)hoistAt()
                                         : new Vector3(fish.x + (side == 0 ? -0.7f : 0.7f), Mathf.Max(ropesTo, from.y + 2f), 0f);
            Vector3[] path = paths[4 + side];
            for (int i = 0; i < path.Length; i++)
            {
                float k = i / (path.Length - 1f);
                path[i] = Vector3.Lerp(from, to, k) + new Vector3(Mathf.Sin(now * 2.4f + k * 5f + side * 2f) * 0.12f * Mathf.Sin(k * Mathf.PI), 0f, 0f);
            }
        }
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].SetPositions(paths[i / 2]);
            Color c = i % 2 == 0 ? Edge : Rope;
            c.a = fade;
            lines[i].startColor = lines[i].endColor = c;
        }
        for (int i = 0; i < Weights; i++)
        {
            weights[i].transform.position = At(Mathf.RoundToInt((i + 0.5f) / Weights * Cols), 0) + new Vector3(0f, -0.1f, 0f);
            weights[i].color = new Color(1f, 1f, 1f, fade);
        }
        for (int i = 0; i < Floats; i++)
        {
            floats[i].transform.position = At(Mathf.RoundToInt((i + 0.5f) / Floats * Cols), Rows) + new Vector3(0f, 0.12f, 0f);
            floats[i].color = new Color(1f, 1f, 1f, fade);
        }
    }

    void OnDestroy()
    {
        foreach (Sprite s in buffers) if (s != null) Destroy(s);
        if (weightSprite != null) Destroy(weightSprite);
        if (buoySprite != null) Destroy(buoySprite);
        if (mesh != null) Destroy(mesh);
        if (weight != null) Destroy(weight);
        if (buoy != null) Destroy(buoy);
        if (ropeMaterial != null) Destroy(ropeMaterial);
    }
}
