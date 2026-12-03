using UnityEngine;

// Anything the bar can read a dash cooldown from (both player scripts).
public interface IDashCooldown
{
    float DashCooldownFraction { get; }  // 1 = just dashed, 0 = dash ready
    int DashCount { get; }               // goes up by one every dash
    bool IsDead { get; }
}

// Dash energy bar under the fish.
//   Full  = dash ready. While full the bar is hidden.
//   Dash  = it fades in full, then drains fast from the right edge toward the left.
//   Refill = it fills back up from the left with a blue glow and tiny rising bubbles.
//   Ready = a quick pop and flash, then it fades away again.
// Put it on the player fish. It builds its own objects (not children of the fish), so it
// doesn't flip, tilt or roll with the fish.
public class DashCooldownBar : MonoBehaviour
{
    [Tooltip("Add the dash sprite swap (the fish). Off for the bird.")]
    public bool addDashSprite = true;
    [Tooltip("Add the dash trail (after-images and speed lines, see DashTrail).")]
    public bool addDashTrail = true;
    [Header("Size & Position")]
    [Tooltip("Width and height of the bar in world units.")]
    public Vector2 size = new Vector2(0.64f, 0.1f);
    [Tooltip("Gap between the bottom of the fish and the bar.")]
    public float gapBelow = 0.1f;

    [Tooltip("Scales the bar's width and height (the scenes keep their own Size; this makes every bar smaller and thinner).")]
    public Vector2 sizeScale = new Vector2(0.7f, 0.6f);

    [Header("Look")]
    [Range(0f, 1f)] [Tooltip("How see-through the whole bar is (1 = solid).")]
    public float barOpacity = 0.5f;
    public Color backColor = new Color(0.03f, 0.08f, 0.17f, 0.85f);
    public Color fillColor = new Color(0.3f, 0.7f, 1f, 1f);
    [Tooltip("Colour of the fill the moment it drains, and when the dash is ready again.")]
    public Color flashColor = Color.white;
    public Color glowColor = new Color(0.3f, 0.7f, 1f, 1f);
    [Tooltip("Hide the bar while it is full (dash ready).")]
    public bool hideWhenFull = true;
    [Tooltip("Seconds to fade the bar in or out.")]
    public float fadeTime = 0.12f;

    [Header("Motion")]
    [Tooltip("How fast the bar drains when you dash, in full bars per second.")]
    public float drainSpeed = 8f;
    [Tooltip("Seconds the bar stays after refilling, so the ready pop can be seen.")]
    public float readyHoldTime = 0.3f;
    [Tooltip("How much bigger the bar pops when the dash is ready again.")]
    public float readyPop = 0.2f;

    [Header("Glow & Bubbles")]
    [Range(0f, 1f)] public float glowStrength = 0.55f;
    public float glowPulseSpeed = 12f;
    [Tooltip("Tiny bubbles per second while refilling. 0 = none.")]
    public float bubblesPerSecond = 28f;
    public Color bubbleColor = new Color(0.8f, 0.93f, 1f, 0.9f);

    [Header("Drawing Order")]
    public string sortingLayer = "overlay";
    public int sortingOrder = 20;

    private IDashCooldown source;
    private SpriteRenderer fishRenderer;
    private Transform bar;
    private SpriteRenderer back, fill, glow;
    private float alpha;
    private float shown = 1f;       // the fill the player sees, 0..1
    private float lastFraction;
    private int lastDashCount;
    private float holdTimer;
    private float popTimer;
    private float drainFlash;
    private float bubbleCarry;
    private float texel = 0.0167f;

    private class Bubble
    {
        public Transform t;
        public SpriteRenderer r;
        public float age, life, rise, drift, size;
        public bool alive;
    }
    private Bubble[] bubbles;
    private int nextBubble;

