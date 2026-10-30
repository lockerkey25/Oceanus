using UnityEngine;

// Bubbles that come from the player fish (the class keeps its old name so the scene
// doesn't lose it):
//   Breathing : a small bubble or two from the mouth every couple of seconds.
//   Dash      : a stream out of the tail while dashing, plus a puff when it starts.
//   Eating    : a burst where the food or trash was.
//   Death     : one big last burst.
// Bubbles stay in the water: they start with a push, slow down, rise and wobble, then pop
// at the surface or fade out. None appear while the fish is above the water.
// The bubble sprite is generated in code, so no art is needed.
public class SpeedBubbles : MonoBehaviour
{
    [Header("Links")]
    [Tooltip("The fish the bubbles come from. Empty = the player fish in the scene.")]
    public PlayerMovement_chase player;  // CHANGED: the chase scene's player script
    public ChaseCamera chaseCamera;
    public ChaseLevel level;

    [Header("Amounts")]
    [Tooltip("Seconds between breaths (min, max).")]
    public Vector2 breathInterval = new Vector2(1.6f, 2.8f);
    [Tooltip("Bubbles per breath (min, max).")]
    public Vector2Int breathBubbles = new Vector2Int(1, 2);
    [Tooltip("Bubbles per second out of the tail while dashing.")]
    public float dashRate = 45f;
    [Tooltip("Extra bubbles in one puff when a dash starts.")]
    public int dashPuff = 6;
    [Tooltip("Bubbles when eating food or hitting trash.")]
    public int eatBurst = 8;
    public int deathBurst = 22;

    [Header("Look")]
    [Tooltip("Most bubbles alive at once.")]
    public int maxBubbles = 60;
    [Tooltip("Bubble size in world units (min, max).")]
    public Vector2 size = new Vector2(0.05f, 0.14f);
    [Tooltip("Rising speed (min, max).")]
    public Vector2 riseSpeed = new Vector2(0.35f, 0.7f);
    [Tooltip("Seconds a bubble lasts if it doesn't reach the surface (min, max).")]
    public Vector2 lifetime = new Vector2(1.2f, 2.2f);
    public Color color = new Color(0.85f, 0.95f, 1f, 0.6f);
    public Material material;
    public string sortingLayer = "overlay";
    public int sortingOrder = 3;

