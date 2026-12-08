using System.Collections.Generic;
using UnityEngine;

// What lies on the bird stage's perspective sea besides oil: sun glints on the water, litter bobbing
// (more of it the dirtier the sea gets) and fishing boats working far out near the horizon: skiffs at first, bigger
// and bigger ships as the flight goes on, heard faintly (engines, and now and then a horn).
// Each thing has a place on the sea (along, distance); it is drawn where perspective puts it, so it
// grows, slides faster and sits lower the nearer it is, and moves as the camera rises and dips.
public class SeaSurfaceLife : MonoBehaviour
{
    [Header("Amounts")]
    public int glints = 46;
    public int litter = 14;
    public int boats = 2;

    class Thing
    {
        public SpriteRenderer sr;
        public float along, far, size, phase, drift;
        public int kind;                       // 0 glint, 1 litter, 2 boat
        public int boat;                       // which size (BoatArt)
    }

    readonly List<Thing> things = new List<Thing>();
    readonly List<Sprite> rubbish = new List<Sprite>();
    Camera cam;
    OilSurface oil;
    float surfaceY;
    Sprite glint;
    System.Func<float> progress;
    System.Func<bool> quiet;
    System.Func<Transform> listener;
    ShipAmbience noise;
    [System.NonSerialized] public float fade = 1f;      // all of it melting into the dusk at the stage's ending
    float hornIn = 9f;

    // A boat of each size: how long on the near sea, how far off it works, how fast it steams.
    static readonly float[] BoatLength = { 4.6f, 8.5f, 16f, 29f };
    static readonly Vector2[] BoatFar = { new Vector2(3.6f, 5.4f), new Vector2(4.4f, 6.4f), new Vector2(5.4f, 7.4f), new Vector2(6.2f, 7.8f) };
    static readonly float[] BoatSpeed = { 1f, 0.8f, 0.6f, 0.4f };

