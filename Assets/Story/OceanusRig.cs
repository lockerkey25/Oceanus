using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// A Live2D-style puppet of Oceanus, made from the layers of her drawing (Resources/Oceanus/rig_*):
//   back hair, middle hair, face and shoulders, front hair.
// With Rope Hair on, the middle and front hair are cut into separate locks that each swing on their own
// rope (HairRopes). The other layers (and all four with it off) are fine meshes that bend every frame:
//   - hair: floats like it's under water: each strand sways slowly from its root, a bend travels down
//     to the tip, a current pushes it all one way and then the other, and it trails head movements;
//   - head: slow turns and tilts, following the mouse a little, with the middle of the face moving
//     more than its edges so it reads as turning;
//   - breathing in the chest and shoulders, and now and then her eyes narrow (rig_face_glare).
// Depth: the layers shift against each other as she turns, cast soft shadows on the layers behind,
// and the far hair is dimmer and bluer.
// All positions below are in the drawing's own pixels (640 x 360, from the top left).
public class OceanusRig : MonoBehaviour
{
    [Header("Rope hair")]
    [Tooltip("The middle and front hair as separate locks on ropes. Off = bend each layer as one picture.")]
    public bool ropeHair = true;
    [Tooltip("The slow swing of a whole lock (radians each joint can bend).")]
    public float ropeSway = 0.11f;
    [Tooltip("The curl that runs down to the tip.")]
    public float ropeCurl = 0.17f;
    [Tooltip("How hard the drifting current pushes.")]
    public float ropeCurrent = 0.07f;
    [Tooltip("Higher = snappier and stiffer, lower = looser, with more lag and overshoot.")]
    public float ropeStiffness = 1f;
    [Tooltip("How much the locks trail behind when her head moves.")]
    public float ropeHeadDrag = 0.012f;
    [Header("Hair")]
    [Tooltip("How far the hair tips swing, in drawing pixels, for the back, middle and front hair.")]
    public Vector3 hairSwing = new Vector3(17f, 27f, 24f);
    [Tooltip("How fast the hair sways.")]
    public float hairSpeed = 1.35f;
    [Tooltip("How much the tips trail behind head movements.")]
    public float hairLag = 2.2f;
    [Header("Head")]
    public float turnAmount = 1.5f;
    [Tooltip("How much she follows the mouse (0 = only her own slow movement).")]
    [Range(0f, 1f)] public float followMouse = 0.6f;
    public float breathPixels = 3.2f;
    [Tooltip("How far she floats up and down while idle, in drawing pixels.")]
    public float floatPixels = 4f;
    [Header("Eyes")]
    [Tooltip("Her irises follow what she watches, a moment late, behind her eyelids. Off: the face as drawn.")]
    public bool showIrises = true;
    [Header("Depth")]
    [Tooltip("Sideways shift between layers when she turns, in drawing pixels: back, middle, face, front.")]
    public Vector4 layerShift = new Vector4(-4.5f, -2f, 0.5f, 3.5f);
    public Color backTint = new Color(0.72f, 0.73f, 0.96f, 1f);
    public Color midTint = new Color(0.86f, 0.87f, 1f, 1f);
    public Color shadowColor = new Color(0.07f, 0.04f, 0.26f, 0.38f);   // blue-purple, never black

    const float W = 640f, H = 360f, Ppu = 72f;          // the layer art is drawn at 2x: 1280 x 720
    const int Cols = 48, Rows = 27;
    const float EdgeBleed = 62f;         // the layers carry on this far past their edge (mirrored), so swaying never uncovers it
    static readonly Vector2 Roots = new Vector2(320f, 150f);    // where the hair grows from
    static readonly Vector2 Neck = new Vector2(320f, 265f);     // the head turns about here
    static readonly Vector2 Face = new Vector2(320f, 182f);

    enum Kind { Hair, Body }

    class Part
    {
        public Kind kind;
        public int depth;                    // 0 back .. 3 front
        public float swing, phase;
        public Color tint = Color.white;
        public SpriteRenderer renderer, shadow;
        public readonly List<Sprite[]> looks = new List<Sprite[]>();   // each look: two buffers that take turns
        public Sprite[] shadows;             // its soft silhouette (rig_*_shadow), same mesh
        public int look, back;
        public Vector3[] moved;
        public Vector2[] uv;                 // where each mesh point reads the picture (never moves)
    }

