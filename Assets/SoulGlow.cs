using UnityEngine;

// The soul's mark on a creature: the golden skin, orange outline and warm halo the fish wore when the story began
// (SoulDrop), put on any sprite. NetFinale gives it to the seabird the moment the soul goes in, and lets it go over
// the climb, as the fish's was let go.
//   glow : the halo and the outline (0 = gone).   gold : the golden skin over the picture (0 = gone).
// It follows the sprite it is on (picture, position, turn, size) every frame and tidies itself up with it.
public class SoulGlow : MonoBehaviour
{
    public float glow, gold;
    [Tooltip("The halo's width as a share of the picture's.")]
    public float haloSize = 1.35f;

    static readonly Color Gold = new Color(1f, 0.82f, 0.38f);
    static readonly Color Rim = new Color(1f, 0.74f, 0.2f);
    static readonly Vector2[] RimDirs =
    {
        new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.7071f, -0.7071f),
    };

    SpriteRenderer body, halo, fill;
    readonly SpriteRenderer[] rim = new SpriteRenderer[8];
    Material plain, flat;
    Camera cam;
    float born;

    public static SoulGlow Add(SpriteRenderer body, Camera cam)
    {
        SoulGlow g = new GameObject("Soul Glow").AddComponent<SoulGlow>();
        g.body = body;
        g.cam = cam;
        g.born = Time.time;
        Shader sprites = Shader.Find("Sprites/Default");
        if (sprites != null) g.plain = new Material(sprites);
        Shader solid = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        if (solid != null) g.flat = new Material(solid);
        g.halo = g.Part("Halo", -6, g.plain);
        g.halo.sprite = Spirit.HaloSprite();
        for (int i = 0; i < g.rim.Length; i++) g.rim[i] = g.Part("Outline", -1, g.flat);
        g.fill = g.Part("Gold", 1, g.flat);
        return g;
    }

    SpriteRenderer Part(string name, int order, Material material)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform, false);
        if (material != null) r.sharedMaterial = material;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder + order;
        r.color = Color.clear;
        return r;
    }

    void LateUpdate()
    {
        if (body == null) { Destroy(gameObject); return; }
        bool shown = body.enabled && body.sprite != null;
        Transform t = body.transform;
        Vector3 scale = t.lossyScale;
        float pulse = Mathf.Sin((Time.time - born) * 2.4f);

        float width = shown ? body.sprite.bounds.size.x * Mathf.Abs(scale.x) : 1f;
        halo.transform.SetPositionAndRotation(t.position, Quaternion.identity);
        halo.transform.localScale = Vector3.one * (width * 0.5f * haloSize * (1f + 0.05f * pulse));
        halo.color = new Color(Gold.r, Gold.g, Gold.b, shown ? (0.62f + 0.1f * pulse) * glow : 0f);

        // The outline: the picture again, two screen pixels out each way. The offsets are in the world, so they stay
        // true when the creature turns.
        float per = cam != null ? 2f * cam.orthographicSize / Mathf.Max(1, Screen.height) : 0.01f;
        for (int i = 0; i < rim.Length; i++)
        {
            SpriteRenderer r = rim[i];
            Copy(r, t, scale);
            r.transform.position = t.position + (Vector3)(RimDirs[i] * per * 2f);
            r.color = new Color(Rim.r, Rim.g, Rim.b, shown ? glow : 0f);
        }
        Copy(fill, t, scale);
        fill.transform.position = t.position;
        fill.color = new Color(1f, 0.86f, 0.46f, shown ? gold : 0f);
    }

    void Copy(SpriteRenderer r, Transform t, Vector3 scale)
    {
        r.sprite = body.sprite;
        r.flipX = body.flipX;
        r.flipY = body.flipY;
        r.transform.rotation = t.rotation;
        r.transform.localScale = scale;
    }

    // A thin soft ring, two units across at scale 1: the shock that goes out when the soul lands.
    static Sprite ring;
    public static Sprite RingSprite()
    {
        if (ring != null) return ring;
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N * 0.5f, N * 0.5f)) / (N * 0.5f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.07f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return ring = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N / 2f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { ring = null; }

    void OnDestroy()
    {
        if (plain != null) Destroy(plain);
        if (flat != null) Destroy(flat);
    }
}
