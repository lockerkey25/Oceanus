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
    [Tooltip("Only spawn while the scene has fewer than this many objects with the tag.")]
    public int spawnWhileFewerThan = 3;

    [Tooltip("Seconds between spawn checks. At most one object spawns per check.")]
    public float interval = 4f;

    [Tooltip("Seconds to wait after the game starts before the first check.")]
    public float firstDelay = 2f;

    [Header("Where")]
    public Placement placement = Placement.InWater;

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

    private float timer;
    private Transform player;
    private Camera cam;

    void Start()
    {
        timer = firstDelay;
        cam = Camera.main;

        PlayerMovement p = FindAnyObjectByType<PlayerMovement>();
        if (p != null) player = p.transform;

        // FindGameObjectsWithTag throws if the tag doesn't exist, so check once up front.
        try { GameObject.FindGameObjectsWithTag(countTag); }
        catch (UnityException)
        {
            Debug.LogWarning($"{name}: the tag '{countTag}' doesn't exist. Spawner disabled.");
            enabled = false;
        }
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = interval;

        if (prefabs == null || prefabs.Length == 0) return;
        if (CountExisting() >= spawnWhileFewerThan) return;

        TrySpawn();
    }

    public int CountExisting() => GameObject.FindGameObjectsWithTag(countTag).Length;

    bool TrySpawn()
    {
        GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
        if (prefab == null) return false;

        GetSpriteSize(prefab, out float radius, out float pivotToBottom);

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            if (!PickPoint(radius, pivotToBottom, out Vector2 point)) continue;

            // The first half of the attempts insist on off-screen spots; the rest take any
            // valid spot, so a spawn still happens when the camera covers most of the area.
            bool mustBeOffscreen = preferOffscreen && attempt < maxAttempts / 2;
            if (mustBeOffscreen && IsOnScreen(point, radius)) continue;

            if (player != null && Vector2.Distance(point, player.position) < minDistanceFromPlayer) continue;
            if (IsBlocked(point, radius)) continue;

            Instantiate(prefab, point, prefab.transform.rotation, transform);
            return true;
        }

        // Say so in the Console instead of failing silently.
        Debug.LogWarning($"{name}: couldn't find a free spot in {maxAttempts} tries. " +
                         "Check the spawn area (select the spawner to see its box in the Scene view).");
        return false;  // try again next check
    }

    // Picks a random spot in the area. On Seafloor sits the object's base on the floor;
    // In Water picks a height between the floor and the top of the area.
    bool PickPoint(float radius, float pivotToBottom, out Vector2 point)
    {
        Vector2 half = areaSize * 0.5f;
        float x = areaCenter.x + Random.Range(-half.x, half.x);
        float top = areaCenter.y + half.y;
        float bottom = areaCenter.y - half.y;

        bool hasFloor = FindFloor(x, top, bottom, out float floorY);

        if (placement == Placement.OnSeafloor)
        {
            point = new Vector2(x, floorY + pivotToBottom - sinkIntoFloor);
            return hasFloor;
        }

        float minY = (hasFloor ? floorY : bottom) + floorClearance + radius;
        float maxY = top - radius;
        point = new Vector2(x, Random.Range(minY, maxY));
        return minY < maxY;
    }

    // Casts straight down from the top of the area and returns the first seafloor hit.
    bool FindFloor(float x, float top, float bottom, out float floorY)
    {
        floorY = bottom;
        RaycastHit2D[] hits = Physics2D.RaycastAll(new Vector2(x, top), Vector2.down, top - bottom);
        foreach (RaycastHit2D hit in hits)  // sorted nearest first
        {
            if (hit.collider.CompareTag(terrainTag))
            {
                floorY = hit.point.y;
                return true;
            }
        }
        return false;
    }

    // A spot is blocked if it overlaps something solid: coral, prey, other food or
    // trash, or the floor. Trigger colliders are ignored, because they're invisible
    // zones rather than objects (like the CameraBounds area that covers the whole
    // level). The player is kept clear separately by Min Distance From Player.
    // Seafloor items are meant to touch the floor, so the floor doesn't count for them.
    bool IsBlocked(Vector2 point, float radius)
    {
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
