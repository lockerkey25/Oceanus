using System.Collections.Generic;
using UnityEngine;

// Spawns copies of prefabs over time, but only while the scene has fewer than a set
// number of objects with a given tag. One rule covers both jobs, only the numbers differ:
//   Food  : Spawn While Fewer Than = 3   -> only refills when food is running low.
//   Trash : Spawn While Fewer Than = 30  -> keeps adding trash until it hits the cap.
// Hand-placed objects count too, so the limits apply to everything in the level.
public class ItemSpawner : MonoBehaviour
{
    public enum Placement { InWater, OnSeafloor }

    [Header("What")]
    [Tooltip("Prefabs to pick from at random.")]
    public GameObject[] prefabs;

    [Tooltip("Tag used to count how many already exist (Food or Trash).")]
    public string countTag = "Food";

    [Header("When")]
    [Tooltip("Only spawn while the scene has fewer than this many objects with the tag (used when Max Per Shelter is 0).")]
    public int spawnWhileFewerThan = 3;

    [Tooltip("If > 0, limits max objects to (existing shelters * maxPerShelter) instead of Spawn While Fewer Than.")]
    public int maxPerShelter = 0;

    [Tooltip("Tag used to count active shelters when Max Per Shelter > 0.")]
    public string shelterTag = "shelter";

    [Tooltip("If true, spawns items up to the initial cap right when the scene starts.")]
    public bool fillOnStart = false;

    [Tooltip("Seconds between spawn checks. At most one object spawns per check.")]
    public float interval = 4f;

    [Tooltip("Seconds to wait after the game starts before the first check.")]
    public float firstDelay = 2f;

    [Header("Where")]
    public Placement placement = Placement.InWater;
    [Tooltip("Food only: share of seaweed that spawns FLOATING in open water instead of on the floor (playtest: players hugged the seabed, and starved swimming down to it).")]
    [Range(0f, 1f)] public float floatingShare = 0.5f;
    [Tooltip("Food only: floating seaweed placed just ahead of the fish when the level starts, so there's food in sight right away.")]
    public int startFoodNearPlayer = 2;

    [Tooltip("Spawn area in world space. Shown as a box in the Scene view when selected.")]
    public Vector2 areaCenter = Vector2.zero;
    public Vector2 areaSize = new Vector2(30f, 4f);

    [Tooltip("Tag of the seafloor collider.")]
    public string terrainTag = "terrain";

    [Tooltip("In Water: minimum gap between a spawned object and the seafloor.")]
    public float floorClearance = 0.3f;

    [Tooltip("On Seafloor: how far the object's base sinks into the floor so it looks rooted.")]
    public float sinkIntoFloor = 0.05f;

    [Header("Fairness")]
    [Tooltip("Try to spawn outside the camera view so objects don't pop in right in front of the player.")]
    public bool preferOffscreen = true;

    [Tooltip("Never spawn closer than this to the player.")]
    public float minDistanceFromPlayer = 2f;

    [Tooltip("Random spots to try per spawn before waiting for the next check.")]
    public int maxAttempts = 20;

    [Header("Off-Camera Culling & Camera-Window Spawning")]
    [Tooltip("Remove spawned items that are further than Despawn Distance From Camera outside the camera view, and only spawn within the active camera window.")]
    public bool cullOffscreen = true;

    [Tooltip("World units beyond the camera edges before items are destroyed to reduce RAM/CPU load.")]
    public float despawnDistanceFromCamera = 8f;

    [Tooltip("If > 0 and Cull Offscreen is enabled, caps how many items from this spawner can exist near the camera at once.")]
    public int maxActiveNearCamera = 15;

    private float timer;
    private Transform player;
    private Camera cam;
    private readonly HashSet<Sprite> prefabSprites = new HashSet<Sprite>();

