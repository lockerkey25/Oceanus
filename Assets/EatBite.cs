using UnityEngine;

// The one way anything is eaten (seaweed and trash by the fish, fish and trash by the bird, jellyfish and bags
// by the turtle): it tears into pieces from the top down and each is sucked into the mouth, turning and
// shrinking as it goes; a few crumbs in its colours and bubbles drift off. Only a picture: the thing itself
// is gone (and counted) the moment it is touched.
public class EatBite : MonoBehaviour
{
    public enum Kind { Plant, Fish, Jelly, Trash }                  // only the crumbs' colours differ

    static readonly Color[][] Crumbs =
    {
        new[] { new Color(0.35f, 0.66f, 0.23f), new Color(0.56f, 0.82f, 0.32f) },
        new[] { new Color(0.8f, 0.88f, 0.95f), new Color(1f, 0.85f, 0.4f) },
        new[] { new Color(0.9f, 0.72f, 1f), new Color(0.75f, 0.88f, 1f) },
        new[] { new Color(0.62f, 0.63f, 0.68f), new Color(0.46f, 0.4f, 0.36f) },
    };

    const int Columns = 2, Rows = 4;
    const float Pull = 0.26f;        // seconds one piece takes to reach the mouth
    const float TipToRoot = 0.28f;   // seconds between the tip leaving and the root

    class Piece
    {
        public Transform t;
        public SpriteRenderer r;
        public Vector3 from, scale;
        public float delay, spin, sway, angle;
    }

    class Bit
    {
        public Transform t;
        public SpriteRenderer r;
        public Vector3 velocity;
        public float age, life;
        public bool bubble;
    }

    Piece[] pieces;
    Bit[] bits;
    SpriteRenderer fish;
    Vector3 mouth;
    int facing;
    Kind kind;
    float age;
    bool crumbled;

    static Sprite crumbSprite, bubbleSprite;

    // Call just before the food is destroyed or hidden. facing: 1 = the eater looks right, -1 = left,
    // 0 = work it out from its picture.
    public static void Play(GameObject food, Transform eater, int facing = 0, Kind kind = Kind.Plant)
    {
        SpriteRenderer plant = food != null ? food.GetComponentInChildren<SpriteRenderer>() : null;
        SpriteRenderer fish = eater != null ? eater.GetComponentInChildren<SpriteRenderer>() : null;
        if (plant == null || plant.sprite == null || fish == null) return;
        // a swaying plant shows a bent copy of its picture: cut up the picture itself
        SeaweedSway sway = food.GetComponentInParent<SeaweedSway>();
        Sprite whole = sway != null && sway.Picture != null ? sway.Picture : plant.sprite;

        if (facing == 0) facing = fish.flipX ^ (eater.lossyScale.x < 0f) ? -1 : 1;
        EatBite bite = new GameObject("Eat Bite").AddComponent<EatBite>();
        bite.fish = fish;
        bite.facing = facing;
        bite.kind = kind;
        bite.mouth = bite.Mouth();
        bite.Cut(plant, whole);
    }

    Vector3 Mouth()
    {
        if (fish == null) return mouth;
        Bounds b = fish.bounds;
        return new Vector3(b.center.x + facing * b.extents.x * 0.7f, b.center.y - b.extents.y * 0.1f, 0f);
    }

