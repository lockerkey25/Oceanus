using System.Collections.Generic;
using UnityEngine;

// The endless road of the shark chase. As the camera moves right it:
//   - lays ground tiles edge to edge (every other one mirrored, so the art joins seamlessly)
//   - fills each new stretch ("segment") ahead of the screen with a pattern of trash and food
//   - removes everything that has scrolled off the left of the screen
// FloorY(x) gives the height of the ground's top edge, which keeps the fish (and the
// shark) above the ground without needing colliders.
//
// Patterns are picked at random, weighted by Difficulty (0..1, raised by the director):
//   Scatter    a few pieces of trash at random heights
//   Trash Wall a column of trash with one gap to swim through
//   Trash Rain trash dropping in from above as you arrive
//   Food Trail a row of seaweed along the floor
//   Breather   nothing, a moment to recover
//   Net        a fishing net (NetTrap): hanging from the surface or drifting low, with
//              a gap to swim through. Only once the director allows nets (Nets Allowed).
// Seabed hazards (trash resting on the floor, later ghost nets snagged on it) are added on
// top of the pattern, so hugging the floor is never safe.
// Add new patterns in GenerateSegment.
public class ChaseLevel : MonoBehaviour
{
    public enum Content { None, Easy, Full }
    enum Pattern { Scatter, TrashWall, TrashRain, FoodTrail, Breather, Net }

    [Header("Links (filled in by Oceanus > Setup (already done) > Create Shark Chase Level)")]
    public ChaseCamera chaseCamera;
    [Tooltip("Material for the ground tiles and decor. Empty = Unity's default sprite material.")]
    public Material spriteMaterial;

    [Header("Water")]
    [Tooltip("World Y of the calm water surface.")]
    public float surfaceY = 3.15f;

    [Header("Ground")]
    public Sprite groundSprite;
    [Tooltip("Height of the ground's top edge across one tile (0 = bottom, 1 = top of the sprite), left to right. " +
             "Measured from the art by the setup.")]
    public float[] groundProfile;
    [Tooltip("World Y of the bottom of the ground art.")]
    public float groundBottomY = -2f;
    [Tooltip("World X where the first ground tile starts.")]
    public float groundOriginX;
    [Tooltip("Mirror every other tile so neighbouring tiles always line up.")]
    public bool mirrorTiles = true;
    public string groundSortingLayer = "terrain";
    public int groundSortingOrder;

    [Header("What Spawns")]
    [Tooltip("None = empty water, Easy = light trash and plenty of food, Full = every pattern. Set by the director.")]
    public Content content = Content.None;
    [Tooltip("0..1. Higher = more and harder patterns. Set by the director.")]
    [Range(0f, 1f)] public float difficulty;
    public GameObject[] trashPrefabs;
    public GameObject[] foodPrefabs;
    [Tooltip("Width of one stretch of road that gets one pattern.")]
    public float segmentWidth = 6f;
    [Tooltip("How far past the right edge of the screen segments are built.")]
    public float lookAhead = 3f;
    [Tooltip("Gap kept clear between the floor and the lowest trash, and below the surface.")]
    public float trashClearance = 0.5f;

    [Header("Obstacles (solid bumps of sand on the floor)")]
    [Tooltip("Off: no sand bumps (they did not look right). On brings them back.")]
    public bool sandMounds = false;
    [Tooltip("Chance a piece of floor is a sand bump (an obstacle), at difficulty 0 and at difficulty 1. Only in Full content, never in the tutorial.")]
    public Vector2 obstacleChance = new Vector2(0.15f, 0.6f);
    [Tooltip("Height of the sand bumps in world units.")]
    public Vector2 obstacleHeight = new Vector2(1.3f, 1.9f);
    [Tooltip("Chance a piece of food grows right next to an obstacle (a risk to take).")]
    [Range(0f, 1f)] public float foodByObstacleChance = 0.6f;
    [Header("Fishing Nets")]
    [Tooltip("Off: no fishing nets in the chase at all.")]
    public bool nets = true;
    [Tooltip("Set by the director once nets are introduced (Net Start Seconds on the ChaseDirector).")]
    [System.NonSerialized] public bool netsAllowed;
    [System.NonSerialized] public bool forceNetNext;   // the next chunk is a net (so the first net, and its card, come right away)
    [Tooltip("Chance a stretch of road is a net, at difficulty 0 and at difficulty 1 (once nets are allowed).")]
    public Vector2 netChance = new Vector2(0.3f, 0.45f);
    [Tooltip("Height of the open water always left between a net and the seabed hazards (or the surface).")]
    public float netGap = 1.5f;
    [Tooltip("SPACE presses to break free of a net in the chase.")]
    public int netPressesToEscape = 6;
    public string netSortingLayer = "shelter";
    public int netSortingOrder = 2;

