using System.Collections.Generic;
using UnityEngine;

// The water surface of the Overfishing stage, seen at an angle: a band under the horizon line made of
// rows of cells. The far rows are thin and drift slowly, the near row is thick and moves with the world
// (that is the one the bird dives through). Oil is drawn as dark slicks on the cells. The more of the
// sea is covered (Coverage, 0 to 1), the more cells are oil, and at 1 all the water is black.
//   - Oil spreads: clean cells already on screen slowly turn to oil as coverage rises.
//   - IsOilAt(x) tells the bird whether the water it is about to enter is oily.
// All art is drawn in code (pixel art), so there is nothing to import. BirdStage builds this.
public class OilSurface : MonoBehaviour
{
    [Range(0f, 1f)] public float coverage;
    [Tooltip("How fast clean cells on screen turn to oil as coverage rises (share per second at full coverage).")]
    public float spreadRate = 0.3f;
    [Tooltip("Short pale dashes on clean water. Off: they read as random white streaks, not waves.")]
    public bool cleanRipples = false;
    public Color cleanColor = new Color(1f, 1f, 1f, 0.35f);
    public Color oilColor = new Color(1f, 1f, 1f, 0.6f);
    public string sortingLayer = "bg";
    [System.NonSerialized] public float opacity = 1f;     // the sheet melting away at the stage's ending

    private class Cell
    {
        public SpriteRenderer sr;
        public bool oil;
        public float fade = 1f;
        public int variant;
    }

    private class Row
    {
        public float y, height, cellWidth, factor;
        public float distance;                  // perspective: 1 = the wave line, bigger = farther
        public int order;
        public bool gameplay;
        public readonly Dictionary<int, Cell> cells = new Dictionary<int, Cell>();
        public System.Random rng;
    }

    private readonly List<Row> rows = new List<Row>();
    private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    private Sprite[] clean, oil;
    private Row nearRow;
    private Camera cam;

    private const int Variants = 3;
    bool inPerspective;
    float surfaceY, far;

    // Oil lying flat on the perspective sea: rows at growing distances, smaller, thinner and slower
    // the farther they are, up towards the horizon. The nearest row sits on the wave line (the one the
    // bird dives through).
    public void BuildInPerspective(Camera camera, float waterY, float horizon)
    {
        cam = camera;
        inPerspective = true;
        surfaceY = waterY;
        far = horizon;
        MakeArt();
        // One row of cells on the wave line says where the bird meets oil; the picture is the sheet.
        nearRow = new Row { distance = 1f, cellWidth = 3.2f, factor = 1f, order = -31, gameplay = true,
                            rng = new System.Random(37), y = waterY, height = 0.44f };
        rows.Add(nearRow);
        BuildSheet();
    }

    void MakeArt()
    {
        clean = new Sprite[Variants];
        oil = new Sprite[Variants];
        for (int i = 0; i < Variants; i++) { clean[i] = MakeClean(i + 1); oil[i] = MakeOil(i + 1); }
    }

    public void Build(Camera camera, float horizonY)
    {
        cam = camera;
        MakeArt();
        // Far to near, below the horizon line. Perspective: the near row is bigger and moves faster.
        rows.Add(new Row { y = horizonY - 0.20f, height = 0.28f, cellWidth = 1.6f, factor = 0.55f, order = -33, rng = new System.Random(11) });
        rows.Add(new Row { y = horizonY - 0.50f, height = 0.40f, cellWidth = 2.3f, factor = 0.78f, order = -32, rng = new System.Random(23) });
        nearRow = new Row { y = horizonY - 0.92f, height = 0.60f, cellWidth = 3.2f, factor = 1f, order = -31, gameplay = true, rng = new System.Random(37) };
        rows.Add(nearRow);
    }

    // All at once, while a time skip's night hides it: the sea shows this much oil now.
    public void Snap(float to)
    {
        coverage = shownCover = Mathf.Clamp01(to);
        float chance = coverage >= 0.97f ? 1f : Mathf.Clamp01((coverage - 0.25f) * 1.35f);
        foreach (Row row in rows)
            foreach (Cell c in row.cells.Values)
                if (!c.oil && Random.value < chance) { Convert(row, c); c.fade = 1f; }
    }

    // The y of the middle of the near row: where the bird enters the water.
    public float EntryY => nearRow != null ? nearRow.y : 0f;