    class Bubble
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Vector2 position, velocity;
        public float age, life, rise, wobble, phase, alpha;
        public bool alive;
    }

    private Bubble[] bubbles;
    private FishHealth health;
    private SpriteRenderer fishRenderer;
    private float breathTimer, dashCarry;
    private int next;

    void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement_chase>();  // CHANGED
        if (player == null) { enabled = false; return; }
        fishRenderer = player.GetComponent<SpriteRenderer>();
        health = player.GetComponent<FishHealth>();

        Sprite sprite = MakeBubbleSprite();
        bubbles = new Bubble[Mathf.Max(8, maxBubbles)];
        for (int i = 0; i < bubbles.Length; i++)
        {
            GameObject go = new GameObject("Bubble");
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (material != null) sr.sharedMaterial = material;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            go.SetActive(false);
            bubbles[i] = new Bubble { transform = go.transform, renderer = sr };
        }

        player.Dashed += OnDashed;
        player.Ate += OnAte;
        if (health != null) health.OnDied += OnDied;
        breathTimer = Random.Range(breathInterval.x, breathInterval.y);
    }

    void OnDestroy()
    {
        if (player != null) { player.Dashed -= OnDashed; player.Ate -= OnAte; }
        if (health != null) health.OnDied -= OnDied;
    }

    void LateUpdate()
    {
        if (bubbles == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;  // paused

        if (!player.IsDead && Underwater(player.transform.position))
        {
            // Breathing: small bubbles from the mouth now and then.
            breathTimer -= dt;
            if (breathTimer <= 0f)
            {
                breathTimer = Random.Range(breathInterval.x, breathInterval.y);
                int n = Random.Range(breathBubbles.x, breathBubbles.y + 1);
                for (int i = 0; i < n; i++)
                    Emit(Mouth(), new Vector2(Random.Range(0.1f, 0.4f), Random.Range(0.1f, 0.4f)), 0.7f);
            }

            // Dashing: a stream out of the tail, pushed backwards.
            if (player.IsDashing)
            {
                dashCarry += dashRate * dt;
                while (dashCarry >= 1f)
                {
                    dashCarry -= 1f;
                    Emit(Tail(), -Forward() * Random.Range(0.8f, 2f) + Random.insideUnitCircle * 0.4f, 1f);
                }
            }
        }

        foreach (Bubble b in bubbles)
        {
            if (!b.alive) continue;
            b.age += dt;
            b.phase += dt * 4f;

            // The push fades quickly, then the bubble floats up.
            b.velocity = Vector2.Lerp(b.velocity, new Vector2(0f, b.rise), 1f - Mathf.Exp(-3f * dt));
            b.position += b.velocity * dt;

            bool popped = !Underwater(b.position + new Vector2(0f, 0.04f));
            if (popped || b.age >= b.life)
            {
                Kill(b);
                continue;
            }

            float fade = Mathf.Clamp01((b.life - b.age) / 0.35f) * Mathf.Clamp01(b.age / 0.08f);
            Color c = color;
            c.a = b.alpha * fade;
            b.renderer.color = c;
            b.transform.position = new Vector3(b.position.x + Mathf.Sin(b.phase) * b.wobble, b.position.y, 0f);
        }
    }

    // ------------------------------------------------------------------ events

    void OnDashed()
    {
        if (!Underwater(player.transform.position)) return;
        for (int i = 0; i < dashPuff; i++)
            Emit(Tail(), -Forward() * Random.Range(1f, 2.5f) + Random.insideUnitCircle * 0.8f, 1f);
    }

    void OnAte(Vector2 where, bool food)
    {
        Burst(where, food ? eatBurst / 2 : eatBurst, food ? 0.8f : 1.4f);
    }

    void OnDied() => Burst(player.transform.position, deathBurst, 1.8f);

    // Bubbles flying out in every direction from a point.
    public void Burst(Vector2 where, int amount, float force)
    {
        if (!Underwater(where)) return;
        for (int i = 0; i < amount; i++)
            Emit(where + Random.insideUnitCircle * 0.1f, Random.insideUnitCircle.normalized * Random.Range(0.4f, 1f) * force, 1f);
    }

    // ------------------------------------------------------------------ helpers

    void Emit(Vector2 position, Vector2 velocity, float sizeScale)
    {
        Bubble b = bubbles[next];
        next = (next + 1) % bubbles.Length;  // reuses the oldest if all are busy

        b.alive = true;
        b.position = position;
        b.velocity = velocity;
        b.age = 0f;
        b.life = Random.Range(lifetime.x, lifetime.y);
        b.rise = Random.Range(riseSpeed.x, riseSpeed.y);
        b.wobble = Random.Range(0.01f, 0.05f);
        b.phase = Random.value * 6.28f;
        b.alpha = Random.Range(0.6f, 1f);

        float s = Random.Range(size.x, size.y) * sizeScale;
        b.transform.localScale = new Vector3(s / 0.16f, s / 0.16f, 1f);
        b.transform.position = position;
        b.transform.gameObject.SetActive(true);
    }

    void Kill(Bubble b)
    {
        b.alive = false;
        b.transform.gameObject.SetActive(false);
    }

    bool Underwater(Vector2 p)
    {
        float surface = level != null ? level.surfaceY : player.waterLevelY;
        return p.y < WaterSurface.SurfaceY(p.x, surface) - 0.05f;
    }

    // The fish's front and back, following its tilt and which way it faces.
    float HalfLength => fishRenderer != null && fishRenderer.sprite != null ? fishRenderer.sprite.bounds.extents.x * 0.85f : 0.25f;
    Vector2 Mouth() => player.transform.TransformPoint(new Vector3(HalfLength, 0.05f, 0f));
    Vector2 Tail() => player.transform.TransformPoint(new Vector3(-HalfLength, 0f, 0f));
    Vector2 Forward() => ((Vector2)(Mouth() - Tail())).normalized;

    // 16x16 pixel ring with a highlight (0.16 units at 100 pixels per unit).
    static Sprite MakeBubbleSprite()
    {
        const int n = 16;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Bubble (generated)",
        };
        Color[] px = new Color[n * n];
        Vector2 center = new Vector2(7.5f, 7.5f);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), center);
            float a = 0f;
            if (d <= 7.5f && d >= 5.6f) a = 1f;                  // rim
            else if (d < 5.6f) a = 0.15f;                        // faint inside
            if (x >= 9 && x <= 10 && y >= 9 && y <= 10) a = 1f;  // highlight
            px[y * n + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}