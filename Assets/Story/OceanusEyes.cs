using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.U2D;

// Oceanus's eyes, in layers. Her face is drawn with the inside of each eye cut out (rig_face_open), so the
// lids and eye sockets stay in front; behind it sits the plain of each eye with a full round iris (the pale
// disc) that slides after whatever she is watching, a moment late. As in the drawing, the iris never
// touches the lids: a margin of the plain eye shows between them. The shapes come from
// Resources/Oceanus/eyes.json (Tools/oceanus_eyes.py). Each eye is a little mesh that moves with her face,
// lit by the face's own normal map. Built and driven by OceanusRig. Positions are in drawing pixels
// (640 x 360, from the top left); the art itself is twice that. The circle is drawn, and moves, in whole
// drawing pixels, so it is as blocky as the rest of her.
public class OceanusEyes
{
    [Serializable] class Eye { public int x, y, w, h, iris, white; public string shape, show; public float cx, cy, r; }
    [Serializable] class Look { public Eye[] eyes; }
    [Serializable] class Box { public int x, y, w, h; }
    [Serializable] class FileData { public Look[] looks; public Box[] boxes; }

    const int Cols = 4, Rows = 2;
    const float Ppu = 72f;
    // The furthest the iris slides, in drawing pixels.
    static readonly Vector2 Reach = new Vector2(4.6f, 1.8f);
    // The art's pixel: this many texture pixels across.
    const int Block = 2;

    class Socket
    {
        public Box box;
        public Texture2D picture;
        public Color32[] pixels;
        public SpriteRenderer renderer;
        public Sprite[][] sprites;                          // [look][two that take turns]
        public Vector2[] uv;
        public Vector3[] moved;
    }

    FileData data;
    readonly Socket[] sockets = new Socket[2];
    Vector2 gaze, speed;
    Vector2 drawnShift = new Vector2(999f, 999f);
    int back, drawnLook = -1;

    // Null if the eye data is missing.
    public static OceanusEyes Build(Transform parent, int order)
    {
        TextAsset file = Resources.Load<TextAsset>("Oceanus/eyes");
        if (file == null) return null;
        FileData data = JsonUtility.FromJson<FileData>(file.text);
        if (data == null || data.looks == null || data.looks.Length == 0 || data.boxes == null || data.boxes.Length < 2) return null;
        OceanusEyes eyes = new OceanusEyes { data = data };
        for (int i = 0; i < 2; i++) eyes.sockets[i] = eyes.Make(parent, order, i);
        return eyes;
    }

