using System.Collections.Generic;
using UnityEngine;

// The factory trawler whose net ends the Reef. It lies on the surface the whole stage through, and goes on lying there
// as the bird flies past it in the next one. It is so big that only its foot is ever in view (Resources/Boats/hull.png,
// the stern, and bow.png, carried on from it; the net's ropes just run up out of sight). Its outfalls pour waste water,
// and litter comes out with it: the fall is drawn in code, and where it lands the sea's own splashes and ripples.
public class FishingShip : MonoBehaviour
{
    // The picture: 30 pixels a world unit, the waterline 104 pixels up from its bottom, the stern at the left.
    const float Ppu = 30f;
    const float DraftPixels = 104f;
    const int StreamFrames = 16;
    const float Gravity = 0.34f, Throw = 1.15f;       // of the pouring water, in picture pixels a sixteenth of a second

    // The outfalls: pixels from the picture's left and up from the waterline, and the pipe's radius.
    static readonly Vector3[] Outfalls = { new Vector3(176f, 40f, 6f), new Vector3(350f, 38f, 5f) };

    class Fall
    {
        public SpriteRenderer view;
        public Sprite[] frames;
        public Vector2 mouth;           // from the ship's waterline, world units
        public float landing;           // how far aft of the mouth it meets the sea
        public float splash, plunge;
    }

    class Litter
    {
        public SpriteRenderer view;
        public Sprite floating;
        public Vector2 velocity;
        public float spin, afloat = -1f, phase;
    }