    readonly List<Part> parts = new List<Part>();
    HairRopes ropes;
    OceanusEyes eyes;
    // The colour she is before light finds her (black, or the deep water she comes out of).
    [System.NonSerialized] public Color dim = Color.black;
    Vector2[] grid;                          // vertices in texture pixels
    float yaw, pitch, yawSpeed, pitchSpeed;
    Vector2 head, lag, lagSpeed;
    float roll, breath;
    float glareAt = 5f, glareUntil;
    float reveal = 1f;
    public bool Ready => parts.Count > 0;

    // For the fight: where she looks (-1..1 across and up the screen; null = on her own), and her anger.
    [System.NonSerialized] public Vector2? lookAt;
    float angerUntil, anger, sin, cos = 1f, time;

    // Pain: eyes narrowed, hair thrashing and her head shuddering for a while.
    public void Anger(float seconds) => angerUntil = Mathf.Max(angerUntil, Time.time + seconds);

    // Where a point of the drawing (640 x 360, from the top left) is right now in the world, on the
    // given layer (0 back, 1 middle, 2 face, 3 front), so things can ride the moving hair.
    public Vector3 ArtToWorld(Vector2 art, int depth)
    {
        Part p = null;
        foreach (Part candidate in parts) if (candidate.depth == depth) p = candidate;
        Vector2 d = p != null ? Displace(p, art.x, art.y) : ropes != null ? ropes.Follow(art, depth) - art : Vector2.zero;
        return transform.TransformPoint(new Vector3((art.x + d.x - W * 0.5f) * 2f / Ppu, (H * 0.5f - art.y - d.y) * 2f / Ppu, 0f));
    }

    // Yanks the lock of hair at this point of the drawing (rope hair only).
    public void Tug(Vector2 art, int depth, float strength = 2.5f) => ropes?.Tug(art, depth, strength);

    // Takes over the lock at this point of the drawing, to sweep it (null without rope hair).
    public HairRopes.Lock Grab(Vector2 art, int depth) => ropes?.Grab(art, depth);

    // Where a drawing point that has already been moved (a lock's joint) is in the world.
    public Vector3 PlacedToWorld(Vector2 art) =>
        transform.TransformPoint(new Vector3((art.x - W * 0.5f) * 2f / Ppu, (H * 0.5f - art.y) * 2f / Ppu, 0f));

    // 0 = black, 1 = full colour (the fade out of the dark).
    public void SetReveal(float k) => reveal = k;
    // How far out of the dark she is (what's caught in her hair appears with her).
    public float Revealed => reveal;

