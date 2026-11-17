using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The canister menu's aquarium: the game's own NPC fish (npcfish1-4) swimming past at different
// depths and the game's trash (trash1-4) slowly sinking and turning. Depth comes from size, speed and
// fog: far things are small, slow and take on the water's colour; a few near ones pass in front of
// the can. Everything uses the lit sprite material, so the 2D lights (Depth FX's spot light, the god
// rays) and the sprites' normal maps light them. Built in code, follows the camera, nothing saved.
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
    public Color fogColor = new Color(0.04f, 0.33f, 0.50f);
    public float mouseParallax = 0.35f;
    public string sortingLayer = "Default";
    [Tooltip("Far things draw from here up; the can is usually at 40.")]
    public int backOrder = 15;
    public int frontOrder = 46;

    class Swimmer
    {
        public SpriteRenderer r; public float k, speed, y, phase, x; public int dir;
        public bool trash; public float spin, sink, angle;
    }
    readonly List<Swimmer> all = new List<Swimmer>();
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
        }
        root = new GameObject("Menu Aquarium").transform;   // not a child: CanisterMenu clears its own children
        System.Random rng = new System.Random(7);
        float h = cam.orthographicSize * 2f, w = h * cam.aspect;

        if (fishSprites != null && fishSprites.Length > 0)
            for (int i = 0; i < fishCount; i++)
            {
                bool near = i < nearFish;
                float k = near ? Lerp(0.85f, 1f, rng) : Mathf.Pow((float)rng.NextDouble(), 1.4f) * 0.75f;   // 0 far .. 1 near
                Swimmer s = Make(fishSprites[rng.Next(fishSprites.Length)], k, Mathf.Lerp(0.45f, 1.25f, k), near, i);
                s.dir = rng.Next(2) == 0 ? -1 : 1;
                s.speed = Lerp(0.25f, 0.55f, rng) * Mathf.Lerp(0.45f, 1.2f, k);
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

    void OnDisable()
    {
        if (root != null) Destroy(root.gameObject);
        all.Clear();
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
                s.r.flipX = fishFaceLeft ? s.dir > 0 : s.dir < 0;
                s.r.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.8f + s.phase + 1.2f) * 4f * s.dir);
            }
        }
    }
}
