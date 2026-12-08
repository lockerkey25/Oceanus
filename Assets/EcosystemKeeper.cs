using System.Collections.Generic;
using UnityEngine;

// Keeps the ecosystem alive:
//   - At the start of the scene, randomly places `coralCount` coral shelters on the seafloor
//     and an equal number of predators (1:1 ratio with corals) in the water.
//   - Predators eat prey, and this brings new prey in now and then so the population never
//     runs out, capped by (shelters left * preyPerShelter).
public class EcosystemKeeper : MonoBehaviour
{
    // Automatically adds an EcosystemKeeper when a scene has both predators and prey
    // (such as Reef) even if one wasn't placed in the scene yet.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInScene()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        SpawnIfNeeded();
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        SpawnIfNeeded();
    }

    static void SpawnIfNeeded()
    {
        if (FindAnyObjectByType<EcosystemKeeper>() != null) return;
        if (FindAnyObjectByType<Prey>() == null || FindAnyObjectByType<Pred>() == null) return;
        new GameObject("Ecosystem", typeof(EcosystemKeeper));
    }

    [Header("Initial Random Spawn (1:1 Coral to Predator)")]
    [Tooltip("Randomly spawn corals and predators across the map when the scene starts.")]
    public bool spawnCoralsAndPredatorsOnStart = true;
    [Tooltip("Total amount of coral shelters to spawn at start (also spawns the same number of predators, 1:1). " +
             "If 0, uses the number of corals already placed in the scene.")]
    public int coralCount = 15;
    [Range(0f, 0.5f)]
    [Tooltip("Random size variation for spawned corals (0.1 = +-10% size).")]
    public float coralSizeVariation = 0.1f;
    [Tooltip("Predators never spawn closer than this to the player at the start.")]
    public float minPredatorDistanceFromPlayer = 7f;
    [Tooltip("Minimum spacing between spawned corals, and between spawned predators.")]
    public float minSpawnSpacing = 2.5f;
    public string terrainTag = "terrain";

    [Header("Prey Respawning")]
    [Tooltip("How many total prey to have in the scene right when the level starts (capped by the shelter limit).")]
    public int initialPreyCount = 45;
    [Tooltip("Maximum prey allowed in the scene (0 = use shelterCount * preyPerShelter).")]
    public int preyCount = 0;
    [Tooltip("Limit max prey to (shelters left * preyPerShelter). 0 = don't limit by shelters.")]
    public int preyPerShelter = 3;
    public string shelterTag = "shelter";
    [Tooltip("Seconds between new prey while below the count.")]
    public float respawnDelay = 1f;
    [Tooltip("New prey never appear closer than this to a predator.")]
    public float minDistanceFromPredator = 3f;
    public bool preferOffscreen = true;

    [Header("Off-Camera Culling & Camera-Window Spawning")]
    [Tooltip("Apart from corals (shelters), remove everything (prey, predators, food, trash/microplastics) that is further than this distance outside the camera view.")]
    public bool cullOffscreenEntities = true;
    [Tooltip("World units beyond the camera edges before non-coral entities are destroyed to reduce RAM/CPU load.")]
    public float despawnDistanceFromCamera = 8f;
    [Tooltip("Maximum active prey kept near the camera at one time (still capped by shelters * preyPerShelter).")]
    public int maxActivePreyNearCamera = 18;
    [Tooltip("Maximum active predators kept near the camera at one time (still capped by active shelter count).")]
    public int maxActivePredatorsNearCamera = 4;
    [Tooltip("Seconds between predator respawn checks as the camera moves across the map.")]
    public float predatorRespawnDelay = 1.5f;
    [Tooltip("How often (in seconds) to cull entities that are too far off-camera.")]
    public float cullCheckInterval = 0.25f;

    private struct PlatformSegment
    {
        public Vector2 a;
        public Vector2 b;
        public float length;
    }

    private readonly List<GameObject> templates = new List<GameObject>();
    private readonly List<GameObject> coralTemplates = new List<GameObject>();
    private readonly List<GameObject> predTemplates = new List<GameObject>();
    private readonly List<Vector2> spawnPoints = new List<Vector2>();
    private readonly List<PlatformSegment> upwardPlatforms = new List<PlatformSegment>();
    private float totalPlatformLength;
    private int target;
    private bool hasShelters;
    private float timer;
    private float predTimer;
    private float cullTimer;
    private Camera cam;
    private PlayerMovement cachedPlayer;
    private Rect mapArea;
    private float waterSurfaceY;

    // The fish may be moved after the predators spawn (the title card drops it at its own
    // start point), so check again once everything has woken up.
    void Start()
    {
        MovePredatorsAwayFromPlayer(minPredatorDistanceFromPlayer);
    }

    // Call when the player is about to get control (e.g. the end of the title card). Only
    // predators that are really close get moved, so nothing visibly pops away on screen.
    public static void KeepPredatorsAwayFromPlayer(float distance = 2.5f)
    {
        EcosystemKeeper k = FindAnyObjectByType<EcosystemKeeper>();
        if (k != null) k.MovePredatorsAwayFromPlayer(distance);
    }

    // Any predator closer than `distance` to the player is moved to a free spot in open water
    // at least Min Predator Distance From Player away (and away from the other predators).
    public void MovePredatorsAwayFromPlayer(float distance)
    {
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player == null) return;
        Vector2 pp = player.transform.position;
        Pred[] preds = FindObjectsByType<Pred>();
        var others = new List<Vector2>();
        foreach (Pred p in preds) others.Add(p.transform.position);
        for (int i = 0; i < preds.Length; i++)
        {
            Pred p = preds[i];
            if (p == null || Vector2.Distance(p.transform.position, pp) >= distance) continue;
            GetSpriteMetrics(p.gameObject, out float radius, out _);
            int own = others.IndexOf(p.transform.position);
            if (own >= 0) others.RemoveAt(own);
            if (TryPickPredatorSpot(mapArea, waterSurfaceY, radius, player, others, out Vector2 spot))
            {
                p.Relocate(spot);
                others.Add(spot);
            }
            else others.Add(p.transform.position);
        }
    }

    void Awake()
    {
        SyncAllSpriteColliderBorders();
        cam = Camera.main;
        cachedPlayer = FindAnyObjectByType<PlayerMovement>();
        mapArea = FindMapArea(out waterSurfaceY);

        bool isMainMenu = SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

        if (spawnCoralsAndPredatorsOnStart && !isMainMenu)
        {
            RandomizeCoralsAndPredators();
        }

        Prey[] prey = FindObjectsByType<Prey>();
        int shelterCount = CountShelters();
        hasShelters = shelterCount > 0;
        int initialMax = (hasShelters && preyPerShelter > 0) ? shelterCount * preyPerShelter : prey.Length;
        target = preyCount > 0 ? preyCount : Mathf.Max(prey.Length, initialMax);

        // One hidden copy of each kind of prey to clone from later, and remove any initial
        // off-camera prey (or rescue on-camera prey that started inside terrain).
        var kinds = new HashSet<Sprite>();
        int keptPreyCount = 0;
        foreach (Prey p in prey)
        {
            if (p == null) continue;
            SpriteRenderer sr = p.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null && kinds.Add(sr.sprite))
            {
                GameObject copy = Instantiate(p.gameObject, transform);
                copy.SetActive(false);
                copy.name = p.name + " (template)";
                templates.Add(copy);
            }

            if (!isMainMenu && cullOffscreenEntities && IsBeyondDespawnDistance(p.transform.position))
            {
                p.gameObject.SetActive(false);
                Destroy(p.gameObject);
                continue;
            }

            float r = Mathf.Max(0.25f, TerrainBlocker.RadiusOf(p));
            Vector2 pos = p.transform.position;
            if (!IsClearWater(pos, r))
            {
                if (TryPickClearWaterSpot(r, false, null, out Vector2 safePos))
                {
                    pos = safePos;
                    p.transform.position = pos;
                }
            }
            if (IsClearWater(pos, r)) spawnPoints.Add(pos);
            keptPreyCount++;
        }

        // The four small reef fish (2-frame swim) join the prey kinds (SmallFish.cs). The classic main menu
        // also gets one of each swimming from the start (the canister menu has its own aquarium, MenuAquarium).
        bool classicMenu = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == SceneFlow.MainMenu;
        if (!isMainMenu || classicMenu)
        {
            int before = templates.Count;
            SmallFish.AddReefTemplates(templates, transform);
            if (classicMenu)
                for (int i = before; i < templates.Count; i++)
                {
                    GetSpriteMetrics(templates[i], out float rad, out _);
                    if (TryPickClearWaterSpot(Mathf.Max(0.25f, rad), false, null, out Vector2 spot))
                    {
                        GameObject fish = Instantiate(templates[i], spot, templates[i].transform.rotation);
                        fish.name = templates[i].name.Replace(" (template)", "");
                        fish.SetActive(true);
                    }
                }
        }

        // Spawn initial prey within the active camera window up to the active/shelter cap.
        if (templates.Count > 0 && !isMainMenu)
        {
            int maxAllowed = initialMax;
            if (preyCount > 0)
                maxAllowed = (hasShelters && preyPerShelter > 0) ? Mathf.Min(preyCount, initialMax) : preyCount;
            int startCount = initialPreyCount > 0 ? Mathf.Min(initialPreyCount, maxAllowed) : maxAllowed;
            if (cullOffscreenEntities && maxActivePreyNearCamera > 0)
                startCount = Mathf.Min(startCount, maxActivePreyNearCamera);

            Pred[] activePreds = FindObjectsByType<Pred>();
            for (int i = keptPreyCount; i < startCount; i++)
            {
                GameObject template = templates[Random.Range(0, templates.Count)];
                GetSpriteMetrics(template, out float r, out _);
                float clearRadius = Mathf.Max(0.25f, r);
                if (TryPickClearWaterSpot(clearRadius, false, activePreds, out Vector2 spot) ||
                    TryPickClearWaterSpot(clearRadius, false, null, out spot))
                {
                    GameObject fish = Instantiate(template, spot, template.transform.rotation);
                    fish.name = template.name.Replace(" (template)", "");
                    fish.SetActive(true);
                }
            }
        }

        if (!isMainMenu && cullOffscreenEntities)
            CullOffscreenEverythingExceptCorals();

        timer = respawnDelay;
        predTimer = predatorRespawnDelay;
        cullTimer = cullCheckInterval;
    }

    // Ensures every sprite object in the scene has its Collider2D borders synced to the
    // actual sprite pixel physics shape (skipping custom multi-path terrain colliders).
    public static void SyncAllSpriteColliderBorders()
    {
        SpriteRenderer[] renderers = FindObjectsByType<SpriteRenderer>();
        var shapePoints = new List<Vector2>();
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr.sprite == null) continue;
            GameObject go = sr.gameObject;
            if (go.name == "Reef Maze" || go.name == "Seafloor" || go.CompareTag("terrain")) continue;

            Sprite sprite = sr.sprite;
            PolygonCollider2D poly = go.GetComponent<PolygonCollider2D>();
            if (poly != null)
            {
                int shapeCount = sprite.GetPhysicsShapeCount();
                if (shapeCount > 0 && poly.pathCount != shapeCount)
                {
                    poly.pathCount = shapeCount;
                    for (int i = 0; i < shapeCount; i++)
                    {
                        shapePoints.Clear();
                        sprite.GetPhysicsShape(i, shapePoints);
                        poly.SetPath(i, shapePoints);
                    }
                }
            }

            CapsuleCollider2D capsule = go.GetComponent<CapsuleCollider2D>();
            if (capsule != null)
            {
                capsule.size = sprite.bounds.size;
                capsule.offset = sprite.bounds.center;
            }
        }
        Physics2D.SyncTransforms();
    }

    // ------------------------------------------------------------------ initial random coral & pred spawn

    void RandomizeCoralsAndPredators()
    {
        GameObject[] existingCorals;
        try { existingCorals = GameObject.FindGameObjectsWithTag(shelterTag); }
        catch (UnityException) { existingCorals = new GameObject[0]; }

        Pred[] existingPreds = FindObjectsByType<Pred>();
        if (existingCorals.Length == 0 || existingPreds.Length == 0) return;

        int totalToSpawn = coralCount > 0 ? coralCount : existingCorals.Length;

        // Save one hidden template per unique sprite for corals and predators, then remove the hand-placed ones.
        var seenCoralSprites = new HashSet<Sprite>();
        foreach (GameObject c in existingCorals)
        {
            SpriteRenderer sr = c.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null && seenCoralSprites.Add(sr.sprite))
            {
                GameObject copy = Instantiate(c, transform);
                copy.SetActive(false);
                copy.tag = "Untagged";  // don't count hidden templates as active shelters
                copy.name = c.name + " (template)";
                ShelterDecay decay = copy.GetComponent<ShelterDecay>();
                if (decay != null)
                {
                    decay.greyTimeRange = new Vector2(17.5f, 28f);   // was 25-40: 30% shorter
                    decay.breakTimeRange = new Vector2(10.5f, 17.5f);   // was 15-25: 30% shorter
                }
                coralTemplates.Add(copy);
            }
            c.tag = "Untagged";
            c.SetActive(false);
            Destroy(c);
        }

        var seenPredSprites = new HashSet<Sprite>();
        foreach (Pred p in existingPreds)
        {
            SpriteRenderer sr = p.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null && seenPredSprites.Add(sr.sprite))
            {
                GameObject copy = Instantiate(p.gameObject, transform);
                copy.SetActive(false);
                copy.tag = "Untagged";
                copy.name = p.name + " (template)";
                predTemplates.Add(copy);
            }
            p.gameObject.SetActive(false);
            Destroy(p.gameObject);
        }

        Rect area = mapArea;
        float surfaceY = waterSurfaceY;
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();

        BuildUpwardPlatforms(area, surfaceY);

        // 1. Spawn `totalToSpawn` Corals on any upward-facing platform not inside terrain
        //    and at least as wide as the scaled coral.
        var placedCorals = new List<Vector2>();
        // Space already taken by a coral: the ones painted on the map, then each one placed here.
        var takenAreas = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == SceneFlow.Game
            ? ReefCoralGuide.PaintedAreas() : new List<Rect>();
        for (int i = 0; i < totalToSpawn; i++)
        {
            GameObject prefab = coralTemplates[Random.Range(0, coralTemplates.Count)];
            float scaleMult = 1f + Random.Range(-coralSizeVariation, coralSizeVariation);
            GetSpriteMetrics(prefab, out float baseRadius, out float basePivotToBottom, out float baseWidth);
            float radius = baseRadius * scaleMult;
            float pivotToBottom = basePivotToBottom * scaleMult;
            float coralWidth = baseWidth * scaleMult;
            SpriteRenderer art = prefab.GetComponentInChildren<SpriteRenderer>();
            float coralHeight = art != null && art.sprite != null
                ? art.sprite.bounds.size.y * Mathf.Abs(art.transform.lossyScale.y) * scaleMult : coralWidth;

            if (TryPickCoralSpot(area, surfaceY, coralWidth, coralHeight, radius, pivotToBottom, placedCorals, takenAreas, out Vector2 spot))
            {
                GameObject coral = Instantiate(prefab, spot, prefab.transform.rotation);
                coral.transform.localScale = prefab.transform.localScale * scaleMult;
                coral.name = prefab.name.Replace(" (template)", "");
                coral.tag = shelterTag;
                coral.SetActive(true);
                placedCorals.Add(spot);
                takenAreas.Add(CoralFootprint(spot, coralWidth, coralHeight, pivotToBottom));
            }
        }

        // 2. Spawn initial Predators within the active camera window (kept away from the player).
        int initialPredCap = totalToSpawn;
        if (cullOffscreenEntities && maxActivePredatorsNearCamera > 0)
            initialPredCap = Mathf.Min(initialPredCap, maxActivePredatorsNearCamera);

        Rect predSpawnArea = cullOffscreenEntities ? GetActiveSpawnRect(area) : area;
        var placedPreds = new List<Vector2>();
        for (int i = 0; i < initialPredCap; i++)
        {
            GameObject prefab = predTemplates[Random.Range(0, predTemplates.Count)];
            GetSpriteMetrics(prefab, out float radius, out _);

            if (TryPickPredatorSpot(predSpawnArea, surfaceY, radius, player, placedPreds, out Vector2 spot))
            {
                GameObject pred = Instantiate(prefab, spot, prefab.transform.rotation);
                pred.name = prefab.name.Replace(" (template)", "");
                pred.tag = "pred";
                pred.SetActive(true);
                placedPreds.Add(spot);
            }
        }
    }

    // Collects every upward-facing platform segment across all active terrain colliders
    // (both the main seafloor and any middle maze platforms/islands) that has open water
    // above it and solid terrain below it.
    void BuildUpwardPlatforms(Rect area, float surfaceY)
    {
        upwardPlatforms.Clear();
        totalPlatformLength = 0f;

        GameObject[] terrains;
        try { terrains = GameObject.FindGameObjectsWithTag(terrainTag); }
        catch (UnityException) { return; }

        float xMin = area.xMin + 1f;
        float xMax = area.xMax - 1f;
        float yMin = area.yMin + 0.2f;
        float yMax = surfaceY - 0.6f;

        foreach (GameObject go in terrains)
        {
            if (go == null || !go.activeInHierarchy) continue;

            foreach (PolygonCollider2D poly in go.GetComponents<PolygonCollider2D>())
            {
                if (poly == null || !poly.enabled || poly.isTrigger) continue;
                Transform tr = poly.transform;
                Vector2 offset = poly.offset;

                for (int p = 0; p < poly.pathCount; p++)
                {
                    Vector2[] pts = poly.GetPath(p);
                    int n = pts.Length;
                    if (n < 2) continue;

                    for (int i = 0; i < n; i++)
                    {
                        Vector2 w0 = tr.TransformPoint(pts[i] + offset);
                        Vector2 w1 = tr.TransformPoint(pts[(i + 1) % n] + offset);
                        TryAddPlatformSegment(w0, w1, poly, xMin, xMax, yMin, yMax);
                    }
                }
            }

            foreach (EdgeCollider2D edge in go.GetComponents<EdgeCollider2D>())
            {
                if (edge == null || !edge.enabled || edge.isTrigger) continue;
                Transform tr = edge.transform;
                Vector2 offset = edge.offset;
                Vector2[] pts = edge.points;
                for (int i = 0; i + 1 < pts.Length; i++)
                {
                    Vector2 w0 = tr.TransformPoint(pts[i] + offset);
                    Vector2 w1 = tr.TransformPoint(pts[i + 1] + offset);
                    TryAddPlatformSegment(w0, w1, null, xMin, xMax, yMin, yMax);
                }
            }
        }
    }

    void TryAddPlatformSegment(Vector2 w0, Vector2 w1, PolygonCollider2D ownerPoly, float xMin, float xMax, float yMin, float yMax)
    {
        Vector2 left = w0.x <= w1.x ? w0 : w1;
        Vector2 right = w0.x <= w1.x ? w1 : w0;

        float dx = right.x - left.x;
        float dy = Mathf.Abs(right.y - left.y);
        // Must have horizontal span and an upward-facing platform slope (not a steep wall).
        if (dx < 0.08f || dy > dx * 1.15f) return;

        Vector2 mid = 0.5f * (left + right);
        if (mid.x < xMin || mid.x > xMax || mid.y < yMin || mid.y > yMax) return;

        // Point just above the platform must be in open water (not inside any terrain).
        if (InsideTerrain(mid + Vector2.up * 0.2f)) return;

        // For polygon colliders (like Reef Maze islands & seabed), a point just below the
        // segment must be inside the rock polygon (rejects downward-facing cave ceilings).
        if (ownerPoly != null && !ownerPoly.OverlapPoint(mid + Vector2.down * 0.12f)) return;

        float len = Vector2.Distance(left, right);
        upwardPlatforms.Add(new PlatformSegment { a = left, b = right, length = len });
        totalPlatformLength += len;
    }

    // The picture of a coral standing at `spot` (a little narrower than the sprite, which has empty margins).
    static Rect CoralFootprint(Vector2 spot, float width, float height, float pivotToBottom)
    {
        return new Rect(spot.x - width * 0.45f, spot.y - pivotToBottom, width * 0.9f, height);
    }

    bool TryPickCoralSpot(Rect area, float surfaceY, float coralWidth, float coralHeight, float radius, float pivotToBottom,
                          List<Vector2> placed, List<Rect> taken, out Vector2 spot)
    {
        const int maxAttempts = 300;
        const float gap = 0.15f;   // open water left between two corals
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float minDist = attempt < 75 ? minSpawnSpacing : minSpawnSpacing * 0.4f;
            float x, floorY;

            if (upwardPlatforms.Count > 0 && totalPlatformLength > 0f)
            {
                // Pick a random upward-facing platform segment weighted by its length.
                float r = Random.Range(0f, totalPlatformLength);
                PlatformSegment chosen = upwardPlatforms[upwardPlatforms.Count - 1];
                float accum = 0f;
                for (int i = 0; i < upwardPlatforms.Count; i++)
                {
                    accum += upwardPlatforms[i].length;
                    if (r <= accum)
                    {
                        chosen = upwardPlatforms[i];
                        break;
                    }
                }

                Vector2 surfPt = Vector2.Lerp(chosen.a, chosen.b, Random.Range(0.1f, 0.9f));
                x = surfPt.x;
                floorY = surfPt.y;
                if (FindFloorBelow(x, surfPt.y + 0.35f, surfPt.y - 0.35f, out float exactY))
                    floorY = exactY;
            }
            else
            {
                x = Random.Range(area.xMin + 1f, area.xMax - 1f);
                float probeY = Random.Range(area.yMin + 0.5f, surfaceY - 0.4f);
                if (InsideTerrain(new Vector2(x, probeY))) continue;
                if (!FindFloorBelow(x, probeY, area.yMin - 2f, out floorY)) continue;
            }

            // Do not allow the coral to spawn bigger than the platform underneath it:
            // verify the upward-facing platform supports the entire width of the coral.
            if (!HasPlatformUnderCoral(x, floorY, coralWidth, out float settledFloorY))
                continue;

            Vector2 candidate = new Vector2(x, settledFloorY + pivotToBottom - 0.05f);
            if (candidate.y > surfaceY - 0.5f) continue;

            // Never on top of another coral, however crowded the map gets.
            Rect footprint = CoralFootprint(candidate, coralWidth + gap * 2f, coralHeight, pivotToBottom);
            bool covers = false;
            foreach (Rect other in taken)
                if (footprint.Overlaps(other)) { covers = true; break; }
            if (covers) continue;

            // Ensure the coral's base, center, top, and sides are in open water and not inside terrain.
            float sideOffset = Mathf.Max(0.15f, coralWidth * 0.5f);
            if (InsideTerrain(new Vector2(x, settledFloorY + 0.15f)) ||
                InsideTerrain(candidate) ||
                InsideTerrain(new Vector2(x, settledFloorY + pivotToBottom * 1.5f)) ||
                InsideTerrain(new Vector2(x - sideOffset, candidate.y)) ||
                InsideTerrain(new Vector2(x + sideOffset, candidate.y)))
            {
                continue;
            }

            bool tooClose = false;
            foreach (Vector2 other in placed)
                if (Vector2.Distance(candidate, other) < minDist) { tooClose = true; break; }
            if (tooClose) continue;

            spot = candidate;
            return true;
        }
        spot = default;
        return false;
    }

    // Verifies that the platform under `x` extends continuously across the full `coralWidth`
    // without dropping off a ledge or running into a rock wall.
    bool HasPlatformUnderCoral(float x, float centerFloorY, float coralWidth, out float minFloorY)
    {
        float halfWidth = coralWidth * 0.5f;
        minFloorY = centerFloorY;

        const int samples = 5;
        for (int i = 0; i < samples; i++)
        {
            float t = -1f + (2f * i) / (samples - 1); // -1, -0.5, 0, +0.5, +1
            float sampleX = x + t * halfWidth;

            if (!FindFloorBelow(sampleX, centerFloorY + 0.35f, centerFloorY - 0.35f, out float sampleFloorY))
                return false;

            // Reject if the floor drops off sharply under any part of the coral base.
            if (Mathf.Abs(sampleFloorY - centerFloorY) > 0.25f)
                return false;

            // Must have solid terrain right below the base and open water right above it.
            if (!InsideTerrain(new Vector2(sampleX, sampleFloorY - 0.08f)))
                return false;
            if (InsideTerrain(new Vector2(sampleX, sampleFloorY + 0.18f)))
                return false;

            if (sampleFloorY < minFloorY)
                minFloorY = sampleFloorY;
        }
        return true;
    }

    bool TryPickPredatorSpot(Rect area, float surfaceY, float radius, PlayerMovement player, List<Vector2> placed, out Vector2 spot)
    {
        const int maxAttempts = 60;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float x = Random.Range(area.xMin + 1f, area.xMax - 1f);
            float y = Random.Range(area.yMin + radius + 0.5f, surfaceY - radius - 0.4f);
            Vector2 candidate = new Vector2(x, y);

            if (!IsClearWater(candidate, radius)) continue;

            if (player != null && Vector2.Distance(candidate, player.transform.position) < minPredatorDistanceFromPlayer)
                continue;

            float minDist = attempt < 40 ? minSpawnSpacing : minSpawnSpacing * 0.4f;
            bool tooClose = false;
            foreach (Vector2 other in placed)
                if (Vector2.Distance(candidate, other) < minDist) { tooClose = true; break; }
            if (tooClose) continue;

            spot = candidate;
            return true;
        }
        spot = default;
        return false;
    }

    Rect FindMapArea(out float surfaceY)
    {
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        surfaceY = player != null ? player.waterLevelY : 3.095f;

        GameObject boundsGO = GameObject.Find("CameraBounds");
        Collider2D col = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        if (col != null && col.bounds.size.x > 0f)
        {
            Bounds b = col.bounds;
            return Rect.MinMaxRect(b.min.x + 0.5f, b.min.y + 0.5f, b.max.x - 0.5f, Mathf.Min(b.max.y, surfaceY - 0.3f));
        }

        ItemSpawner spawner = FindAnyObjectByType<ItemSpawner>();
        if (spawner != null)
        {
            Vector2 c = spawner.areaCenter;
            Vector2 s = spawner.areaSize;
            return new Rect(c.x - s.x * 0.5f, c.y - s.y * 0.5f, s.x, s.y);
        }

        return Rect.MinMaxRect(-22f, -1.5f, 11f, surfaceY - 0.3f);
    }

    bool InsideTerrain(Vector2 point)
    {
        foreach (Collider2D c in Physics2D.OverlapPointAll(point))
            if (!c.isTrigger && c.CompareTag(terrainTag)) return true;
        return false;
    }

    // Checks that the point and a circle of (radius + clearance) around it are completely
    // free of terrain colliders and within the water bounds.
    bool IsClearWater(Vector2 point, float radius)
    {
        float clearRadius = radius + 0.35f;
        if (point.y > waterSurfaceY - clearRadius || point.y < mapArea.yMin + clearRadius)
            return false;

        foreach (Collider2D c in Physics2D.OverlapCircleAll(point, clearRadius))
            if (!c.isTrigger && c.CompareTag(terrainTag)) return false;

        return true;
    }

    bool TryPickClearWaterSpot(float radius, bool mustBeOffscreen, Pred[] predators, out Vector2 spot)
    {
        Rect searchRect = cullOffscreenEntities ? GetActiveSpawnRect(mapArea) : mapArea;
        const int maxAttempts = 50;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float x = Random.Range(searchRect.xMin + 0.5f, searchRect.xMax - 0.5f);
            float y = Random.Range(Mathf.Max(searchRect.yMin, mapArea.yMin) + radius + 0.5f,
                                   Mathf.Min(searchRect.yMax, waterSurfaceY) - radius - 0.4f);
            Vector2 candidate = new Vector2(x, y);

            if (mustBeOffscreen && OnScreen(candidate)) continue;
            if (!IsClearWater(candidate, radius)) continue;

            if (predators != null)
            {
                bool safe = true;
                foreach (Pred pred in predators)
                    if (pred != null && Vector2.Distance(candidate, pred.transform.position) < minDistanceFromPredator)
                    {
                        safe = false;
                        break;
                    }
                if (!safe) continue;
            }

            spot = candidate;
            return true;
        }
        spot = default;
        return false;
    }

    // Returns the active spawn rectangle around the camera (intersected with fullArea) so newly
    // spawned entities appear inside the active window instead of far off-camera.
    Rect GetActiveSpawnRect(Rect fullArea)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || !cam.orthographic) return fullArea;

        Vector2 center = cam.transform.position;
        if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerMovement>();
        if (cachedPlayer != null && Vector2.Distance(center, cachedPlayer.transform.position) > 8f)
            center = cachedPlayer.transform.position;

        float margin = Mathf.Max(2.5f, despawnDistanceFromCamera - 0.8f);
        float halfW = cam.orthographicSize * cam.aspect + margin;
        float halfH = cam.orthographicSize + margin;

        float xMin = Mathf.Max(fullArea.xMin, center.x - halfW);
        float xMax = Mathf.Min(fullArea.xMax, center.x + halfW);
        float yMin = Mathf.Max(fullArea.yMin, center.y - halfH);
        float yMax = Mathf.Min(fullArea.yMax, center.y + halfH);

        if (xMax <= xMin + 1f || yMax <= yMin + 1f)
            return fullArea;

        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    // True if `pos` is further than `despawnDistanceFromCamera` outside the camera view (and away from the player).
    public bool IsBeyondDespawnDistance(Vector2 pos)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || !cam.orthographic) return false;

        float margin = Mathf.Max(2f, despawnDistanceFromCamera);
        float maxDx = cam.orthographicSize * cam.aspect + margin;
        float maxDy = cam.orthographicSize + margin;

        Vector2 camPos = cam.transform.position;
        bool outsideCam = Mathf.Abs(pos.x - camPos.x) > maxDx || Mathf.Abs(pos.y - camPos.y) > maxDy;
        if (!outsideCam) return false;

        if (cachedPlayer != null)
        {
            Vector2 pPos = cachedPlayer.transform.position;
            bool outsidePlayer = Mathf.Abs(pos.x - pPos.x) > maxDx || Mathf.Abs(pos.y - pPos.y) > maxDy;
            if (!outsidePlayer) return false;
        }
        return true;
    }

    // Removes everything (Prey, Predators, Food, Trash/Microplastics) that is beyond
    // `despawnDistanceFromCamera` outside the camera view, EXCEPT corals (shelters) and the player.
    void CullOffscreenEverythingExceptCorals()
    {
        if (!cullOffscreenEntities) return;

        // 1. Cull off-camera Prey (never cull the player or inactive templates).
        foreach (Prey p in FindObjectsByType<Prey>())
        {
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            if (p.GetComponent<PlayerMovement>() != null) continue;
            if (IsBeyondDespawnDistance(p.transform.position))
                Destroy(p.gameObject);
        }

        // 2. Cull off-camera Predators.
        foreach (Pred pred in FindObjectsByType<Pred>())
        {
            if (pred == null || !pred.gameObject.activeInHierarchy) continue;
            if (IsBeyondDespawnDistance(pred.transform.position))
                Destroy(pred.gameObject);
        }

        // 3. Cull off-camera Food.
        CullTagOffscreen("Food");

        // 4. Cull off-camera Trash & Microplastics.
        CullTagOffscreen("Trash");
    }

    void CullTagOffscreen(string tagToCull)
    {
        GameObject[] objs;
        try { objs = GameObject.FindGameObjectsWithTag(tagToCull); }
        catch (UnityException) { return; }

        for (int i = 0; i < objs.Length; i++)
        {
            GameObject go = objs[i];
            if (go == null || !go.activeInHierarchy) continue;
            if (IsBeyondDespawnDistance(go.transform.position))
                Destroy(go);
        }
    }

    bool FindFloorBelow(float x, float top, float bottom, out float floorY)
    {
        floorY = bottom;
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, top), Vector2.down, Mathf.Max(0.1f, top - bottom));
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag(terrainTag) && hit.normal.y > 0.35f)
            {
                floorY = hit.point.y;
                return true;
            }
        }
        return false;
    }

    static void GetSpriteMetrics(GameObject obj, out float radius, out float pivotToBottom)
    {
        GetSpriteMetrics(obj, out radius, out pivotToBottom, out _);
    }

    static void GetSpriteMetrics(GameObject obj, out float radius, out float pivotToBottom, out float width)
    {
        radius = 0.3f;
        pivotToBottom = 0.3f;
        width = 0.6f;
        SpriteRenderer sr = obj.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        Vector3 scale = sr.transform.lossyScale;
        Bounds b = sr.sprite.bounds;
        width = Mathf.Abs(b.size.x * scale.x);
        radius = Mathf.Max(Mathf.Abs(b.extents.x * scale.x), Mathf.Abs(b.extents.y * scale.y));
        pivotToBottom = -b.min.y * Mathf.Abs(scale.y);
    }

    void Update()
    {
        bool isMainMenu = SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

        // 1. Periodically remove off-camera entities (except corals and the player) to keep RAM/CPU low.
        if (!isMainMenu && cullOffscreenEntities)
        {
            cullTimer -= Time.deltaTime;
            if (cullTimer <= 0f)
            {
                cullTimer = Mathf.Max(0.1f, cullCheckInterval);
                CullOffscreenEverythingExceptCorals();
            }
        }

        // 2. Respawn Predators in the off-camera ring around the camera as the player moves.
        if (!isMainMenu && predTemplates.Count > 0)
        {
            predTimer -= Time.deltaTime;
            if (predTimer <= 0f)
            {
                predTimer = Mathf.Max(0.5f, predatorRespawnDelay);
                int shelterCap = hasShelters ? CountShelters() : coralCount;
                int maxPreds = (cullOffscreenEntities && maxActivePredatorsNearCamera > 0)
                    ? Mathf.Min(maxActivePredatorsNearCamera, shelterCap)
                    : shelterCap;

                Pred[] activePreds = FindObjectsByType<Pred>();
                if (activePreds.Length < maxPreds)
                {
                    GameObject prefab = predTemplates[Random.Range(0, predTemplates.Count)];
                    GetSpriteMetrics(prefab, out float predRadius, out _);
                    var existingPositions = new List<Vector2>(activePreds.Length);
                    foreach (Pred p in activePreds)
                        if (p != null) existingPositions.Add(p.transform.position);

                    if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerMovement>();
                    Rect spawnRect = cullOffscreenEntities ? GetActiveSpawnRect(mapArea) : mapArea;
                    if (TryPickPredatorSpotOffscreen(spawnRect, waterSurfaceY, predRadius, cachedPlayer, existingPositions, out Vector2 predSpot))
                    {
                        GameObject pred = Instantiate(prefab, predSpot, prefab.transform.rotation);
                        pred.name = prefab.name.Replace(" (template)", "");
                        pred.tag = "pred";
                        pred.SetActive(true);
                    }
                }
            }
        }

        // 3. Respawn Prey in the off-camera ring when timer elapses (check timer first to avoid per-frame allocations!).
        if (templates.Count == 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = respawnDelay;

        int maxPrey = target;
        if (hasShelters && preyPerShelter > 0)
        {
            int shelterCap = CountShelters() * preyPerShelter;
            maxPrey = preyCount > 0 ? Mathf.Min(target, shelterCap) : shelterCap;
        }
        if (!isMainMenu && cullOffscreenEntities && maxActivePreyNearCamera > 0)
            maxPrey = Mathf.Min(maxPrey, maxActivePreyNearCamera);

        if (FindObjectsByType<Prey>().Length >= maxPrey) return;

        GameObject template = templates[Random.Range(0, templates.Count)];
        GetSpriteMetrics(template, out float radius, out _);
        if (TryPickSpot(Mathf.Max(0.25f, radius), out Vector2 spot))
        {
            GameObject fish = Instantiate(template, spot, template.transform.rotation);
            fish.name = template.name.Replace(" (template)", "");
            fish.SetActive(true);
        }
    }

    bool TryPickPredatorSpotOffscreen(Rect area, float surfaceY, float radius, PlayerMovement player, List<Vector2> placed, out Vector2 spot)
    {
        const int maxAttempts = 40;
        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            float x = Random.Range(area.xMin + 0.5f, area.xMax - 0.5f);
            float y = Random.Range(Mathf.Max(area.yMin, mapArea.yMin) + radius + 0.5f,
                                   Mathf.Min(area.yMax, surfaceY) - radius - 0.4f);
            Vector2 candidate = new Vector2(x, y);

            if (preferOffscreen && OnScreen(candidate)) continue;
            if (!IsClearWater(candidate, radius)) continue;
            if (player != null && Vector2.Distance(candidate, player.transform.position) < minPredatorDistanceFromPlayer)
                continue;

            float minDist = attempt < 25 ? minSpawnSpacing : minSpawnSpacing * 0.4f;
            bool tooClose = false;
            foreach (Vector2 other in placed)
                if (Vector2.Distance(candidate, other) < minDist) { tooClose = true; break; }
            if (tooClose) continue;

            spot = candidate;
            return true;
        }
        spot = default;
        return false;
    }

    int CountShelters()
    {
        if (string.IsNullOrEmpty(shelterTag)) return 0;
        try { return GameObject.FindGameObjectsWithTag(shelterTag).Length; }
        catch (UnityException) { return 0; }
    }

    bool TryPickSpot(float radius, out Vector2 spot)
    {
        Pred[] predators = FindObjectsByType<Pred>();

        // First pass: off screen, clear of terrain, and away from predators.
        // Second pass: clear of terrain and away from predators.
        for (int pass = 0; pass < 2; pass++)
        {
            bool requireOffscreen = pass == 0 && preferOffscreen;

            // Try random clear-water points across the map first, then fall back to verified initial spawn points.
            if (TryPickClearWaterSpot(radius, requireOffscreen, predators, out spot))
                return true;

            if (spawnPoints.Count > 0)
            {
                int start = Random.Range(0, spawnPoints.Count);
                for (int i = 0; i < spawnPoints.Count; i++)
                {
                    Vector2 p = spawnPoints[(start + i) % spawnPoints.Count];
                    if (cullOffscreenEntities && IsBeyondDespawnDistance(p)) continue;
                    if (requireOffscreen && OnScreen(p)) continue;
                    if (!IsClearWater(p, radius)) continue;

                    bool safe = true;
                    foreach (Pred pred in predators)
                        if (pred != null && Vector2.Distance(p, pred.transform.position) < minDistanceFromPredator) { safe = false; break; }

                    if (safe) { spot = p; return true; }
                }
            }
        }
        spot = default;
        return false;
    }

    bool OnScreen(Vector2 p)
    {
        if (cam == null || !cam.orthographic) return false;
        Vector2 c = cam.transform.position;
        return Mathf.Abs(p.x - c.x) < cam.orthographicSize * cam.aspect + 0.5f &&
               Mathf.Abs(p.y - c.y) < cam.orthographicSize + 0.5f;
    }
}
