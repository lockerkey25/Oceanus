using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.U2D;

// Oceanus's hair as separate locks (Resources/Oceanus/strands, cut from her middle and front hair),
// each hanging on its own rope, like the hair of a Live2D VTuber model under water:
//   - a rope is a chain of joints along the lock, from the roots to beyond the screen edge;
//   - every joint is a soft spring around its drawn direction. The water pushes it (a slow sway of the
//     whole lock, a curl running to the tip, a drifting current) and her head moving drags it behind,
//     and because each joint also follows the one before it, motion travels down the lock, lags,
//     overshoots and settles;
//   - the lock's drawing is a mesh bound to the joints, so it bends smoothly with them.
// All positions are in the drawing's pixels (640 x 360, from the top left). Built and driven by OceanusRig.
public class HairRopes
{
    [System.Serializable] class PieceData
    {
        public string name, parent;
        public int depth, order, x, y, w, h;        // x, y: top-left in the layer art (1280 x 720)
        public float[] chain, verts, share;         // share / near: two per mesh point
        public int[] tris, near;                    // near: the joined pieces it also follows (-1 = none)
    }
    [System.Serializable] class FileData { public PieceData[] pieces; }

    // What the rig tells the ropes each frame.
    public struct Pose
    {
        public float time, dt, yaw, pitch, anger, reveal, roll;
        public Vector2 head;                         // how far her head has moved
        public Vector4 layerShift;
        public Color midTint, shadowColor, dim;
    }

    public struct Motion
    {
        public float sway, curl, current, stiffness, headDrag;
    }

    const float Joint = 11f;                         // spacing of the joints
    const float Step = 1f / 60f;
    const int Binds = 6;                             // joints each mesh point listens to
    const float Ppu = 72f;
    static readonly Vector2 Roots = new Vector2(320f, 150f), Neck = new Vector2(320f, 265f), Face = new Vector2(320f, 182f);

    class Rope
    {
        public PieceData data;
        public Rope parent;
        public int fork;                             // the parent's joint this one grows from
        public float phase;
        public float tuned;                          // the length its motion is set for: what can be seen of it
        public Vector2[] rest, now, drawn;
        public float[] along, free, angle, speed, cos, sin;
        public Vector2[] points;                     // the mesh at rest
        public int[] start;                          // where each point's bindings begin in the lists below
        public Rope[] mate;                          // whose joint each binding is (its own, or a joined lock's)
        public int[] joint;
        public float[] weight, bulge, end;           // end: how near the lock's tip each point is
        public Vector2[] normal;                     // across the lock, at each joint
        // A sweep: the whole lock swung about its roots (HairRopes.Lock).
        public float[] swung;
        public float swingTo, detach, glow;
        public Color glowColor;
        public bool grabbed;
        public int restOrder, restShadowOrder;
        public SpriteRenderer renderer, shadow;
        public readonly Sprite[] skin = new Sprite[2], shade = new Sprite[2];
        public Vector3[] moved;
        public Vector2[] uv;                         // where each mesh point reads the picture (never moves)
    }

    readonly List<Rope> ropes = new List<Rope>();    // parents before their branches
    float behind, clock;
    int buffer;
    Vector2 rootWas, rootSpeed;
    bool started;

    // Null if the pieces are missing or Unity won't take their meshes.
    public static HairRopes Build(Transform parent)
    {
        TextAsset file = Resources.Load<TextAsset>("Oceanus/strands/strands");
        if (file == null) return null;
        FileData data = JsonUtility.FromJson<FileData>(file.text);
        if (data == null || data.pieces == null || data.pieces.Length == 0) return null;

        HairRopes hair = new HairRopes();
        for (int i = 0; i < data.pieces.Length; i++)
        {
            Rope rope = hair.Make(data.pieces[i], parent, i);
            if (rope == null) { hair.Destroy(); return null; }
            hair.ropes.Add(rope);
        }
        foreach (Rope r in hair.ropes) Bind(r, hair.ropes);          // while still in the file's order
        foreach (Rope r in hair.ropes)
        {
            if (string.IsNullOrEmpty(r.data.parent)) continue;
            r.parent = hair.ropes.Find(o => o.data.name == r.data.parent);
            if (r.parent == null) continue;
            r.fork = Nearest(r.parent.rest, r.rest[0]);
            r.phase = r.parent.phase + 0.7f;
        }
        // Branches move after what they grow from.
        hair.ropes.Sort((a, b) => (a.parent != null ? 1 : 0).CompareTo(b.parent != null ? 1 : 0));
        return hair;
    }

