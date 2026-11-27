using Unity.Collections;
using UnityEngine;

// Makes a net's art behave like netting: the fish pushes the ropes out of its way, drags them as it
// swims through, and the net springs back and ripples. A caught fish gets wrapped: the ropes pull in
// around it. Only the picture bends; where the net catches (NetTrap) doesn't change.
//   Nets hanging from the surface are tied along the top, ground nets along the bottom (buried),
//   and free nets are only held loosely at their rim.
// A grid of points on springs; its shape is written into the sprite's mesh (two copies of the sprite
// take turns, so the renderer always picks up the new shape). NetTrap adds this to its art.
public class NetCloth : MonoBehaviour
{
    [Tooltip("How strongly each point springs back to its place.")]
    public float stiffness = 38f;
    [Tooltip("How much neighbouring points drag each other along (ripples).")]
    public float coupling = 130f;
    public float damping = 4.5f;
    [Tooltip("The furthest a point can be pushed, in world units.")]
    public float maxStretch = 0.55f;
    [Tooltip("How much of the fish's speed the ropes it touches pick up.")]
    public float drag = 7f;

    const int N = 12;   // points per side = N + 1

    NetTrap net;
    SpriteRenderer sr;
    Sprite original;
    readonly Sprite[] buffers = new Sprite[2];
    int back;
    Vector2[] grid;                       // pixel positions in the sprite's rect
    Vector3[] rest;                       // local positions
    Vector2[] restUv;                     // where each point reads the picture (never moves)
    Vector2[] off, vel, prev;
    float[] free;                         // 0 = tied down, 1 = loose
    bool bent;
    Vector2 lastFish;
    bool haveLast;
    SpriteRenderer fishRenderer;
    Transform fishSeen;

    public Sprite Original => original;

    public enum Tie { Rim, Top, Bottom }

    public void Init(NetTrap owner, SpriteRenderer renderer, Tie tie)
    {
        net = owner;
        sr = renderer;
        original = sr.sprite;
        Rect r = original.rect;
        Vector2 pivot = original.pivot;
        float ppu = original.pixelsPerUnit;
        int count = (N + 1) * (N + 1);
        grid = new Vector2[count]; rest = new Vector3[count];
        off = new Vector2[count]; vel = new Vector2[count]; prev = new Vector2[count]; free = new float[count];
        for (int y = 0; y <= N; y++)
            for (int x = 0; x <= N; x++)
            {
                int i = y * (N + 1) + x;
                grid[i] = new Vector2(r.width * x / N, r.height * y / N);
                rest[i] = (grid[i] - pivot) / ppu;
                float u = x / (float)N, v = y / (float)N;
                if (tie == Tie.Top) free[i] = Mathf.Clamp01((1f - v) * 2.2f);
                else if (tie == Tie.Bottom) free[i] = Mathf.Clamp01((v - 0.12f) * 1.8f);
                else free[i] = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f - 0.4f));
            }
        var tris = new ushort[N * N * 6];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int a = y * (N + 1) + x, t = (y * N + x) * 6;
                tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + N + 1); tris[t + 2] = (ushort)(a + 1);
                tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + N + 1); tris[t + 5] = (ushort)(a + N + 2);
            }
        for (int b = 0; b < 2; b++)
        {
            buffers[b] = Sprite.Create(original.texture, r, new Vector2(pivot.x / r.width, pivot.y / r.height),
                                       ppu, 0, SpriteMeshType.FullRect);
            buffers[b].name = original.name;
            buffers[b].OverrideGeometry(grid, tris);
        }
        restUv = buffers[0].uv;
    }

    void OnDestroy()
    {
        foreach (Sprite s in buffers) if (s != null) Destroy(s);
    }

    void LateUpdate()
    {
        if (net == null || sr == null || original == null) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        if (dt <= 0f) return;

        // The fish: where it is, how big, how fast.
        INetCatchable player = net.Player;
        bool alive = player is Object o && o != null;
        Vector2 fish = default, fishVel = default;
        float radius = 0f;
        bool near = false;
        if (alive)
        {
            Transform t = player.transform;
            if (t != fishSeen) { fishSeen = t; fishRenderer = t.GetComponentInChildren<SpriteRenderer>(); haveLast = false; }
            fish = t.position;
            fishVel = haveLast ? Vector2.ClampMagnitude((fish - lastFish) / Time.deltaTime, 9f) : Vector2.zero;
            lastFish = fish;
            haveLast = true;
            if (fishRenderer != null)
            {
                Vector3 e = fishRenderer.bounds.extents;
                radius = Mathf.Max(e.y, e.x * 0.7f);
            }
            if (radius <= 0.01f) radius = 0.35f;
            Bounds area = sr.bounds;
            area.Expand((radius + maxStretch) * 2f);
            near = area.Contains(new Vector3(fish.x, fish.y, area.center.z));
        }
        if (!near && !bent) return;

        System.Array.Copy(off, prev, off.Length);
        bool holding = net.IsHolding;
        float moving = 0f;
        for (int y = 0; y <= N; y++)
            for (int x = 0; x <= N; x++)
            {
                int i = y * (N + 1) + x;
                if (free[i] <= 0f) continue;
                Vector2 sum = Vector2.zero; int n = 0;
                if (x > 0) { sum += prev[i - 1]; n++; }
                if (x < N) { sum += prev[i + 1]; n++; }
                if (y > 0) { sum += prev[i - N - 1]; n++; }
                if (y < N) { sum += prev[i + N + 1]; n++; }
                Vector2 force = -stiffness * off[i] + coupling * (sum / n - off[i]) - damping * vel[i];

                if (near)
                {
                    Vector2 p = (Vector2)transform.TransformPoint(rest[i]) + off[i];
                    Vector2 d = p - fish;
                    float dist = d.magnitude;
                    float touch = radius * 1.1f;
                    if (holding && dist < radius * 3f)
                        force += (fish - p) * 55f * (1f - dist / (radius * 3f));   // wraps in around a caught fish
                    else if (dist < touch)
                    {
                        float k = 1f - dist / touch;
                        Vector2 away = dist > 0.001f ? d / dist : Vector2.up;
                        off[i] += away * (touch - dist) * Mathf.Min(1f, dt * 14f) * free[i];   // out of the way
                        vel[i] += (away * 15f * k + fishVel * (drag * 0.6f * k)) * free[i] * dt;
                    }
                }
                vel[i] += force * dt;
                off[i] += vel[i] * dt;
                off[i] = Vector2.ClampMagnitude(off[i], maxStretch * free[i]);
                moving = Mathf.Max(moving, off[i].sqrMagnitude + vel[i].sqrMagnitude * 0.01f);
            }

        if (moving < 0.00002f)
        {
            if (bent) { bent = false; sr.sprite = original; }
            System.Array.Clear(off, 0, off.Length);
            System.Array.Clear(vel, 0, vel.Length);
            return;
        }
        Write();
    }

    void Write()
    {
        var moved = new NativeArray<Vector3>(rest.Length, Allocator.Temp);
        for (int i = 0; i < rest.Length; i++)
            moved[i] = rest[i] + transform.InverseTransformVector(off[i]);
        var uv = new NativeArray<Vector2>(restUv, Allocator.Temp);
        Sprite target = buffers[back];
        SpriteMesh.Bend(target, moved, uv);
        moved.Dispose();
        uv.Dispose();
        sr.sprite = target;
        back = 1 - back;
        bent = true;
    }
}
