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

    [Header("Links (filled in by Oceanus > Scene Setup (already done) > Create Shark Chase Level)")]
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

    [Header("Trash Walls")]
    [Tooltip("Trash walls come in variations as difficulty rises (leaning, bowed, two gaps with seaweed bait, thick,\n" +
             "zigzag pairs, sliding gaps). Off = only the original straight wall with one gap.")]
    public bool trashWallVariants = true;

    [Header("Net Variety And Difficulty")]
    [Tooltip("Nets get harder net by net: after this many nets they are at their hardest (the story chase is short, so\n" +
             "time alone barely ramps it). The level's Difficulty also counts, whichever is higher.")]
    public int netRampNets = 14;
    [Tooltip("Ground (ghost) net width range, world units.")]
    public Vector2 groundNetWidth = new Vector2(1.0f, 2.5f);
    [Tooltip("How far a ground net sticks up out of the sand (min, max): early and at the hardest.")]
    public Vector2 groundNetRiseEarly = new Vector2(0.35f, 0.7f);
    public Vector2 groundNetRiseLate = new Vector2(0.6f, 1.45f);
    [Tooltip("Ground nets are stretched up to this much taller than their art (more at the hardest).")]
    public float groundNetMaxStretch = 1.5f;
    [Tooltip("Chance a ground net comes as a row of 2-3 with uneven gaps, early and at the hardest.")]
    public Vector2 groundClusterChance = new Vector2(0.1f, 0.55f);
    [Tooltip("Gap between ground nets in a row (min, max), world units.")]
    public Vector2 groundClusterGap = new Vector2(0.4f, 2.6f);
    [Tooltip("Chance a ground net (or row) has floating seaweed just above it: food as bait.")]
    public Vector2 baitChance = new Vector2(0.1f, 0.4f);
    [Tooltip("Open water left above/below a net at the hardest (Net Gap is the early one).")]
    public float netGapLate = 1.15f;
    [Tooltip("Chance a low net drifts slowly up and down (its gap opens and closes), early and at the hardest.")]
    public Vector2 movingNetChance = new Vector2(0f, 0.5f);
    [Tooltip("How far a drifting net moves up and down, world units, and how long one rise and fall takes (min, max seconds).")]
    public float movingNetAmplitude = 0.55f;
    public Vector2 movingNetPeriod = new Vector2(4.5f, 7f);
    [Tooltip("Chance a net stretch is a gate: a hanging net, then a low net soon after (under, then over).\n" +
             "Only once net difficulty passes Gate From.")]
    public Vector2 netGateChance = new Vector2(0f, 0.45f);
    [Range(0f, 1f)] public float gateFrom = 0.4f;
    [Tooltip("SPACE presses to break free at the hardest (Net Presses To Escape is the early one).")]
    public int netPressesLate = 9;

    private int netsBuilt;
    // 0 = first nets, 1 = hardest: by nets met so far, or by the level's Difficulty if that's higher.
    public float NetDifficulty => Mathf.Max(difficulty, Mathf.Clamp01(netsBuilt / (float)Mathf.Max(1, netRampNets)));
    float Ramp(Vector2 earlyLate) => Mathf.Lerp(earlyLate.x, earlyLate.y, NetDifficulty);
    int PressesNow => Mathf.RoundToInt(Mathf.Lerp(netPressesToEscape, Mathf.Max(netPressesToEscape, netPressesLate), NetDifficulty));
    float GapNow => Mathf.Lerp(netGap, Mathf.Min(netGap, netGapLate), NetDifficulty);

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
    [Tooltip("The tutorial's lesson net fills the whole water, surface to floor, so the fish can't swim round it:\n" +
             "it has to dash through or get caught and struggle free.")]
    public bool fullHeightLessonNet = true;
    [Tooltip("Width of that lesson net compared with its normal shape (0.4 = 60% thinner).")]
    [Range(0.1f, 1f)] public float lessonNetWidth = 0.4f;
    // The tutorial's lesson net, once built (the director slows time if the fish gets caught in it).
    public NetTrap LessonNet { get; private set; }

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
        sr.sprite = ShadedGround();  // pivot is at the bottom center
        DepthFX.AddOccluder(sr);     // as in the Reef: the sun rays light the floor where they land
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
        sr.sortingLayerName = groundSortingLayer;
        sr.sortingOrder = groundSortingOrder;
        return go.transform;
    }

    // The floor shaded like the Reef's (the second stage): a broad lit band of sand under the blue top line (the user:
    // more ground, not mostly dark), then stepping down into deep blue. Made once from the ground art.
    static readonly Color FloorLip = new Color(0.80f, 0.84f, 0.95f, 1f);     // the sand seen through the water
    static readonly Color FloorDeep = new Color32(34, 60, 106, 255);
    Sprite shadedGround;

    Sprite ShadedGround()
    {
        if (shadedGround != null) return shadedGround;
        Texture2D source = groundSprite.texture;
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture was = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        Rect r = groundSprite.rect;
        int w = (int)r.width, h = (int)r.height;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = source.filterMode, wrapMode = TextureWrapMode.Clamp };
        // (a sprite's rect counts from the bottom; the part of a render texture read does too)
        t.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
        RenderTexture.active = was;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = t.GetPixels32();
        for (int x = 0; x < w; x++)
        {
            int top = h - 1;
            while (top >= 0 && px[top * w + x].a <= 127) top--;
            int lip = 66 + (x / 18 * 7919 % 13) % 3 * 5;                     // the lip's lower edge is stepped, like the Reef's
            for (int y = top; y >= 0; y--)
            {
                Color32 c = px[y * w + x];
                if (c.a <= 127) continue;
                int down = top - y;
                float deep = down >= lip + 56 ? 0.9f : down >= lip + 30 ? 0.74f : down >= lip + 10 ? 0.52f : down >= lip - 8 ? 0.24f : 0f;
                Color shaded = Color.Lerp((Color)c * FloorLip, FloorDeep, deep);
                shaded.a = c.a / 255f;
                px[y * w + x] = shaded;
            }
        }
        t.SetPixels32(px);
        t.Apply();
        Vector2 pivot = new Vector2(groundSprite.pivot.x / r.width, groundSprite.pivot.y / r.height);
        shadedGround = Sprite.Create(t, new Rect(0, 0, w, h), pivot, groundSprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        return shadedGround;
    }

    void OnDestroy()
    {
        if (shadedGround == null) return;
        Destroy(shadedGround.texture);
        Destroy(shadedGround);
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
                if (fullHeightLessonNet) LessonNet = WallNet((x0 + x1) * 0.5f);   // surface to floor: no way round it
                else Net((x0 + x1) * 0.5f, lowNetForLesson ? NetKind.Low : NetKind.Any);   // low, along the floor: the floor isn't a safe lane
                return;
            }
            Scatter(x0, x1, Random.Range(1, 3));
            // Once nets are introduced, ghost nets snag on the floor in the tutorial too, so the fish
            // doesn't settle on the bottom early on.
            if (nets && netsAllowed && Random.value < easySeabedNetChance)
                SeabedNets(Random.Range(x0 + 1f, x1 - 1f));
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
            case Pattern.Net:
            {
                float mid = (x0 + x1) * 0.5f + Random.Range(-0.8f, 0.8f);
                // Later on, sometimes a gate: under a hanging net, then over a low one.
                if (NetDifficulty >= gateFrom && Random.value < Ramp(netGateChance))
                {
                    float half = Random.Range(1.1f, 1.6f);
                    Net(mid - half, NetKind.Hanging);
                    Net(mid + half, NetKind.Low);
                }
                else Net(mid);
                break;
            }
        }

        if (seabedHazards && Random.value < Mathf.Lerp(seabedChance.x, seabedChance.y, d))
            Seabed(Random.Range(x0 + 1f, x1 - 1f), pattern == Pattern.Net,
                   pattern != Pattern.TrashWall);   // a trash wall's gap may be at the bottom: keep ground nets low there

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

    // A column of trash from the floor to the surface with a gap to swim through. Variations unlock as
    // difficulty rises (so mostly in Endless): leaning or bowed columns, two gaps with seaweed bait in the
    // narrow one, thick double columns, a zigzag of two walls (gaps at opposite ends) and walls whose
    // gap slides up and down. Early on the gap stays near the middle; later it can be anywhere.
    // Variants off = only the original straight wall.
    enum WallKind { Straight, Lean, Bow, TwoGaps, Thick, Zigzag, Sliding }

    void TrashWall(float x, float d)
    {
        float bottom = LowestTrash(x) - 0.15f, top = HighestTrash(x) + 0.15f;
        const float step = 0.55f;
        int slots = Mathf.Max(3, Mathf.FloorToInt((top - bottom) / step) + 1);
        int gapSize = d < 0.6f ? 3 : 2;  // 3 slots = 1.65 units, 2 slots = 1.1 units

        WallKind kind = trashWallVariants ? PickWall(d) : WallKind.Straight;
        switch (kind)
        {
            case WallKind.Lean:
            {
                bool[] open = Gaps(slots, gapSize, d);
                WallColumn(x, bottom, step, open, (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.6f, 1.3f), 0f, 0f, 0f);
                break;
            }
            case WallKind.Bow:
            {
                bool[] open = Gaps(slots, gapSize, d);
                WallColumn(x, bottom, step, open, 0f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(0.4f, 0.8f), 0f, 0f);
                break;
            }
            case WallKind.TwoGaps:
            {
                // A roomy gap and a tight one with seaweed in it: safe, or fed.
                bool[] open = new bool[slots];
                int wide = gapSize, tight = 2;
                int a = Random.Range(0, Mathf.Max(1, slots / 2 - wide + 1));
                int b = Random.Range(Mathf.Min(slots - tight, slots / 2 + 1), slots - tight + 1);
                bool wideLow = Random.value < 0.5f;
                int wideAt = wideLow ? a : Mathf.Min(b, slots - wide), tightAt = wideLow ? b : a;
                for (int i = 0; i < wide; i++) open[Mathf.Clamp(wideAt + i, 0, slots - 1)] = true;
                for (int i = 0; i < tight; i++) open[Mathf.Clamp(tightAt + i, 0, slots - 1)] = true;
                WallColumn(x, bottom, step, open, 0f, 0f, 0f, 0f);
                FoodAt(new Vector2(x + 0.1f, bottom + (tightAt + 0.5f) * step));
                break;
            }
            case WallKind.Thick:
            {
                bool[] open = Gaps(slots, gapSize + 1, d);   // one slot more: the staggered column narrows it
                WallColumn(x - 0.3f, bottom, step, open, 0f, 0f, 0f, 0f);
                WallColumn(x + 0.3f, bottom + step * 0.5f, step, open, 0f, 0f, 0f, 0f);   // staggered, a short tunnel
                break;
            }
            case WallKind.Zigzag:
            {
                // Two walls a little apart, gaps at opposite ends: over the first, under the second (or the reverse).
                bool firstHigh = Random.value < 0.5f;
                int zig = Mathf.Max(gapSize, 3);
                bool[] one = new bool[slots], two = new bool[slots];
                for (int i = 0; i < zig; i++) { one[firstHigh ? slots - 1 - i : i] = true; two[firstHigh ? i : slots - 1 - i] = true; }
                float half = Random.Range(1.2f, 1.7f);
                WallColumn(x - half, bottom, step, one, 0f, 0f, 0f, 0f);
                WallColumn(x + half, bottom, step, two, 0f, 0f, 0f, 0f);
                break;
            }
            case WallKind.Sliding:
            {
                // The whole column slides up and down together, so the gap moves: time the pass.
                bool[] open = Gaps(slots, Mathf.Max(gapSize, 3), 0f);   // gap starts mid-wall, it travels anyway
                WallColumn(x, bottom, step, open, 0f, 0f, Random.Range(0.4f, 0.6f), Random.Range(2.8f, 4.5f));
                break;
            }
            default:
                WallColumn(x, bottom, step, Gaps(slots, gapSize, d), 0f, 0f, 0f, 0f);
                break;
        }
    }

    WallKind PickWall(float d)
    {
        float[] w =
        {
            1f,                                         // Straight
            0.5f,                                       // Lean
            0.4f,                                       // Bow
            d >= 0.15f ? 0.5f : 0f,                     // TwoGaps
            d >= 0.35f ? 0.4f : 0f,                     // Thick
            d >= 0.3f ? Mathf.Lerp(0.2f, 0.8f, d) : 0f, // Zigzag
            d >= 0.5f ? Mathf.Lerp(0.2f, 0.7f, d) : 0f, // Sliding
        };
        float total = 0f;
        foreach (float v in w) total += v;
        float pick = Random.value * total;
        for (int i = 0; i < w.Length; i++) { pick -= w[i]; if (pick <= 0f) return (WallKind)i; }
        return WallKind.Straight;
    }

    // One gap of gapSize slots: near the middle early, anywhere (even at the very top or bottom) later.
    static bool[] Gaps(int slots, int gapSize, float d)
    {
        bool[] open = new bool[slots];
        int maxStart = Mathf.Max(0, slots - gapSize);
        float spread = Mathf.Lerp(0.35f, 1f, d);   // share of the wall the gap can be in
        int mid = maxStart / 2, reach = Mathf.CeilToInt(maxStart * 0.5f * spread);
        int start = Mathf.Clamp(Random.Range(mid - reach, mid + reach + 1), 0, maxStart);
        for (int i = 0; i < gapSize; i++) open[Mathf.Min(slots - 1, start + i)] = true;
        return open;
    }

    // Builds one column bottom to top, skipping open slots. lean = sideways shift from bottom to top,
    // bow = sideways bulge in the middle, slide = up/down travel of the whole column (with its period).
    void WallColumn(float x, float bottom, float step, bool[] open, float lean, float bow, float slide, float slidePeriod)
    {
        int slots = open.Length;
        float phase = Random.value * Mathf.PI * 2f;
        for (int i = 0; i < slots; i++)
        {
            if (open[i]) continue;
            float t = slots > 1 ? i / (float)(slots - 1) : 0.5f;
            float px = x + lean * (t - 0.5f) + bow * Mathf.Sin(t * Mathf.PI) + Random.Range(-0.08f, 0.08f);
            float y = bottom + i * step + Random.Range(-0.06f, 0.06f);
            GameObject piece = Trash(new Vector2(px, y));
            if (piece == null || slide <= 0f) continue;
            Trashdrift drift = piece.GetComponent<Trashdrift>();
            if (drift != null) drift.enabled = false;
            TrashSlide s = piece.AddComponent<TrashSlide>();
            s.amplitude = slide;
            s.period = slidePeriod;
            s.phase = phase;   // the whole column moves together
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

    enum NetKind { Any, Hanging, Low }

    // A net with one gap: hanging from the surface (gap below) or drifting low (gap above).
    // Harder later: smaller gaps, and some low nets drift up and down so the gap opens and closes.
    void Net(float x, NetKind kind = NetKind.Any)
    {
        float floor = FloorY(x) + (seabedHazards ? seabedHeight : 0.2f);
        float water = surfaceY - floor;
        float gap = GapNow;
        bool hanging = kind == NetKind.Hanging || (kind == NetKind.Any && Random.value < 0.55f);
        if (hanging)
        {
            Sprite sprite = NetTrap.LoadSprite("net_panel");
            float maxH = water - gap;
            if (maxH < 0.8f) return;
            float h = Mathf.Min(maxH, Random.Range(1.5f, Mathf.Lerp(2.3f, 2.8f, NetDifficulty)));
            float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
            float top = surfaceY + 0.12f;
            NetTrap net = NewNet(sprite, new Vector3(x, top - h * 0.5f, 0f), scale, NetTrap.Shape.Box);
            net.sway = 2f;
            net.AddFloats(3, sprite.bounds.extents.y * 0.97f);
        }
        else
        {
            Sprite sprite = NetTrap.LoadSprite("net");
            bool moving = Random.value < Ramp(movingNetChance);
            float amp = moving ? movingNetAmplitude : 0f;
            float maxH = water - gap - amp * 2f;   // room above it even at the top of its drift
            if (maxH < 0.8f) { moving = false; amp = 0f; maxH = water - gap; }
            if (maxH < 0.8f) return;
            float h = Mathf.Min(maxH, Random.Range(1.3f, Mathf.Lerp(1.9f, 2.4f, NetDifficulty)));
            float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
            // A drifting net's lowest point still touches the floor; at its highest a gap opens under it.
            NetTrap net = NewNet(sprite, new Vector3(x, floor + h * 0.5f - 0.1f + amp, 0f), scale, NetTrap.Shape.Diamond);
            net.sway = 5f;
            if (moving)
            {
                NetDrift drift = net.gameObject.AddComponent<NetDrift>();
                drift.amplitude = amp;
                drift.period = Random.Range(movingNetPeriod.x, movingNetPeriod.y);
            }
        }
    }

    // The tutorial's lesson net: a hanging net from the surface all the way down into the floor, so there
    // is no gap to swim through. Dash through it, or get caught and struggle free.
    NetTrap WallNet(float x)
    {
        Sprite sprite = NetTrap.LoadSprite("net_panel");
        float top = surfaceY + 0.12f;
        float bottom = FloorY(x) - 0.25f;
        float h = Mathf.Max(1f, top - bottom);
        float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
        NetTrap net = NewNet(sprite, new Vector3(x, top - h * 0.5f, 0f), scale, NetTrap.Shape.Box);
        net.sway = 1.5f;
        // Thinner than it is tall-scaled (playtest: too wide): squeeze only its width.
        float thin = Mathf.Clamp(lessonNetWidth, 0.1f, 1f);
        Vector3 ls = net.transform.localScale;
        net.transform.localScale = new Vector3(ls.x * thin, ls.y, ls.z);
        net.AddFloats(2, sprite.bounds.extents.y * 0.97f);
        foreach (Transform f in net.GetComponentsInChildren<Transform>())
            if (f.name == "Float") f.localScale = new Vector3(f.localScale.x / thin, f.localScale.y, f.localScale.z);   // floats keep their shape
        return net;
    }

    // A net the player has already seen: any of it left of the view's right edge.
    bool Seen(Transform net)
    {
        foreach (SpriteRenderer r in net.GetComponentsInChildren<SpriteRenderer>())
            if (r.enabled && r.bounds.min.x < chaseCamera.Right) return true;
        return false;
    }

    // Where the shelter coral can go: x, or farther on, so that it stands `room` past every net already in view.
    public float PastSeenNets(float x, float room)
    {
        foreach (Transform t in spawned)
            if (t != null && t.GetComponent<NetTrap>() != null && Seen(t)) x = Mathf.Max(x, t.position.x + room);
        return x;
    }

    // Removes nets built near x but not yet on screen (the shelter coral spawns where a net may be waiting).
    // One in view is never taken away (it vanished in front of the player), nor one that is holding the fish.
    public void ClearNetsNear(float x, float radius)
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            Transform t = spawned[i];
            if (t == null) continue;
            NetTrap net = t.GetComponent<NetTrap>();
            if (net == null || net.IsHolding) continue;
            if (Mathf.Abs(t.position.x - x) > radius || Seen(t)) continue;
            spawned.RemoveAt(i);
            Destroy(t.gameObject);
        }
    }

    NetTrap NewNet(Sprite sprite, Vector3 at, float scale, NetTrap.Shape shape)
    {
        NetTrap net = NetTrap.Create(sprite, at, scale, shape, netSortingLayer, netSortingOrder, spriteMaterial, itemRoot);
        net.pressesToEscape = PressesNow;
        net.holdPull = 8f;   // strong enough to hold the fish against the scroll
        netsBuilt++;
        net.tearOnDash = false;
        spawned.Add(net.transform);
        return net;
    }

    // Something on the floor that hurts or snags: a pile of trash (taught earlier) or,
    // once nets are introduced, a ghost net caught on the seabed.
    void Seabed(float x, bool netAbove, bool allowTall = true)
    {
        if (nets && netsAllowed && !netAbove && Random.value < seabedNetChance)
        {
            SeabedNets(x, allowTall);
            return;
        }
        SeabedTrash(x);
    }

    // One ground net, or (more often later) a row of 2-3 with uneven gaps, sometimes with seaweed
    // floating just above as bait.
    void SeabedNets(float x, bool allowTall = true)
    {
        int count = Random.value < Ramp(groundClusterChance) ? Random.Range(2, 4) : 1;
        float at = x, highest = 0f, first = x;
        for (int i = 0; i < count; i++)
        {
            float w = SeabedNet(at, allowTall, out float rise);
            highest = Mathf.Max(highest, rise);
            if (i < count - 1) at += w * 0.5f + Random.Range(groundClusterGap.x, groundClusterGap.y) + Random.Range(groundNetWidth.x, groundNetWidth.y) * 0.5f;
        }
        if (Random.value < Ramp(baitChance))
        {
            float bx = (first + at) * 0.5f;
            float by = FloorY(bx) + highest + Random.Range(0.45f, 0.8f);
            if (by < surfaceY - 0.6f) FoodAt(new Vector2(bx, by));
        }
    }

    // A ghost net caught on the seabed: random width, how far it sticks up, and stretch, all growing
    // with net difficulty. Returns its width; rise = how far it sticks up out of the sand.
    float SeabedNet(float x, bool allowTall = true) => SeabedNet(x, allowTall, out _);
    float SeabedNet(float x, bool allowTall, out float rise)
    {
        Sprite sprite = NetTrap.LoadSprite("net_seabed");
        float k = NetDifficulty;
        float w = Random.Range(groundNetWidth.x, Mathf.Lerp(Mathf.Lerp(groundNetWidth.x, groundNetWidth.y, 0.6f), groundNetWidth.y, k));
        float scale = w / Mathf.Max(0.01f, sprite.bounds.size.x);
        Vector2 riseRange = Vector2.Lerp(groundNetRiseEarly, groundNetRiseLate, k);
        rise = Random.Range(riseRange.x, riseRange.y);
        if (!allowTall) rise = Mathf.Min(rise, seabedHeight);
        float baseH = sprite.bounds.size.y * scale;
        // Taller than the art (up to Max Stretch), and always tall enough to stay buried in the sand.
        float stretch = Random.Range(0.85f, Mathf.Lerp(1.1f, groundNetMaxStretch, k));
        stretch = Mathf.Max(stretch, (rise + 0.25f) / Mathf.Max(0.01f, baseH));
        float h = baseH * stretch;
        // Half sunk into the sand, drawn behind the ground so it looks buried.
        NetTrap net = NetTrap.Create(sprite, new Vector3(x, FloorY(x) + rise - h * 0.5f, 0f), scale,
                                     NetTrap.Shape.Box, groundSortingLayer, groundSortingOrder - 1, spriteMaterial, itemRoot);
        net.transform.localScale = new Vector3(Random.value < 0.5f ? -scale : scale, scale * stretch, 1f);   // flipped for variety
        net.pressesToEscape = PressesNow;
        net.holdPull = 8f;
        net.sway = Random.Range(0.6f, 1.6f);
        net.bob = 0.01f;
        net.halfSize = new Vector2(sprite.bounds.extents.x * 0.85f, sprite.bounds.extents.y * 0.8f);
        spawned.Add(net.transform);
        netsBuilt++;
        return w;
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
        else GroundSeaweed.Place(go);   // sometimes the tall clump; either way it sways
        spawned.Add(go.transform);
    }

    // Floating seaweed at an exact spot (bait above a ground net).
    void FoodAt(Vector2 at)
    {
        GameObject prefab = Pick(foodPrefabs);
        if (prefab == null || !FloatingFood.Available) return;
        GameObject go = Instantiate(prefab, new Vector3(at.x, at.y, 0f), prefab.transform.rotation, itemRoot);
        FloatingFood.Make(go);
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
        sr.color = FloorLip;                       // the same water over it as the floor's top
        DepthFX.AddOccluder(sr);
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

    // ------------------------------------------------------------------ smashing
    // Breaks whatever stands inside this part of the water: seaweed, trash, sand mounds, coral decor.
    // (Nets are the shark's own business: NetTrap.Tear.) Returns how many broke.
    public int Smash(Rect area, Vector2 blow)
    {
        int broken = 0;
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            Transform t = spawned[i];
            if (t == null || t.GetComponent<NetTrap>() != null) continue;
            SpriteRenderer[] parts = t.GetComponentsInChildren<SpriteRenderer>();
            bool hit = false;
            foreach (SpriteRenderer r in parts)
            {
                if (!r.enabled || r.name == "Outline") continue;
                Bounds b = r.bounds;
                Vector3 half = b.extents * 0.7f;           // the picture itself, not its empty corners
                if (b.center.x - half.x < area.xMax && b.center.x + half.x > area.xMin &&
                    b.center.y - half.y < area.yMax && b.center.y + half.y > area.yMin) { hit = true; break; }
            }
            if (!hit) continue;
            foreach (SpriteRenderer r in parts) if (r.name != "Outline") ShatterFX.Burst(r, blow);
            spawned.RemoveAt(i);
            t.gameObject.SetActive(false);                 // gone at once (it can't be eaten now)
            Destroy(t.gameObject);
            broken++;
        }
        return broken;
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

// Moves a fishing net slowly up and down (from where it was placed upward and back), so its gap
// opens and closes. Holds still while it has the fish.
public class NetDrift : MonoBehaviour
{
    public float amplitude = 0.5f;
    public float period = 5f;
    NetTrap net;
    float baseY, phase, offset;

    void Start()
    {
        net = GetComponent<NetTrap>();
        baseY = transform.position.y - amplitude;   // placed at its middle height
        phase = Random.value * Mathf.PI * 2f;
    }

    void Update()
    {
        if (net == null || net.IsHolding || net.IsTorn) return;
        offset += Time.deltaTime;
        float y = baseY + amplitude * (1f + Mathf.Sin(offset / Mathf.Max(0.5f, period) * Mathf.PI * 2f + phase));
        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, y, p.z);
    }
}

// Slides a piece of a trash wall up and down; every piece in the column shares the phase, so the gap moves.
public class TrashSlide : MonoBehaviour
{
    public float amplitude = 0.5f, period = 3.5f, phase;
    float baseY;
    bool started;

    void Start() { baseY = transform.position.y; started = true; }

    void Update()
    {
        if (!started) return;
        Vector3 p = transform.position;
        float y = baseY + amplitude * Mathf.Sin(Time.time / Mathf.Max(0.5f, period) * Mathf.PI * 2f + phase);
        transform.position = new Vector3(p.x, y, p.z);
    }
}