    void Start()
    {
        timer = firstDelay;
        cam = Camera.main;

        PlayerMovement p = FindAnyObjectByType<PlayerMovement>();
        if (p != null) player = p.transform;

        RebuildPrefabSprites();
        ClampAreaToCameraBounds();

        // FindGameObjectsWithTag throws if the tag doesn't exist, so check once up front.
        try { GameObject.FindGameObjectsWithTag(countTag); }
        catch (UnityException)
        {
            Debug.LogWarning($"{name}: the tag '{countTag}' doesn't exist. Spawner disabled.");
            enabled = false;
            return;
        }

        if (prefabs != null && prefabs.Length > 0 &&
            !SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
        {
            RelocateInvalidExisting();

            if (fillOnStart)
            {
                int initialCap = GetMaxAllowed();
                int current = CountExisting();
                for (int i = current; i < initialCap; i++)
                    TrySpawn(allowOnscreen: true);
            }

            // Food in sight right away: a couple of floating seaweeds just ahead of the fish.
            if (countTag == "Food" && startFoodNearPlayer > 0 && player != null && FloatingFood.Available)
            {
                GameObject prefab = prefabs[0];
                GetSpriteSize(prefab, out float radius, out _);
                int placed = 0;
                for (int attempt = 0; attempt < 60 && placed < startFoodNearPlayer; attempt++)
                {
                    Vector2 spot = (Vector2)player.position + new Vector2(Random.Range(1.6f, 4.5f), Random.Range(-1.2f, 1.2f));
                    if (InsideTerrain(spot) || TouchesTerrain(spot, radius + 0.2f) || IsBlocked(spot, radius)) continue;
                    if (WaterSurface.Active != null && spot.y > WaterSurface.Active.restY - 0.6f) continue;
                    FloatingFood.Make(Instantiate(prefab, spot, prefab.transform.rotation, transform));
                    placed++;
                }
            }
        }
    }

    void RebuildPrefabSprites()
    {
        prefabSprites.Clear();
        if (prefabs == null) return;
        foreach (GameObject prefab in prefabs)
        {
            if (prefab == null) continue;
            SpriteRenderer sr = prefab.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
                prefabSprites.Add(sr.sprite);
        }
    }

    void ClampAreaToCameraBounds()
    {
        GameObject boundsGO = GameObject.Find("CameraBounds");
        Collider2D col = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        if (col == null || col.bounds.size.x <= 0f) return;

        Bounds b = col.bounds;
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        float surfaceY = pm != null ? pm.waterLevelY - 0.35f : 2.8f;

        Vector2 half = areaSize * 0.5f;
        float xMin = Mathf.Max(areaCenter.x - half.x, b.min.x + 1f);
        float xMax = Mathf.Min(areaCenter.x + half.x, b.max.x - 1f);
        float yMin = Mathf.Max(areaCenter.y - half.y, b.min.y + 1f);
        float yMax = Mathf.Min(areaCenter.y + half.y, Mathf.Min(b.max.y, surfaceY));

        if (xMax > xMin && yMax > yMin)
        {
            areaCenter = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            areaSize = new Vector2(xMax - xMin, yMax - yMin);
        }
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;

        if (prefabs == null || prefabs.Length == 0) return;

        if (cullOffscreen && !SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
            CullOffscreenExisting();

        if (CountExisting() >= GetMaxAllowed()) return;

        TrySpawn(allowOnscreen: false);
    }

    public int CountExisting()
    {
        if (prefabSprites.Count == 0 && prefabs != null && prefabs.Length > 0)
            RebuildPrefabSprites();

        GameObject[] all = GameObject.FindGameObjectsWithTag(countTag);
        if (prefabSprites.Count == 0) return all.Length;

        int count = 0;
        foreach (GameObject go in all)
        {
            if (go == null || !go.activeInHierarchy) continue;
            SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null && prefabSprites.Contains(SeaweedSway.IdentityOf(sr)))
                count++;
        }
        return count;
    }

    public int GetMaxAllowed()
    {
        int cap = spawnWhileFewerThan;
        if (maxPerShelter > 0 && !string.IsNullOrEmpty(shelterTag))
        {
            try
            {
                cap = GameObject.FindGameObjectsWithTag(shelterTag).Length * maxPerShelter;
            }
            catch (UnityException) { }
        }
        if (cullOffscreen && maxActiveNearCamera > 0 &&
            !SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
        {
            cap = Mathf.Min(cap, maxActiveNearCamera);
        }
        return cap;
    }

    void CullOffscreenExisting()
    {
        if (prefabSprites.Count == 0 && prefabs != null && prefabs.Length > 0)
            RebuildPrefabSprites();

        GameObject[] existing = GameObject.FindGameObjectsWithTag(countTag);
        for (int i = 0; i < existing.Length; i++)
        {
            GameObject go = existing[i];
            if (go == null || !go.activeInHierarchy) continue;
            if (prefabSprites.Count > 0)
            {
                SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
                if (sr == null || sr.sprite == null || !prefabSprites.Contains(SeaweedSway.IdentityOf(sr)))
                    continue;
            }
            if (IsBeyondDespawnDistance(go.transform.position))
            {
                go.SetActive(false);
                Destroy(go);
            }
        }
    }

    bool IsBeyondDespawnDistance(Vector2 pos)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || !cam.orthographic) return false;

        float margin = Mathf.Max(2f, despawnDistanceFromCamera);
        float maxDx = cam.orthographicSize * cam.aspect + margin;
        float maxDy = cam.orthographicSize + margin;

        Vector2 camPos = cam.transform.position;
        bool outsideCam = Mathf.Abs(pos.x - camPos.x) > maxDx || Mathf.Abs(pos.y - camPos.y) > maxDy;
        if (!outsideCam) return false;

        if (player != null)
        {
            Vector2 pPos = player.position;
            bool outsidePlayer = Mathf.Abs(pos.x - pPos.x) > maxDx || Mathf.Abs(pos.y - pPos.y) > maxDy;
            if (!outsidePlayer) return false;
        }
        return true;
    }

