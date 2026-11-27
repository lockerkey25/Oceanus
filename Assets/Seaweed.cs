using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

// Seaweed sway and the tall ground variant.
//   - Every piece of food seaweed sways: the bottom stays put and the fronds bend more the higher
//     they are. The tall clump (Resources/Food/seaweed_tall) bends the furthest.
//   - The tall clump only grows on the ground. It REPLACES some of the ordinary ground seaweed
//     (GroundSeaweed.TallChance), so the amount of food stays the same.
// The sway frames are copies of the sprite that share its texture, with only their mesh bent.
public class SeaweedSway : MonoBehaviour
{
    // How far the top moves each way, as a share of the sprite's width.
    public const float RootedBend = 0.045f, TallBend = 0.13f, FloatingBend = 0.05f;
    const int Frames = 24, Rows = 16;

    public float bend = RootedBend;
    [Tooltip("Sway cycles per second.")]
    public float speed = 0.32f;
    // What spawners count this as (the sprite it was spawned with), whatever frame is showing.
    [System.NonSerialized] public Sprite countsAs;

    SpriteRenderer sr;
    Sprite baseSprite;
    Sprite[] frames;
    float phase;

    static readonly Dictionary<(Sprite, float), Sprite[]> cache = new Dictionary<(Sprite, float), Sprite[]>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => cache.Clear();

    // The sprite to count a renderer as: its own, or the one it had before it started swaying.
    public static Sprite IdentityOf(SpriteRenderer r)
    {
        if (r == null) return null;
        SeaweedSway s = r.GetComponentInParent<SeaweedSway>();
        return s != null && s.countsAs != null ? s.countsAs : r.sprite;
    }

    public static SeaweedSway Add(GameObject go, float bend, Sprite countsAs = null)
    {
        SpriteRenderer r = go.GetComponentInChildren<SpriteRenderer>();
        if (r == null || r.sprite == null) return null;
        SeaweedSway s = go.GetComponent<SeaweedSway>();
        if (s == null) s = go.AddComponent<SeaweedSway>();
        s.sr = r;
        s.bend = bend;
        s.baseSprite = r.sprite;
        s.countsAs = countsAs != null ? countsAs : r.sprite;
        s.frames = null;
        return s;
    }

    void Start()
    {
        phase = Random.value;
        speed *= Random.Range(0.85f, 1.15f);
        if (sr == null) Add(gameObject, bend);
    }

    void Update()
    {
        if (sr == null || baseSprite == null) return;
        if (frames == null) frames = FramesFor(baseSprite, bend);
        float k = Mathf.Repeat(Time.time * speed + phase, 1f);
        Sprite f = frames[Mathf.Min(Frames - 1, (int)(k * Frames))];
        if (sr.sprite != f) sr.sprite = f;
    }

    static Sprite[] FramesFor(Sprite source, float bend)
    {
        if (cache.TryGetValue((source, bend), out Sprite[] made) && made[0] != null) return made;
        made = new Sprite[Frames];
        Rect rect = source.rect;
        Vector2 pivot = source.pivot;
        float ppu = source.pixelsPerUnit;

        // A strip of rows from root to tip, so the bend is a curve.
        Vector2[] grid = new Vector2[(Rows + 1) * 2];
        ushort[] tris = new ushort[Rows * 6];
        for (int y = 0; y <= Rows; y++)
        {
            float py = rect.height * y / Rows;
            grid[y * 2] = new Vector2(0f, py);
            grid[y * 2 + 1] = new Vector2(rect.width, py);
        }
        for (int y = 0; y < Rows; y++)
        {
            int a = y * 2, t = y * 6;
            tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + 2); tris[t + 2] = (ushort)(a + 1);
            tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + 2); tris[t + 5] = (ushort)(a + 3);
        }

        for (int i = 0; i < Frames; i++)
        {
            Sprite s = Sprite.Create(source.texture, rect, new Vector2(pivot.x / rect.width, pivot.y / rect.height),
                                     ppu, 0, SpriteMeshType.FullRect);
            s.name = source.name;
            s.OverrideGeometry(grid, tris);
            var moved = new NativeArray<Vector3>(grid.Length, Allocator.Temp);
            float cycle = i / (float)Frames * Mathf.PI * 2f;
            for (int v = 0; v < grid.Length; v++)
            {
                float h = grid[v].y / rect.height;                       // 0 root, 1 tip
                float dx = bend * rect.width * Mathf.Pow(h, 1.5f) * Mathf.Sin(cycle - h * 2.2f);
                moved[v] = new Vector3((grid[v].x - pivot.x + dx) / ppu, (grid[v].y - pivot.y) / ppu, 0f);
            }
            s.SetVertexAttribute(VertexAttribute.Position, moved);
            moved.Dispose();
            made[i] = s;
        }
        cache[(source, bend)] = made;
        return made;
    }
}

public static class GroundSeaweed
{
    // Share of ground seaweed that grows as the tall clump instead.
    public static float TallChance = 0.5f;

    static Sprite tall;
    public static Sprite Tall => tall != null ? tall : (tall = Resources.Load<Sprite>("Food/seaweed_tall"));

    // Call for a seaweed standing on the ground: sometimes makes it the tall clump, and starts it swaying.
    public static void Place(GameObject go)
    {
        if (go == null) return;
        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Sprite original = sr.sprite;
        if (Tall == null || Random.value >= TallChance) { SeaweedSway.Add(go, SeaweedSway.RootedBend); return; }

        float bottom = sr.bounds.min.y;
        sr.sprite = Tall;
        go.transform.position += new Vector3(0f, bottom - sr.bounds.min.y, 0f);   // roots stay on the ground
        PolygonCollider2D old = sr.GetComponent<PolygonCollider2D>();
        if (old != null)
        {
            bool trigger = old.isTrigger;
            Object.DestroyImmediate(old);
            sr.gameObject.AddComponent<PolygonCollider2D>().isTrigger = trigger;
        }
        SeaweedSway.Add(go, SeaweedSway.TallBend, original);
    }
}

// Starts the sway on any other food seaweed (placed in a scene by hand, floating clumps, the menu's).
// Hand-placed ground seaweed in the Reef can also become the tall clump.
public class SeaweedKeeper : MonoBehaviour
{
    float next;
    bool firstPass = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => new GameObject("Seaweed Keeper").AddComponent<SeaweedKeeper>();

    void Start() => next = Time.unscaledTime + 0.1f;   // after the spawners have placed their food

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        GameObject[] food;
        try { food = GameObject.FindGameObjectsWithTag("Food"); }
        catch (UnityException) { enabled = false; return; }
        bool reefStart = firstPass && SceneManager.GetActiveScene().name == SceneFlow.Game;
        firstPass = false;
        foreach (GameObject go in food)
        {
            if (go.GetComponent<SeaweedSway>() != null) continue;
            SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr == null || sr.sprite == null || !sr.sprite.name.ToLowerInvariant().Contains("seaweed")) continue;
            if (go.GetComponent<FloatBob>() != null) SeaweedSway.Add(go, SeaweedSway.FloatingBend);
            else if (reefStart && OnGround(sr)) GroundSeaweed.Place(go);
            else SeaweedSway.Add(go, SeaweedSway.RootedBend);
        }
    }

    static bool OnGround(SpriteRenderer sr)
    {
        Bounds b = sr.bounds;
        foreach (RaycastHit2D h in Physics2D.RaycastAll(new Vector2(b.center.x, b.min.y + 0.25f), Vector2.down, 0.6f))
            if (h.collider != null && !h.collider.isTrigger && h.collider.CompareTag("terrain")) return true;
        return false;
    }
}