    public bool IsOilAt(float worldX)
    {
        if (nearRow == null) return false;
        int k = Mathf.FloorToInt(worldX / nearRow.cellWidth);
        // Make sure the cell exists even if it has not been drawn yet.
        Cell c = GetCell(nearRow, k, 0f);
        return c.oil;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        float camX = cam.transform.position.x;
        float halfW = cam.orthographicSize * cam.aspect;
        foreach (Row row in rows) UpdateRow(row, camX, halfW);
        if (inPerspective) DrawSheet(camX, halfW);
    }

    void UpdateRow(Row row, float camX, float halfW)
    {
        float offset = camX * (1f - row.factor);                 // factor 1 = fixed in the world
        int first = Mathf.FloorToInt((camX - halfW - offset) / row.cellWidth) - 1;
        int last = Mathf.FloorToInt((camX + halfW - offset) / row.cellWidth) + 1;

        // Recycle cells that have left the screen.
        List<int> gone = null;
        foreach (KeyValuePair<int, Cell> kv in row.cells)
            if (kv.Key < first - 2 || kv.Key > last + 2) (gone ?? (gone = new List<int>())).Add(kv.Key);
        if (gone != null)
            foreach (int k in gone) { Release(row.cells[k]); row.cells.Remove(k); }

        for (int k = first; k <= last; k++)
        {
            Cell c = GetCell(row, k, offset);
            // Oil creeps onto clean cells that are on screen.
            if (!c.oil && coverage > 0.05f && Random.value < spreadRate * coverage * coverage * Time.deltaTime) Convert(row, c);
            if (coverage >= 0.995f && !c.oil) Convert(row, c);
            c.fade = Mathf.MoveTowards(c.fade, 1f, 1.4f * Time.deltaTime);
            Color col = c.oil ? oilColor : cleanColor;
            col.a *= c.fade;
            c.sr.enabled = !inPerspective && (c.oil || cleanRipples);
            c.sr.color = col;
            float w = row.cellWidth * (c.oil ? 1.18f : 1f);                // oil slicks overlap, so they join up
            c.sr.transform.position = new Vector3(offset + (k + 0.5f) * row.cellWidth, row.y, 0f);
            Vector2 size = c.sr.sprite.bounds.size;
            c.sr.transform.localScale = new Vector3(w / size.x * (k % 2 == 0 ? 1f : -1f), row.height / size.y, 1f);
        }
    }

    Cell GetCell(Row row, int k, float offset)
    {
        if (row.cells.TryGetValue(k, out Cell c)) return c;
        c = new Cell { sr = Take(row), variant = row.rng.Next(Variants), fade = 0f };
        // Slicks come in clumps: a cell next to an oily one is more likely to be oily.
        bool neighbour = (row.cells.TryGetValue(k - 1, out Cell a) && a.oil) || (row.cells.TryGetValue(k + 1, out Cell b) && b.oil);
        float chance = Mathf.Clamp01(coverage * 1.05f + (neighbour ? 0.22f * coverage : 0f) - (coverage < 0.15f ? 0.1f : 0f));
        c.oil = coverage >= 0.97f || row.rng.NextDouble() < chance * chance + (coverage > 0.5f ? (chance - 0.5f) * 0.3f : 0f);
        if (coverage < 0.04f) c.oil = false;
        c.sr.sprite = c.oil ? oil[c.variant] : clean[c.variant];
        row.cells[k] = c;
        return c;
    }

    void Convert(Row row, Cell c)
    {
        c.oil = true;
        c.fade = 0.3f;   // the slick darkens in
        c.sr.sprite = oil[c.variant];
    }

    SpriteRenderer Take(Row row)
    {
        SpriteRenderer sr;
        if (pool.Count > 0) { sr = pool.Pop(); sr.gameObject.SetActive(true); }
        else
        {
            sr = new GameObject("Surface Cell").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
        }
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = row.order;
        return sr;
    }

    void Release(Cell c)
    {
        if (c.sr == null) return;
        c.sr.gameObject.SetActive(false);
        pool.Push(c.sr);
    }

    // ------------------------------------------------------------------ the oil sheet (perspective)
    // The whole sea surface, from the wave line to the horizon, as one picture: every pixel is traced to
    // its place on the water, where patches of oil grow, join and finally cover everything. Along the
    // wave line it follows the cells above, so what you see is what the bird dives into. The water under
    // the line darkens with it.
    const float Fine = 24f;                     // sheet pixels per world unit
    Texture2D sheet;
    Color32[] sheetPx;
    SpriteRenderer sheetView, below;
    float shownCover;

