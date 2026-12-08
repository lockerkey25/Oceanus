using System.Collections.Generic;
using UnityEngine;

// Dash feedback on the player fish, made to read as water rather than cartoon speed lines:
//   Wake    : soft, pale streaks peel off the fish's flanks behind it. The water they show was dragged
//             along by the fish, so they start moving with it, are braked hard by drag, curl outward a
//             little (the vortices a tail kick sheds), spread wider and fade as they diffuse.
//   Bubbles : air shaken out by the kick. Thrown back, slowed fast by drag, then buoyancy takes over and
//             they wobble upward, growing a touch, and pop at the surface.
//   Ghosts  : two or three faint, water-tinted after-images right behind the fish.
// Everything is sized from the fish's own height. Nothing shows above the water.
// Added automatically by DashCooldownBar (every player fish and the turtle), so there is nothing to set up.
public class DashTrail : MonoBehaviour
{
    [Tooltip("Seconds the trail keeps coming after a dash starts.")]
    public float trailTime = 0.24f;
    [Header("Wake")]
    public float wakePerSecond = 34f;
    public int wakeAtStart = 4;
    public Vector2 wakeLife = new Vector2(0.35f, 0.6f);
    public Color wakeColor = new Color(0.78f, 0.93f, 1f, 0.32f);
    [Tooltip("The streaks are drawn at least as if the swimmer were this long (world units), so the small fish leaves lines " +
             "as clear as the turtle's.")]
    public float wakeMinLength = 1.6f;
    [Tooltip("How much stronger the streaks are behind a swimmer shorter than that.")]
    public float smallWakeStrength = 1.35f;
    [Tooltip("Water drag on the wake (higher = it stops sooner).")]
    public float wakeDrag = 6f;
    [Header("Bubbles (only where the scene has no bubbles of its own: the chase's SpeedBubbles)")]
    public int bubblesAtStart = 6;
    public float bubblesPerSecond = 22f;
    public Vector2 bubbleLife = new Vector2(0.6f, 1.1f);
    public Color bubbleColor = new Color(0.88f, 0.97f, 1f, 0.75f);
    public float bubbleDrag = 7f;
    [Tooltip("Upward pull on bubbles, world units per second squared.")]
    public float buoyancy = 2.2f;
    [Header("After-images")]
    public float ghostEvery = 0.05f;
    public float ghostLife = 0.16f;
    public Color ghostColor = new Color(0.55f, 0.85f, 1f, 0.3f);

    IDashCooldown source;
    SpriteRenderer fish;
    int lastCount;
    float until = -1f, ghostTimer, wakeCarry, bubbleCarry;
    Vector3 lastPos;
    Vector2 dir = Vector2.right, fishVel;
    bool ownBubbles;
    static Sprite wakeSprite, bubbleSprite;

    enum Kind { Wake, Bubble, Ghost }
    class Bit
    {
        public SpriteRenderer sr; public Kind kind; public float age, life, size, curl, phase; public Vector2 pos, v; public Color c;
    }
    readonly List<Bit> live = new List<Bit>();
    readonly Stack<Bit> spare = new Stack<Bit>();
    Transform holder;

    void Start()
    {
        source = GetComponent<IDashCooldown>();
        fish = GetComponent<SpriteRenderer>();
        if (source == null || fish == null) { enabled = false; return; }
        lastCount = source.DashCount;
        lastPos = transform.position;
        holder = new GameObject("Dash Trail").transform;
        ownBubbles = FindAnyObjectByType<SpeedBubbles>() == null;
        if (wakeSprite == null) wakeSprite = MakeWake();
        if (bubbleSprite == null) bubbleSprite = MakeBubble();
    }

    void OnDestroy() { if (holder != null) Destroy(holder.gameObject); }

    // The fish's height and length in world units (from its sprite, ignoring its tilt).
    float FishH => fish.sprite != null ? fish.sprite.bounds.size.y * Mathf.Abs(transform.lossyScale.y) : 0.4f;
    float FishL => fish.sprite != null ? fish.sprite.bounds.size.x * Mathf.Abs(transform.lossyScale.x) : 0.8f;