    void RelocateInvalidExisting()
    {
        Vector2 half = areaSize * 0.5f;
        Rect validRect = new Rect(areaCenter.x - half.x, areaCenter.y - half.y, areaSize.x, areaSize.y);

        GameObject[] existing = GameObject.FindGameObjectsWithTag(countTag);
        foreach (GameObject go in existing)
        {
            if (go == null) continue;
            if (prefabSprites.Count > 0)
            {
                SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
                if (sr == null || sr.sprite == null || !prefabSprites.Contains(SeaweedSway.IdentityOf(sr)))
                    continue;
            }

            Vector2 pos = go.transform.position;
            if (cullOffscreen && IsBeyondDespawnDistance(pos))
            {
                go.SetActive(false);
                Destroy(go);
                continue;
            }

            GetSpriteSize(go, out float radius, out float pivotToBottom);
            bool invalid;

            if (placement == Placement.OnSeafloor)
            {
                bool insideRock = InsideTerrain(pos);
                bool hasFloorNear = FindFloor(pos.x, pos.y + 0.5f, pos.y - pivotToBottom - 0.5f, radius, pivotToBottom, out _);
                invalid = insideRock || !hasFloorNear || !validRect.Contains(pos);
            }
            else
            {
                invalid = !validRect.Contains(pos) || InsideTerrain(pos) || TouchesTerrain(pos, radius + 0.12f);
            }

            if (invalid)
            {
                bool moved = false;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    if (PickPoint(radius, pivotToBottom, out Vector2 spot) && !IsBlocked(spot, radius))
                    {
                        go.transform.position = spot;
                        moved = true;
                        break;
                    }
                }
                if (!moved)
                {
                    go.SetActive(false);
                    Destroy(go);
                }
            }
        }
    }

    bool TrySpawn(bool allowOnscreen = false)
    {
        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
        if (prefab == null) return false;
        // Some seaweed floats: pick an open-water spot for it this time.
        bool floating = countTag == "Food" && floatingShare > 0f && Random.value < floatingShare && FloatingFood.Available;
        Placement saved = placement;
        if (floating) placement = Placement.InWater;
        try { return TrySpawnAt(prefab, allowOnscreen, floating); }
        finally { placement = saved; }
    }

    bool TrySpawnAt(GameObject prefab, bool allowOnscreen, bool floating)
    {

        GetSpriteSize(prefab, out float radius, out float pivotToBottom);

        int attempts = Mathf.Max(maxAttempts, 30);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (!PickPoint(radius, pivotToBottom, out Vector2 point)) continue;

            // Enforce off-screen placement when preferOffscreen is enabled (with a small fallback only on final tries).
            bool mustBeOffscreen = !allowOnscreen && preferOffscreen && attempt < attempts - 3;
            if (mustBeOffscreen && IsOnScreen(point, radius)) continue;

            if (player != null && Vector2.Distance(point, player.position) < minDistanceFromPlayer) continue;
            if (IsBlocked(point, radius)) continue;

            GameObject spawned = Instantiate(prefab, point, prefab.transform.rotation, transform);
            if (floating) FloatingFood.Make(spawned);
            else if (countTag == "Food" && placement == Placement.OnSeafloor) GroundSeaweed.Place(spawned);
            return true;
        }

        return false;  // try again next check
    }

    // Picks a random spot in the active camera window (intersected with the spawner area).
    bool PickPoint(float radius, float pivotToBottom, out Vector2 point)
    {
        Vector2 half = areaSize * 0.5f;
        float xMin = areaCenter.x - half.x;
        float xMax = areaCenter.x + half.x;
        float bottom = areaCenter.y - half.y;
        float top = areaCenter.y + half.y;

        if (cullOffscreen && !SceneFlow.IsMainMenu(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name))
        {
            if (cam == null) cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                Vector2 center = cam.transform.position;
                if (player != null && Vector2.Distance(center, player.position) > 8f)
                    center = player.position;

                float margin = Mathf.Max(2.5f, despawnDistanceFromCamera - 0.8f);
                float halfW = cam.orthographicSize * cam.aspect + margin;
                float halfH = cam.orthographicSize + margin;

                float cxMin = Mathf.Max(xMin, center.x - halfW);
                float cxMax = Mathf.Min(xMax, center.x + halfW);
                float cyMin = Mathf.Max(bottom, center.y - halfH);
                float cyMax = Mathf.Min(top, center.y + halfH);

                if (cxMax > cxMin + 0.5f) { xMin = cxMin; xMax = cxMax; }
                if (cyMax > cyMin + 0.5f) { bottom = cyMin; top = cyMax; }
            }
        }

        float x = Random.Range(xMin, xMax);

        if (placement == Placement.OnSeafloor)
        {
            if (FindFloor(x, top, bottom, radius, pivotToBottom, out float floorY))
            {
                point = new Vector2(x, floorY + pivotToBottom - sinkIntoFloor);
                return true;
            }
            point = default;
            return false;
        }

        float y = Random.Range(bottom + radius + floorClearance, top - radius);
        point = new Vector2(x, y);

        // Must be in open water, completely clear of rock walls/ceilings/floors.
        if (InsideTerrain(point) || TouchesTerrain(point, radius + floorClearance))
            return false;

        // Also ensure there is a floor below this water tunnel so items never spawn beneath the map.
        if (FindNearestFloorBelow(x, y, bottom - 3f, out float waterFloorY))
        {
            if (point.y < waterFloorY + floorClearance + radius)
                return false;
        }

        return point.y < top - radius;
    }

    // True if the point is inside solid terrain (a rock wall with a polygon collider).
    bool InsideTerrain(Vector2 point)
    {
        foreach (Collider2D c in Physics2D.OverlapPointAll(point))
            if (!c.isTrigger && c.CompareTag(terrainTag)) return true;
        return false;
    }

    bool TouchesTerrain(Vector2 point, float checkRadius)
    {
        foreach (Collider2D c in Physics2D.OverlapCircleAll(point, checkRadius))
            if (!c.isTrigger && c.CompareTag(terrainTag)) return true;
        return false;
    }

    bool FindNearestFloorBelow(float x, float y, float bottom, out float floorY)
    {
        floorY = bottom;
        if (y <= bottom) return false;
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, y), Vector2.down, y - bottom);
        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag(terrainTag) && hit.normal.y > 0.25f)
            {
                floorY = hit.point.y;
                return true;
            }
        }
        return false;
    }

    // Casts straight down from a point and returns a valid upward-facing seafloor hit below it.
    bool FindFloor(float x, float top, float bottom, float radius, float pivotToBottom, out float floorY)
    {
        floorY = bottom;
        if (top <= bottom) return false;
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, top), Vector2.down, top - bottom);
        int validCount = 0;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit2D hit = hits[i];
            if (hit.collider == null || hit.collider.isTrigger || !hit.collider.CompareTag(terrainTag))
                continue;
            if (hit.normal.y <= 0.35f)
                continue;

            Vector2 checkAbove = new Vector2(x, hit.point.y + pivotToBottom + 0.08f);
            if (InsideTerrain(checkAbove))
                continue;

            validCount++;
            // Reservoir sample so both middle-of-maze platforms and tunnel floors below them are chosen equally.
            if (Random.Range(0, validCount) == 0)
                floorY = hit.point.y;
        }
        return validCount > 0;
    }

    // A spot is blocked if it overlaps something solid: coral, prey, other food or
    // trash, or the floor. Trigger colliders are ignored, because they're invisible
    // zones rather than objects (like the CameraBounds area that covers the whole
    // level). The player is kept clear separately by Min Distance From Player.
    // Seafloor items are meant to touch the floor, so the floor doesn't count for them.
    bool IsBlocked(Vector2 point, float radius)
    {
        // Hiding corals are a safe space: no trash or microplastics are ever placed in one.
        if (countTag == "Trash" && ShelterZones.Contains(point, radius + 0.25f)) return true;
        foreach (Collider2D other in Physics2D.OverlapCircleAll(point, radius))
        {
            if (other.isTrigger) continue;
            if (placement == Placement.OnSeafloor && other.CompareTag(terrainTag)) continue;
            return true;
        }
        return false;
    }

    bool IsOnScreen(Vector2 point, float radius)
    {
        if (cam == null || !cam.orthographic) return false;

        Vector2 c = cam.transform.position;
        float halfHeight = cam.orthographicSize + radius;
        float halfWidth = cam.orthographicSize * cam.aspect + radius;
        return Mathf.Abs(point.x - c.x) < halfWidth && Mathf.Abs(point.y - c.y) < halfHeight;
    }

    // Size of the prefab's sprite in world units: a radius for overlap checks, and the
    // distance from its pivot down to its bottom edge (used to stand it on the floor).
    static void GetSpriteSize(GameObject prefab, out float radius, out float pivotToBottom)
    {
        radius = 0.2f;
        pivotToBottom = 0.2f;

        SpriteRenderer sr = prefab.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;

        Vector3 scale = sr.transform.lossyScale;
        Bounds b = sr.sprite.bounds;
        radius = Mathf.Max(Mathf.Abs(b.extents.x * scale.x), Mathf.Abs(b.extents.y * scale.y));
        pivotToBottom = -b.min.y * Mathf.Abs(scale.y);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = placement == Placement.OnSeafloor
            ? new Color(0.3f, 1f, 0.3f)
            : new Color(1f, 0.85f, 0.2f);
        Gizmos.DrawWireCube(areaCenter, areaSize);
    }
}