    Rope Make(PieceData d, Transform parent, int index)
    {
        Texture2D art = Resources.Load<Texture2D>("Oceanus/strands/" + d.name);
        if (art == null) return null;
        Texture2D normal = Resources.Load<Texture2D>("Oceanus/strands/" + d.name + "_n");
        Texture2D soft = Resources.Load<Texture2D>("Oceanus/strands/" + d.name + "_shadow");
        // The three side locks are drawn joined at the base, so they move nearly together there.
        bool side = d.name.StartsWith("side_");
        float phase = side ? (d.name.EndsWith("_r") ? 3.9f : 0.8f) + 0.4f * (d.name[5] - 'a') : index * 2.4f;
        Rope r = new Rope { data = d, phase = phase };

        // The joints, evenly along the lock.
        var path = new List<Vector2>();
        for (int i = 0; i + 1 < d.chain.Length; i += 2) path.Add(new Vector2(d.chain[i], d.chain[i + 1]));
        var joints = new List<Vector2> { path[0] };
        float left = Joint;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 from = path[i - 1];
            float length = Vector2.Distance(from, path[i]);
            while (length >= left)
            {
                from = Vector2.MoveTowards(from, path[i], left);
                joints.Add(from);
                length -= left;
                left = Joint;
            }
            left -= length;
        }
        int n = joints.Count;
        r.rest = joints.ToArray();
        r.now = joints.ToArray();
        r.drawn = joints.ToArray();
        r.along = new float[n]; r.free = new float[n]; r.angle = new float[n]; r.speed = new float[n];
        r.cos = new float[n]; r.sin = new float[n];
        for (int i = 1; i < n; i++) r.along[i] = r.along[i - 1] + Vector2.Distance(r.rest[i - 1], r.rest[i]);
        // The chain's last stretch runs on out of sight (so the end never swings into view). The motion is
        // paced by the part before it plus a little, as if the lock stopped just past the screen edge.
        float beyond = path.Count > 1 ? Vector2.Distance(path[path.Count - 2], path[path.Count - 1]) : 0f;
        r.tuned = Mathf.Max(Joint, r.along[n - 1] - Mathf.Max(0f, beyond - 80f));
        bool branch = !string.IsNullOrEmpty(d.parent);
        for (int i = 0; i < n; i++)
        {
            // Held at the scalp, free further out; a branch loosens from its fork.
            r.free[i] = branch ? Smooth(0f, 60f, r.along[i])
                      : Smooth(side ? 90f : 62f, side ? 240f : 165f, FromRoots(r.rest[i]));
            if (i > 0 && !branch) r.free[i] = Mathf.Max(r.free[i], r.free[i - 1]);
        }

