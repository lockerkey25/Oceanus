using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Put this on each object tagged "shelter". Every shelter runs its own random timers:
// first it fades to grey, then later it shatters into pieces and disappears.
public class ShelterDecay : MonoBehaviour
{
    [Header("Timers (seconds)")]
    [Tooltip("Random wait before the shelter turns grey (min, max).")]
    public Vector2 greyTimeRange = new Vector2(17.5f, 28f);   // was 25-40: 30% shorter
    [Tooltip("Random wait after turning grey before it breaks (min, max).")]
    public Vector2 breakTimeRange = new Vector2(10.5f, 17.5f);   // was 15-25: 30% shorter

    [Header("Grey Stage")]
    public Color greyColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [Tooltip("Seconds to fade from the normal colour to grey.")]
    public float greyFadeTime = 1.5f;

    [Header("Break Apart")]
    [Tooltip("Pieces per side. 3 = 3x3 = 9 pieces.")]
    public int piecesPerSide = 15;
    [Tooltip("How fast the pieces burst outward.")]
    public float burstSpeed = 0.0001f;
    [Tooltip("Maximum spin of each piece, in degrees per second.")]
    public float spinSpeed = 0f;
    [Tooltip("How quickly the pieces sink. Low values feel like water.")]
    public float pieceGravity = 5f;
    [Tooltip("Seconds before the pieces fully fade away.")]
    public float pieceLifetime = 0.4f;

    private SpriteRenderer sr;
    [Header("Health cues (so players notice a coral is dying)")]
    [Tooltip("Colour the coral slowly drifts toward while it is still healthy-ish (before it turns grey).")]
    public Color wearColor = new Color(0.8f, 0.84f, 0.8f, 1f);
    [Tooltip("In its last stage the coral shrinks by this much and crumbles at the edges.")]
    [Range(0f, 0.5f)] public float shrinkAmount = 0.14f;
    [Tooltip("Crumbs per second at the start and at the end of the last stage.")]
    public Vector2 crumbleRate = new Vector2(0.8f, 8f);
    [Tooltip("The coral flickers for this many seconds right before it breaks.")]
    public float flickerSeconds = 3f;
    [Tooltip("A small bar under the coral shows how long it has left, when the fish is near.")]
    public bool showTimerBar = true;
    public float timerBarShowDistance = 7f;
    private Vector3 baseScale;
    private Color baseColor;
    private float life = 1f;              // 1 = just born, 0 = about to break
    private float crumbleCarry;
    private class Bit { public Transform t; public SpriteRenderer r; public Vector2 v; public float age, life; public Color color; }
    private readonly List<Bit> bits = new List<Bit>();
    private SpriteRenderer barBack, barFill;
    private float barWidth;
    private PlayerMovement player;
    private static Sprite pixel;

