using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

// Seaweed sway and the tall ground variant.
//   - Every piece of seaweed sways: the bottom stays put and the fronds bend more the higher they are,
//     each plant with its own pace, timing, lean and gusts, and the fronds across one plant out of step
//     with each other, so no two move together. The tall clump (Resources/Food/seaweed_tall) bends the
//     furthest.
//   - The tall clump only grows on the ground. It REPLACES some of the ordinary ground seaweed
//     (GroundSeaweed.TallChance), so the amount of food stays the same.
// Each plant has its own copy of the sprite (sharing the texture) whose mesh is bent every frame.
public class SeaweedSway : MonoBehaviour
{
    // How far the top moves each way, as a share of the sprite's width.
    public const float RootedBend = 0.12f, TallBend = 0.19f, FloatingBend = 0.11f;
    const int Rows = 14, Cols = 6;

    public float bend = RootedBend;
    [Tooltip("Sway cycles per second (each plant picks its own around this).")]
    public float speed = 0.24f;
    public Sprite Picture => baseSprite;   // the shape it is showing, unbent
    // What spawners count this as (the sprite it was spawned with), whatever shape is showing.
    [System.NonSerialized] public Sprite countsAs;

    SpriteRenderer sr;
    Sprite baseSprite;
    readonly Sprite[] buffers = new Sprite[2];
    Vector2[] grid, uv;
    Vector3[] moved;
    int back;
    // This plant's own movement.
    float rate, rate2, phase, phase2, lean, seed, amount;
    bool personal, drawn;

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
        s.Release();
        s.sr = r;
        s.bend = bend;
        s.baseSprite = r.sprite;
        s.countsAs = countsAs != null ? countsAs : r.sprite;
        return s;
    }

    void Start()
    {
        if (sr == null) Add(gameObject, bend);
        Personalise();
    }

    void Personalise()
    {
        if (personal) return;
        personal = true;
        rate = speed * Random.Range(0.65f, 1.45f);
        rate2 = rate * Random.Range(1.7f, 2.6f);
        phase = Random.value * 6.283f;
        phase2 = Random.value * 6.283f;
        lean = Random.Range(0.25f, 0.75f) * (Random.value < 0.5f ? -1f : 1f);
        seed = Random.value * 100f;
        amount = Random.Range(0.75f, 1.2f);
    }

    void LateUpdate()
    {
        if (sr == null || baseSprite == null) return;
        // Something else gave it a new picture: sway that one.
        if (sr.sprite != buffers[0] && sr.sprite != buffers[1] && sr.sprite != baseSprite && sr.sprite != null)
        {
            Release();
            baseSprite = sr.sprite;
        }
        if (buffers[0] == null && !Make()) return;
        if (drawn && !sr.isVisible) return;
        Bend(Time.time);
    }

    bool Make()
    {
        Rect rect = baseSprite.rect;
        Vector2 pivot = baseSprite.pivot;
        // A grid: rows so the bend is a curve, columns so the fronds can move on their own.
        grid = new Vector2[(Cols + 1) * (Rows + 1)];
        for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Cols; x++)
                grid[y * (Cols + 1) + x] = new Vector2(rect.width * x / Cols, rect.height * y / Rows);
        var tris = new ushort[Cols * Rows * 6];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                int a = y * (Cols + 1) + x, t = (y * Cols + x) * 6;
                tris[t] = (ushort)a; tris[t + 1] = (ushort)(a + Cols + 1); tris[t + 2] = (ushort)(a + 1);
                tris[t + 3] = (ushort)(a + 1); tris[t + 4] = (ushort)(a + Cols + 1); tris[t + 5] = (ushort)(a + Cols + 2);
            }
        var extra = new SecondarySpriteTexture[baseSprite.GetSecondaryTextureCount()];
        if (extra.Length > 0) baseSprite.GetSecondaryTextures(extra);      // keeps its normal map
        for (int i = 0; i < 2; i++)
        {
            buffers[i] = Sprite.Create(baseSprite.texture, rect, new Vector2(pivot.x / rect.width, pivot.y / rect.height),
                                       baseSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false, extra);
            buffers[i].name = baseSprite.name;
            buffers[i].OverrideGeometry(grid, tris);
        }
        uv = buffers[0].uv;
        moved = new Vector3[grid.Length];
        drawn = false;
        return true;
    }

    void Bend(float t)
    {
        Personalise();
        Rect rect = baseSprite.rect;
        Vector2 pivot = baseSprite.pivot;
        float ppu = baseSprite.pixelsPerUnit;
        // The water comes in gusts, different for every plant.
        float gust = 0.55f + 0.9f * Mathf.PerlinNoise(seed, t * 0.17f);
        float reach = bend * rect.width * amount;
        float a = t * rate * 6.283f + phase, b = t * rate2 * 6.283f + phase2;
        for (int i = 0; i < grid.Length; i++)
        {
            float u = grid[i].x / rect.width, h = grid[i].y / rect.height;       // h: 0 root, 1 tip
            float give = h * Mathf.Sqrt(h);
            float dx = reach * give * (gust * (0.72f * Mathf.Sin(a - h * 2.4f + u * 2.8f) +
                                               0.34f * Mathf.Sin(b - h * 4.6f - u * 4.3f)) + lean * h);
            float dy = -Mathf.Abs(dx) * 0.16f * h;                               // a bent frond reaches less high
            moved[i] = new Vector3((grid[i].x - pivot.x + dx) / ppu, (grid[i].y - pivot.y + dy) / ppu, 0f);
        }
        var positions = new NativeArray<Vector3>(moved, Allocator.Temp);
        var restUv = new NativeArray<Vector2>(uv, Allocator.Temp);
        back = 1 - back;
        SpriteMesh.Bend(buffers[back], positions, restUv);
        positions.Dispose();
        restUv.Dispose();
        sr.sprite = buffers[back];
        drawn = true;
    }

    void Release()
    {
        if (sr != null && baseSprite != null && (sr.sprite == buffers[0] || sr.sprite == buffers[1])) sr.sprite = baseSprite;
        for (int i = 0; i < 2; i++)
        {
            if (buffers[i] != null) Destroy(buffers[i]);
            buffers[i] = null;
        }
    }

    void OnDestroy()
    {
        foreach (Sprite s in buffers) if (s != null) Destroy(s);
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

// Starts the sway on any other seaweed: placed in a scene by hand, floating clumps, the menus' decoration.
// Hand-placed ground seaweed in the Reef can also become the tall clump.
public class SeaweedKeeper : MonoBehaviour
{
    float next;
    bool firstPass = true;
    int looks;
    // Performance: renderers already looked at are skipped on later passes, and "is this sprite seaweed" is
    // worked out once per sprite. (Every 3 s it used to re-check every sprite in the scene, each with several
    // GetComponentInParent calls and a lower-cased copy of the sprite name: a stutter in a busy Reef.)
    readonly System.Collections.Generic.HashSet<Object> seen = new System.Collections.Generic.HashSet<Object>();
    static readonly System.Collections.Generic.Dictionary<Sprite, bool> seaweedSprite = new System.Collections.Generic.Dictionary<Sprite, bool>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => seaweedSprite.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        seaweedSprite.Clear();   // sprites made at run time in the last scene are gone
        new GameObject("Seaweed Keeper").AddComponent<SeaweedKeeper>();
    }

    void Start() => next = Time.unscaledTime + 0.1f;   // after the spawners have placed their food

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + (firstPass ? 0.1f : 0.5f);
        // The first look takes in everything drawn (decoration too); later ones only the new food.
        if (firstPass || ++looks % 6 == 0)
        {
            bool reefStart = firstPass && SceneManager.GetActiveScene().name == SceneFlow.Game;
            firstPass = false;
            foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>())
            {
                if (sr == null || !seen.Add(sr)) continue;   // looked at before
                if (!IsSeaweed(sr)) continue;
                FloatBob bob = sr.GetComponentInParent<FloatBob>();
                Take(bob != null ? bob.gameObject : sr.gameObject, sr, reefStart);
            }
            return;
        }
        // Spawned seaweed now starts its own sway (FloatingFood / GroundSeaweed), so this is only a slow backstop.
        if (looks % 4 != 0) return;
        GameObject[] food;
        try { food = GameObject.FindGameObjectsWithTag("Food"); }
        catch (UnityException) { return; }
        foreach (GameObject go in food)
        {
            if (go == null || !seen.Add(go)) continue;
            SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
            if (IsSeaweed(sr)) Take(go, sr, false);
        }
    }

    // (Not the outline copies of one: swaying those on their own pulled the outline away from its plant.)
    static bool IsSeaweed(SpriteRenderer sr) =>
        sr != null && sr.sprite != null && sr.name != "Outline" && SeaweedSprite(sr.sprite) &&
        sr.GetComponentInParent<SeaweedSway>() == null;

    static bool SeaweedSprite(Sprite s)
    {
        if (!seaweedSprite.TryGetValue(s, out bool yes))
            seaweedSprite[s] = yes = s.name.IndexOf("seaweed", System.StringComparison.OrdinalIgnoreCase) >= 0;
        return yes;
    }

    static void Take(GameObject go, SpriteRenderer sr, bool reefStart)
    {
        if (go.GetComponent<SeaweedSway>() != null) return;
        if (go.GetComponent<FloatBob>() != null) SeaweedSway.Add(go, SeaweedSway.FloatingBend);
        else if (reefStart && go.CompareTag("Food") && OnGround(sr)) GroundSeaweed.Place(go);
        else SeaweedSway.Add(go, SeaweedSway.RootedBend);
    }

    static bool OnGround(SpriteRenderer sr)
    {
        Bounds b = sr.bounds;
        foreach (RaycastHit2D h in Physics2D.RaycastAll(new Vector2(b.center.x, b.min.y + 0.25f), Vector2.down, 0.6f))
            if (h.collider != null && !h.collider.isTrigger && h.collider.CompareTag("terrain")) return true;
        return false;
    }
}
