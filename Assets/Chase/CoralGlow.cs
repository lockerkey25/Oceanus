using System.Collections.Generic;
using UnityEngine;

// A soft pixel halo behind a coral, pulsing gently, with a few twinkling sparkles round its edge.
// The same look as the glow on the Reef's corals (the one that marks the coral F will open), so
// the shelter coral at the end of the chase reads as "go here". ChaseDirector adds it to the
// shelter coral. The halo and sparkles are separate objects (not children), so the coral's own
// scale does not distort them; they are removed with the coral.
public class CoralGlow : MonoBehaviour
{
    public Color glowColor = new Color(1f, 0.95f, 0.62f, 0.6f);
    public Color sparkleColor = new Color(1f, 1f, 0.85f, 1f);
    [Tooltip("Size of the halo compared with the coral.")]
    public float glowSize = 1.55f;
    [Tooltip("Pulses per second.")]
    public float pulseRate = 1.1f;
    [Header("Drawing order")]
    [Tooltip("The halo goes behind the fish; the sparkles in front of the coral.")]
    public string haloLayer = "Default";
    public int haloOrder = 0;
    public string sparkleLayer = "Default";
    public int sparkleOrder = 6;
    public Material material;

    private SpriteRenderer sr;
    private SpriteRenderer halo;
    private readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    private float alpha;
    private static Sprite haloSprite, sparkleSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { haloSprite = null; sparkleSprite = null; }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) { enabled = false; return; }
        if (haloSprite == null) haloSprite = MakeHalo();
        if (sparkleSprite == null) sparkleSprite = MakeSparkle();

        halo = new GameObject("Coral Halo").AddComponent<SpriteRenderer>();
        halo.sprite = haloSprite;
        halo.sortingLayerName = haloLayer;
        halo.sortingOrder = haloOrder;
        if (material != null) halo.sharedMaterial = material;
        for (int i = 0; i < 5; i++)
        {
            SpriteRenderer s = new GameObject("Coral Sparkle").AddComponent<SpriteRenderer>();
            s.sprite = sparkleSprite;
            s.sortingLayerName = sparkleLayer;
            s.sortingOrder = sparkleOrder;
            if (material != null) s.sharedMaterial = material;
            sparkles.Add(s);
        }
    }

    void Update()
    {
        if (halo == null || sr == null) return;
        alpha = Mathf.MoveTowards(alpha, 1f, 2f * Time.unscaledDeltaTime);   // fades in when the coral appears
        float now = Time.unscaledTime;
        Bounds b = sr.bounds;
        Vector2 sprSize = halo.sprite.bounds.size;
        float pulse = 1f + 0.06f * Mathf.Sin(now * pulseRate * Mathf.PI * 2f);
        halo.transform.position = new Vector3(b.center.x, b.center.y, 0f);
        halo.transform.localScale = new Vector3(b.size.x * glowSize / sprSize.x * pulse, b.size.y * glowSize / sprSize.y * pulse, 1f);
        Color gc = glowColor;
        gc.a *= alpha * (0.8f + 0.2f * Mathf.Sin(now * pulseRate * Mathf.PI * 2f));
        halo.color = gc;

        // Sparkles: spread round the edge of the coral (golden angle), drifting slowly, twinkling in turn.
        for (int i = 0; i < sparkles.Count; i++)
        {
            float a = i * 2.39996f + now * 0.25f;
            Vector2 pos = (Vector2)b.center + new Vector2(Mathf.Cos(a) * b.extents.x * 1.0f, Mathf.Sin(a) * b.extents.y * 1.0f + b.extents.y * 0.1f);
            float tw = Mathf.Max(0f, Mathf.Sin(now * 3.2f + i * 1.7f));
            SpriteRenderer s = sparkles[i];
            s.transform.position = new Vector3(pos.x, pos.y, 0f);
            float size = (0.6f + 0.5f * tw) * 0.16f / Mathf.Max(0.001f, s.sprite.bounds.size.y);
            s.transform.localScale = new Vector3(size, size, 1f);
            Color sc = sparkleColor;
            sc.a *= alpha * tw;
            s.color = sc;
        }
    }

    void OnDestroy()
    {
        if (halo != null) Destroy(halo.gameObject);
        foreach (SpriteRenderer s in sparkles) if (s != null) Destroy(s.gameObject);
    }

    // A round halo in a few flat rings (pixel art, not a smooth blur), white so it takes glowColor.
    static Sprite MakeHalo()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                byte a = d < 0.45f ? (byte)200 : d < 0.65f ? (byte)140 : d < 0.82f ? (byte)80 : d < 1f ? (byte)32 : (byte)0;
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // A tiny 5 x 5 pixel plus-shaped twinkle.
    static Sprite MakeSparkle()
    {
        const int n = 5;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool centre = x == 2 && y == 2;
                bool arm = x == 2 || y == 2;
                px[y * n + x] = new Color32(255, 255, 255, centre ? (byte)255 : arm ? (byte)190 : (byte)0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
