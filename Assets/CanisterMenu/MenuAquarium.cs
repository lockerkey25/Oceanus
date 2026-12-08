using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The canister menu's aquarium: the game's own NPC fish (npcfish1-4) swimming past at different
// depths and the game's trash (trash1-4) slowly sinking and turning. Depth comes from size, speed and
// fog: far things are small, slow and take on the water's colour; a few near ones pass in front of
// the can. The fish are shaded as round bodies lit from the surface (Shaders/MenuFish with a normal map made
// here from each picture's shape; the menu has no 2D light that would read one). Trash uses the lit sprite
// material. Built in code, follows the camera, nothing saved.
// CanisterMenu adds it (and hands it the sprites); untick CanisterMenu's Aquarium to remove it.
[DefaultExecutionOrder(1000)]
public class MenuAquarium : MonoBehaviour
{
    public Sprite[] fishSprites;
    public Sprite[] trashSprites;
    [Tooltip("The fish sprites face left (true for npcfish1-4).")]
    public bool fishFaceLeft = true;
    public int fishCount = 11;
    public int trashCount = 9;
    [Tooltip("How many of the fish swim in front of the can.")]
    public int nearFish = 2;
    [Tooltip("Extra small reef fish (SmallFish.cs, 2-frame swims) on top of Fish Count, one of each kind first.")]
    public int smallFishCount = 6;
    public Color fogColor = new Color(0.04f, 0.33f, 0.50f);
    public float mouseParallax = 0.35f;
    public string sortingLayer = "Default";
    [Tooltip("Far things draw from here up; the can is usually at 40.")]
    public int backOrder = 15;
    public int frontOrder = 46;

    class Swimmer
    {
        public SpriteRenderer r; public float k, speed, y, phase, x; public int dir;
        public Sprite[] frames; public Material mat; public int frame; public bool faceLeft = true;   // small fish: tail wag
        public bool trash; public float spin, sink, angle;
    }
    readonly List<Swimmer> all = new List<Swimmer>();
    readonly Dictionary<Texture, Texture2D> normals = new Dictionary<Texture, Texture2D>();
    readonly List<Material> materials = new List<Material>();
    Shader fishShader;
    const float ArtPixel = 20f;        // texture pixels to one pixel of the drawn fish (the art is drawn enlarged)
    Camera cam;
    Transform root;
    Vector2 mouse;