    void BuildSheet()
    {
        sheetView = new GameObject("Oil Sheet").AddComponent<SpriteRenderer>();
        sheetView.transform.SetParent(transform, false);
        sheetView.sortingLayerName = sortingLayer;
        sheetView.sortingOrder = -36;                      // on the sea, under the boats' litter
        sheetView.color = new Color(1f, 1f, 1f, 0.72f);    // the oil is see-through
        below = new GameObject("Oil Under Water").AddComponent<SpriteRenderer>();
        below.transform.SetParent(transform, false);
        below.sortingLayerName = sortingLayer;
        below.sortingOrder = -34;
        const int h = 64;
        Texture2D fade = new Texture2D(1, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        // Row 0 is the bottom: clear there, solid at the top, just under the wave.
        for (int y = 0; y < h; y++) fade.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, y / (h - 1f))));
        fade.Apply();
        below.sprite = Sprite.Create(fade, new Rect(0, 0, 1, h), new Vector2(0.5f, 1f), h);       // 1 unit tall, hung from the top
    }

    void DrawSheet(float camX, float halfW)
    {
        float eye = cam.transform.position.y;
        float top = eye + (surfaceY - eye) * far;                // the horizon
        float bottom = surfaceY - 0.3f;
        int w = Mathf.CeilToInt((halfW * 2f + 1.6f) * Fine), h = Mathf.Max(2, Mathf.CeilToInt((top - bottom) * Fine));
        if (sheet == null || sheet.width != w || sheet.height < h)
        {
            if (sheet != null) { Destroy(sheetView.sprite); Destroy(sheet); }
            int tall = h + 24;
            sheet = new Texture2D(w, tall, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            sheetPx = new Color32[w * tall];
            sheetView.sprite = Sprite.Create(sheet, new Rect(0, 0, w, tall), new Vector2(0.5f, 0f), Fine, 0, SpriteMeshType.FullRect);
        }
        System.Array.Clear(sheetPx, 0, sheetPx.Length);
        shownCover = Mathf.MoveTowards(shownCover, coverage, Time.deltaTime * 0.25f);
        if (Time.timeSinceLevelLoad < 0.5f) shownCover = coverage;
        // How much of the open sea is oil: all of it by the time the stage is nearly over.
        float fill = Mathf.Clamp01((shownCover - 0.04f) * 1.45f);
        float leftX = camX - w * 0.5f / Fine;
        for (int x = 0; x < w; x++)
        {
            float wx = leftX + (x + 0.5f) / Fine;
            float wave = WaterSurface.SurfaceY(wx, surfaceY);
            Cell cell = GetCell(nearRow, Mathf.FloorToInt(wx / nearRow.cellWidth), 0f);
            for (int y = 0; y < h; y++)
            {
                float wy = bottom + (y + 0.5f) / Fine;
                if (wy < wave - 0.03f || wy > top) continue;
                float z = Mathf.Clamp((surfaceY - eye) / Mathf.Min(-0.001f, wy - eye), 1f, 1f / Mathf.Max(0.01f, far));
                float along = camX + (wx - camX) * z;
                float big = Mathf.PerlinNoise(along * 0.23f + 31.7f, z * 1.9f + 4.1f);
                float small = Mathf.PerlinNoise(along * 0.95f + 7.3f, z * 5.3f + 11.9f);
                float p = Mathf.Clamp01((big * 0.75f + small * 0.25f - 0.22f) / 0.56f);      // spread over 0..1
                float edge = fill >= 0.999f ? 1f : fill - p;                                  // > 0: oil here
                // Next to the wave line, the cells decide (ragged at their ends).
                if (z < 1.22f)
                {
                    int ragged = Mathf.FloorToInt((wx + (small - 0.5f) * 1.1f) / nearRow.cellWidth);
                    Cell near = GetCell(nearRow, ragged, 0f);
                    edge = near.oil ? near.fade * (cell.oil ? 1f : 0.5f) - 0.2f : -1f;
                }
                if (edge <= 0f) continue;
                float haze = Mathf.InverseLerp(1.5f, 1f / Mathf.Max(0.01f, far), z);
                Color c = new Color(0.055f, 0.04f, 0.105f);
                if (edge < 0.045f) c = new Color(0.17f, 0.13f, 0.32f);                         // the slick's rim
                else
                {
                    // Rainbow sheen in long thin streaks, drifting.
                    float sheen = Mathf.PerlinNoise(along * 0.42f + Time.time * 0.05f, z * 9f);
                    float line = Mathf.PerlinNoise(along * 1.7f, z * 17f + 3f);
                    if (line > 0.64f && sheen > 0.56f) c = new Color(0.32f, 0.17f, 0.45f);
                    else if (line > 0.62f && sheen < 0.4f) c = new Color(0.07f, 0.33f, 0.38f);
                    else if (sheen > 0.7f) c = new Color(0.1f, 0.07f, 0.19f);
                }
                c = Color.Lerp(c, new Color(0.2f, 0.22f, 0.43f), haze * 0.6f);
                c.a = 0.97f - haze * 0.12f;
                sheetPx[y * w + x] = c;
            }
        }
        sheet.SetPixels32(sheetPx);
        sheet.Apply(false);
        sheetView.transform.position = new Vector3(leftX + w * 0.5f / Fine, bottom, 0f);
        sheetView.color = new Color(1f, 1f, 1f, 0.72f * opacity);
        // Under the line the light is cut off too.
        below.transform.position = new Vector3(camX, surfaceY, 0f);
        Vector2 unit = below.sprite.bounds.size;                    // the fade picture is one pixel wide
        below.transform.localScale = new Vector3((halfW * 2f + 4f) / unit.x, 4.5f / unit.y, 1f);
        below.color = new Color(0.04f, 0.02f, 0.1f, 0.35f * Mathf.SmoothStep(0f, 1f, fill) * opacity);
    }

    void OnDestroy()
    {
        if (sheet != null) Destroy(sheet);
    }

    // ------------------------------------------------------------------ pixel art, drawn in code
    static Texture2D NewTexture(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
    }

    // Faint light ripples on clean water.
    static Sprite MakeClean(int seed)
    {
        const int w = 48, h = 12;
        System.Random rng = new System.Random(seed * 101);
        Color32[] px = new Color32[w * h];
        for (int line = 0; line < 4; line++)
        {
            int y = 1 + line * 3 + rng.Next(0, 2);
            int len = rng.Next(7, 15), x0 = rng.Next(0, w - len);
            for (int x = x0; x < x0 + len && y < h; x++) px[y * w + x] = new Color32(255, 255, 255, 255);
            // a shorter, fainter echo
            int len2 = len / 2, x1 = Mathf.Clamp(x0 + rng.Next(-6, 8), 0, w - len2 - 1);
            if (y + 1 < h) for (int x = x1; x < x1 + len2; x++) px[(y + 1) * w + x] = new Color32(200, 235, 255, 200);
        }
        Texture2D t = NewTexture(w, h);
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
    }

    // A dark slick: near-black, jagged edges, a few purple and teal sheen streaks.
    static Sprite MakeOil(int seed)
    {
        const int w = 48, h = 14;
        System.Random rng = new System.Random(seed * 211);
        Color32[] px = new Color32[w * h];
        Color32 dark = new Color32(14, 10, 20, 255), edge = new Color32(34, 26, 44, 255);
        Color32 purple = new Color32(78, 46, 104, 255), teal = new Color32(22, 86, 92, 255), green = new Color32(40, 90, 60, 255);
        float c = (w - 1) * 0.5f;
        int[] top = new int[w], bottom = new int[w];
        for (int x = 0; x < w; x++)
        {
            float u = (x - c) / c;
            float half = (h * 0.5f - 0.5f) * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u * u * u)) * (0.78f + 0.22f * (float)rng.NextDouble());
            top[x] = Mathf.RoundToInt(h * 0.5f + half);
            bottom[x] = Mathf.RoundToInt(h * 0.5f - half);
            for (int y = bottom[x]; y < top[x] && y >= 0 && y < h; y++)
                px[y * w + x] = (y == top[x] - 1 || y == bottom[x]) ? edge : dark;
        }
        // Sheen: short coloured streaks across the slick.
        for (int s = 0; s < 4; s++)
        {
            int y = rng.Next(3, h - 3), x0 = rng.Next(6, w - 14), len = rng.Next(5, 11);
            Color32 col = s % 3 == 0 ? purple : s % 3 == 1 ? teal : green;
            for (int x = x0; x < x0 + len && x < w; x++)
                if (y < top[x] - 1 && y > bottom[x]) px[y * w + x] = col;
        }
        Texture2D t = NewTexture(w, h);
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
    }
}