    void Start()
    {
        source = GetComponent<IDashCooldown>();
        if (source == null)
        {
            Debug.LogWarning("DashCooldownBar: put this on the fish that has PlayerMovement or PlayerMovement_chase.");
            enabled = false;
            return;
        }
        fishRenderer = GetComponent<SpriteRenderer>();
        size = new Vector2(size.x * sizeScale.x, size.y * sizeScale.y);
        if (fishRenderer != null) { sortingLayer = SortingLayer.IDToName(fishRenderer.sortingLayerID); sortingOrder = fishRenderer.sortingOrder + 1; }   // the fish's own layer, just over it
        if (addDashSprite && GetComponent<FishDashSprite>() == null) gameObject.AddComponent<FishDashSprite>();
        if (addDashTrail && GetComponent<DashTrail>() == null) gameObject.AddComponent<DashTrail>();

        // A plain 1 x 1 unit white square, tinted for the background and the fill.
        // The bar is plain: blue-ink outline, dark inside, a flat fill.
        // (Sliced sprites, so any width keeps the round ends; one art pixel = size.y / 6.)
        float ppu = 6f / Mathf.Max(0.02f, size.y);
        texel = 1f / ppu;
        Sprite backSprite = MakeCapsule(false, ppu);
        Sprite fillSprite = MakeCapsule(true, ppu);

        bar = new GameObject("Dash Energy Bar").transform;
        glow = MakePart("Glow", MakeGlow(), sortingOrder - 1);
        back = MakePart("Back", backSprite, sortingOrder);
        fill = MakePart("Fill", fillSprite, sortingOrder + 1);
        back.drawMode = SpriteDrawMode.Sliced; fill.drawMode = SpriteDrawMode.Sliced;

        Sprite dot = MakeDot();
        bubbles = new Bubble[16];
        for (int i = 0; i < bubbles.Length; i++)
        {
            GameObject go = new GameObject("Dash Bubble");
            go.transform.SetParent(bar, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dot;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder + 2;
            go.SetActive(false);
            bubbles[i] = new Bubble { t = go.transform, r = sr };
        }

        SetAlpha(0f);
    }

    SpriteRenderer MakePart(string partName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(partName);
        go.transform.SetParent(bar, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return sr;
    }

    void LateUpdate()
    {
        if (bar == null) return;

        float dt = Time.unscaledDeltaTime;                 // keeps animating during slow motion
        float fraction = source.DashCooldownFraction;      // 1 = just dashed, 0 = ready
        float energy = 1f - fraction;                      // what the bar is heading toward

        // A new dash: the cooldown jumps back up. Make sure the bar starts from full,
        // flash it, and let it drain.
        if (fraction > lastFraction + 0.5f) shown = Mathf.Max(shown, 1f);
        if (source.DashCount != lastDashCount)   // any dash, including the second of a pair
        {
            drainFlash = 0.18f;
            holdTimer = 0f;
        }
        lastDashCount = source.DashCount;
        // Back to ready: pop and flash.
        if (lastFraction > 0f && fraction <= 0f)
        {
            popTimer = 0.25f;
            holdTimer = readyHoldTime;
        }
        lastFraction = fraction;
        drainFlash = Mathf.Max(0f, drainFlash - dt);
        popTimer = Mathf.Max(0f, popTimer - dt);
        holdTimer = Mathf.Max(0f, holdTimer - dt);

        // Drain fast, refill at the pace of the real cooldown.
        float speed = energy < shown ? drainSpeed : 20f;
        shown = Mathf.MoveTowards(shown, energy, speed * dt);

        // Only visible while not full (or just after it fills).
        bool full = shown >= 0.999f && fraction <= 0f;
        bool show = !source.IsDead && (!hideWhenFull || !full || holdTimer > 0f);
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, fadeTime > 0f ? dt / fadeTime : 1f);

        // Sit just under the fish, centred.
        Vector3 p = transform.position;
        float bottom = p.y - HalfHeight() - gapBelow - size.y * 0.5f;
        bar.position = new Vector3(p.x, bottom, p.z);

        // Ready pop: the bar swells briefly.
        float pop = popTimer > 0f ? 1f + readyPop * Mathf.Sin(popTimer / 0.25f * Mathf.PI) : 1f;
        bar.localScale = new Vector3(pop, pop, 1f);

        // Background: full width. Fill: anchored on the left, so draining pulls its right
        // edge toward the left.
        back.transform.localPosition = Vector3.zero;
        back.transform.localScale = Vector3.one;
        back.size = size;

        float inner = size.x - texel * 2f;
        float w = inner * Mathf.Clamp01(shown);
        fill.enabled = w >= texel * 4f;
        fill.size = new Vector2(Mathf.Max(texel * 4f, w), size.y - texel * 2f);
        fill.transform.localPosition = new Vector3(-inner * 0.5f + w * 0.5f, 0f, 0f);
        fill.transform.localScale = Vector3.one;

        // Fill colour: white flash when draining or just ready, otherwise blue.
        float flash = Mathf.Max(drainFlash / 0.18f, popTimer / 0.25f);
        Color f = Color.Lerp(fillColor, flashColor, flash);
        fill.color = new Color(f.r, f.g, f.b, f.a * alpha * barOpacity);
        back.color = new Color(1f, 1f, 1f, alpha * barOpacity);

        // Glow: pulses while refilling, bursts when ready.
        bool refilling = energy > shown - 0.001f && shown < 0.999f;
        float pulse = refilling ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * glowPulseSpeed) : 0f;
        float g = Mathf.Max(0.25f * pulse + (refilling ? 0.2f : 0f), popTimer / 0.25f);
        glow.transform.localPosition = Vector3.zero;
        glow.transform.localScale = new Vector3(size.x * 1.7f, size.y * 6f, 1f);
        glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowStrength * g * alpha * barOpacity);