    [Header("Seabed Hazards (so hugging the floor isn't safe)")]
    [Tooltip("Off: nothing extra on the floor.")]
    public bool seabedHazards = true;
    [Tooltip("Chance a stretch of road has a seabed hazard, at difficulty 0 and at difficulty 1.")]
    public Vector2 seabedChance = new Vector2(0.55f, 0.85f);
    [Tooltip("How high above the floor the seabed hazards reach (world units).")]
    public float seabedHeight = 0.55f;
    [Tooltip("Once nets are allowed: chance a seabed hazard is a snagged ghost net instead of a pile of trash.")]
    [Range(0f, 1f)] public float seabedNetChance = 0.7f;   // was 0.45: more ground nets, so camping the floor for seaweed is risky
    [Tooltip("Share of seaweed that floats in open water instead of growing on the floor (playtest: players stuck to the bottom).")]
    [Range(0f, 1f)] public float floatingFoodChance = 0.55f;
    [Tooltip("Tutorial (Easy content), once nets are introduced: chance a stretch gets a ghost net on the floor.")]
    [Range(0f, 1f)] public float easySeabedNetChance = 0.6f;
    [Tooltip("The tutorial's lesson net is the low net sitting on the floor (gap above), not the one hanging from the surface.")]
    public bool lowNetForLesson = true;

    [Header("Decor (coral on the floor, no collisions)")]
    [Tooltip("Off: only the spiky obstacle corals are placed. The harmless coral that can't be hidden in looked like a hiding spot, so it is gone.")]
    public bool harmlessDecor = false;
    public Sprite[] decorSprites;
    [Tooltip("Decor height range in world units.")]
    public Vector2 decorHeight = new Vector2(0.7f, 1.3f);
    [Tooltip("Chance a piece of decor is drawn in front of the fish instead of behind.")]
    [Range(0f, 1f)] public float decorInFrontChance = 0.3f;

    // ------------------------------------------------------------------ state

    private readonly Dictionary<int, Transform> tiles = new Dictionary<int, Transform>();
    private readonly Stack<Transform> tilePool = new Stack<Transform>();
    private readonly List<int> tileScratch = new List<int>();
    private readonly List<Transform> spawned = new List<Transform>();
    private Transform tileRoot, itemRoot;
    private float tileW = 1f, tileH = 1f;
    private float builtUntil;
    private bool started;
    private Pattern lastPattern = Pattern.Breather;
    private float cleanupTimer;

    public float TileWidth => tileW;

    void Awake()
    {
        tileRoot = new GameObject("Ground Tiles").transform;
        tileRoot.SetParent(transform, false);
        itemRoot = new GameObject("Spawned").transform;
        itemRoot.SetParent(transform, false);

        if (groundSprite != null)
        {
            tileW = groundSprite.bounds.size.x;
            tileH = groundSprite.bounds.size.y;
        }
    }

    void LateUpdate()
    {
        if (chaseCamera == null) return;

        if (!started)
        {
            started = true;
            builtUntil = chaseCamera.Left - 2f;
        }

        UpdateTiles();

        while (builtUntil < chaseCamera.Right + lookAhead)
        {
            GenerateSegment(builtUntil, builtUntil + segmentWidth);
            builtUntil += segmentWidth;
        }

        cleanupTimer -= Time.unscaledDeltaTime;
        if (cleanupTimer <= 0f)
        {
            cleanupTimer = 0.25f;
            Cleanup();
        }
    }

    // ------------------------------------------------------------------ ground

