using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Stage 2 predator warnings:
//   Range circle : a faint ring around each predator showing how close it notices you.
//                  It's invisible until you get near (fades in from Show Distance x its
//                  range) and turns stronger red once that predator is chasing you.
//   Vignette     : red screen edges that grow as the nearest predator gets closer, and
//                  pulse while one is chasing you (like the shark chase).
// Added by "Oceanus > Scene Setup (already done) > Apply Playtest Fixes (Reef)". Builds its visuals at runtime.
public class PredatorWarning : MonoBehaviour
{
    public PlayerMovement player;

    [Header("Range Circle")]
    public bool showCircles = true;
    [Tooltip("The circle starts fading in when you're this many times its range away.")]
    public float showDistance = 2f;
    public Color circleColor = UIKit.Danger;
    [Tooltip("Circle strength when you're right at its edge.")]
    [Range(0f, 1f)] public float circleOpacity = 0.3f;
    [Tooltip("Circle strength while that predator is chasing you.")]
    [Range(0f, 1f)] public float chasingOpacity = 0.5f;
    [Tooltip("Drawn size of the glow as a share of the predator's real detection range. " +
             "Below 1 the glow looks smaller than the range it shows.")]
    [Range(0.2f, 1f)] public float circleScale = 0.6f;
    public string sortingLayer = "overlay";
    public int sortingOrder = 2;

    [Header("Danger Vignette")]
    public bool showVignette = true;
    public Color vignetteColor = new Color(0.85f, 0f, 0.05f, 1f);
    [Range(0f, 1f)] public float maxVignette = 0.6f;
    [Tooltip("The vignette starts when the nearest predator is this many times its range away.")]
    public float vignetteDistance = 2f;
    [Tooltip("How far the red reaches in from the edges, as a share of the screen height.")]
    [Range(0.02f, 0.3f)] public float edgeThickness = 0.08f;
    [Tooltip("Higher = the red drops off faster (crisper edge).")]
    [Range(1f, 4f)] public float edgeSharpness = 2f;

    private readonly Dictionary<Pred, SpriteRenderer> rings = new Dictionary<Pred, SpriteRenderer>();
    private readonly List<Pred> scratch = new List<Pred>();
    private Sprite ringSprite;
    private Image vignette;
    private float refreshTimer;
    private bool wasHunted;
    private List<Pred> predators = Pred.All;   // the live list kept by Pred itself

    void Awake()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        ringSprite = MakeRing(256);
        if (showVignette) BuildVignette();
    }

    void Update()
    {
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f)
        {
            refreshTimer = 0.5f;
            predators = Pred.All;
        }

        bool alive = player != null && !player.IsDead && player.isActiveAndEnabled;
        Vector2 fish = alive ? (Vector2)player.transform.position : Vector2.zero;
        float danger = 0f;
        bool hunted = false;

        foreach (Pred p in predators)
        {
            if (p == null) continue;
            float range = Mathf.Max(0.1f, p.detectionRadius);
            float dist = alive ? Vector2.Distance(fish, p.transform.position) : float.MaxValue;
            bool chasing = alive && p.CurrentTarget == player.transform;
            hunted |= chasing;

            // 0 far away, 1 at the edge of its range.
            float near = 1f - Mathf.Clamp01((dist - range) / Mathf.Max(0.01f, range * (showDistance - 1f)));
            if (dist < range) near = 1f;

            if (showCircles) UpdateRing(p, range, chasing ? chasingOpacity : near * circleOpacity);

            float d = 1f - Mathf.Clamp01((dist - range * 0.5f) / Mathf.Max(0.01f, range * (vignetteDistance - 0.5f)));
            if (chasing) d = Mathf.Max(d, 0.75f);
            danger = Mathf.Max(danger, d);
        }

        // Drop rings of predators that are gone.
        scratch.Clear();
        foreach (var kv in rings) if (kv.Key == null) scratch.Add(kv.Key);
        foreach (Pred gone in scratch) { if (rings[gone] != null) Destroy(rings[gone].gameObject); rings.Remove(gone); }

        // A sharp alert the moment a predator starts chasing you.
        if (hunted && !wasHunted) AudioManager.Sfx("predator_alert", 0.6f, 0.03f, 1f);
        wasHunted = hunted;

        if (vignette != null)
        {
            float beat = hunted ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 11f) : 1f;
            float target = danger * danger * maxVignette * beat;
            Color c = vignetteColor;
            c.a = Mathf.MoveTowards(vignette.color.a, target, 2.5f * Time.unscaledDeltaTime);
            vignette.color = c;
        }
    }

    void UpdateRing(Pred p, float range, float alpha)
    {
        rings.TryGetValue(p, out SpriteRenderer ring);
        if (alpha <= 0.005f)
        {
            if (ring != null) ring.enabled = false;
            return;
        }
        if (ring == null)
        {
            GameObject go = new GameObject("Predator Range");
            ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = ringSprite;
            ring.sortingLayerName = sortingLayer;
            ring.sortingOrder = sortingOrder;
            rings[p] = ring;
        }
        // Not a child of the predator, so its flipping and tilting don't affect the ring.
        ring.enabled = true;
        ring.transform.position = p.transform.position;
        float size = range * 2f * circleScale;  // the sprite is 1 world unit wide
        ring.transform.localScale = new Vector3(size, size, 1f);
        Color c = circleColor;
        c.a = alpha;
        ring.color = c;
    }

    void OnDestroy()
    {
        foreach (var kv in rings) if (kv.Value != null) Destroy(kv.Value.gameObject);
    }

    // Soft glow, 1 world unit across: strongest in the middle, fading smoothly to
    // nothing at the edge, so there's no hard outline.
    Sprite MakeRing(int n)
    {
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Predator Glow (generated)" };
        Color[] px = new Color[n * n];
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;  // 0 center, 1 edge
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);  // smooth falloff
            px[y * n + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    void BuildVignette()
    {
        GameObject canvasGO = new GameObject("Predator Vignette", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;  // under the HP bar and cards

        GameObject img = new GameObject("Vignette", typeof(RectTransform));
        img.transform.SetParent(canvasGO.transform, false);
        vignette = img.AddComponent<Image>();
        vignette.raycastTarget = false;
        vignette.sprite = MakeVignette();
        Color c = vignetteColor; c.a = 0f;
        vignette.color = c;
        RectTransform rt = vignette.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // A tight band hugging all four screen edges: solid at the very edge, then a short,
    // steep fade, so it reads as a crisp frame instead of a big blurry oval.
    Sprite MakeVignette()
    {
        const int w = 320, h = 180;  // 16:9, so the band is the same thickness on every side
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Predator Vignette (generated)" };
        Color[] px = new Color[w * h];
        float band = Mathf.Max(1f, edgeThickness * h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float d = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));  // pixels from the nearest edge
            float t = Mathf.Clamp01(d / band);
            float a = Mathf.Pow(1f - t, edgeSharpness);
            px[y * w + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
    }
}