    static bool Underwater(Vector2 p) => p.y < WaterSurface.SurfaceY(p.x, float.PositiveInfinity) - 0.03f;

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 pos = transform.position;
        if (dt > 0f)
        {
            Vector2 moved = pos - lastPos;
            fishVel = moved / dt;
            if (moved.sqrMagnitude > 1e-6f) dir = Vector2.Lerp(dir, moved.normalized, 0.6f).normalized;
        }
        lastPos = pos;

        int n = source.DashCount;
        if (n != lastCount && !source.IsDead && Underwater(pos))
        {
            until = Time.time + trailTime;
            ghostTimer = 0f;
            for (int i = 0; i < wakeAtStart; i++) Wake();
            if (ownBubbles) for (int i = 0; i < bubblesAtStart; i++) Bubble(true);
        }
        lastCount = n;

        if (Time.time < until && dt > 0f && Underwater(pos))
        {
            ghostTimer -= dt;
            if (ghostTimer <= 0f) { ghostTimer = ghostEvery; Ghost(); }
            wakeCarry += wakePerSecond * dt;
            while (wakeCarry >= 1f) { wakeCarry -= 1f; Wake(); }
            if (ownBubbles)
            {
                bubbleCarry += bubblesPerSecond * dt;
                while (bubbleCarry >= 1f) { bubbleCarry -= 1f; Bubble(false); }
            }
        }