    // Height of the ground's top edge at x.
    public float FloorY(float x)
    {
        if (groundSprite == null || groundProfile == null || groundProfile.Length < 2)
            return groundBottomY + tileH * 0.9f;

        float f = (x - groundOriginX) / tileW;
        int k = Mathf.FloorToInt(f);
        float u = f - k;
        if (mirrorTiles && (k & 1) == 1) u = 1f - u;

        float p = u * (groundProfile.Length - 1);
        int i = Mathf.Clamp((int)p, 0, groundProfile.Length - 2);
        float h = Mathf.Lerp(groundProfile[i], groundProfile[i + 1], p - i);
        return groundBottomY + h * tileH;
    }

    void UpdateTiles()
    {
        if (groundSprite == null) return;

        int first = Mathf.FloorToInt((chaseCamera.Left - 1f - groundOriginX) / tileW);
        int last = Mathf.FloorToInt((chaseCamera.Right + 1f - groundOriginX) / tileW);

        tileScratch.Clear();
        foreach (int k in tiles.Keys)
            if (k < first || k > last) tileScratch.Add(k);
        foreach (int k in tileScratch)
        {
            Transform t = tiles[k];
            tiles.Remove(k);
            t.gameObject.SetActive(false);
            tilePool.Push(t);
        }

        for (int k = first; k <= last; k++)
        {
            if (tiles.ContainsKey(k)) continue;
            Transform t = tilePool.Count > 0 ? tilePool.Pop() : NewTile();
            t.gameObject.SetActive(true);
            bool mirrored = mirrorTiles && (k & 1) == 1;
            t.position = new Vector3(groundOriginX + (k + 0.5f) * tileW, groundBottomY, 0f);
            t.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            tiles[k] = t;
        }
    }

    Transform NewTile()
    {
        GameObject go = new GameObject("Ground Tile");
        go.transform.SetParent(tileRoot, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = groundSprite;  // pivot is at the bottom center
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
        sr.sortingLayerName = groundSortingLayer;
        sr.sortingOrder = groundSortingOrder;
        return go.transform;
    }

    // ------------------------------------------------------------------ patterns

    void GenerateSegment(float x0, float x1)
    {
        PlaceDecor(x0, x1);
        if (content == Content.None) return;

        float d = difficulty;

        if (content == Content.Easy)
        {
            // The tutorial's lesson net (ChaseDirector Nets In Tutorial): a stretch with just the net.
            if (nets && netsAllowed && forceNetNext)
            {
                forceNetNext = false;
                lastPattern = Pattern.Net;
                Net((x0 + x1) * 0.5f, lowNetForLesson);   // low, along the floor: the floor isn't a safe lane
                return;
            }
            Scatter(x0, x1, Random.Range(1, 3));
            // Once nets are introduced, ghost nets snag on the floor in the tutorial too, so the fish
            // doesn't settle on the bottom early on.
            if (nets && netsAllowed && Random.value < easySeabedNetChance)
                SeabedNet(Random.Range(x0 + 1f, x1 - 1f));
            if (Random.value < 0.6f) Food(Random.Range(x0 + 0.5f, x1 - 0.5f));
            return;
        }

        Pattern pattern = PickPattern(d);
        if (nets && netsAllowed && (forceNetNext || (lastPattern != Pattern.Net && Random.value < Mathf.Lerp(netChance.x, netChance.y, d))))
        {
            pattern = Pattern.Net;
            forceNetNext = false;
        }
        lastPattern = pattern;

        switch (pattern)
        {
            case Pattern.Scatter: Scatter(x0, x1, 2 + Mathf.RoundToInt(d * 3f) + Random.Range(0, 2)); break;
            case Pattern.TrashWall: TrashWall((x0 + x1) * 0.5f + Random.Range(-1f, 1f), d); break;
            case Pattern.TrashRain: TrashRain(x0, x1, 3 + Mathf.RoundToInt(d * 3f)); break;
            case Pattern.FoodTrail: FoodTrail(x0 + Random.Range(0.5f, 2f)); break;
            case Pattern.Breather: break;
            case Pattern.Net: Net((x0 + x1) * 0.5f + Random.Range(-0.8f, 0.8f)); break;
        }

        if (seabedHazards && Random.value < Mathf.Lerp(seabedChance.x, seabedChance.y, d))
            Seabed(Random.Range(x0 + 1f, x1 - 1f), pattern == Pattern.Net);

        // Always some food around, so a careful player never starves.
        if (pattern != Pattern.FoodTrail && Random.value < Mathf.Lerp(0.45f, 0.3f, d))
            Food(Random.Range(x0 + 0.5f, x1 - 0.5f));
    }

    Pattern PickPattern(float d)
    {
        float[] weights =
        {
            1f,                                                                 // Scatter
            lastPattern == Pattern.TrashWall ? 0f : Mathf.Lerp(0.35f, 1f, d),  // TrashWall
            lastPattern == Pattern.TrashRain ? 0f : Mathf.Lerp(0.25f, 0.9f, d),// TrashRain
            Mathf.Lerp(0.6f, 0.35f, d),                                         // FoodTrail
            lastPattern == Pattern.Breather ? 0f : Mathf.Lerp(0.4f, 0.15f, d), // Breather
        };

        float total = 0f;
        foreach (float w in weights) total += w;
        float pick = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return (Pattern)i;
        }
        return Pattern.Scatter;
    }