    Socket Make(Transform parent, int order, int index)
    {
        Box box = data.boxes[index];
        Socket s = new Socket { box = box };
        s.picture = new Texture2D(box.w, box.h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        s.pixels = new Color32[box.w * box.h];
        s.picture.SetPixels32(s.pixels);
        s.picture.Apply();
        var grid = new Vector2[(Cols + 1) * (Rows + 1)];
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
                grid[y * (Cols + 1) + x] = new Vector2(box.w * (float)x / Cols, box.h * (float)y / Rows);
        var tris = new ushort[Cols * Rows * 6];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int a = y * (Cols + 1) + x, t = (y * Cols + x) * 6;
                tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + Cols + 1); tris[t + 2] = (ushort)(a + 1);
                tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + Cols + 1); tris[t + 5] = (ushort)(a + Cols + 2);
            }
        s.sprites = new Sprite[data.looks.Length][];
        for (int look = 0; look < data.looks.Length; look++)
        {
            Texture2D normal = Resources.Load<Texture2D>("Oceanus/eye_" + look + "_" + index + "_n");
            var extra = normal != null ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } } : null;
            s.sprites[look] = new Sprite[2];
            for (int b = 0; b < 2; b++)
            {
                s.sprites[look][b] = Sprite.Create(s.picture, new Rect(0, 0, box.w, box.h), new Vector2(0.5f, 0.5f), Ppu, 0,
                                                   SpriteMeshType.FullRect, Vector4.zero, false, extra);
                s.sprites[look][b].OverrideGeometry(grid, tris);
            }
        }
        s.uv = s.sprites[0][0].uv;
        s.moved = new Vector3[grid.Length];
        s.renderer = LitSprites.Apply(new GameObject("Iris " + index).AddComponent<SpriteRenderer>());
        s.renderer.transform.SetParent(parent, false);
        s.renderer.transform.localPosition = new Vector3(0f, 0f, -0.005f);     // over the face's own shadow
        s.renderer.sortingOrder = order;
        s.renderer.sprite = s.sprites[0][0];
        return s;
    }

    // watch: where to look, -1..1 across and up. look: which face is showing. move: how far the face has
    // carried a point of the drawing. colour: the face's own tint (so the patches fade in with it).
    public void Update(Vector2 watch, int look, float dt, Func<Vector2, Vector2> move, Color colour)
    {
        watch = new Vector2(Mathf.Clamp(watch.x, -1f, 1f), Mathf.Clamp(watch.y, -1f, 1f));
        gaze = Vector2.SmoothDamp(gaze, watch, ref speed, 0.45f, Mathf.Infinity, Mathf.Max(0.0001f, dt));
        look = Mathf.Clamp(look, 0, data.looks.Length - 1);
        var wanted = new Vector2(gaze.x * Reach.x, -gaze.y * Reach.y) * Block;   // texture pixels, y down
        // A step at a time, one drawing pixel each, and not flickering between two.
        Vector2 shift = drawnShift;
        if (Mathf.Abs(wanted.x - shift.x) > Block * 0.65f) shift.x = Snap(wanted.x);
        if (Mathf.Abs(wanted.y - shift.y) > Block * 0.65f) shift.y = Snap(wanted.y);
        bool redraw = look != drawnLook || shift != drawnShift;
        if (redraw) { drawnLook = look; drawnShift = shift; }
        back = 1 - back;
        for (int i = 0; i < 2; i++)
        {
            Socket s = sockets[i];
            if (redraw) Paint(s, data.looks[look].eyes[i], drawnShift);
            for (int v = 0; v < s.moved.Length; v++)
            {
                int column = v % (Cols + 1), row = v / (Cols + 1);
                // Rows count up from the bottom of the box.
                Vector2 art = new Vector2(s.box.x + s.box.w * (float)column / Cols, s.box.y + s.box.h * (1f - (float)row / Rows)) * 0.5f;
                Vector2 at = art + move(art);
                s.moved[v] = new Vector3((at.x - 320f) * 2f / Ppu, (180f - at.y) * 2f / Ppu, 0f);
            }
            Sprite target = s.sprites[look][back];
            var positions = new NativeArray<Vector3>(s.moved, Allocator.Temp);
            var uv = new NativeArray<Vector2>(s.uv, Allocator.Temp);
            SpriteMesh.Bend(target, positions, uv);
            positions.Dispose();
            uv.Dispose();
            s.renderer.sprite = target;
            s.renderer.color = colour;
        }
    }

    // The eye behind the lids: plain, with the round iris where it has slid to.
    static void Paint(Socket s, Eye eye, Vector2 shift)
    {
        Array.Clear(s.pixels, 0, s.pixels.Length);
        Color32 iris = Rgb(eye.iris), white = Rgb(eye.white);
        float cx = Snap(eye.cx) + shift.x, cy = Snap(eye.cy) + shift.y, r2 = eye.r * eye.r;
        for (int y = 0; y < eye.h; y++)
            for (int x = 0; x < eye.w; x++)
            {
                if (eye.shape[y * eye.w + x] != '1') continue;
                // Decided once for the whole art pixel this texture pixel belongs to.
                float dx = (eye.x + x) / Block * Block + Block * 0.5f - cx, dy = (eye.y + y) / Block * Block + Block * 0.5f - cy;
                int px = eye.x - s.box.x + x, py = eye.y - s.box.y + y;
                bool open = eye.show == null || eye.show.Length != eye.shape.Length || eye.show[y * eye.w + x] == '1';
                s.pixels[(s.box.h - 1 - py) * s.box.w + px] = open && dx * dx + dy * dy < r2 ? iris : white;
            }
        s.picture.SetPixels32(s.pixels);
        s.picture.Apply();
    }

    static float Snap(float texels) => Mathf.Round(texels / Block) * Block;

    static Color32 Rgb(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);

    public void Destroy()
    {
        foreach (Socket s in sockets)
        {
            if (s == null) continue;
            foreach (Sprite[] pair in s.sprites)
                foreach (Sprite sprite in pair) if (sprite != null) UnityEngine.Object.Destroy(sprite);
            if (s.picture != null) UnityEngine.Object.Destroy(s.picture);
        }
    }
}
