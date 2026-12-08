using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A coral painted into the Reef's decor art lives and dies like the hiding corals: it hides the fish, it wears
// down (a thin bar under it shows how long it has left when the fish is near), turns to bleached grey,
// crumbles and dies, collapsing into a heap of white rubble. Dead, it can't hide anyone, has no [F] bubble,
// and the quest marker looks elsewhere.
// ReefCoralGuide adds one of these for each painted coral.
public class PaintedCoralLife : MonoBehaviour
{
    public static readonly List<PaintedCoralLife> All = new List<PaintedCoralLife>();
    public bool Dead { get; private set; }

    [Tooltip("Seconds before it starts to bleach, and from then to its death (min, max). A bit longer than the hiding corals' own, so the guide has time to be read.")]
    public Vector2 greyTimeRange = new Vector2(30f, 45f);
    public Vector2 breakTimeRange = new Vector2(18f, 28f);
    public float barHeight = 0.045f;
    public float barShowDistance = 7f;

    SpriteRenderer art, overlay, front, barBack, barFill;
    SpriteRenderer rock;          // the rock tile it stands on (ReefMaze_Rock_* beside its ReefMaze_Decor_* tile)
    bool overlayGone;             // the bleach overlay has finished its collapse
    Sprite picture;
    string rubbleName;
    Vector2 center, size;
    float life = 1f;
    PlayerMovement player;
    static Sprite pixel;
    static Material greyMat;
    class Bit { public Transform t; public SpriteRenderer r; public Vector2 v; public float age, life; public Color color; }
    readonly List<Bit> bits = new List<Bit>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); pixel = null; greyMat = null; }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    // Where it hides things: the painted part, like the hiding corals' zones.
    public Bounds Zone => new Bounds(center, new Vector3(size.x * 0.8f, size.y * 0.79f, 1f));

    public void Init(SpriteRenderer art, Sprite picture, Vector2 center, Vector2 size, string rubbleName)
    {
        this.art = art; this.picture = picture; this.center = center; this.size = size; this.rubbleName = rubbleName;
    }

    void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (art == null || picture == null) { enabled = false; return; }
        GameObject rockTile = GameObject.Find(art.gameObject.name.Replace("Decor", "Rock"));
        if (rockTile != null) rock = rockTile.GetComponent<SpriteRenderer>();
        if (greyMat == null)
        {
            Shader sh = Resources.Load<Shader>("Shaders/OceanusGreySprite");
            if (sh != null) greyMat = new Material(sh);
        }
        if (pixel == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            pixel = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        }
        GameObject g = new GameObject("Coral Bleach");
        g.transform.SetParent(transform, false);
        overlay = g.AddComponent<SpriteRenderer>();
        overlay.sprite = picture;
        if (greyMat != null) overlay.sharedMaterial = greyMat;
        Vector2 b = picture.bounds.size;
        g.transform.position = new Vector3(center.x, center.y, 0f);
        g.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1f);
        // The fish hides BEHIND it: a copy of the painted coral is drawn over the fish (the "shelter" layer is in front of it,
        // like the hiding corals), the wear-down tint over that copy. Once the coral is dead it goes back behind the fish.
        GameObject fg = new GameObject("Coral Front");
        fg.transform.SetParent(transform, false);
        fg.transform.position = g.transform.position;
        fg.transform.localScale = g.transform.localScale;
        front = fg.AddComponent<SpriteRenderer>();
        front.sprite = picture;
        front.sortingLayerName = "shelter";
        front.sortingOrder = -50;
        overlay.sortingLayerName = "shelter";
        overlay.sortingOrder = -49;
        overlay.color = new Color(0.8f, 0.82f, 0.86f, 0f);
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        float greyWait = Random.Range(greyTimeRange.x, greyTimeRange.y), breakWait = Random.Range(breakTimeRange.x, breakTimeRange.y);
        float total = greyWait + breakWait;
        for (float t = 0f; t < greyWait; t += Time.deltaTime) { life = 1f - t / total; yield return null; }
        AudioManager.SfxIfVisible("coral_break", new Bounds(center, size), 0.3f, 0.1f);
        for (int i = 0; i < 12; i++) Crumb(0.4f);
        for (float t = 0f; t < 1.5f; t += Time.deltaTime) { overlay.color = new Color(0.8f, 0.82f, 0.86f, t / 1.5f); yield return null; }
        float carry = 0f;
        for (float t = 0f; t < breakWait; t += Time.deltaTime)
        {
            float p = t / breakWait;
            life = 1f - (greyWait + t) / total;
            carry += Mathf.Lerp(0.8f, 8f, p) * Time.deltaTime;
            while (carry >= 1f) { carry -= 1f; Crumb(p); }
            float a = breakWait - t < 3f ? (Mathf.Sin(Time.time * 22f) > 0f ? 1f : 0.55f) : 1f;
            overlay.color = new Color(0.8f, 0.82f, 0.86f, a);
            yield return null;
        }
        life = 0f;
        Dead = true;
        AudioManager.SfxIfVisible("coral_break", new Bounds(center, size), 0.8f);
        for (int i = 0; i < 40; i++) Crumb(1f);
        if (front != null) front.enabled = false;
        overlay.sortingLayerID = art.sortingLayerID;
        overlay.sortingOrder = art.sortingOrder + 1;
        HideBar();
        yield return Collapse();
    }

    // What stays behind: a heap of white rubble, behind the fish. The standing coral is part of the decor
    // tile's picture, so a mask in its shape cuts it out of the tile.
    IEnumerator Collapse()
    {
        Sprite heap = CoralRubble.Picture(rubbleName, size.x);
        if (heap == null)
        {
            overlay.color = new Color(0.46f, 0.47f, 0.52f, 1f);     // no picture baked for this one: a grey skeleton stays
            yield break;
        }
        GameObject m = new GameObject("Coral Cut Out");
        m.transform.SetParent(transform, false);
        m.transform.position = overlay.transform.position;
        m.transform.localScale = overlay.transform.localScale;
        SpriteMask mask = m.AddComponent<SpriteMask>();
        mask.sprite = picture;
        mask.alphaCutoff = 0.01f;
        art.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        const float time = 0.35f;
        CoralRubble.Place(heap, new Vector3(center.x, center.y, 0f), Vector3.one, art.sortingLayerID, art.sortingOrder + 1, time)
                   .transform.SetParent(transform, true);

        // The standing shape sags into the heap as it fades.
        Vector3 from = overlay.transform.localScale;
        overlay.sortingOrder = art.sortingOrder + 2;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time, squash = 1f - 0.8f * k * k;
            overlay.transform.localScale = new Vector3(from.x, from.y * squash, 1f);
            overlay.transform.position = new Vector3(center.x, center.y - size.y * 0.5f * (1f - squash), 0f);
            overlay.color = new Color(0.9f, 0.92f, 0.96f, 1f - k);
            yield return null;
        }
        overlay.enabled = false;
        overlayGone = true;
    }

    void Crumb(float p)
    {
        Vector2 pos = new Vector2(Random.Range(center.x - size.x * 0.4f, center.x + size.x * 0.4f), Random.Range(center.y, center.y + size.y * 0.5f));
        GameObject g = new GameObject("Crumb");
        g.transform.position = pos;
        float s = Random.Range(0.04f, 0.09f);
        g.transform.localScale = new Vector3(s, s, 1f);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = pixel; r.sortingLayerID = art.sortingLayerID; r.sortingOrder = art.sortingOrder + 2;
        Color tint = Color.Lerp(new Color(0.85f, 0.78f, 0.66f), new Color(0.6f, 0.6f, 0.6f), p);
        r.color = tint;
        bits.Add(new Bit { t = g.transform, r = r, v = new Vector2(Random.Range(-0.25f, 0.25f), Random.Range(0f, 0.2f)), life = Random.Range(0.7f, 1.2f), color = tint });
    }

    void Update()
    {
        // The copies drawn over the fish follow the map: if its tile is not being drawn (seen in the web build:
        // the map tiles went missing while the copies stayed, so corals hung in open water), they hide too.
        bool mapShown = art != null && art.isVisible && (rock == null || rock.isVisible);
        if (front != null) front.enabled = mapShown && !Dead;
        if (overlay != null && !overlayGone) overlay.enabled = mapShown;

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

    void UpdateBar()
    {
        if (Dead || art == null || player == null || Vector2.Distance(player.transform.position, center) >= barShowDistance) { HideBar(); return; }
        if (barBack == null)
        {
            barBack = Part("Timer Back", new Color(0f, 0f, 0f, 0.6f), 8);
            barFill = Part("Timer Fill", Color.white, 9);
        }
        float w = Mathf.Max(0.5f, size.x * 0.7f), h = barHeight;
        Vector3 pos = new Vector3(center.x, center.y - size.y * 0.5f - 0.12f, 0f);
        barBack.enabled = barFill.enabled = true;
        barBack.transform.position = pos;
        barBack.transform.localScale = new Vector3(w + 0.03f, h + 0.03f, 1f);
        float l = Mathf.Clamp01(life);
        barFill.transform.position = pos + new Vector3(-(w * (1f - l)) * 0.5f, 0f, 0f);
        barFill.transform.localScale = new Vector3(Mathf.Max(0.001f, w * l), h, 1f);
        barFill.color = Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(0.4f, 0.9f, 0.45f), l);
    }

    SpriteRenderer Part(string n, Color c, int order)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = pixel; r.color = c; r.sortingLayerID = art.sortingLayerID; r.sortingOrder = art.sortingOrder + order;
        return r;
    }

    void HideBar() { if (barBack != null) barBack.enabled = false; if (barFill != null) barFill.enabled = false; }
}
