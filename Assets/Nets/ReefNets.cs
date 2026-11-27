using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Fishing nets in the Coral Reef (added to the scene by Oceanus > Scene Setup (already done) > Nets > Add Nets To Reef).
//   - Drifting ghost nets catch the fish: mash SPACE to break free, or dash through.
//   - Some hold trapped fish. Rip the net (dash through it, or break free from inside) to
//     free them: +1 karma each (see Karma.cs).
// Nets go at Spots if you list any; otherwise (Auto Place) they are scattered at random in
// open water each play, away from rock, hiding corals and where the fish starts.
// To turn them off, untick this component (or delete the "Reef Nets" object).
public class ReefNets : MonoBehaviour
{
    [System.Serializable]
    public class Spot
    {
        public Vector2 position;
        [Tooltip("Fish stuck in this net (0 = an empty net).")]
        public int trappedFish;
        [Tooltip("Upright panel instead of the loose diamond net.")]
        public bool panel;
        public float rotation;
        public float scale = 1f;
    }

    [Header("Where")]
    [Tooltip("Scatter nets at random in open water when Spots is empty.")]
    public bool autoPlace = true;
    [Tooltip("How many nets Auto Place puts down.")]
    public int count = 7;
    [Tooltip("Hand-placed nets (world positions). When this has entries, Auto Place is not used.")]
    public List<Spot> spots = new List<Spot>();
    [Tooltip("Smallest distance between two nets.")]
    public float minSpacing = 6f;
    [Tooltip("No nets this close to where the fish starts or is dropped in by the title card.")]
    public float keepClearRadius = 8f;
    public Vector2[] keepClear = { new Vector2(-14.5f, 1f) };
    [Tooltip("Nets stay at least this far below the water surface.")]
    public float belowSurface = 1.5f;
    public float waterSurfaceY = 3.095f;
    [Tooltip("Room kept free of rock around each net, in world units.")]
    public float clearRadius = 1.2f;

    [Header("Nets")]
    public Vector2 scaleRange = new Vector2(0.9f, 1.25f);
    [Range(0f, 1f)] public float panelChance = 0.3f;
    [Tooltip("SPACE presses to break free in the Reef.")]
    public int pressesToEscape = 8;
    [Tooltip("Dashing through an empty net rips it too (nets with trapped fish always rip).")]
    public bool tearEmptyNetsOnDash = false;
    public string sortingLayer = "shelter";
    public int sortingOrder = 2;

    [Header("Trapped Fish")]
    [Tooltip("Share of auto-placed nets that hold fish.")]
    [Range(0f, 1f)] public float trappedChance = 0.5f;
    public Vector2Int fishPerNet = new Vector2Int(1, 3);
    [Tooltip("Sprites under Resources (first sprite of each file is used).")]
    public string[] fishSprites = { "Bird/npcfish1", "Bird/npcfish2", "Bird/npcfish3" };
    [Tooltip("Height of a trapped fish in world units.")]
    public float fishHeight = 0.3f;
    [Tooltip("Untick if the fish art faces left.")]
    public bool fishFaceRight = true;

    [Tooltip("Also put nets in Reef endless mode.")]
    public bool inEndless = true;

    private readonly List<NetTrap> nets = new List<NetTrap>();
    private Sprite[] fishArt;

    IEnumerator Start()
    {
        if (SceneFlow.Endless && !inEndless) yield break;
        yield return null;   // let the ecosystem spawn its hiding corals first

        fishArt = LoadFishArt();
        List<Spot> list = spots != null && spots.Count > 0 ? spots : (autoPlace ? AutoSpots() : new List<Spot>());
        foreach (Spot s in list) Build(s);
    }