    void OnEnable()
    {
        cam = Camera.main;
        if (cam == null) { enabled = false; return; }
        CanisterMenu can = GetComponent<CanisterMenu>();
        if (can != null)
        {
            if (can.aquariumFish != null && can.aquariumFish.Length > 0) fishSprites = can.aquariumFish;
            if (can.aquariumTrash != null && can.aquariumTrash.Length > 0) trashSprites = can.aquariumTrash;
            backOrder = can.sortingOrder - 25; frontOrder = can.sortingOrder + 6;
            fogColor = Color.Lerp(fogColor, new Color(0.28f, 0.72f, 0.90f), can.backgroundLighten);   // fog matches the water
            if (can.Palette != null) fogColor = can.Palette.fishFog;
        }
        fishShader = Resources.Load<Shader>("Shaders/MenuFish");
        root = new GameObject("Menu Aquarium").transform;   // not a child: CanisterMenu clears its own children
        System.Random rng = new System.Random(7);
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;

        if (fishSprites != null && fishSprites.Length > 0)
            for (int i = 0; i < fishCount; i++)
            {
                bool near = i < nearFish;
                float k = near ? Lerp(0.85f, 1f, rng) : Mathf.Pow((float)rng.NextDouble(), 1.4f) * 0.75f;   // 0 far .. 1 near
                Swimmer s = Make(fishSprites[rng.Next(fishSprites.Length)], k, Mathf.Lerp(0.45f, 1.25f, k), near, i);
                Shade(s.r);
                s.dir = rng.Next(2) == 0 ? -1 : 1;
                s.speed = Lerp(0.25f, 0.55f, rng) * Mathf.Lerp(0.45f, 1.2f, k);
                s.y = Lerp(-0.38f, 0.30f, rng) * h;
                s.x = Lerp(-0.6f, 0.6f, rng) * w;
                s.phase = (float)rng.NextDouble() * 6.28f;
                all.Add(s);
            }
        // The small reef fish: drawn facing right, 2-frame tail wag at the in-game 2.5 fps.
        var kinds = new List<Sprite[]>();
        var kindScale = new List<float>();
        foreach (string kind in SmallFish.Kinds) { Sprite[] f = SmallFish.Frames(kind); if (f.Length > 0) { kinds.Add(f); kindScale.Add(SmallFish.Scale(kind)); } }
        if (kinds.Count > 0)
            for (int i = 0; i < smallFishCount; i++)
            {
                int ki = i < kinds.Count ? i : rng.Next(kinds.Count);
                Sprite[] frames = kinds[ki];
                float rel = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(17f, 41f, frames[0].texture.width)) * kindScale[ki];   // their sizes relative to each other
                float k = Mathf.Pow((float)rng.NextDouble(), 1.2f) * 0.8f;
                Swimmer s = Make(frames[0], k, Mathf.Lerp(0.3f, 0.75f, k) * rel, false, fishCount + i);
                s.frames = frames; s.faceLeft = false;
                int had = materials.Count;
                Shade(s.r);
                s.mat = materials.Count > had ? materials[materials.Count - 1] : null;
                foreach (Sprite f in frames) if (f != null && !normals.ContainsKey(f.texture)) normals[f.texture] = BodyNormals(f.texture);
                s.dir = rng.Next(2) == 0 ? -1 : 1;
                s.speed = Lerp(0.3f, 0.65f, rng) * Mathf.Lerp(0.45f, 1.2f, k);
                s.y = Lerp(-0.38f, 0.30f, rng) * h;
                s.x = Lerp(-0.6f, 0.6f, rng) * w;
                s.phase = (float)rng.NextDouble() * 6.28f;
                all.Add(s);
            }
        if (trashSprites != null && trashSprites.Length > 0)
            for (int i = 0; i < trashCount; i++)
            {
                float k = Mathf.Pow((float)rng.NextDouble(), 1.2f) * 0.85f;
                Swimmer s = Make(trashSprites[rng.Next(trashSprites.Length)], k, Mathf.Lerp(0.22f, 0.5f, k), false, i);
                s.trash = true;
                s.x = Lerp(-0.55f, 0.55f, rng) * w;
                s.y = Lerp(-0.5f, 0.5f, rng) * h;
                s.sink = Lerp(0.04f, 0.12f, rng) * Mathf.Lerp(0.5f, 1f, k);
                s.spin = Lerp(-14f, 14f, rng);
                s.angle = (float)rng.NextDouble() * 360f;
                s.phase = (float)rng.NextDouble() * 6.28f;
                all.Add(s);
            }
    }

    static float Lerp(float a, float b, System.Random r) => Mathf.Lerp(a, b, (float)r.NextDouble());

    Swimmer Make(Sprite sp, float k, float width, bool near, int i)
    {
        GameObject g = new GameObject(sp.name);
        g.transform.SetParent(root, false);
        SpriteRenderer r = LitSprites.Apply(g.AddComponent<SpriteRenderer>());   // lit: 2D lights + normal maps apply
        r.sprite = sp;
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = near ? frontOrder + (i % 3) : backOrder + Mathf.RoundToInt(k * 20f);   // nearer draws on top
        float sw = Mathf.Max(0.01f, sp.bounds.size.x);
        g.transform.localScale = Vector3.one * (width / sw);
        // Fog: far things fade into the water colour.
        Color c = Color.Lerp(fogColor, Color.white, Mathf.Lerp(0.25f, 1f, k));
        r.color = c;
        return new Swimmer { r = r, k = k };
    }

    // The fog tint moves from the renderer into the fish's own material, along with its normal map.
    void Shade(SpriteRenderer r)
    {
        if (fishShader == null || r.sprite == null) return;
        Texture art = r.sprite.texture;
        if (!normals.TryGetValue(art, out Texture2D normal)) normals[art] = normal = BodyNormals(art);
        Material m = new Material(fishShader) { name = "Menu Fish" };
        m.SetTexture("_BodyNormal", normal);
        m.SetColor("_Tint", r.color);
        m.SetColor("_Water", fogColor);
        float px = art.width >= 200 ? ArtPixel : 1f;   // the small reef fish are drawn at 1 texture pixel per pixel
        m.SetVector("_Art", new Vector4(Mathf.Round(art.width / px), Mathf.Round(art.height / px), 0f, 0f));
        r.color = Color.white;
        r.sharedMaterial = m;
        materials.Add(m);
    }

    // A rounded body from the picture's shape: the further a pixel is from the edge the higher it stands, like the
    // cross-section of a fish, so thin fins and tail stay flat. Worked out at a quarter of the art's size.
    static Texture2D BodyNormals(Texture art)
    {
        // Small pixel art (the small reef fish) is worked out at 4x its size instead, for the same smoothness.
        bool tiny = art.width < 200;
        int w = Mathf.Max(8, tiny ? art.width * 4 : art.width / 4), h = Mathf.Max(8, tiny ? art.height * 4 : art.height / 4);
        RenderTexture small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        RenderTexture before = RenderTexture.active;
        Graphics.Blit(art, small);
        RenderTexture.active = small;
        Texture2D read = new Texture2D(w, h, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(small);
        Color32[] c = read.GetPixels32();
        Destroy(read);

        // distance to the nearest see-through pixel (two sweeps)
        float[] d = new float[w * h];
        for (int i = 0; i < d.Length; i++) d[i] = c[i].a > 100 ? 10000f : 0f;
        float At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : d[y * w + x];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                d[y * w + x] = Mathf.Min(d[y * w + x], At(x - 1, y) + 1f, At(x, y - 1) + 1f, At(x - 1, y - 1) + 1.414f, At(x + 1, y - 1) + 1.414f);
        for (int y = h - 1; y >= 0; y--)
            for (int x = w - 1; x >= 0; x--)
                d[y * w + x] = Mathf.Min(d[y * w + x], At(x + 1, y) + 1f, At(x, y + 1) + 1f, At(x + 1, y + 1) + 1.414f, At(x - 1, y + 1) + 1.414f);

        float thick = 1f;
        foreach (float v in d) if (v < 10000f) thick = Mathf.Max(thick, v);
        float[] height = new float[w * h];
        for (int i = 0; i < height.Length; i++)
        {
            float k = Mathf.Clamp01(d[i] / thick);
            height[i] = Mathf.Sqrt(k * (2f - k)) * thick;
        }
        height = Smooth(Smooth(height, w, h, 4), w, h, 3);

        Color32[] px = new Color32[w * h];
        float H(int x, int y) => height[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector3 n = new Vector3((H(x - 1, y) - H(x + 1, y)) * 0.65f, (H(x, y - 1) - H(x, y + 1)) * 0.65f, 1f).normalized;
                px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        Texture2D result = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = art.name + " body normals" };
        result.SetPixels32(px);
        result.Apply();
        return result;
    }

    static float[] Smooth(float[] a, int w, int h, int r)
    {
        float[] t = new float[a.Length], o = new float[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += a[y * w + Mathf.Clamp(x + k, 0, w - 1)];
                t[y * w + x] = s / (2 * r + 1);
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += t[Mathf.Clamp(y + k, 0, h - 1) * w + x];
                o[y * w + x] = s / (2 * r + 1);
            }
        return o;
    }

    void OnDisable()
    {
        if (root != null) Destroy(root.gameObject);
        all.Clear();
        foreach (Material m in materials) Destroy(m);
        materials.Clear();
        foreach (Texture2D t in normals.Values) Destroy(t);
        normals.Clear();
    }

    void LateUpdate()
    {
        if (root == null || cam == null) return;
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        Vector3 c = cam.transform.position;
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;
        root.position = new Vector3(c.x, c.y, 0f);

        Mouse m = Mouse.current;
        if (m != null && mouseParallax > 0f)
        {
            Vector2 p = m.position.ReadValue();
            Vector2 t = new Vector2(Mathf.Clamp01(p.x / Mathf.Max(1, Screen.width)) - 0.5f, Mathf.Clamp01(p.y / Mathf.Max(1, Screen.height)) - 0.5f);
            mouse = Vector2.Lerp(mouse, t, 1f - Mathf.Exp(-3f * dt));
        }

        float edgeX = w * 0.5f + 1.2f, edgeY = h * 0.5f + 0.8f;
        foreach (Swimmer s in all)
        {
            Vector2 par = -mouse * mouseParallax * Mathf.Lerp(0.2f, 1.2f, s.k);
            if (s.trash)
            {
                s.y -= s.sink * dt;
                s.angle += s.spin * dt;
                if (s.y < -edgeY) { s.y = edgeY; s.x = Random.Range(-0.5f, 0.5f) * w; }
                float sway = Mathf.Sin(now * 0.5f + s.phase) * 0.25f;
                s.r.transform.localPosition = new Vector3(s.x + sway + par.x, s.y + par.y, 0f);
                s.r.transform.localRotation = Quaternion.Euler(0f, 0f, s.angle);
            }
            else
            {
                // swim with a gentle speed pulse, bob, and come back round from the other side
                float pulse = 0.75f + 0.25f * Mathf.Sin(now * 1.3f + s.phase);
                s.x += s.dir * s.speed * pulse * dt;
                if (s.x > edgeX) { s.x = -edgeX; s.y = Random.Range(-0.38f, 0.30f) * h; }
                if (s.x < -edgeX) { s.x = edgeX; s.y = Random.Range(-0.38f, 0.30f) * h; }
                float bob = Mathf.Sin(now * 0.8f + s.phase) * 0.06f;
                s.r.transform.localPosition = new Vector3(s.x + par.x, s.y + bob + par.y, 0f);
                // mirrored by scale (not flipX), so the shading knows which way the fish faces
                Vector3 size = s.r.transform.localScale;
                bool left = s.frames != null ? s.faceLeft : fishFaceLeft;
                size.x = Mathf.Abs(size.x) * ((left ? s.dir > 0 : s.dir < 0) ? -1f : 1f);
                s.r.transform.localScale = size;
                s.r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.8f + s.phase + 1.2f) * 4f * s.dir);
                if (s.frames != null && s.frames.Length > 1)   // tail wag
                {
                    int n = Mathf.FloorToInt((now + s.phase) * 2.5f) % s.frames.Length;
                    if (n != s.frame && s.frames[n] != null)
                    {
                        s.frame = n;
                        s.r.sprite = s.frames[n];
                        if (s.mat != null && normals.TryGetValue(s.frames[n].texture, out Texture2D nm)) s.mat.SetTexture("_BodyNormal", nm);
                    }
                }
            }
        }
    }
}