    private class Piece
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Sprite sprite;
        public Vector2 velocity;
        public float spin;
    }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        player = FindAnyObjectByType<PlayerMovement>();
        StartCoroutine(DecayRoutine());
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { pixel = null; }

    IEnumerator DecayRoutine()
    {
        float greyWait = Random.Range(greyTimeRange.x, greyTimeRange.y);
        float breakWait = Random.Range(breakTimeRange.x, breakTimeRange.y);
        float total = Mathf.Max(0.01f, greyWait + breakWait);
        baseScale = transform.localScale;
        baseColor = sr != null ? sr.color : Color.white;
        if (sr != null) barWidth = Mathf.Max(0.5f, sr.bounds.size.x * 0.7f);

        // Stage 1: slowly losing colour (a steady drift, not one sudden change)
        for (float t = 0f; t < greyWait; t += Time.deltaTime)
        {
            life = 1f - t / total;
            if (sr != null) sr.color = Color.Lerp(baseColor, new Color(wearColor.r, wearColor.g, wearColor.b, baseColor.a), 0.8f * t / greyWait);
            yield return null;
        }

        // The turn: a little pop and a burst of crumbs, then the colour drains to grey.
        yield return Pop();
        yield return FadeToGrey();

        // Stage 2: shrinking and crumbling away, flickering at the very end
        for (float t = 0f; t < breakWait; t += Time.deltaTime)
        {
            float p = t / breakWait;
            life = 1f - (greyWait + t) / total;
            transform.localScale = baseScale * (1f - shrinkAmount * p);
            crumbleCarry += Mathf.Lerp(crumbleRate.x, crumbleRate.y, p) * Time.deltaTime;
            while (crumbleCarry >= 1f) { crumbleCarry -= 1f; SpawnCrumb(p); }
            if (sr != null && breakWait - t < flickerSeconds)
            {
                Color c = sr.color;
                c.a = baseColor.a * (Mathf.Sin(Time.time * 22f) > 0f ? 1f : 0.55f);
                sr.color = c;
            }
            yield return null;
        }
        life = 0f;
        if (sr != null) { Color c = sr.color; c.a = baseColor.a; sr.color = c; }
        transform.localScale = baseScale;
        HideBar();
        LeaveRubble();
        yield return BreakApart();
        Destroy(gameObject);
    }

    // The dead coral stays on the reef as a low white heap, behind the fish. It hides nobody.
    void LeaveRubble()
    {
        if (sr == null || sr.sprite == null) return;
        Sprite heap = CoralRubble.Picture("shelter", sr.sprite.bounds.size.x);
        if (heap == null) return;
        CoralRubble rubble = CoralRubble.Place(heap, transform.TransformPoint(sr.sprite.bounds.center), transform.lossyScale,
                                               SortingLayer.NameToID("terrain"), 2);
        rubble.transform.rotation = transform.rotation;
    }

    // Scale punch and a burst of crumbs when the coral turns sick.
    IEnumerator Pop()
    {
        AudioManager.SfxIfVisible("coral_break", SoundBounds(), 0.35f, 0.1f);   // only heard when on screen
        for (int i = 0; i < 14; i++) SpawnCrumb(0.4f);
        const float time = 0.28f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            transform.localScale = baseScale * (1f + 0.12f * Mathf.Sin(t / time * Mathf.PI));
            yield return null;
        }
        transform.localScale = baseScale;
    }

    static void EnsurePixel()
    {
        if (pixel != null) return;
        Texture2D white = Texture2D.whiteTexture;
        pixel = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
    }

    void SpawnCrumb(float p)
    {
        if (sr == null) return;
        EnsurePixel();
        Bounds b = sr.bounds;
        Vector2 pos = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.center.y, b.max.y));
        GameObject g = new GameObject("Crumb");
        g.transform.position = pos;
        float size = Random.Range(0.04f, 0.09f);
        g.transform.localScale = new Vector3(size, size, 1f);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = pixel;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + 1;
        Color tint = Color.Lerp(new Color(0.85f, 0.78f, 0.66f), new Color(0.6f, 0.6f, 0.6f), p);
        r.color = tint;
        bits.Add(new Bit { t = g.transform, r = r, v = new Vector2(Random.Range(-0.25f, 0.25f), Random.Range(0f, 0.2f)), life = Random.Range(0.7f, 1.2f), color = tint });
    }

    void Update()
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.age += Time.deltaTime;
            if (b.age >= b.life || b.t == null) { if (b.t != null) Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
            b.v.y -= 1.2f * Time.deltaTime;
            b.t.position += (Vector3)(b.v * Time.deltaTime);
            b.r.color = new Color(b.color.r, b.color.g, b.color.b, 1f - b.age / b.life);
        }
        UpdateBar();
    }

    // Small bar under the coral: how long it has left. Only shown when the fish is close.
    void UpdateBar()
    {
        if (!showTimerBar || sr == null || !sr.enabled || player == null) { HideBar(); return; }
        if (Vector2.Distance(player.transform.position, sr.bounds.center) >= timerBarShowDistance) { HideBar(); return; }
        if (barBack == null)
        {
            EnsurePixel();
            barBack = MakeBarPart("Timer Back", new Color(0f, 0f, 0f, 0.6f), 8);
            barFill = MakeBarPart("Timer Fill", Color.white, 9);
        }
        Bounds b = sr.bounds;
        Vector3 pos = new Vector3(b.center.x, b.min.y - 0.12f, 0f);
        float h = 0.045f;
        barBack.enabled = barFill.enabled = true;
        barBack.transform.position = pos;
        barBack.transform.localScale = new Vector3(barWidth + 0.04f, h + 0.04f, 1f);
        float l = Mathf.Clamp01(life);
        barFill.transform.position = pos + new Vector3(-(barWidth * (1f - l)) * 0.5f, 0f, 0f);
        barFill.transform.localScale = new Vector3(Mathf.Max(0.001f, barWidth * l), h, 1f);
        barFill.color = Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(0.4f, 0.9f, 0.45f), l);
    }

    SpriteRenderer MakeBarPart(string name, Color color, int order)
    {
        GameObject g = new GameObject(name);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = pixel;
        r.color = color;
        r.sortingLayerID = sr.sortingLayerID;
        r.sortingOrder = sr.sortingOrder + order;
        return r;
    }

    void HideBar()
    {
        if (barBack != null) barBack.enabled = false;
        if (barFill != null) barFill.enabled = false;
    }

    void OnDestroy()
    {
        if (barBack != null) Destroy(barBack.gameObject);
        if (barFill != null) Destroy(barFill.gameObject);
        foreach (Bit b in bits) if (b.t != null) Destroy(b.t.gameObject);
    }

    IEnumerator FadeToGrey()
    {
        if (sr == null) yield break;

        Color start = sr.color;
        Color target = new Color(greyColor.r, greyColor.g, greyColor.b, start.a);

        float t = 0f;
        while (t < greyFadeTime)
        {
            t += Time.deltaTime;
            sr.color = Color.Lerp(start, target, t / greyFadeTime);
            yield return null;
        }
        sr.color = target;
    }

    // Where the coral is, for "is it on screen?" (its sprite, or just its position).
    Bounds SoundBounds() => sr != null ? sr.bounds : new Bounds(transform.position, Vector3.one);

    IEnumerator BreakApart()
    {
        // Stop working as a shelter immediately: prey can't pick it, predators can see through it
        gameObject.tag = "Untagged";
        foreach (Collider2D c in GetComponents<Collider2D>())
        {
            c.enabled = false;
        }

        AudioManager.SfxIfVisible("coral_break", SoundBounds(), 0.9f);   // only heard when on screen
        List<Piece> pieces = CreatePieces();

        if (pieces != null)
        {
            sr.enabled = false;  // hide the whole shelter; the pieces take its place
        }

        float elapsed = 0f;
        Color baseColor = sr != null ? sr.color : Color.white;

        while (elapsed < pieceLifetime)
        {
            elapsed += Time.deltaTime;
            float alpha = baseColor.a * (1f - elapsed / pieceLifetime);

            if (pieces != null)
            {
                foreach (Piece p in pieces)
                {
                    p.velocity.y -= pieceGravity * Time.deltaTime;
                    p.transform.position += (Vector3)(p.velocity * Time.deltaTime);
                    p.transform.Rotate(0f, 0f, p.spin * Time.deltaTime);

                    Color c = p.renderer.color;
                    c.a = alpha;
                    p.renderer.color = c;
                }
            }
            else if (sr != null)
            {
                // Couldn't split the sprite: just fade the whole thing out instead
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            yield return null;
        }

        // Clean up the pieces and the sprites made for them
        if (pieces != null)
        {
            foreach (Piece p in pieces)
            {
                Destroy(p.transform.gameObject);
                Destroy(p.sprite);
            }
        }
    }

    List<Piece> CreatePieces()
    {
        if (sr == null || sr.sprite == null) return null;

        Sprite sprite = sr.sprite;
        Rect texRect;

        try
        {
            texRect = sprite.textureRect;  // fails for tightly packed atlas sprites
        }
        catch
        {
            return null;
        }

        if (sprite.texture == null) return null;

        int n = Mathf.Max(1, piecesPerSide);
        float pieceW = texRect.width / n;
        float pieceH = texRect.height / n;
        Bounds local = sprite.bounds;          // sprite size in its own local space
        Vector3 worldCenter = sr.bounds.center;

        List<Piece> pieces = new List<Piece>();

        for (int x = 0; x < n; x++)
        {
            for (int y = 0; y < n; y++)
            {
                // Cut this piece's region out of the original image
                Rect r = new Rect(texRect.x + x * pieceW, texRect.y + y * pieceH, pieceW, pieceH);
                Sprite pieceSprite = Sprite.Create(sprite.texture, r, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit);

                GameObject go = new GameObject(name + " piece");
                SpriteRenderer psr = go.AddComponent<SpriteRenderer>();
                psr.sprite = pieceSprite;
                psr.color = sr.color;
                psr.sharedMaterial = sr.sharedMaterial;
                psr.sortingLayerID = sr.sortingLayerID;
                psr.sortingOrder = sr.sortingOrder;
                psr.flipX = sr.flipX;
                psr.flipY = sr.flipY;

                // Place the piece exactly where that part of the shelter was
                Vector3 localCenter = new Vector3(
                    local.min.x + (x + 0.5f) * local.size.x / n,
                    local.min.y + (y + 0.5f) * local.size.y / n,
                    0f);
                if (sr.flipX) localCenter.x = -localCenter.x;
                if (sr.flipY) localCenter.y = -localCenter.y;

                go.transform.position = transform.TransformPoint(localCenter);
                go.transform.rotation = transform.rotation;
                go.transform.localScale = transform.lossyScale;

                // Burst outward from the middle, with some randomness
                Vector2 outward = go.transform.position - worldCenter;
                outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Random.insideUnitCircle.normalized;

                pieces.Add(new Piece
                {
                    transform = go.transform,
                    renderer = psr,
                    sprite = pieceSprite,
                    velocity = outward * burstSpeed * Random.Range(0.6f, 1.2f) + Random.insideUnitCircle * 0.3f,
                    spin = Random.Range(-spinSpeed, spinSpeed)
                });
            }
        }

        return pieces;
    }
}