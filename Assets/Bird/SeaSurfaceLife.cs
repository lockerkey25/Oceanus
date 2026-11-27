using System.Collections.Generic;
using UnityEngine;

// What lies on the bird stage's perspective sea besides oil: sun glints on the water, litter bobbing
// (more of it the dirtier the sea gets) and fishing boats working far out near the horizon.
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
    }

    readonly List<Thing> things = new List<Thing>();
    readonly List<Sprite> rubbish = new List<Sprite>();
    Camera cam;
    OilSurface oil;
    float surfaceY;
    Sprite glint, boat;

    public void Build(Camera camera, float waterY, float horizon, OilSurface surface)
    {
        cam = camera;
        oil = surface;
        surfaceY = waterY;
        glint = MakeGlint();
        boat = MakeBoat();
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
    }

    void Add(int kind, int index)
    {
        SpriteRenderer sr = new GameObject(kind == 0 ? "Glint" : kind == 1 ? "Floating Litter" : "Fishing Boat").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.sortingLayerName = "bg";
        Thing t = new Thing { sr = sr, kind = kind, phase = Random.value * 6.28f };
        things.Add(t);
        Place(t, true);
        if (kind == 2) { t.far = 5.6f + index * 1.6f; t.along = cam.transform.position.x + (index - 0.3f) * 40f; }
    }

    // Puts a thing somewhere on the sea: anywhere in view at the start, afterwards just past the right edge.
    void Place(Thing t, bool anywhere)
    {
        float halfW = cam.orthographicSize * cam.aspect, camX = cam.transform.position.x;
        t.far = t.kind == 2 ? Random.Range(5.5f, 8f) : Mathf.Pow(7f, Random.value) * (t.kind == 1 ? 1.15f : 1.05f);
        float reach = halfW * t.far + 2f;
        t.along = anywhere ? camX + Random.Range(-reach, reach) : camX + reach + Random.Range(0f, halfW * (t.kind == 2 ? 14f : 1.5f));
        t.drift = t.kind == 2 ? Random.Range(1.2f, 2.8f) : Random.Range(-0.1f, 0.1f);
        if (t.kind == 0) t.sr.sprite = glint;
        else if (t.kind == 1) t.sr.sprite = rubbish[Random.Range(0, rubbish.Count)];
        else t.sr.sprite = boat;
        t.size = t.kind == 0 ? Random.Range(0.5f, 1.1f) : t.kind == 1 ? Random.Range(0.45f, 0.7f) : Random.Range(3.6f, 4.8f);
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
            if (x < eye.x - halfW - 1.5f) { Place(t, false); x = eye.x + (t.along - eye.x) / t.far; }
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
                c = new Color(0.8f, 0.88f, 1f, 0.92f);
                t.sr.flipX = false;
                y += Mathf.Sin(now * 1.1f + t.phase) * 0.008f - 0.02f;
                t.sr.transform.localScale = new Vector3(scale, scale, 1f);
                t.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.8f + t.phase) * 1.6f);
            }
            t.sr.color = c;
            t.sr.transform.position = new Vector3(x, y, 0f);
        }
    }

    static Sprite MakeGlint()
    {
        Texture2D t = Canvas(9, 2);
        for (int x = 0; x < 9; x++) t.SetPixel(x, 0, Color.white);
        for (int x = 3; x < 6; x++) t.SetPixel(x, 1, Color.white);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 9, 2), new Vector2(0.5f, 0.5f), 24f);
    }

    // A small trawler, side on: hull, cabin, mast and the net boom trailing astern.
    static Sprite MakeBoat()
    {
        string[] art =
        {
            "..........................#.....................",
            "..........................#.....................",
            ".#........................##....................",
            "..#.......................#.#...................",
            "...#......................#..#..................",
            "....#...............######....#.................",
            ".....#..............#ww#w#.....#................",
            "......#.............#ww#w#......#...............",
            ".......#............######.......#..............",
            "........#.....########################..........",
            "...##########rrrrrrrrrrrrrrrrrrrrrrrr########...",
            "...#rrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrrr#...",
            "....#hhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhh#....",
            ".....#hhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhhh#.....",
            "......##################################.......",
        };
        int w = art[0].Length, h = art.Length;
        Texture2D t = Canvas(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char k = x < art[y].Length ? art[y][x] : '.';
                Color c = k == '#' ? UIKit.Ink : k == 'r' ? new Color(0.62f, 0.3f, 0.42f) :
                          k == 'h' ? new Color(0.2f, 0.24f, 0.55f) : k == 'w' ? new Color(0.78f, 0.9f, 1f) : Color.clear;
                t.SetPixel(x, h - 1 - y, c);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.05f), 48f);
    }

    static Texture2D Canvas(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(new Color32[w * h]);
        return t;
    }
}
