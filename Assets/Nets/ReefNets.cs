using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Fishing nets in the Coral Reef (added to the scene by Oceanus > Scene Setup (already done) > Nets > Add Nets To Reef).
//   - Drifting ghost nets catch the fish: mash SPACE to break free, or dash through.
//   - Some hold trapped fish. Rip the net (dash through it, or break free from inside) to
//     free them: +1 karma each (see Karma.cs).
// Nets go at Spots if you list any; otherwise (Auto Place) they are scattered at random in
// open water each play, away from rock, hiding corals and where the fish starts.
// Road nets: a few more are strung right across narrow corridors of the maze (found automatically). They're
// solid like rock to a swimming fish; only a dash rips through (see NetTrap.MakeRoadBlock).
// A "FREED x/y" counter shows how many trapped fish you've let go out of all of them.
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
    public bool fishFaceRight = false;   // the npcfish art faces left

    [Header("Road Nets (across corridors: dash to get through)")]
    [Tooltip("How many corridor-blocking nets to string up. 0 = none.")]
    public int roadNets = 5;
    [Tooltip("Corridors this narrow (rock to rock, world units) can be blocked.")]
    public Vector2 roadGap = new Vector2(1.3f, 3.8f);
    [Tooltip("Smallest distance between two road nets.")]
    public float roadSpacing = 14f;
    [Tooltip("No road net this close to where the fish starts.")]
    public float roadKeepClear = 10f;

    [System.Serializable]
    public class Web
    {
        [Tooltip("Any open-water point in the passage. The web is measured from here: it spans rock to rock, up and down.")]
        public Vector2 position;
        [Tooltip("Turn it to span the passage left to right instead (a lying web, for a passage that runs up and down).")]
        public bool lying;
    }

    [Header("Webs (hand-placed: a net across one particular passage, dash to get through)")]
    [Tooltip("Placed before the random road nets, which keep their distance from these.")]
    public List<Web> webs = new List<Web>
    {
        // Under the rock that hangs at x 16-20 (the one the 'Find a pillar coral' goal leads past): the way up the slope
        // to the pillar coral at (19.7, -13.7) runs between that rock and the sea floor, about 2.3 units tall here.
        new Web { position = new Vector2(18.4f, -14.3f) },
    };

    [Tooltip("Freed fish follow the fish for the rest of the Reef (and are caught in the final net with it).")]
    public bool freedFishStay = true;

    [Header("Freed counter")]
    [Tooltip("Endless only: FREED and DISCOVERED counts under the HP bar. The story points at the trapped fish instead.")]
    public bool showFreedCounter = true;
    [Tooltip("Story mode: a pointer to the nearest net with a trapped fish in it (FishPointer).")]
    public bool showFishPointer = true;

    [Tooltip("Also put nets in Reef endless mode.")]
    public bool inEndless = true;
    [Tooltip("No nets under the ship, or this far short of its stern.")]
    public float shipMargin = 3f;

    private float netsEndX = float.PositiveInfinity;
    private readonly List<NetTrap> nets = new List<NetTrap>();
    private Sprite[] fishArt;

    IEnumerator Start()
    {
        if (SceneFlow.Endless && !inEndless) yield break;
        yield return null;   // let the ecosystem spawn its hiding corals first

        fishArt = LoadFishArt();
        // The water under the ship is the finale's: a net there tangles with the trawl.
        netsEndX = NetFinale.ShipFromX() - shipMargin;
        List<Spot> list = spots != null && spots.Count > 0 ? spots : (autoPlace ? AutoSpots() : new List<Spot>());
        foreach (Spot s in list) if (s.position.x < netsEndX) Build(s);
        BuildWebs();
        BuildRoadNets();

        foreach (NetTrap n in nets) totalTrapped += n.trapped.Count;
        NetTrap.AnyFreed += OnFreed;
        if (totalTrapped > 0)
        {
            if (SceneFlow.Endless) { if (showFreedCounter) BuildCounter(); }
            else if (showFishPointer) new GameObject("Fish Pointer").AddComponent<FishPointer>();
        }
    }

    void OnDestroy() { NetTrap.AnyFreed -= OnFreed; }

    // ------------------------------------------------------------------ road nets

    // The hand-placed webs: one net across each listed passage, measured from its point to the rock on both sides.
    void BuildWebs()
    {
        if (webs == null || webs.Count == 0) return;
        Sprite sprite = NetTrap.LoadSprite("net_panel");
        Vector2 ext = sprite != null ? (Vector2)sprite.bounds.extents : new Vector2(1f, 1f);
        foreach (Web w in webs)
        {
            Vector2 p = w.position;
            float a = RockDistance(p, w.lying ? Vector2.left : Vector2.up, 6f), b = RockDistance(p, w.lying ? Vector2.right : Vector2.down, 6f);
            float gap = a + b;
            if (gap < 0.4f || gap > 5.5f) continue;                 // not a passage (or the rock isn't there): leave it out
            Vector2 centre = w.lying ? new Vector2(p.x + (b - a) * 0.5f, p.y) : new Vector2(p.x, p.y + (a - b) * 0.5f);
            StringRoadNet(sprite, ext, centre, gap, w.lying, false);
        }
    }

    // A panel net as tall as the gap (a little into the rock on both ends), turned to cross the corridor.
    NetTrap StringRoadNet(Sprite sprite, Vector2 ext, Vector2 centre, float gap, bool vertical, bool mayHoldFish)
    {
        float scale = (gap + 0.5f) / Mathf.Max(0.1f, ext.y * 2f);
        NetTrap net = NetTrap.Create(sprite, centre, scale, NetTrap.Shape.Box, sortingLayer, sortingOrder, null, transform);
        net.transform.rotation = Quaternion.Euler(0f, 0f, vertical ? 90f : 0f);
        net.halfSize = new Vector2(ext.x * 0.35f, ext.y);   // a thin wall, the full height of the gap
        net.sway = 1.5f;
        net.bob = 0.02f;
        net.MakeRoadBlock();
        if (mayHoldFish && fishArt.Length > 0 && Random.value < trappedChance)
            for (int i = Random.Range(fishPerNet.x, fishPerNet.y + 1); i > 0; i--)
                net.AddTrappedFish(fishArt[Random.Range(0, fishArt.Length)], fishHeight, fishFaceRight, freedFishStay);
        roadBlocks.Add(net);
        nets.Add(net);
        return net;
    }

    void BuildRoadNets()
    {
        if (roadNets <= 0) return;
        Sprite sprite = NetTrap.LoadSprite("net_panel");
        Vector2 ext = sprite != null ? (Vector2)sprite.bounds.extents : new Vector2(1f, 1f);
        var avoid = new List<Vector2>(keepClear ?? new Vector2[0]);
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) avoid.Add(player.transform.position);

        int made = 0;
        foreach (Corridor c in FindCorridors())
        {
            if (made >= roadNets) break;
            bool ok = c.center.x < netsEndX && !ShelterZones.Contains(c.center, 1f);
            foreach (Vector2 a in avoid)          // the start, and the drifting nets (not on top of each other)
                if (Vector2.Distance(a, c.center) < roadKeepClear) { ok = false; break; }
            foreach (NetTrap n in nets)           // not on top of a drifting net
                if (Vector2.Distance(n.transform.position, c.center) < 3.5f) { ok = false; break; }
            foreach (NetTrap r in roadBlocks)     // spread out along the maze
                if (Vector2.Distance(r.transform.position, c.center) < roadSpacing) { ok = false; break; }
            if (!ok) continue;

            StringRoadNet(sprite, ext, c.center, c.gap, c.vertical, true);
            made++;
        }
    }

    struct Corridor { public Vector2 center; public float gap; public bool vertical; }
    private readonly List<NetTrap> roadBlocks = new List<NetTrap>();

    // Spots in open water with rock close on two opposite sides and a long way open on the other two:
    // a corridor. Horizontal ones get an upright net, vertical ones a lying one. Narrowest first.
    List<Corridor> FindCorridors()
    {
        var found = new List<Corridor>();
        Rect area = MapArea();
        for (float x = area.xMin; x <= area.xMax; x += 1f)
            for (float y = area.yMin; y <= area.yMax; y += 1f)
            {
                Vector2 p = new Vector2(x, y);
                if (!OpenWater(p, 0.3f)) continue;
                float up = RockDistance(p, Vector2.up, 6f), down = RockDistance(p, Vector2.down, 6f);
                float left = RockDistance(p, Vector2.left, 10f), right = RockDistance(p, Vector2.right, 10f);
                float vGap = up + down, hGap = left + right;
                if (vGap >= roadGap.x && vGap <= roadGap.y && hGap >= vGap * 2.5f)
                    found.Add(new Corridor { center = new Vector2(x, y + (up - down) * 0.5f), gap = vGap, vertical = false });
                else if (hGap >= roadGap.x && hGap <= roadGap.y && vGap >= hGap * 2.5f)
                    found.Add(new Corridor { center = new Vector2(x + (right - left) * 0.5f, y), gap = hGap, vertical = true });
            }
        // Shuffle a little so it isn't always the same corridors, then narrowest first.
        found.Sort((a, b) => (a.gap + Random.Range(0f, 0.6f)).CompareTo(b.gap + Random.Range(0f, 0.6f)));
        return found;
    }

    static readonly RaycastHit2D[] rayHits = new RaycastHit2D[16];
    // Distance to the nearest solid rock that way (max if none within it).
    static float RockDistance(Vector2 from, Vector2 dir, float max)
    {
        int n = Physics2D.Raycast(from, dir, new ContactFilter2D { useTriggers = false }, rayHits, max);
        float best = max;
        for (int i = 0; i < n; i++)
            if (rayHits[i].collider != null && rayHits[i].collider.CompareTag("terrain") && rayHits[i].distance < best)
                best = rayHits[i].distance;
        return best;
    }

    // ------------------------------------------------------------------ freed counter

    private int totalTrapped, freedCount;
    private float shownFreed, counterPop;
    private UnityEngine.UI.Text counterText, coralText;
    private RectTransform counterRect, countersCanvas;
    private HungerIndicator hunger;
    private ReefCoralGuide corals;

    void OnFreed(NetTrap net, int freed)
    {
        if (!nets.Contains(net)) return;
        freedCount += freed;
        counterPop = 1f;
        if (freedCount >= totalTrapped && totalTrapped > 0)
        {
            ComboMeter.Banner("ALL FISH FREED!", ComboMeter.Gold, 110);
            AudioManager.Sfx("level_clear", 0.8f, 0f);
        }
    }

    // Endless: two lines of counts, hung under the HP bar and the hunger bubbles.
    void BuildCounter()
    {
        Canvas canvas = UIKit.NewCanvas("Freed Counter", 40, transform);
        countersCanvas = (RectTransform)canvas.transform;
        counterText = CounterLine(canvas.transform, "Freed");
        coralText = CounterLine(canvas.transform, "Discovered");
        counterRect = counterText.rectTransform;
    }

    static UnityEngine.UI.Text CounterLine(Transform parent, string name)
    {
        UnityEngine.UI.Text t = UIKit.Text(name, parent, "", 26, Color.white, TextAnchor.MiddleLeft);
        UnityEngine.UI.Outline o = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0f, 1f);                         // placed by its top-left corner
        r.sizeDelta = new Vector2(420f, 34f);
        return t;
    }

    void LateUpdate()
    {
        if (counterText == null) return;
        float dt = Time.unscaledDeltaTime;
        shownFreed = Mathf.MoveTowards(shownFreed, freedCount, 6f * dt);   // counts up one by one
        counterPop = Mathf.MoveTowards(counterPop, 0f, 3f * dt);
        counterText.text = "FREED " + Mathf.FloorToInt(shownFreed + 0.001f) + "/" + totalTrapped;
        counterText.color = Color.Lerp(Color.white, ComboMeter.Gold, counterPop);
        counterRect.localScale = Vector3.one * (1f + 0.35f * counterPop * counterPop);
        if (corals == null) corals = FindAnyObjectByType<ReefCoralGuide>();
        coralText.text = corals != null ? "DISCOVERED " + corals.ReadCount() + "/" + corals.KindCount : "";

        // Under the HP bar and the hunger bubbles (the panel they sit in), left edges together.
        if (hunger == null) hunger = FindAnyObjectByType<HungerIndicator>();
        Vector2 at = new Vector2(countersCanvas.rect.xMin + 40f, countersCanvas.rect.yMax - 250f);
        if (hunger != null && hunger.Panel != null)
        {
            Vector3[] c = new Vector3[4];
            hunger.Panel.GetWorldCorners(c);                       // 0 is the bottom-left
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(countersCanvas, c[0], null, out Vector2 bl)) at = new Vector2(bl.x, bl.y - 14f);
        }
        counterRect.anchoredPosition = at;
        coralText.rectTransform.anchoredPosition = at + new Vector2(0f, -36f);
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
                net.AddTrappedFish(fishArt[Random.Range(0, fishArt.Length)], fishHeight, fishFaceRight, freedFishStay);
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
            if (p.x >= netsEndX || !OpenWater(p, clearRadius * scale)) continue;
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
