using UnityEngine;

// A spiky coral on the floor of the shark chase. It is SOLID: the fish can't swim through it
// (it is tagged "terrain" like the rock, so the fish slides round it), and touching it hurts,
// so the food that grows on the floor is no longer free. ChaseLevel adds this to some of the
// floor corals as the level scrolls (see Obstacles there). It has a red outline so it reads as a
// hazard, the same red as the trash.
public class ChaseCoralObstacle : MonoBehaviour
{
    public float damage = 8f;
    [Tooltip("While you stay touching it, it hurts again after this many seconds.")]
    public float repeatEvery = 1.1f;
    [Tooltip("How much of the sprite is solid. The art has empty margins, so this is below 1.")]
    public Vector2 solidScale = new Vector2(0.72f, 0.7f);
    [Tooltip("Extra reach around the solid part where it still hurts (on top of the fish's own size).")]
    public float touchMargin = 0.12f;

    private SpriteRenderer sr;
    private BoxCollider2D box;
    private PlayerMovement_chase player;
    private FishHealth health;
    private float nextHurt;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        player = FindAnyObjectByType<PlayerMovement_chase>();
        if (player != null) health = player.GetComponent<FishHealth>();

        // Solid: a box over the painted part of the coral, on the same "terrain" tag the rock uses.
        gameObject.tag = "terrain";
        box = gameObject.AddComponent<BoxCollider2D>();
        Bounds b = sr.bounds;                                   // world-space box of the sprite
        Vector3 s = transform.lossyScale;
        box.size = new Vector2(b.size.x * solidScale.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
                               b.size.y * solidScale.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)));
        box.offset = transform.InverseTransformPoint(b.center);

        ItemOutlines.Track(gameObject, new Color(1f, 0.1f, 0.08f, 1f));
    }

    void Update()
    {
        if (sr == null || box == null || player == null || health == null || health.IsDead) return;
        if (!player.inputEnabled || player.IsDead || Time.timeScale <= 0f) return;

        // The fish can't enter the box, so "touching" means its centre is within its own radius
        // (plus a little) of the box's edge.
        Bounds b = box.bounds;
        float reach = player.Radius + touchMargin;
        Vector2 p = player.transform.position;
        float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x);
        float dy = Mathf.Max(b.min.y - p.y, 0f, p.y - b.max.y);
        if (dx * dx + dy * dy > reach * reach) return;
        if (Time.time < nextHurt) return;
        nextHurt = Time.time + repeatEvery;
        health.Damage(damage, "Coral");
        AudioManager.Sfx("eat_trash", 0.6f, 0.08f, 0.1f);
    }
}