    void Scatter(float x0, float x1, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = Random.Range(x0 + 0.3f, x1 - 0.3f);
            Trash(new Vector2(x, Random.Range(LowestTrash(x), HighestTrash(x))));
        }
    }

    // A column of trash from the floor to the surface with one gap. The gap gets a
    // little smaller as difficulty rises, but always fits the fish comfortably.
    void TrashWall(float x, float d)
    {
        float bottom = LowestTrash(x) - 0.15f, top = HighestTrash(x) + 0.15f;
        const float step = 0.55f;
        int slots = Mathf.Max(3, Mathf.FloorToInt((top - bottom) / step) + 1);
        int gapSize = d < 0.6f ? 3 : 2;  // 3 slots = 1.65 units, 2 slots = 1.1 units
        int gapStart = Random.Range(0, Mathf.Max(1, slots - gapSize + 1));

        for (int i = 0; i < slots; i++)
        {
            if (i >= gapStart && i < gapStart + gapSize) continue;
            float y = bottom + i * step;
            Trash(new Vector2(x + Random.Range(-0.08f, 0.08f), y + Random.Range(-0.06f, 0.06f)));
        }
    }

    // Trash that waits above the surface and drops in as the screen reaches it.
    void TrashRain(float x0, float x1, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(x0, x1, (i + Random.Range(0.2f, 0.8f)) / count);
            GameObject t = Trash(new Vector2(x, surfaceY + Random.Range(1.4f, 2.2f)));
            if (t == null) continue;

            TrashSinker sinker = t.AddComponent<TrashSinker>();
            sinker.level = this;
            // Starts falling a little before it would come into view, staggered.
            sinker.triggerX = x - Random.Range(0.5f, 3f);
        }
    }

    void FoodTrail(float x)
    {
        for (int i = 0; i < 3; i++) Food(x + i * 1.1f);
    }

    // ------------------------------------------------------------------ nets

    // A net with one gap: hanging from the surface (gap below) or drifting low (gap above).
    void Net(float x, bool forceLow = false)
    {
        float floor = FloorY(x) + (seabedHazards ? seabedHeight : 0.2f);
        float water = surfaceY - floor;
        bool hanging = !forceLow && Random.value < 0.55f;
        if (hanging)
        {
            Sprite sprite = NetTrap.LoadSprite("net_panel");
            float maxH = water - netGap;
            if (maxH < 0.8f) return;
            float h = Mathf.Min(maxH, Random.Range(1.5f, 2.3f));
            float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
            float top = surfaceY + 0.12f;
            NetTrap net = NewNet(sprite, new Vector3(x, top - h * 0.5f, 0f), scale, NetTrap.Shape.Box);
            net.sway = 2f;
            net.AddFloats(3, sprite.bounds.extents.y * 0.97f);
        }
        else
        {
            Sprite sprite = NetTrap.LoadSprite("net");
            float maxH = water - netGap;
            if (maxH < 0.8f) return;
            float h = Mathf.Min(maxH, Random.Range(1.3f, 1.9f));
            float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
            NetTrap net = NewNet(sprite, new Vector3(x, floor + h * 0.5f - 0.1f, 0f), scale, NetTrap.Shape.Diamond);
            net.sway = 5f;
        }
    }

    // Removes nets already built near x (the shelter coral spawns where a net may already be waiting).
    // Leaves a net that is holding the fish.
    public void ClearNetsNear(float x, float radius)
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            Transform t = spawned[i];
            if (t == null) continue;
            NetTrap net = t.GetComponent<NetTrap>();
            if (net == null || net.IsHolding) continue;
            if (Mathf.Abs(t.position.x - x) > radius) continue;
            spawned.RemoveAt(i);
            Destroy(t.gameObject);
        }
    }

    NetTrap NewNet(Sprite sprite, Vector3 at, float scale, NetTrap.Shape shape)
    {
        NetTrap net = NetTrap.Create(sprite, at, scale, shape, netSortingLayer, netSortingOrder, spriteMaterial, itemRoot);
        net.pressesToEscape = netPressesToEscape;
        net.holdPull = 8f;   // strong enough to hold the fish against the scroll
        net.tearOnDash = false;
        spawned.Add(net.transform);
        return net;
    }

    // Something on the floor that hurts or snags: a pile of trash (taught earlier) or,
    // once nets are introduced, a ghost net caught on the seabed.
    void Seabed(float x, bool netAbove)
    {
        if (nets && netsAllowed && !netAbove && Random.value < seabedNetChance)
        {
            SeabedNet(x);
            return;
        }
        SeabedTrash(x);
    }

    // A ghost net caught on the seabed.
    void SeabedNet(float x)
    {
        {
            Sprite sprite = NetTrap.LoadSprite("net_seabed");
            float w = Random.Range(1.4f, 2.0f);
            float scale = w / Mathf.Max(0.01f, sprite.bounds.size.x);
            float h = sprite.bounds.size.y * scale;
            // Half sunk into the sand, drawn behind the ground so it looks buried.
            NetTrap net = NetTrap.Create(sprite, new Vector3(x, FloorY(x) + seabedHeight - h * 0.5f, 0f), scale,
                                         NetTrap.Shape.Box, groundSortingLayer, groundSortingOrder - 1, spriteMaterial, itemRoot);
            net.pressesToEscape = netPressesToEscape;
            net.holdPull = 8f;
            net.sway = 1f;
            net.bob = 0.01f;
            net.halfSize = new Vector2(sprite.bounds.extents.x * 0.85f, sprite.bounds.extents.y * 0.8f);
            spawned.Add(net.transform);
        }
    }

    // A little pile of trash resting on the floor.
    void SeabedTrash(float x)
    {
        int count = Random.Range(2, 4);
        for (int i = 0; i < count; i++)
        {
            float px = x + (i - (count - 1) * 0.5f) * 0.45f + Random.Range(-0.08f, 0.08f);
            GameObject t = Trash(new Vector2(px, FloorY(px) + Random.Range(0.12f, seabedHeight - 0.1f)));
            if (t == null) continue;
            Trashdrift drift = t.GetComponent<Trashdrift>();
            if (drift != null) drift.enabled = false;   // it rests on the floor
            t.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f));
        }
    }

    float LowestTrash(float x) => FloorY(x) + trashClearance + 0.1f;
    float HighestTrash(float x) => surfaceY - trashClearance;

    GameObject Trash(Vector2 position)
    {
        GameObject prefab = Pick(trashPrefabs);
        if (prefab == null) return null;
        // Never right in front of a seaweed (playtest: in Endless the trash covered the food).
        foreach (Transform t in spawned)
            if (t != null && t.CompareTag("Food") && Mathf.Abs(t.position.x - position.x) < 1.0f && Mathf.Abs(t.position.y - position.y) < 0.9f)
                return null;
        GameObject go = Instantiate(prefab, position, prefab.transform.rotation, itemRoot);
        spawned.Add(go.transform);
        return go;
    }

    void Food(float x)
    {
        GameObject prefab = Pick(foodPrefabs);
        if (prefab == null) return;
        float y = FloorY(x) + PivotToBottom(prefab) - 0.06f;  // stands on the floor, roots slightly sunk in
        float low = FloorY(x) + 1.1f, high = surfaceY - 0.9f;
        bool floating = Random.value < floatingFoodChance && high > low && FloatingFood.Available;
        if (floating) y = Random.Range(low, high);                // drifting in open water
        GameObject go = Instantiate(prefab, new Vector3(x, y, 0f), prefab.transform.rotation, itemRoot);
        if (floating) FloatingFood.Make(go);
        spawned.Add(go.transform);
    }

    // A solid bump of sand, drawn in the floor's own colours, sitting on the floor.
    void SpawnMound(float x)
    {
        ChaseSandMound.Shape shape = ChaseSandMound.Random(new System.Random(Random.Range(0, int.MaxValue)));
        float height = Random.Range(obstacleHeight.x, obstacleHeight.y);
        float scale = height / Mathf.Max(0.01f, shape.height);
        GameObject go = new GameObject("Sand Mound");
        go.transform.SetParent(itemRoot, false);
        go.transform.position = new Vector3(x, FloorY(x) - 0.12f, 0f);          // sunk in a little, so it grows out of the floor
        go.transform.localScale = new Vector3(Random.value < 0.5f ? -scale : scale, scale, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shape.sprite;
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
        sr.sortingLayerName = groundSortingLayer;
        sr.sortingOrder = groundSortingOrder + 1;
        // Solid, on the same "terrain" tag as the floor and rock: the fish slides round it.
        go.tag = "terrain";
        PolygonCollider2D col = go.AddComponent<PolygonCollider2D>();
        col.pathCount = 1;
        col.SetPath(0, shape.outline);
        // Bait: food grows beside it, so reaching it is a choice between going round and going hungry.
        if (Random.value < foodByObstacleChance)
            Food(x + (Random.value < 0.5f ? -1f : 1f) * Random.Range(1.0f, 1.6f));
        spawned.Add(go.transform);
    }

    void PlaceDecor(float x0, float x1)
    {
        bool haveSprites = decorSprites != null && decorSprites.Length > 0;
        int count = Random.Range(0, 3);
        for (int i = 0; i < count; i++)
        {
            Sprite sprite = haveSprites ? decorSprites[Random.Range(0, decorSprites.Length)] : null;
            float x = Random.Range(x0, x1);
            // Some of the floor is a solid bump of sand (an obstacle). Never during the tutorial's easy water.
            bool obstacle = sandMounds && content == Content.Full && Random.value < Mathf.Lerp(obstacleChance.x, obstacleChance.y, difficulty);
            if (obstacle) { SpawnMound(x); continue; }
            if (!harmlessDecor || sprite == null) continue;
            float height = Random.Range(decorHeight.x, decorHeight.y);
            float scale = height / Mathf.Max(0.01f, sprite.bounds.size.y);
            bool front = Random.value < decorInFrontChance;

            GameObject go = new GameObject("Decor");
            go.transform.SetParent(itemRoot, false);
            float bottom = -sprite.bounds.min.y * scale;
            go.transform.position = new Vector3(x, FloorY(x) + bottom - 0.1f, 0f);
            go.transform.localScale = new Vector3(Random.value < 0.5f ? -scale : scale, scale, 1f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            // Behind: on the ground layer, a little darker. In front: drawn over the fish.
            sr.sortingLayerName = front ? "shelter" : groundSortingLayer;
            sr.sortingOrder = front ? 0 : groundSortingOrder + 2;
            sr.color = front ? Color.white : new Color(0.8f, 0.85f, 0.9f, 1f);
            spawned.Add(go.transform);
        }
    }

    static GameObject Pick(GameObject[] list)
    {
        if (list == null || list.Length == 0) return null;
        return list[Random.Range(0, list.Length)];
    }

    static float PivotToBottom(GameObject prefab)
    {
        SpriteRenderer sr = prefab.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return 0.2f;
        return -sr.sprite.bounds.min.y * Mathf.Abs(sr.transform.lossyScale.y);
    }

    // ------------------------------------------------------------------ cleanup

    void Cleanup()
    {
        float limit = chaseCamera.Left - 3f;
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            Transform t = spawned[i];
            if (t == null) { spawned.RemoveAt(i); continue; }  // eaten
            if (t.position.x < limit)
            {
                Destroy(t.gameObject);
                spawned.RemoveAt(i);
            }
        }
    }
}