        for (int i = live.Count - 1; i >= 0; i--)
        {
            Bit b = live[i];
            b.age += dt;
            float k = b.age / b.life;
            bool popped = b.kind == Kind.Bubble && !Underwater(b.pos);
            if (k >= 1f || popped) { b.sr.enabled = false; spare.Push(b); live.RemoveAt(i); continue; }
            Color c = b.c;
            switch (b.kind)
            {
                case Kind.Wake:
                {
                    b.v *= Mathf.Exp(-wakeDrag * dt);                 // drag brakes the dragged-along water
                    b.v += Vector2.up * 0.12f * dt;                   // a faint rise
                    b.pos += b.v * dt;
                    float ang = b.sr.transform.eulerAngles.z + b.curl * dt * (1f - k);   // the vortex curls it outward
                    b.sr.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, 0f, ang));
                    float len = b.size * Mathf.Lerp(1f, 0.6f, k);    // shortens as it slows
                    float wid = b.size * 0.16f * Mathf.Lerp(1f, 2.4f, k);   // diffuses wider
                    b.sr.transform.localScale = new Vector3(len, wid, 1f);
                    c.a *= Mathf.Clamp01(b.age / 0.05f) * (1f - k) * (1f - k);
                    break;
                }
                case Kind.Bubble:
                {
                    b.v *= Mathf.Exp(-bubbleDrag * dt);               // thrown back, braked fast
                    b.v += Vector2.up * buoyancy * dt;                // then it floats up
                    b.v.y = Mathf.Min(b.v.y, 0.9f);                   // terminal rise speed
                    b.pos += b.v * dt;
                    float wob = Mathf.Sin(b.age * 14f + b.phase) * 0.012f * Mathf.Clamp01(b.age * 3f);
                    b.sr.transform.position = b.pos + new Vector2(wob, 0f);
                    float s = b.size * (1f + 0.3f * k);
                    b.sr.transform.localScale = new Vector3(s, s, 1f);
                    c.a *= Mathf.Clamp01((1f - k) / 0.25f);
                    break;
                }
                default:
                    c.a *= 1f - k;
                    break;
            }
            b.sr.color = c;
        }
    }

    Bit Take(Kind kind)
    {
        Bit b = spare.Count > 0 ? spare.Pop() : null;
        if (b == null)
        {
            SpriteRenderer sr = new GameObject("Bit").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(holder, false);
            b = new Bit { sr = sr };
        }
        b.kind = kind;
        b.age = 0f;
        b.sr.enabled = true;
        b.sr.flipX = b.sr.flipY = false;
        b.sr.sortingLayerID = fish.sortingLayerID;
        live.Add(b);
        return b;
    }

    void Wake()
    {
        Bit b = Take(Kind.Wake);
        float h = FishH, l = FishL;
        Vector2 side = new Vector2(-dir.y, dir.x);
        float flank = Random.value < 0.5f ? -1f : 1f;
        float drawn = Mathf.Max(l, wakeMinLength);          // a small fish still gets full-length lines
        b.size = drawn * Random.Range(0.5f, 0.85f);
        // From the flanks behind the middle of the body, within the fish's height (a longer line starts further back,
        // so it still begins on the body and trails away).
        b.pos = (Vector2)transform.position - dir * (Random.Range(0.1f, 0.5f) * l + (drawn - l) * 0.35f) + side * flank * Random.Range(0.15f, 0.42f) * h;
        b.v = fishVel * Random.Range(0.15f, 0.3f) + side * flank * Random.Range(0.1f, 0.35f);   // dragged along, pushed aside
        b.curl = flank * Random.Range(30f, 70f);
        b.life = Random.Range(wakeLife.x, wakeLife.y);
        b.c = wakeColor;
        if (l < wakeMinLength) b.c.a = Mathf.Clamp01(b.c.a * smallWakeStrength);
        b.sr.sprite = wakeSprite;
        b.sr.sortingOrder = fish.sortingOrder - 2;
        b.sr.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        b.sr.transform.localScale = new Vector3(b.size, b.size * 0.16f, 1f);
        b.sr.color = new Color(0f, 0f, 0f, 0f);
    }

    void Bubble(bool burst)
    {
        Bit b = Take(Kind.Bubble);
        float h = FishH, l = FishL;
        Vector2 side = new Vector2(-dir.y, dir.x);
        b.pos = (Vector2)transform.position - dir * l * 0.45f + side * Random.Range(-0.3f, 0.3f) * h;   // at the tail
        b.v = -dir * Random.Range(0.8f, burst ? 2.6f : 1.8f) + Random.insideUnitCircle * 0.5f;
        b.size = h * Random.Range(0.1f, burst ? 0.26f : 0.18f);
        b.phase = Random.value * 6.28f;
        b.life = Random.Range(bubbleLife.x, bubbleLife.y);
        b.c = bubbleColor * new Color(1f, 1f, 1f, Random.Range(0.6f, 1f));
        b.sr.sprite = bubbleSprite;
        b.sr.sortingOrder = fish.sortingOrder + 1;
        b.sr.transform.SetPositionAndRotation(b.pos, Quaternion.identity);
        b.sr.transform.localScale = new Vector3(b.size, b.size, 1f);
        b.sr.color = b.c;
    }

    void Ghost()
    {
        Bit b = Take(Kind.Ghost);
        b.life = ghostLife;
        b.c = ghostColor;
        b.sr.sprite = fish.sprite;
        b.sr.flipX = fish.flipX;
        b.sr.flipY = fish.flipY;
        b.sr.sortingOrder = fish.sortingOrder - 1;
        b.sr.transform.SetPositionAndRotation(transform.position, transform.rotation);
        b.sr.transform.localScale = transform.lossyScale;
        b.sr.color = b.c;
    }

    // A soft streak, 1 x 1 world unit: tapered at both ends (sharper at the head), soft across.
    static Sprite MakeWake()
    {
        const int w = 32, h = 8;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Dash Wake (generated)" };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h * 2f - 1f;
                float along = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f));        // thin tail, fuller near the head
                float across = Mathf.Clamp01(1f - v * v / Mathf.Max(0.05f, along * along));
                t.SetPixel(x, y, new Color(1f, 1f, 1f, across * along));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
    }

    // A bubble, 1 x 1 world unit: a bright rim, a faint inside and a highlight.
    static Sprite MakeBubble()
    {
        const int n = 16;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Dash Bubble (generated)" };
        Vector2 c = new Vector2(7.5f, 7.5f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                float a = d <= 7.5f && d >= 5.6f ? 1f : d < 5.6f ? 0.15f : 0f;
                if (x >= 9 && x <= 10 && y >= 9 && y <= 10) a = 1f;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