    void Build(Spot s)
    {
        Sprite sprite = NetTrap.LoadSprite(s.panel ? "net_panel" : "net");
        float scale = Mathf.Max(0.2f, s.scale);
        NetTrap net = NetTrap.Create(sprite, s.position, scale, s.panel ? NetTrap.Shape.Box : NetTrap.Shape.Diamond,
                                     sortingLayer, sortingOrder, null, transform);
        net.transform.rotation = Quaternion.Euler(0f, 0f, s.rotation);
        net.pressesToEscape = pressesToEscape;
        net.tearOnDash = tearEmptyNetsOnDash;
        net.sway = 4f;
        net.bob = 0.08f;
        if (fishArt.Length > 0)
            for (int i = 0; i < s.trappedFish; i++)
                net.AddTrappedFish(fishArt[Random.Range(0, fishArt.Length)], fishHeight, fishFaceRight);
        nets.Add(net);
    }

    List<Spot> AutoSpots()
    {
        var result = new List<Spot>();
        Rect area = MapArea();
        var avoid = new List<Vector2>(keepClear ?? new Vector2[0]);
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) avoid.Add(player.transform.position);

        for (int tries = 0; tries < 600 && result.Count < count; tries++)
        {
            Vector2 p = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
            float scale = Random.Range(scaleRange.x, scaleRange.y);
            if (!OpenWater(p, clearRadius * scale)) continue;
            if (ShelterZones.Contains(p, 1.5f)) continue;
            bool ok = true;
            foreach (Vector2 a in avoid) if (Vector2.Distance(a, p) < keepClearRadius) { ok = false; break; }
            foreach (Spot other in result) if (Vector2.Distance(other.position, p) < minSpacing) { ok = false; break; }
            if (!ok) continue;

            bool panel = Random.value < panelChance;
            result.Add(new Spot
            {
                position = p,
                panel = panel,
                scale = scale,
                rotation = panel ? Random.Range(-20f, 20f) : Random.Range(-35f, 35f),
                trappedFish = Random.value < trappedChance ? Random.Range(fishPerNet.x, fishPerNet.y + 1) : 0,
            });
        }
        // Make sure at least one net has fish to free (if any nets have fish at all).
        if (trappedChance > 0f && result.Count > 0 && !result.Exists(s => s.trappedFish > 0))
            result[Random.Range(0, result.Count)].trappedFish = Mathf.Max(1, fishPerNet.x);
        return result;
    }

    Rect MapArea()
    {
        float top = waterSurfaceY - belowSurface;
        GameObject boundsGO = GameObject.Find("CameraBounds");
        Collider2D col = boundsGO != null ? boundsGO.GetComponent<Collider2D>() : null;
        if (col != null && col.bounds.size.x > 0f)
        {
            Bounds b = col.bounds;
            return Rect.MinMaxRect(b.min.x + 1.5f, b.min.y + 1.5f, b.max.x - 1.5f, Mathf.Min(b.max.y, top));
        }
        return Rect.MinMaxRect(-22f, -20f, 22f, top);
    }

    // No rock (or other solid "terrain") anywhere within the radius.
    static bool OpenWater(Vector2 p, float radius)
    {
        foreach (Collider2D c in Physics2D.OverlapCircleAll(p, radius))
            if (c != null && !c.isTrigger && c.CompareTag("terrain")) return false;
        return true;
    }

    Sprite[] LoadFishArt()
    {
        var list = new List<Sprite>();
        if (fishSprites != null)
            foreach (string path in fishSprites)
            {
                if (string.IsNullOrEmpty(path)) continue;
                Sprite[] all = Resources.LoadAll<Sprite>(path);
                if (all != null && all.Length > 0) list.Add(all[0]);
            }
        return list.ToArray();
    }

    void OnDrawGizmos()
    {
        if (spots == null) return;
        foreach (Spot s in spots)
        {
            Gizmos.color = s.trappedFish > 0 ? new Color(1f, 0.85f, 0.3f, 0.9f) : new Color(0.85f, 0.65f, 0.35f, 0.9f);
            Gizmos.DrawWireSphere(s.position, 1f * Mathf.Max(0.2f, s.scale));
        }
    }
}