    // The ship in the sea just now, if any.
    public static FishingShip Current { get; private set; }
    // The catch is being hauled up to it (the finale): the other boats leave it the stage.
    public static bool Hauling;
    // Where its stern was from the middle of the view as the Reef handed over to the bird stage, which puts it there.
    public static float? CarriedOver;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Current = null; Hauling = false; CarriedOver = null; }

    SpriteRenderer view, bow;
    float length;
    readonly List<Fall> falls = new List<Fall>();
    readonly List<Litter> litter = new List<Litter>();
    readonly List<Sprite> rubbish = new List<Sprite>(), afloat = new List<Sprite>();
    readonly List<Object> made = new List<Object>();
    float surfaceY, sternX, age, bobPhase, litterIn = 0.4f;
    ShipAmbience noise;
    int thrown;

    // Where its stern is, and how far it runs on from there (world units).
    public float Stern => sternX;
    public float Length => length;
    // Lies somewhere else along the sea (only ever done while it is out of view).
    public void MoveTo(float stern)
    {
        sternX = stern;
        transform.position = new Vector3(sternX, surfaceY, 0f);
    }

    // 1 = as usual; more = its engines are made louder (when people have to shout over it).
    public float Loud { set { if (noise != null) noise.gain = value; } }

    // Whose ears its engines are heard through (set by whoever made it).
    [System.NonSerialized] public System.Func<Transform> listener;

    // stern: where the picture's left edge meets the sea.
    // settled: it is there already, rather than looming in.
    public static FishingShip Create(Vector2 stern, bool settled = false)
    {
        Texture2D art = Resources.Load<Texture2D>("Boats/hull");
        if (art == null) return null;
        FishingShip s = new GameObject("Fishing Ship").AddComponent<FishingShip>();
        s.Build(stern, art);
        if (settled) { s.age = 2f; s.Fade(1f); }
        Current = s;
        return s;
    }

    void Build(Vector2 stern, Texture2D art)
    {
        surfaceY = stern.y;
        sternX = stern.x;
        transform.position = stern;
        art.filterMode = FilterMode.Point;
        Sprite hull = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0f, DraftPixels / art.height), Ppu, 0, SpriteMeshType.FullRect);
        made.Add(hull);
        // Behind the fish (order 0) and the net (20): the catch is hauled up alongside, never behind the hull.
        view = Renderer("Hull", transform, -2);
        view.sprite = hull;
        length = art.width / Ppu;
        Texture2D front = Resources.Load<Texture2D>("Boats/bow");
        if (front != null)
        {
            front.filterMode = FilterMode.Point;
            Sprite s = Sprite.Create(front, new Rect(0, 0, front.width, front.height), new Vector2(0f, DraftPixels / front.height), Ppu, 0, SpriteMeshType.FullRect);
            made.Add(s);
            bow = Renderer("Bow", transform, -2);
            bow.transform.localPosition = new Vector3(length, 0f, 0f);
            bow.sprite = s;
            length += front.width / Ppu;
        }
        for (int i = 0; i < Outfalls.Length; i++) falls.Add(MakeFall(i));
        for (int i = 0; i < 4; i++)
        {
            AddRubbish("Oceanus/trash_" + i, 0.75f);
            AddRubbish("Oceanus/bag_" + i, 0.6f);
        }
        bobPhase = Random.value * 6.28f;
        noise = ShipAmbience.Create(transform, () => listener != null ? listener() : null);
        Fade(0f);
    }

    SpriteRenderer Renderer(string name, Transform parent, int order)
    {
        SpriteRenderer r = LitSprites.Apply(new GameObject(name).AddComponent<SpriteRenderer>());
        r.transform.SetParent(parent, false);
        r.sortingLayerName = "Default";
        r.sortingOrder = order;
        return r;
    }

    void AddRubbish(string path, float tall)
    {
        Texture2D t = Resources.Load<Texture2D>(path);
        if (t == null) return;
        float ppu = t.height / tall;
        Sprite whole = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu);
        int cut = t.height / 3;                                    // afloat, its foot is under water
        Sprite top = Sprite.Create(t, new Rect(0, cut, t.width, t.height - cut), new Vector2(0.5f, 0f), ppu);
        rubbish.Add(whole);
        afloat.Add(top);
        made.Add(whole);
        made.Add(top);
    }

    // One outfall's falling water: a looping strip of frames, streaks running down it.
    Fall MakeFall(int index)
    {
        Vector3 o = Outfalls[index];
        float seconds = Mathf.Sqrt(2f * o.y / Gravity);            // in sixteenths of a second
        float wide = o.z * (index == 0 ? 1.25f : 1.05f);
        int w = Mathf.CeilToInt(Throw * seconds + wide * 2f + 10f), h = Mathf.CeilToInt(o.y + wide + 6f);
        int mouthX = w - Mathf.CeilToInt(wide) - 3, mouthY = h - Mathf.CeilToInt(wide) - 2;
        var spray = new Color32(230, 247, 255, 242);
        var water = new Color32(170, 214, 236, 242);
        var shade = new Color32(112, 168, 206, 180);
        var frames = new Sprite[StreamFrames];
        for (int f = 0; f < StreamFrames; f++)
        {
            float phase = f / (float)StreamFrames * Mathf.PI * 2f;
            var px = new Color32[w * h];
            for (float u = 0f; u <= seconds + 0.5f; u += 0.2f)
            {
                float k = u / seconds;
                float cx = mouthX - Throw * u, cy = mouthY - 0.5f * Gravity * u * u;
                float half = wide * (1f - 0.35f * k) + 2.4f * k * k;
                for (int j = -Mathf.CeilToInt(half); j <= half; j++)
                {
                    if (Mathf.Abs(j) > half) continue;
                    int x = Mathf.RoundToInt(cx + j), y = Mathf.RoundToInt(cy);
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    float q = Mathf.Sin(u * 2.2f - phase * 2f + j * 1.9f + index) + Mathf.Sin(u * 0.9f - phase + j * 0.7f);
                    px[y * w + x] = q > 0.7f ? spray : q > -0.5f ? water : shade;
                }
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply();
            frames[f] = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2((mouthX + 0.5f) / w, (mouthY + 0.5f) / h), Ppu, 0, SpriteMeshType.FullRect);
            made.Add(t);
            made.Add(frames[f]);
        }
        Fall fall = new Fall { frames = frames, mouth = new Vector2(o.x / Ppu, o.y / Ppu), landing = Throw * seconds / Ppu };
        fall.view = Renderer("Outfall", transform, -1);
        fall.view.transform.localPosition = fall.mouth;
        fall.view.sprite = frames[0];
        return fall;
    }

    void Fade(float alpha)
    {
        var c = new Color(1f, 1f, 1f, alpha);
        view.color = c;
        if (bow != null) bow.color = c;
        foreach (Fall f in falls) f.view.color = c;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        Fade(Mathf.Clamp01(age / 1.2f));                          // it looms in rather than popping up
        // Something this heavy hardly stirs.
        transform.position = new Vector3(sternX, surfaceY + Mathf.Sin(Time.time * 0.8f + bobPhase) * 0.025f, 0f);
        if (noise != null) noise.level = Loudness();
        Pour(dt);
        if (Seen(sternX + 8f, 12f)) ThrowLitter(dt);
        Drift(dt);
    }

    // Loudest alongside, fading with the way along the sea to it, and fainter the deeper the listener is.
    float Loudness()
    {
        Transform ears = listener != null ? listener() : null;
        if (ears == null) return 0f;
        float x = ears.position.x;
        float along = Mathf.Max(0f, Mathf.Max(sternX - x, x - (sternX + length)));
        float deep = Mathf.InverseLerp(1f, 15f, surfaceY - ears.position.y);
        return (1f - Mathf.Clamp01(along / 18f)) * Mathf.Lerp(1f, 0.35f, deep);
    }

    // Is this stretch of the sea anywhere near the view?
    static bool Seen(float x, float reach)
    {
        Camera cam = Camera.main;
        return cam != null && Mathf.Abs(x - cam.transform.position.x) < cam.orthographicSize * cam.aspect + reach;
    }

    void Pour(float dt)
    {
        WaterSurface water = WaterSurface.Active;
        for (int i = 0; i < falls.Count; i++)
        {
            Fall f = falls[i];
            f.view.sprite = f.frames[(int)(Time.time * 16f + i * 5) % StreamFrames];
            f.splash -= dt;
            f.plunge -= dt;
            float x = transform.position.x + f.mouth.x - f.landing;
            if (water == null || f.splash > 0f || !Seen(x, 3f)) continue;
            f.splash = 0.22f;
            x += Random.Range(-0.12f, 0.12f);
            bool deep = f.plunge <= 0f;                           // now and then hard enough to drag air under
            if (deep) f.plunge = 0.7f;
            WaterSurface.RaiseCrossed(new Vector2(x, water.restY), new Vector2(-0.5f, deep ? -1.9f : -1.1f), 0.12f, true, false);
            water.Splash(x, -0.22f, 0.2f);
        }
    }

    void ThrowLitter(float dt)
    {
        litterIn -= dt;
        if (litterIn > 0f || rubbish.Count == 0 || falls.Count == 0) return;
        litterIn = Random.Range(0.6f, 1.2f);
        Fall from = falls[thrown++ % 3 == 2 && falls.Count > 1 ? 1 : 0];
        int which = Random.Range(0, rubbish.Count);
        SpriteRenderer r = Renderer("Litter", null, 5);
        r.sprite = rubbish[which];
        r.transform.position = transform.position + (Vector3)from.mouth;
        litter.Add(new Litter
        {
            view = r, floating = afloat[which], phase = Random.value * 6.28f,
            velocity = new Vector2(-Throw * 16f / Ppu + Random.Range(-0.2f, 0.1f), 0f),
            spin = Random.Range(60f, 220f) * (Random.value < 0.5f ? -1f : 1f),
        });
    }

    // Down with the water, then bobbing off astern until it fades.
    void Drift(float dt)
    {
        WaterSurface water = WaterSurface.Active;
        float fallGravity = Gravity * 256f / Ppu;
        for (int i = litter.Count - 1; i >= 0; i--)
        {
            Litter l = litter[i];
            Vector3 p = l.view.transform.position;
            float sea = water != null ? water.HeightAt(p.x) : surfaceY;
            if (l.afloat < 0f)
            {
                l.velocity.y -= fallGravity * dt;
                p += (Vector3)(l.velocity * dt);
                l.view.transform.Rotate(0f, 0f, l.spin * dt);
                if (p.y <= sea)
                {
                    l.afloat = 0f;
                    l.view.sprite = l.floating;
                    if (water != null) water.Splash(p.x, -0.7f, 0.25f);
                    WaterSurface.RaiseCrossed(new Vector2(p.x, sea), new Vector2(0f, -1.5f), 0.15f, true, false);
                }
            }
            else
            {
                l.afloat += dt;
                p.x += Mathf.Lerp(-0.9f, -0.25f, l.afloat / 2f) * dt;
                p.y = sea - 0.05f + Mathf.Sin(Time.time * 2.4f + l.phase) * 0.035f;
                l.view.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.3f + l.phase) * 14f);
                l.view.color = new Color(1f, 1f, 1f, Mathf.Clamp01((6.5f - l.afloat) / 2f));
                if (l.afloat > 6.5f)
                {
                    Destroy(l.view.gameObject);
                    litter.RemoveAt(i);
                    continue;
                }
            }
            l.view.transform.position = p;
        }
    }

    void OnDestroy()
    {
        if (Current == this) { Current = null; Hauling = false; }
        foreach (Litter l in litter)
            if (l.view != null) Destroy(l.view.gameObject);
        foreach (Object o in made)
            if (o != null) Destroy(o);
    }
}