        r.swung = new float[n];
        r.normal = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 along = (r.rest[Mathf.Min(n - 1, i + 1)] - r.rest[Mathf.Max(0, i - 1)]).normalized;
            r.normal[i] = new Vector2(-along.y, along.x);
        }

        // The mesh at rest.
        int count = d.verts.Length / 2;
        r.points = new Vector2[count];
        r.bulge = new float[count];
        r.end = new float[count];
        r.moved = new Vector3[count];
        var grid = new Vector2[count];
        for (int v = 0; v < count; v++)
        {
            grid[v] = new Vector2(d.verts[v * 2], d.verts[v * 2 + 1]);
            Vector2 p = new Vector2((d.x + grid[v].x) * 0.5f, (d.y + d.h - grid[v].y) * 0.5f);
            r.points[v] = p;
            r.end[v] = Smooth(r.along[n - 1] - 60f, r.along[n - 1] - 10f, r.along[Nearest(r.rest, p)]);   // out of sight
            float fx = (p.x - Face.x) / 62f, fy = (p.y - Face.y) / 78f;
            r.bulge[v] = d.depth >= 2 ? Mathf.Exp(-(fx * fx + fy * fy)) : 0f;
        }
        var tris = new ushort[d.tris.Length];
        for (int i = 0; i < tris.Length; i++) tris[i] = (ushort)d.tris[i];

        // The pivot is the middle of the whole drawing, so the pieces line up with the other layers.
        Vector2 pivot = new Vector2((640f - d.x) / d.w, (d.h - (360f - d.y)) / d.h);
        var rect = new Rect(0, 0, d.w, d.h);
        var secondary = normal != null ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normal } } : null;
        for (int b = 0; b < 2; b++)
        {
            r.skin[b] = Sprite.Create(art, rect, pivot, Ppu, 0, SpriteMeshType.FullRect, Vector4.zero, false, secondary);
            r.skin[b].name = d.name;
            r.skin[b].OverrideGeometry(grid, tris);
            if (soft != null)
            {
                r.shade[b] = Sprite.Create(soft, rect, pivot, Ppu, 0, SpriteMeshType.FullRect);
                r.shade[b].OverrideGeometry(grid, tris);
            }
            if (r.skin[b].vertices.Length != count) return null;
        }
        r.uv = r.skin[0].uv;
        r.renderer = NewRenderer(parent, "lock " + d.name, d.order, index);
        r.renderer.sprite = r.skin[0];
        if (soft != null)
        {
            r.shadow = NewRenderer(parent, "shadow " + d.name, d.order - 1, index);
            r.shadow.sprite = r.shade[0];
        }
        return r;
    }

    static SpriteRenderer NewRenderer(Transform parent, string name, int order, int index)
    {
        SpriteRenderer s = LitSprites.Apply(new GameObject(name).AddComponent<SpriteRenderer>());
        s.transform.SetParent(parent, false);
        s.transform.localPosition = new Vector3(0f, 0f, -0.01f * index);     // later pieces lie on top
        s.sortingOrder = order;
        return s;
    }

    static float Smooth(float from, float to, float x)
    {
        float k = Mathf.Clamp01((x - from) / (to - from));
        return k * k * (3f - 2f * k);
    }

    // Upwards counts for more: the top locks are shorter on screen.
    static float FromRoots(Vector2 p)
    {
        float dx = p.x - Roots.x, dy = (p.y - Roots.y) * (p.y < Roots.y ? 1.65f : 1f);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    static int Nearest(Vector2[] joints, Vector2 p)
    {
        int found = 0;
        for (int i = 1; i < joints.Length; i++)
            if ((joints[i] - p).sqrMagnitude < (joints[found] - p).sqrMagnitude) found = i;
        return found;
    }

    // The closest joints to a point, weighted so the nearest count most.
    static void Bind(Vector2[] joints, Vector2 p, int[] which, float[] weights)
    {
        for (int k = 0; k < Binds; k++) { which[k] = 0; weights[k] = 0f; }
        for (int j = 0; j < joints.Length; j++)
        {
            float q = 1f / ((joints[j] - p).sqrMagnitude + 40f);
            float w = q * q * q;
            int low = 0;
            for (int k = 1; k < Binds; k++) if (weights[k] < weights[low]) low = k;
            if (w > weights[low]) { weights[low] = w; which[low] = j; }
        }
        // Fades the weakest to nothing, so a point doesn't jump as it changes which joints it uses.
        float floor = float.MaxValue, total = 0f;
        for (int k = 0; k < Binds; k++) floor = Mathf.Min(floor, weights[k]);
        for (int k = 0; k < Binds; k++) { weights[k] -= floor * 0.999f; total += weights[k]; }
        for (int k = 0; k < Binds; k++) weights[k] /= total;
    }

    // Binds each mesh point to the joints near it: its own lock's, plus those of the locks it is drawn
    // joined to (the more, the nearer the shared edge), so the two sides of a join move together.
    static void Bind(Rope r, List<Rope> byIndex)
    {
        PieceData d = r.data;
        int count = r.points.Length;
        r.start = new int[count + 1];
        var mates = new List<Rope>();
        var joints = new List<int>();
        var weights = new List<float>();
        var which = new int[Binds];
        var w = new float[Binds];
        for (int v = 0; v < count; v++)
        {
            r.start[v] = joints.Count;
            for (int m = -1; m < 2; m++)
            {
                Rope other = r;
                float share = 1f;
                if (m >= 0)
                {
                    if (d.near == null || d.near.Length <= v * 2 + m || d.near[v * 2 + m] < 0) continue;
                    other = byIndex[d.near[v * 2 + m]];
                    share = d.share[v * 2 + m];
                }
                Bind(other.rest, r.points[v], which, w);
                for (int k = 0; k < Binds; k++) { mates.Add(other); joints.Add(which[k]); weights.Add(w[k] * share); }
            }
        }
        r.start[count] = joints.Count;
        r.mate = mates.ToArray();
        r.joint = joints.ToArray();
        r.weight = weights.ToArray();
    }

    // How her head's movement carries a point near the scalp.
    static Vector2 HeadCarry(Vector2 p, in Pose pose, float cos, float sin)
    {
        float rx = p.x - Neck.x, ry = p.y - Neck.y;
        return new Vector2(rx * cos - ry * sin - rx, rx * sin + ry * cos - ry) + pose.head;
    }

    public void Update(in Pose pose, in Motion motion)
    {
        float cos = Mathf.Cos(pose.roll), sin = Mathf.Sin(pose.roll);
        Vector2 root = HeadCarry(Roots, pose, cos, sin);
        if (!started) { rootWas = root; clock = pose.time; started = true; }
        if (pose.dt > 0f)
        {
            rootSpeed = Vector2.Lerp(rootSpeed, (root - rootWas) / pose.dt, 1f - Mathf.Exp(-12f * pose.dt));
            rootWas = root;
            behind = Mathf.Min(behind + pose.dt, Step * 4f);
            float pace = (pose.time - clock) / Mathf.Max(behind, Step);       // anger runs the water faster
            while (behind >= Step)
            {
                clock += pace * Step;
                behind -= Step;
                foreach (Rope r in ropes) Swing(r, clock, pose.anger, motion);
            }
            clock = pose.time;
        }
        foreach (Rope r in ropes) Place(r, pose, cos, sin);
        buffer = 1 - buffer;
        foreach (Rope r in ropes) Draw(r, pose);
    }

    // One tick of the rope: every joint's bend away from its drawn direction is pushed and sprung back.
    void Swing(Rope r, float t, float anger, in Motion m)
    {
        float strength = (1f + anger * 0.9f) * (r.data.depth >= 3 ? 1f : 0.85f);
        // The current swings round slowly, and every lock is in it together.
        Vector2 current = new Vector2(Mathf.Sin(t * 0.37f), Mathf.Sin(t * 0.53f + 1.1f) * 0.6f);
        int n = r.rest.Length;
        for (int i = 1; i < n; i++)
        {
            Vector2 along = (r.rest[i] - r.rest[i - 1]).normalized;
            float s = r.along[i], tip = Mathf.Min(1f, s / r.tuned);
            float push = m.sway * Mathf.Sin(t * 1.2f - s * 0.007f + r.phase)
                       + m.curl * Mathf.Sin(t * 2.3f - s * 0.027f + r.phase * 1.7f) * (0.45f + 0.55f * tip)
                       + m.current * (along.x * current.y - along.y * current.x);
            float drag = -(along.x * rootSpeed.y - along.y * rootSpeed.x) * m.headDrag;      // trails the head
            float want = r.free[i] * (push * strength + drag);
            want = Mathf.Lerp(want, r.angle[i - 1], 0.45f);                                  // follows the joint before
            float spring = Mathf.Lerp(8f, 4.2f, tip) * m.stiffness;                          // softer towards the tip
            r.speed[i] += (spring * spring * (want - r.angle[i]) - 0.7f * spring * r.speed[i]) * Step;
            r.angle[i] = Mathf.Clamp(r.angle[i] + r.speed[i] * Step, -0.75f, 0.75f);
        }
    }

    // Lays the joints out from the root with their bends, then adds the head's movement and depth.
    void Place(Rope r, in Pose pose, float cos, float sin)
    {
        int n = r.rest.Length;
        float carried = 0f;
        r.now[0] = r.rest[0];
        if (r.parent != null)
        {
            carried = r.parent.angle[r.fork] + r.parent.swung[r.fork] * Smooth(0f, 0.7f, r.parent.free[r.fork]);
            Vector2 off = r.rest[0] - r.parent.rest[r.fork];
            r.now[0] = r.parent.now[r.fork] + Turn(off, Mathf.Cos(carried), Mathf.Sin(carried));
        }
        for (int i = 0; i < n; i++)
        {
            // A swept lock turns from its roots, the tip trailing behind like a whip.
            float quick = Mathf.Lerp(22f, 9f, r.along[i] / r.tuned);
            r.swung[i] = Mathf.Lerp(r.swung[i], r.swingTo, 1f - Mathf.Exp(-quick * pose.dt));
        }
        for (int i = 1; i < n; i++)
        {
            float a = r.angle[i] + carried + r.swung[i] * Smooth(0f, 0.7f, r.free[i]);
            r.now[i] = r.now[i - 1] + Turn(r.rest[i] - r.rest[i - 1], Mathf.Cos(a), Mathf.Sin(a));
        }
        int depth = Mathf.Clamp(r.data.depth, 0, 3);
        for (int i = 0; i < n; i++)
        {
            float held = Smooth(62f, 165f, FromRoots(r.rest[i]));
            float shift = Mathf.Lerp(pose.layerShift[2], pose.layerShift[depth], held);
            r.drawn[i] = r.now[i] + HeadCarry(r.rest[i], pose, cos, sin) * (1f - held)
                       + new Vector2(pose.yaw * shift, pose.pitch * shift * 0.6f);
            float before = r.angle[Mathf.Max(1, i)], after = r.angle[Mathf.Min(n - 1, i + 1)];
            float turn = (before + after) * 0.5f + carried + pose.roll * (1f - held)
                       + r.swung[i] * Smooth(0f, 0.7f, r.free[i]);
            r.cos[i] = Mathf.Cos(turn); r.sin[i] = Mathf.Sin(turn);
        }
    }

    static Vector2 Turn(Vector2 v, float cos, float sin) => new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);

    void Draw(Rope r, in Pose pose)
    {
        for (int v = 0; v < r.points.Length; v++)
        {
            Vector2 p = r.points[v];
            float x = 0f, y = 0f, total = 0f;
            float thin = r.detach * r.end[v] * 0.94f;          // a swept lock narrows to a tip
            for (int k = r.start[v], stop = r.start[v + 1]; k < stop; k++)
            {
                Rope m = r.mate[k];
                float w = r.weight[k];
                // A swept lock comes away from the rest, but not from its own branch.
                if (m != r && m != r.parent && m.parent != r) w *= 1f - Mathf.Max(r.detach, m.detach);
                if (w <= 0f) continue;
                int j = r.joint[k];
                float ox = p.x - m.rest[j].x, oy = p.y - m.rest[j].y;
                if (thin > 0f)
                {
                    float across = (ox * m.normal[j].x + oy * m.normal[j].y) * thin;
                    ox -= m.normal[j].x * across; oy -= m.normal[j].y * across;
                }
                x += w * (m.drawn[j].x + ox * m.cos[j] - oy * m.sin[j]);
                y += w * (m.drawn[j].y + ox * m.sin[j] + oy * m.cos[j]);
                total += w;
            }
            x /= total; y /= total;
            x += pose.yaw * 3.6f * r.bulge[v];
            y += pose.pitch * 2.4f * r.bulge[v];
            r.moved[v] = new Vector3((x - 320f) * 2f / Ppu, (180f - y) * 2f / Ppu, 0f);
        }
        var moved = new NativeArray<Vector3>(r.moved, Allocator.Temp);
        var uv = new NativeArray<Vector2>(r.uv, Allocator.Temp);
        SpriteMesh.Bend(r.skin[buffer], moved, uv);
        if (r.shadow != null) SpriteMesh.Bend(r.shade[buffer], moved, uv);
        moved.Dispose();
        uv.Dispose();
        r.renderer.sprite = r.skin[buffer];
        Color c = Color.Lerp(pose.dim, r.data.depth >= 3 ? Color.white : pose.midTint, pose.reveal); c.a = 1f;
        r.renderer.color = Color.Lerp(c, r.glowColor, r.glow);
        if (r.shadow == null) return;
        r.shadow.sprite = r.shade[buffer];
        Color s = pose.shadowColor; s.a *= pose.reveal;
        r.shadow.color = s;
        r.shadow.transform.localPosition = new Vector3(pose.yaw * -0.05f, -0.11f, 0f);
    }

    // One lock taken over for a sweep: swing it, make it glow, let it go. Any branch growing from it goes
    // with it (left behind, it showed as a broken stub with the lock's outline missing beside it).
    public class Lock
    {
        readonly Rope rope;
        readonly List<Rope> whole = new List<Rope>();                  // the lock, then its branches
        internal Lock(object r, IEnumerable<object> branches)
        {
            rope = (Rope)r;
            whole.Add(rope);
            foreach (object b in branches) whole.Add((Rope)b);
        }
        public bool Busy => rope.grabbed;

        // The way it hangs, as an angle on screen (degrees, 0 = right, 90 = up).
        public float Direction
        {
            get
            {
                int j = 0;
                while (j < rope.rest.Length - 1 && rope.along[j] < rope.tuned * 0.66f) j++;
                Vector2 d = rope.rest[j] - rope.rest[0];
                return Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;
            }
        }

        public Vector2 Root => rope.drawn[2];                          // drawing pixels
        public float Length => Vector2.Distance(rope.rest[0], rope.rest[rope.rest.Length - 4]);

        public void Take(int order)
        {
            foreach (Rope r in whole)
            {
                if (!r.grabbed) { r.restOrder = r.renderer.sortingOrder; r.restShadowOrder = r.shadow != null ? r.shadow.sortingOrder : 0; }
                r.grabbed = true;
                r.renderer.sortingOrder = order;
                if (r.shadow != null) r.shadow.sortingOrder = order - 1;
            }
        }

        // Swung this many degrees on screen (counter-clockwise), and glowing this much.
        public void Set(float degrees, float glow, Color colour, float detach)
        {
            rope.swingTo = -degrees * Mathf.Deg2Rad;                   // (branches follow it in Place)
            foreach (Rope r in whole)
            {
                r.glow = glow;
                r.glowColor = colour;
                r.detach = detach;
            }
        }

        public void Release()
        {
            rope.swingTo = 0f;
            foreach (Rope r in whole)
            {
                r.glow = 0f; r.detach = 0f;
                if (!r.grabbed) continue;
                r.grabbed = false;
                r.renderer.sortingOrder = r.restOrder;
                if (r.shadow != null) r.shadow.sortingOrder = r.restShadowOrder;
            }
        }

        // Where the free part of the lock is now (drawing pixels), for hitting things.
        public void Points(List<Vector2> into)
        {
            into.Clear();
            for (int i = 0; i < rope.rest.Length; i++)
                if (rope.free[i] > 0.5f) into.Add(rope.drawn[i]);
        }
    }

    public Lock Grab(Vector2 art, int depth)
    {
        Rope r = At(art, depth, out int _);
        if (r == null) return null;
        if (r.parent != null) r = r.parent;                    // a branch: take the lock it grows from
        return new Lock(r, ropes.FindAll(o => o.parent == r));
    }

    // The lock on this layer that a point of the drawing belongs to.
    Rope At(Vector2 art, int depth, out int joint)
    {
        Rope found = null;
        joint = 0;
        float best = float.MaxValue;
        foreach (Rope r in ropes)
        {
            if (r.data.depth != depth) continue;
            int j = Nearest(r.rest, art);
            float d = (r.rest[j] - art).sqrMagnitude;
            if (d < best) { best = d; found = r; joint = j; }
        }
        return found;
    }

    // Where a point of the drawing is now, riding its lock.
    public Vector2 Follow(Vector2 art, int depth)
    {
        Rope r = At(art, depth, out int _);
        if (r == null) return art;
        var which = new int[Binds];
        var weights = new float[Binds];
        Bind(r.rest, art, which, weights);
        Vector2 sum = Vector2.zero;
        for (int k = 0; k < Binds; k++)
        {
            int j = which[k];
            sum += weights[k] * (r.drawn[j] + Turn(art - r.rest[j], r.cos[j], r.sin[j]));
        }
        return sum;
    }

    // A yank on the lock at this point, e.g. something torn out of it: it whips and settles.
    public void Tug(Vector2 art, int depth, float strength)
    {
        Rope r = At(art, depth, out int joint);
        if (r == null) return;
        float way = Random.value < 0.5f ? -1f : 1f;
        for (int i = 1; i < r.rest.Length; i++)
        {
            float near = (i - joint) / 6f;
            r.speed[i] += way * strength * r.free[i] * Mathf.Exp(-near * near);
        }
    }

    public void Destroy()
    {
        foreach (Rope r in ropes)
        {
            foreach (Sprite s in r.skin) if (s != null) Object.Destroy(s);
            foreach (Sprite s in r.shade) if (s != null) Object.Destroy(s);
            if (r.renderer != null) Object.Destroy(r.renderer.gameObject);
            if (r.shadow != null) Object.Destroy(r.shadow.gameObject);
        }
        ropes.Clear();
    }
}