        // Bubbles rise from the leading edge of the fill while it refills.
        if (refilling && alpha > 0.1f && bubblesPerSecond > 0f)
        {
            bubbleCarry += bubblesPerSecond * dt;
            while (bubbleCarry >= 1f)
            {
                bubbleCarry -= 1f;
                Vector3 edge = bar.position + new Vector3(-inner * 0.5f + w, size.y * 0.5f, 0f);
                EmitBubble(edge);
            }
        }
        UpdateBubbles(dt);
    }

    void EmitBubble(Vector3 where)
    {
        Bubble b = bubbles[nextBubble];
        nextBubble = (nextBubble + 1) % bubbles.Length;
        b.alive = true;
        b.age = 0f;
        b.life = Random.Range(0.35f, 0.6f);
        b.rise = Random.Range(0.25f, 0.5f);
        b.drift = Random.Range(-0.08f, 0.08f);
        b.size = Random.Range(0.025f, 0.045f);
        b.t.gameObject.SetActive(true);
        b.t.position = where + new Vector3(Random.Range(-0.02f, 0.02f), 0f, 0f);
        b.t.localScale = new Vector3(b.size / 0.04f, b.size / 0.04f, 1f);
    }

    void UpdateBubbles(float dt)
    {
        foreach (Bubble b in bubbles)
        {
            if (!b.alive) continue;
            b.age += dt;
            if (b.age >= b.life)
            {
                b.alive = false;
                b.t.gameObject.SetActive(false);
                continue;
            }
            b.t.position += new Vector3(b.drift, b.rise, 0f) * dt;
            float fade = 1f - b.age / b.life;
            b.r.color = new Color(bubbleColor.r, bubbleColor.g, bubbleColor.b, bubbleColor.a * fade * alpha * barOpacity);
        }
    }

    // Half the fish's height, ignoring its tilt, so the bar doesn't bob as it turns.
    float HalfHeight()
    {
        if (fishRenderer == null || fishRenderer.sprite == null) return 0.25f;
        return fishRenderer.sprite.bounds.extents.y * Mathf.Abs(transform.lossyScale.y);
    }

    void SetAlpha(float a)
    {
        alpha = a;
        if (back != null) back.color = new Color(1f, 1f, 1f, a);
        if (fill != null) fill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * a);
        if (glow != null) glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0f);
    }

    void OnDestroy()
    {
        if (bar != null) Destroy(bar.gameObject);
    }

    // The bar: a plain outlined case (12 x 6 art pixels) and a flat fill, like the HP and hunger bars (tinted by the bar's colours).
    static Sprite MakeCapsule(bool fillPart, float ppu)
    {
        int w = fillPart ? 5 : 12, h = fillPart ? 4 : 6;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color ink = new Color(32f / 255f, 34f / 255f, 189f / 255f, 1f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c;
                if (fillPart) c = Color.white;                                        // a flat fill, like the other bars
                else if (x == 0 || y == 0 || x == w - 1 || y == h - 1) c = ink;      // a simple outline round a dark case
                else c = new Color(0.03f, 0.08f, 0.17f, 0.92f);
                t.SetPixel(x, y, c);
            }
        t.Apply();
        Vector4 border = fillPart ? new Vector4(2, 0, 2, 0) : new Vector4(3, 3, 3, 3);
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
    }

    // Soft rounded glow, 1 world unit wide, fading to nothing at the edges.
    static Sprite MakeGlow()
    {
        const int w = 64, h = 16;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Dash Glow (generated)" };
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
            px[y * w + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
    }

    // Tiny round pixel bubble, 0.04 world units wide.
    static Sprite MakeDot()
    {
        const int n = 4;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Dash Bubble (generated)",
        };
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            bool corner = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
            px[y * n + x] = new Color(1f, 1f, 1f, corner ? 0f : 1f);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }
}
