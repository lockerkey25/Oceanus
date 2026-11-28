using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.U2D;

// The big fishing net of the Reef's ending, standing in the water like everything else: a mesh of cords
// that comes down as an open curtain, closes into a bag round the fish, and is hauled up by two ropes
// from above. It has a weighted rope along its whole bottom edge, so it ends cleanly all round.
// Drawn in code. NetFinale makes it and moves it with Shape(), once a frame.
public class TrawlNet : MonoBehaviour
{
    const int Cols = 20, Rows = 22;
    const float Ppu = 40f;
    const float OpenHalf = 2.5f, Half = 1.35f, Tall = 2.5f;      // half width open and closed, height (world units)
    const float Belly = 0.38f;                                   // how far up the bag the fish rests

    static readonly Color Rope = new Color(0.84f, 0.68f, 0.42f, 1f);
    static readonly Color Edge = new Color(0.125f, 0.133f, 0.74f, 1f);

    Texture2D mesh, weight;
    SpriteRenderer view;
    readonly Sprite[] buffers = new Sprite[2];
    Sprite weightSprite;
    Vector2[] grid, uv;
    Vector3[] moved;
    int back;
    readonly List<LineRenderer> lines = new List<LineRenderer>();
    readonly List<Vector3[]> paths = new List<Vector3[]>();
    readonly SpriteRenderer[] weights = new SpriteRenderer[6];
    Material ropeMaterial;

    public static TrawlNet Create()
    {
        TrawlNet net = new GameObject("Trawl Net").AddComponent<TrawlNet>();
        net.Build();
        return net;
    }

    void Build()
    {
        // The netting: a diamond mesh of cords with knots where they cross, outlined like the small nets.
        int w = Mathf.RoundToInt(OpenHalf * 2f * Ppu), h = Mathf.RoundToInt(Tall * Ppu);
        const int cell = 14;
        mesh = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        var cord = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = (x + y) % cell, b = (x - y + cell * 64) % cell;
                bool knot = (a <= 2 || a >= cell - 1) && (b <= 2 || b >= cell - 1);
                cord[y * w + x] = a < 2 || b < 2 || knot;
                if (cord[y * w + x]) px[y * w + x] = knot ? new Color32(240, 214, 160, 255) : (Color32)Rope;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (!cord[y * w + x] && ((x > 0 && cord[y * w + x - 1]) || (x < w - 1 && cord[y * w + x + 1]) ||
                                         (y > 0 && cord[(y - 1) * w + x]) || (y < h - 1 && cord[(y + 1) * w + x])))
                    px[y * w + x] = Edge;
        mesh.SetPixels32(px);
        mesh.Apply();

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
        view = LitSprites.Apply(gameObject.AddComponent<SpriteRenderer>());
        view.sprite = buffers[0];
        view.sortingLayerName = "Default";
        view.sortingOrder = 20;

        ropeMaterial = new Material(Shader.Find("Sprites/Default"));
        // The bottom rope, the two sides, the draw rope round the mouth, and the two hauling ropes.
        AddRope(Cols + 1, 0.11f);
        AddRope(Rows + 1, 0.065f);
        AddRope(Rows + 1, 0.065f);
        AddRope(Cols + 1, 0.065f);
        AddRope(12, 0.075f);
        AddRope(12, 0.075f);

        // Lead weights along the bottom.
        const int n = 9;
        weight = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                weight.SetPixel(x, y, d > 4.5f ? Color.clear : d > 3.2f ? Edge : x < 4 && y > 4 ? new Color(0.72f, 0.76f, 0.86f) : new Color(0.4f, 0.43f, 0.56f));
            }
        weight.Apply();
        weightSprite = Sprite.Create(weight, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), Ppu);
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = LitSprites.Apply(new GameObject("Weight").AddComponent<SpriteRenderer>());
            weights[i].transform.SetParent(transform, false);
            weights[i].sprite = weightSprite;
            weights[i].sortingLayerName = "Default";
            weights[i].sortingOrder = 23;
        }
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

    // fish: where the catch is. closed: 0 an open curtain, 1 a bag round it. jolt: how hard it is
    // shaking. ropesTo: the height the hauling ropes run up to. fade: 1 solid, 0 gone.
    public void Shape(Vector2 fish, float closed, float jolt, float ropesTo, float fade)
    {
        float now = Time.time;
        Vector2 foot = fish + new Vector2(0f, -Tall * Belly);
        transform.position = foot;
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
            {
                float u = x / (float)Cols * 2f - 1f, v = y / (float)Rows;
                // Closed: round at the bottom, widest a little under half way, drawn in at the mouth.
                float bag = v < 0.4f ? Mathf.Lerp(0.5f, 1f, Mathf.Sin(v / 0.4f * Mathf.PI * 0.5f))
                                     : Mathf.Lerp(1f, 0.14f, Mathf.SmoothStep(0f, 1f, (v - 0.4f) / 0.6f));
                var shut = new Vector2(u * Half * bag, v * Tall - (1f - u * u) * 0.34f * (1f - v));
                var open = new Vector2(u * OpenHalf, v * Tall - (1f - u * u) * 0.55f * (1f - v) + Mathf.Sin(u * 4f + now * 3f) * 0.08f);
                Vector2 p = Vector2.Lerp(open, shut, closed);
                // The water works it, and a struggle shakes it.
                p.x += Mathf.Sin(now * 2.1f + v * 4f) * 0.05f * (1f - v * 0.6f) + Mathf.Sin(now * 43f + v * 7f) * 0.11f * jolt * (1f - v);
                p.y += Mathf.Sin(now * 3.1f + u * 5f) * 0.03f + Mathf.Cos(now * 37f + u * 6f) * 0.09f * jolt * (1f - v);
                moved[y * (Cols + 1) + x] = p;
            }
        back = 1 - back;
        var positions = new NativeArray<Vector3>(moved, Allocator.Temp);
        var rest = new NativeArray<Vector2>(uv, Allocator.Temp);
        SpriteMesh.Bend(buffers[back], positions, rest);
        positions.Dispose();
        rest.Dispose();
        view.sprite = buffers[back];
        view.color = new Color(1f, 1f, 1f, fade);

        Vector3 At(int x, int y) => (Vector3)foot + moved[y * (Cols + 1) + x];
        for (int x = 0; x <= Cols; x++) { paths[0][x] = At(x, 0); paths[3][x] = At(x, Rows); }
        for (int y = 0; y <= Rows; y++) { paths[1][y] = At(0, y); paths[2][y] = At(Cols, y); }
        for (int side = 0; side < 2; side++)
        {
            Vector3 from = At(side == 0 ? 0 : Cols, Rows);
            var to = new Vector3(fish.x + (side == 0 ? -0.7f : 0.7f), Mathf.Max(ropesTo, from.y + 2f), 0f);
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
        for (int i = 0; i < weights.Length; i++)
        {
            int x = Mathf.RoundToInt((i + 0.5f) / weights.Length * Cols);
            weights[i].transform.position = At(x, 0) + new Vector3(0f, -0.1f, 0f);
            weights[i].color = new Color(1f, 1f, 1f, fade);
        }
    }

    void OnDestroy()
    {
        foreach (Sprite s in buffers) if (s != null) Destroy(s);
        if (weightSprite != null) Destroy(weightSprite);
        if (mesh != null) Destroy(mesh);
        if (weight != null) Destroy(weight);
        if (ropeMaterial != null) Destroy(ropeMaterial);
    }
}
