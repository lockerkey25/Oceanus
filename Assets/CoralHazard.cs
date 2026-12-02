using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Spiky corals on the seabed hurt a little when the fish swims into them, so the floor is no
// longer the one safe place to feed. It uses the corals already painted on the map
// (Resources/ReefCorals.json) and the art as it is; a faint red glow behind them says "careful".
//   - which kinds hurt: the Hazard Types list (default: staghorn and red coral)
//   - hiding corals (the shelters) are never hazards
// Not in any scene: it builds itself when the Reef loads.
public class CoralHazard : MonoBehaviour
{
    [Header("Which corals hurt")]
    public List<string> hazardTypes = new List<string>();   // empty: no coral hurts in the Reef. Add "staghorn" / "red" to bring it back.
    [Header("Damage")]
    public float damage = 6f;
    [Tooltip("While you stay inside a coral, it hurts again after this many seconds.")]
    public float repeatEvery = 1.2f;
    [Tooltip("How much of the painted coral counts as spiky (1 = its whole outline).")]
    [Range(0.4f, 1.2f)] public float zoneScale = 0.85f;
    [Header("Warning glow")]
    public bool showGlow = true;
    public Color glowColor = new Color(UIKit.Danger.r, UIKit.Danger.g, UIKit.Danger.b, 0.22f);
    public float glowSize = 1.5f;

    [Serializable] class SpotData { public string type; public float x, y, w, h; }
    [Serializable] class SpotFile { public List<SpotData> spots = new List<SpotData>(); }

    private class Zone
    {
        public Vector2 center, radius;
        public float nextHurt;
        public SpriteRenderer glow;
    }

    private readonly List<Zone> zones = new List<Zone>();
    private PlayerMovement player;
    private FishHealth health;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game) return;
        new GameObject("Coral Hazard").AddComponent<CoralHazard>();
    }

    void Awake()
    {
        if (hazardTypes.Count == 0) { Destroy(gameObject); return; }   // nothing hurts: switched off
        player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) health = player.GetComponent<FishHealth>();
        TextAsset json = Resources.Load<TextAsset>("ReefCorals");
        if (player == null || health == null || json == null) { Destroy(gameObject); return; }

        // Draw the glow just behind the painted corals, like the coral guide's halo.
        GameObject tile = GameObject.Find("ReefMaze_Decor_0_0");
        SpriteRenderer under = tile != null ? tile.GetComponent<SpriteRenderer>() : null;
        Sprite halo = MakeHalo();

        foreach (SpotData d in JsonUtility.FromJson<SpotFile>(json.text).spots)
        {
            if (!hazardTypes.Contains(d.type)) continue;
            Zone z = new Zone
            {
                center = new Vector2(d.x, d.y),
                radius = new Vector2(d.w * 0.5f * zoneScale, d.h * 0.5f * zoneScale),
            };
            if (showGlow)
            {
                GameObject g = new GameObject("Hazard Glow");
                g.transform.SetParent(transform, false);
                g.transform.position = new Vector3(d.x, d.y, 0f);
                Vector2 hs = halo.bounds.size;
                g.transform.localScale = new Vector3(d.w * glowSize / hs.x, d.h * glowSize / hs.y, 1f);
                SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
                sr.sprite = halo;
                sr.color = glowColor;
                if (under != null)
                {
                    sr.sortingLayerID = under.sortingLayerID;
                    sr.sortingOrder = under.sortingOrder - 1;
                    if (under.sharedMaterial != null) sr.sharedMaterial = under.sharedMaterial;
                }
                z.glow = sr;
            }
            zones.Add(z);
        }
    }

    // Select the "Coral Hazard" object while playing to see each spiky zone in the Scene view.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        foreach (Zone z in zones)
        {
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2f;
                Vector3 p = new Vector3(z.center.x + Mathf.Cos(a) * (z.radius.x + 0.12f), z.center.y + Mathf.Sin(a) * (z.radius.y + 0.12f), 0f);
                if (i > 0) Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }
    }

    void Update()
    {
        if (player == null || health == null) return;
        float now = Time.time;

        // Slow pulse on the glows.
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.5f);
        foreach (Zone z in zones)
            if (z.glow != null) z.glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * pulse);

        if (!player.inputEnabled || player.IsDead || health.IsDead || Time.timeScale <= 0f) return;
        Vector2 p = player.transform.position;
        foreach (Zone z in zones)
        {
            float dx = (p.x - z.center.x) / (z.radius.x + 0.12f);
            float dy = (p.y - z.center.y) / (z.radius.y + 0.12f);
            if (dx * dx + dy * dy > 1f) continue;       // outside this coral
            if (now < z.nextHurt) continue;
            z.nextHurt = now + repeatEvery;
            health.Damage(damage, "Coral");
            AudioManager.Sfx("eat_trash", 0.6f, 0.08f, 0.1f);
        }
    }

    // A soft round halo in a few flat rings (white, so the glow colour applies).
    static Sprite MakeHalo()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                byte a = d < 0.45f ? (byte)255 : d < 0.65f ? (byte)170 : d < 0.82f ? (byte)90 : d < 1f ? (byte)35 : (byte)0;
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