    void Cut(SpriteRenderer plant, Sprite whole)
    {
        Rect art = whole.textureRect;
        float ppu = whole.pixelsPerUnit;
        pieces = new Piece[Columns * Rows];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
            {
                var cut = new Rect(art.x + art.width * x / Columns, art.y + art.height * y / Rows, art.width / Columns, art.height / Rows);
                Vector2 local = (cut.center - art.position + whole.textureRectOffset - whole.pivot) / ppu;
                if (plant.flipX) local.x = -local.x;
                if (plant.flipY) local.y = -local.y;
                var go = new GameObject("Mouthful");
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(plant.transform.TransformPoint(local), plant.transform.rotation);
                go.transform.localScale = plant.transform.lossyScale;
                SpriteRenderer r = go.AddComponent<SpriteRenderer>();
                r.sprite = Sprite.Create(whole.texture, cut, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
                r.flipX = plant.flipX; r.flipY = plant.flipY;
                r.sharedMaterial = plant.sharedMaterial;
                r.color = plant.color;
                r.sortingLayerID = fish.sortingLayerID;
                r.sortingOrder = fish.sortingOrder + 1;        // seen going into the mouth
                pieces[y * Columns + x] = new Piece
                {
                    t = go.transform, r = r, from = go.transform.position, scale = go.transform.localScale,
                    angle = go.transform.eulerAngles.z,
                    delay = TipToRoot * (1f - y / (Rows - 1f)) + Random.Range(0f, 0.05f),
                    spin = Random.Range(-220f, 220f), sway = Random.Range(-0.18f, 0.18f),
                };
            }
    }

    // A few crumbs and bubbles from the mouth, as it chews.
    void Crumble()
    {
        crumbled = true;
        bits = new Bit[8];
        for (int i = 0; i < bits.Length; i++)
        {
            bool bubble = i >= 5;
            var go = new GameObject(bubble ? "Bubble" : "Crumb");
            go.transform.SetParent(transform, false);
            go.transform.position = mouth;
            go.transform.localScale = Vector3.one * (bubble ? Random.Range(0.6f, 1f) : Random.Range(0.7f, 1.2f));
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = bubble ? BubbleSprite() : CrumbSprite();
            r.color = bubble ? new Color(0.85f, 0.96f, 1f, 0.9f) : Crumbs[(int)kind][i % 2];
            r.sortingLayerID = fish != null ? fish.sortingLayerID : 0;
            r.sortingOrder = fish != null ? fish.sortingOrder + 2 : 2;
            Vector3 v = bubble ? new Vector3(facing * Random.Range(0f, 0.35f), Random.Range(0.5f, 0.9f), 0f)
                               : new Vector3(facing * Random.Range(0.2f, 1.1f), Random.Range(-0.7f, 0.7f), 0f);
            bits[i] = new Bit { t = go.transform, r = r, velocity = v, bubble = bubble, life = bubble ? Random.Range(0.6f, 0.9f) : Random.Range(0.3f, 0.55f) };
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        mouth = Mouth();
        bool left = false;

        foreach (Piece p in pieces)
        {
            if (p.t == null) continue;
            float k = Mathf.Clamp01((age - p.delay) / Pull);
            if (k >= 1f) { Destroy(p.r.sprite); Destroy(p.t.gameObject); p.t = null; continue; }
            left = true;
            float pulled = k * k;                                          // slow to come loose, then gulped
            Vector3 way = mouth - p.from;
            Vector3 side = new Vector3(-way.y, way.x, 0f);
            p.t.position = p.from + way * pulled + side * (p.sway * Mathf.Sin(k * Mathf.PI));
            p.t.localScale = p.scale * Mathf.Lerp(1f, 0.2f, pulled);
            p.t.rotation = Quaternion.Euler(0f, 0f, p.angle + p.spin * pulled);
        }

        if (!crumbled && age >= Pull) Crumble();
        if (bits != null)
            foreach (Bit b in bits)
            {
                if (b.t == null) continue;
                b.age += dt;
                if (b.age >= b.life) { Destroy(b.t.gameObject); b.t = null; continue; }
                left = true;
                if (!b.bubble) b.velocity *= Mathf.Exp(-4f * dt);          // the water stops crumbs quickly
                b.t.position += b.velocity * dt;
                Color c = b.r.color; c.a = Mathf.Clamp01((b.life - b.age) / (b.life * 0.4f)); b.r.color = c;
            }

        if (!left && crumbled) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (pieces == null) return;
        foreach (Piece p in pieces) if (p.t != null && p.r != null) Destroy(p.r.sprite);
    }

    static Sprite CrumbSprite()
    {
        if (crumbSprite != null) return crumbSprite;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(new[] { (Color32)Color.white, (Color32)Color.white, (Color32)Color.white, (Color32)Color.white });
        t.Apply();
        return crumbSprite = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 36f);
    }

    static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        const int n = 8;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * n * 0.5f);
                px[y * n + x] = d <= 3.8f && d > 2.5f ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        t.SetPixels32(px); t.Apply();
        return bubbleSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 90f);
    }
}