    // howFar: 0..1 through the flight. ears: the bird. hush: when the ships should fall silent.
    public void Build(Camera camera, float waterY, float horizon, OilSurface surface,
                      System.Func<float> howFar = null, System.Func<Transform> ears = null, System.Func<bool> hush = null)
    {
        progress = howFar;
        listener = ears;
        quiet = hush;
        cam = camera;
        oil = surface;
        surfaceY = waterY;
        glint = MakeGlint();
        for (int i = 0; i < 4; i++)
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/trash_" + i);
            if (t == null) continue;
            // Floating: the bottom third is under water.
            int cut = t.height / 3;
            rubbish.Add(Sprite.Create(t, new Rect(0, cut, t.width, t.height - cut), new Vector2(0.5f, 0f), t.height));
        }
        for (int i = 0; i < glints; i++) Add(0, i);
        for (int i = 0; i < litter && rubbish.Count > 0; i++) Add(1, i);
        for (int i = 0; i < boats; i++) Add(2, i);
        noise = ShipAmbience.Create(transform, listener);
    }

    void Add(int kind, int index)
    {
        SpriteRenderer sr = new GameObject(kind == 0 ? "Glint" : kind == 1 ? "Floating Litter" : "Fishing Boat").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.sortingLayerName = "bg";
        Thing t = new Thing { sr = sr, kind = kind, phase = Random.value * 6.28f };
        things.Add(t);
        Place(t, true);
        // Boats come over the edge in their own time (the opening view, carried over from the Reef, is clear sea).
        if (kind == 2) t.along += index * cam.orthographicSize * cam.aspect * t.far * 1.15f;
    }

    // Bigger as the flight goes on, with a smaller one among them; never two of the giants at once.
    int NextBoat()
    {
        float done = progress != null ? Mathf.Clamp01(progress()) : 0f;
        int size = Mathf.Clamp(Mathf.FloorToInt(done * 3.6f + Random.Range(0f, 0.5f)), 0, BoatArt.Super);
        if (size > 0 && Random.value < 0.25f) size--;
        if (size == BoatArt.Super && things.Exists(o => o.kind == 2 && o.boat == BoatArt.Super)) size--;
        return size;
    }

    // Puts a thing somewhere on the sea: anywhere in view at the start, afterwards just past the right edge.
    void Place(Thing t, bool anywhere)
    {
        float halfW = cam.orthographicSize * cam.aspect, camX = cam.transform.position.x;
        if (t.kind == 2)
        {
            t.boat = 0;
            t.boat = NextBoat();
            t.far = Random.Range(BoatFar[t.boat].x, BoatFar[t.boat].y);
            t.size = BoatLength[t.boat] * Random.Range(0.9f, 1.1f);
            t.drift = BoatSpeed[t.boat] * Random.Range(0.8f, 1.2f);
            // Just past the right edge, all of it.
            // (Some empty sea between them, but one is usually in sight.)
            t.along = camX + (halfW + 0.3f) * t.far + t.size * 0.5f + (anywhere ? halfW * t.far * 0.08f : Random.Range(halfW * 0.15f, halfW) * t.far);
            float shownLength = Mathf.Max(0.2f, t.size / t.far);
            float soft = t.far > 5.5f ? Mathf.Lerp(0.008f, 0.016f, Mathf.InverseLerp(5.5f, 7.8f, t.far)) : 0f;   // only the far ones, a little
            t.sr.sprite = BoatArt.Get(t.boat, soft * BoatArt.Width(t.boat) / shownLength);
            t.sr.flipX = false;
            return;
        }
        t.far = Mathf.Pow(7f, Random.value) * (t.kind == 1 ? 1.15f : 1.05f);
        float reach = halfW * t.far + 2f;
        t.along = anywhere ? camX + Random.Range(-reach, reach) : camX + reach + Random.Range(0f, halfW * 1.5f);
        t.drift = Random.Range(-0.1f, 0.1f);
        t.sr.sprite = t.kind == 0 ? glint : rubbish[Random.Range(0, rubbish.Count)];
        t.size = t.kind == 0 ? Random.Range(0.5f, 1.1f) : Random.Range(0.45f, 0.7f);
        t.sr.flipX = Random.value < 0.5f;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 eye = cam.transform.position;
        float halfW = cam.orthographicSize * cam.aspect, now = Time.time;
        float dirt = oil != null ? oil.coverage : 0f;
        for (int i = 0; i < things.Count; i++)
        {
            Thing t = things[i];
            t.along += t.drift * Time.deltaTime;
            float x = eye.x + (t.along - eye.x) / t.far;
            float past = t.kind == 2 ? t.size * 0.5f / t.far + 0.3f : 1.5f;
            if (x < eye.x - halfW - past) { Place(t, false); x = eye.x + (t.along - eye.x) / t.far; }
            float y = eye.y + (surfaceY - eye.y) / t.far;
            t.sr.sortingOrder = t.far > 3f ? -35 : t.far > 1.6f ? -33 : -31;
            Color c = Color.white;
            float scale = t.size / t.far;
            if (t.kind == 0)
            {
                // A flash that comes and goes; oil swallows the light.
                float flash = Mathf.Max(0f, Mathf.Sin(now * 2.1f + t.phase * 3f));
                c = new Color(0.92f, 0.98f, 1f, flash * flash * 0.75f * (1f - dirt));
                t.sr.transform.localScale = new Vector3(scale * (0.6f + 0.6f * flash), scale, 1f);
                y += 0.02f;
            }
            else if (t.kind == 1)
            {
                bool there = i % litter / (float)litter < 0.25f + dirt * 0.85f;       // dirtier sea, more litter
                float haze = Mathf.InverseLerp(1f, 7f, t.far);
                c = Color.Lerp(Color.white, new Color(0.6f, 0.75f, 0.92f), haze);
                c.a = there ? 1f - haze * 0.35f : 0f;
                y += Mathf.Sin(now * 2.4f + t.phase) * 0.035f / t.far;
                t.sr.transform.localScale = new Vector3(scale, scale, 1f);
                t.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.3f + t.phase) * 14f);
            }
            else
            {
                c = Color.white;                       // (the haze of distance is in the picture)
                t.sr.sortingOrder = -35;
                y += Mathf.Sin(now * 1.1f + t.phase) * 0.008f - 0.02f;
                t.sr.transform.localScale = new Vector3(scale, scale, 1f);
                t.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.8f + t.phase) * 1.6f);
            }
            c.a *= fade;
            t.sr.color = c;
            // (Farther boats a touch deeper, so the nearer one is drawn over them.)
            t.sr.transform.position = new Vector3(x, y, t.kind == 2 ? t.far * 0.01f : 0f);
        }
        Sounds(Time.deltaTime);
    }

    void Sounds(float dt)
    {
        bool hush = quiet != null && quiet();
        float done = progress != null ? Mathf.Clamp01(progress()) : 0f;
        if (noise != null) noise.level = hush ? 0f : 0.1f + 0.22f * done;
        if (hush) return;
        hornIn -= dt;
        if (hornIn > 0f) return;
        hornIn = Random.Range(22f, 38f);
        ShipHorn.Blow(listener, 0.5f, 0.2f, true);                 // from a long way off
    }

    static Sprite MakeGlint()
    {
        Texture2D t = Canvas(9, 2);
        for (int x = 0; x < 9; x++) t.SetPixel(x, 0, Color.white);
        for (int x = 3; x < 6; x++) t.SetPixel(x, 1, Color.white);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 9, 2), new Vector2(0.5f, 0.5f), 24f);
    }

    static Texture2D Canvas(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(new Color32[w * h]);
        return t;
    }
}