    public bool Build()
    {
        if (Resources.Load<Texture2D>("Oceanus/rig_back") == null) return false;
        grid = new Vector2[(Cols + 1) * (Rows + 1)];
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
                grid[y * (Cols + 1) + x] = new Vector2(W * 2f * x / Cols, H * 2f * y / Rows);
        var tris = new ushort[Cols * Rows * 6];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int a = y * (Cols + 1) + x, t = (y * Cols + x) * 6;
                tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + Cols + 1); tris[t + 2] = (ushort)(a + 1);
                tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + Cols + 1); tris[t + 5] = (ushort)(a + Cols + 2);
            }

        //     name           kind       depth swing        phase tint      sorting  shadow
        Add(new[] { "back" }, Kind.Hair, 0, hairSwing.x, 0f, backTint, 0, false, tris);
        if (ropeHair) ropes = HairRopes.Build(transform);
        if (ropes == null) Add(new[] { "mid" }, Kind.Hair, 1, hairSwing.y, 2.1f, midTint, 10, true, tris);
        // With living eyes the face has holes where they are, and they sit on a layer just behind it.
        if (showIrises && Resources.Load<Texture2D>("Oceanus/rig_face_open") != null &&
            Resources.Load<Texture2D>("Oceanus/rig_face_glare_open") != null)
            eyes = OceanusEyes.Build(transform, 19);
        Add(new[] { "face", "face_glare" }, Kind.Body, 2, 0f, 0f, Color.white, 20, true, tris, eyes != null ? "_open" : "");
        if (ropes == null) Add(new[] { "front" }, Kind.Hair, 3, hairSwing.z, 4.2f, Color.white, 40, true, tris);
        // If Unity refused a mesh, that layer would draw as nothing: report it so the flat art is used.
        foreach (Part p in parts)
            foreach (Sprite[] pair in p.looks)
                if (pair[0].vertices.Length != grid.Length || pair[1].vertices.Length != grid.Length)
                {
                    Debug.LogError("OceanusRig: the layer meshes weren't accepted; showing the flat drawing.");
                    return false;
                }
        return parts.Count > 0;
    }

    // `cut`: the ending of a version of the art to draw instead (its normal map stays the plain one's).
    void Add(string[] names, Kind kind, int depth, float swing, float phase, Color tint, int order, bool castsShadow, ushort[] tris,
             string cut = "")
    {
        Part p = new Part { kind = kind, depth = depth, swing = swing, phase = phase, tint = tint, moved = new Vector3[grid.Length] };
        foreach (string name in names)
        {
            Texture2D art = Resources.Load<Texture2D>("Oceanus/rig_" + name + cut);
            Texture2D normal = Resources.Load<Texture2D>("Oceanus/rig_" + name + "_n");
            if (art == null) continue;
            art.wrapMode = TextureWrapMode.Mirror;
            if (normal != null) normal.wrapMode = TextureWrapMode.Mirror;
            var secondary = normal != null ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } } : null;
            var buffers = new Sprite[2];
            for (int b = 0; b < 2; b++)
            {
                buffers[b] = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, 0.5f), Ppu, 0,
                                           SpriteMeshType.FullRect, Vector4.zero, false, secondary);
                buffers[b].name = "rig_" + name;
                buffers[b].OverrideGeometry(grid, tris);
            }
            p.looks.Add(buffers);
        }
        if (p.looks.Count == 0) return;
        p.renderer = NewRenderer("rig " + names[0], order);
        p.renderer.sprite = p.looks[0][0];
        Texture2D soft = castsShadow ? Resources.Load<Texture2D>("Oceanus/rig_" + names[0] + "_shadow") : null;
        if (soft != null)
        {
            soft.wrapMode = TextureWrapMode.Mirror;
            // Its blurred silhouette, dark and a little lower, just behind: a soft shadow on what's behind.
            p.shadows = new Sprite[2];
            for (int b = 0; b < 2; b++)
            {
                p.shadows[b] = Sprite.Create(soft, new Rect(0, 0, soft.width, soft.height), new Vector2(0.5f, 0.5f), Ppu, 0, SpriteMeshType.FullRect);
                p.shadows[b].OverrideGeometry(grid, tris);
            }
            p.shadow = NewRenderer("shadow " + names[0], order - 1);
            p.shadow.sprite = p.shadows[0];
        }
        // The outer points sit EdgeBleed further out and read the picture mirrored there.
        p.uv = p.looks[0][0].uv;
        for (int i = 0; i < grid.Length; i++)
        {
            int column = i % (Cols + 1), row = i / (Cols + 1);
            if (column == 0) p.uv[i].x -= EdgeBleed / W; else if (column == Cols) p.uv[i].x += EdgeBleed / W;
            if (row == 0) p.uv[i].y -= EdgeBleed / H; else if (row == Rows) p.uv[i].y += EdgeBleed / H;
        }
        parts.Add(p);
    }

    SpriteRenderer NewRenderer(string name, int order)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject(name).AddComponent<SpriteRenderer>());
        r.transform.SetParent(transform, false);
        r.sortingOrder = order;
        return r;
    }

    void OnDestroy()
    {
        ropes?.Destroy();
        eyes?.Destroy();
        foreach (Part p in parts)
        {
            foreach (Sprite[] pair in p.looks)
                foreach (Sprite s in pair) if (s != null) Destroy(s);
            if (p.shadows != null)
                foreach (Sprite s in p.shadows) if (s != null) Destroy(s);
        }
    }

    static float Smooth(float from, float to, float x)
    {
        float k = Mathf.Clamp01((x - from) / (to - from));
        return k * k * (3f - 2f * k);
    }

    void LateUpdate()
    {
        if (parts.Count == 0) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        float t = Time.time;

        // Where the head wants to look: its own slow wander, plus a little towards the mouse.
        float wantYaw = Mathf.Sin(t * 0.23f) * 0.55f + Mathf.Sin(t * 0.61f + 1.3f) * 0.2f;
        float wantPitch = Mathf.Sin(t * 0.31f + 2f) * 0.35f;
        Mouse mouse = Mouse.current;
        if (lookAt.HasValue)
        {
            wantYaw = Mathf.Lerp(wantYaw, Mathf.Clamp(lookAt.Value.x, -1f, 1f), 0.8f);
            wantPitch = Mathf.Lerp(wantPitch, Mathf.Clamp(-lookAt.Value.y, -1f, 1f), 0.8f);
        }
        else if (mouse != null && followMouse > 0f && Screen.width > 0)
        {
            Vector2 m = mouse.position.ReadValue();
            wantYaw = Mathf.Lerp(wantYaw, Mathf.Clamp(m.x / Screen.width * 2f - 1f, -1f, 1f), followMouse);
            wantPitch = Mathf.Lerp(wantPitch, Mathf.Clamp(1f - m.y / Screen.height * 2f, -1f, 1f), followMouse);
        }
        yaw = Mathf.SmoothDamp(yaw, wantYaw * turnAmount, ref yawSpeed, 0.7f);
        pitch = Mathf.SmoothDamp(pitch, wantPitch * turnAmount, ref pitchSpeed, 0.7f);
        breath = Mathf.Sin(t * 1.35f);
        anger = Mathf.MoveTowards(anger, t < angerUntil ? 1f : 0f, dt * 2.5f);
        head = new Vector2(yaw * 3.2f, pitch * 2.2f - breath * breathPixels * 0.6f)
             + new Vector2(Mathf.Sin(t * 31f), Mathf.Cos(t * 27f)) * anger * 1.1f;
        time += dt * (1f + anger * 1.3f);      // the waves run faster when she's hurting
        roll = (yaw * 0.9f + Mathf.Sin(t * 0.4f) * 0.35f) * Mathf.Deg2Rad;
        // The whole of her floats gently, as if hanging in the water.
        transform.localPosition = new Vector3(Mathf.Sin(t * 0.47f) * 0.5f, Mathf.Sin(t * 0.9f), 0f) * (floatPixels * 2f / Ppu * OceanusStage.WorldScale);
        // A loose spring follows the head: the difference is how far the hair tips trail.
        if (dt > 0f)
        {
            lagSpeed += ((head - lag) * 14f - lagSpeed * 2.6f) * dt;
            lag += lagSpeed * dt;
        }

        // Now and then her eyes narrow.
        if (t > glareAt) { glareUntil = t + Random.Range(0.6f, 1.4f); glareAt = t + Random.Range(4.5f, 8.5f); }
        bool glare = t < glareUntil || t < angerUntil;

        sin = Mathf.Sin(roll); cos = Mathf.Cos(roll);
        foreach (Part p in parts)
        {
            for (int i = 0; i < grid.Length; i++)
            {
                // The point in drawing pixels (y down).
                float x = grid[i].x * 0.5f, y = H - grid[i].y * 0.5f;
                Vector2 d = Displace(p, x, y);
                if (x <= 0f) d.x -= EdgeBleed; else if (x >= W) d.x += EdgeBleed;
                if (y <= 0f) d.y -= EdgeBleed; else if (y >= H) d.y += EdgeBleed;
                p.moved[i] = new Vector3((x + d.x - W * 0.5f) * 2f / Ppu, (H * 0.5f - y - d.y) * 2f / Ppu, 0f);
            }
            Apply(p, p.kind == Kind.Body && glare && p.looks.Count > 1 ? 1 : 0);
        }
        UpdateEyes(dt, glare);
        ropes?.Update(new HairRopes.Pose
        {
            dim = dim,
            time = time * hairSpeed / 1.35f, dt = dt, yaw = yaw, pitch = pitch, roll = roll, head = head,
            anger = anger, reveal = reveal, layerShift = layerShift, midTint = midTint, shadowColor = shadowColor
        }, new HairRopes.Motion
        {
            sway = ropeSway, curl = ropeCurl, current = ropeCurrent, stiffness = ropeStiffness, headDrag = ropeHeadDrag
        });
    }

    void UpdateEyes(float dt, bool glare)
    {
        if (eyes == null) return;
        Part face = null;
        foreach (Part p in parts) if (p.kind == Kind.Body) face = p;
        if (face == null) return;
        // Watching the turtle if told to; otherwise the mouse, or a slow wander of their own.
        Vector2 watch = lookAt ?? new Vector2(yaw / Mathf.Max(0.1f, turnAmount), -pitch / Mathf.Max(0.1f, turnAmount));
        Color c = Color.Lerp(dim, face.tint, reveal); c.a = 1f;
        eyes.Update(watch, glare ? 1 : 0, dt, art => Displace(face, art.x, art.y), c);
    }

    // How far a point of a layer has moved this frame, in drawing pixels (y down).
    Vector2 Displace(Part p, float x, float y)
    {
        // Distance from the roots. Upwards counts for more: the screen ends sooner there, and the top
        // strands would otherwise look stiff.
        float up = (y - Roots.y) * (y < Roots.y ? 1.65f : 1f);
        float r = Mathf.Sqrt((x - Roots.x) * (x - Roots.x) + up * up);
        // Hair is fixed to the head near the scalp (so it never slides off it) and free further out.
        float tip = p.kind == Kind.Hair ? Smooth(72f, 235f, r) : 0f;
        float shift = p.kind == Kind.Hair ? Mathf.Lerp(layerShift[2], layerShift[p.depth], tip) : layerShift[p.depth];
        float dx = yaw * shift, dy = pitch * shift * 0.6f;

        // Head movement: the head turns about the neck; shoulders stay put, far hair moves less.
        float onHead = p.kind == Kind.Body ? 1f - Smooth(235f, 295f, y) : 0f;
        if (p.kind == Kind.Hair) onHead = 1f - tip;
        if (onHead > 0f)
        {
            float rx = x - Neck.x, ry = y - Neck.y;
            dx += (rx * cos - ry * sin - rx + head.x) * onHead;
            dy += (rx * sin + ry * cos - ry + head.y) * onHead;
        }

        // Turning: the middle of the face (and the hair over it) slides further than its edges.
        if (p.depth >= 2)
        {
            float fx = (x - Face.x) / 62f, fy = (y - Face.y) / 78f;
            float bulge = Mathf.Exp(-(fx * fx + fy * fy));
            dx += yaw * 3.6f * bulge;
            dy += pitch * 2.4f * bulge;
        }

        if (p.kind == Kind.Body)
        {
            float chest = Smooth(255f, 345f, y);
            dy -= breath * breathPixels * chest;
            dx += (x - Face.x) / 130f * breath * breathPixels * 0.5f * chest;   // the shoulders widen
        }
        else if (tip > 0f)
        {
            // Under water: soft hair with nothing stiffening it. All measured from the roots, so the
            // further along a strand, the further it swings and the later it follows.
            float angle = Mathf.Atan2(y - Roots.y, x - Roots.x);      // which strand (whole multiples only below)
            float inv = 1f / Mathf.Max(Mathf.Sqrt((x - Roots.x) * (x - Roots.x) + (y - Roots.y) * (y - Roots.y)), 1f);
            float outX = (x - Roots.x) * inv, outY = (y - Roots.y) * inv;
            float flow = time * hairSpeed + p.phase;
            float sway = Mathf.Sin(flow * 0.9f - r * 0.010f + angle) * 0.7f;           // the whole strand, slowly
            float bend = Mathf.Sin(flow * 1.9f - r * 0.026f + angle * 3f + 1.7f) * 0.42f;   // a curl running to the tip
            float stretch = Mathf.Sin(flow * 0.7f - r * 0.016f + angle * 2f) * 0.22f;
            float amp = p.swing * tip * (0.8f + 0.45f * Smooth(170f, 340f, r)) * (1f + anger * 0.55f);
            // The current: drifts all the hair one way, then back, lifting a little as it goes.
            float current = Mathf.Sin(time * hairSpeed * 0.42f - r * 0.006f + p.phase * 0.25f);
            float lift = Mathf.Sin(time * hairSpeed * 0.63f - r * 0.009f + angle + p.phase * 0.5f);
            float across = sway + bend;
            dx += (-outY * across + outX * stretch + current * 0.45f) * amp + (lag.x - head.x) * hairLag * tip;
            dy += (outX * across + outY * stretch + lift * 0.22f) * amp + (lag.y - head.y) * hairLag * tip;
        }
        return new Vector2(dx, dy);
    }

    void Apply(Part p, int look)
    {
        p.look = look;
        p.back = 1 - p.back;
        Sprite target = p.looks[look][p.back];
        var moved = new NativeArray<Vector3>(p.moved, Allocator.Temp);
        var uv = new NativeArray<Vector2>(p.uv, Allocator.Temp);
        SpriteMesh.Bend(target, moved, uv);
        if (p.shadow != null) SpriteMesh.Bend(p.shadows[p.back], moved, uv);
        moved.Dispose();
        uv.Dispose();
        p.renderer.sprite = target;
        Color c = Color.Lerp(dim, p.tint, reveal); c.a = 1f;
        p.renderer.color = c;
        if (p.shadow != null)
        {
            p.shadow.sprite = p.shadows[p.back];
            Color s = shadowColor; s.a *= reveal;
            p.shadow.color = s;
            p.shadow.transform.localPosition = new Vector3(yaw * -0.05f, -0.11f, 0f);
        }
    }
}
