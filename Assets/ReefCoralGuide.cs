using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Reef coral guide: swim up to a coral on the Reef map, press F, read what it is.
//   - A small "F" bubble floats over every coral that is close. Get nearer and it opens into
//     "[F] STAGHORN CORAL". Press F for a card with the species, a fun fact and its main threat.
//   - The game pauses while the card is open. F, Esc, Enter or Space closes it.
//   - Each kind of coral you read is remembered (PlayerPrefs) and counted: "DISCOVERED 2 / 6".
// Where the corals are comes from two places:
//   1. Assets/Resources/ReefCorals.json: the corals painted into the Reef Maze decor art
//      (type, position, and the picture rectangle). Move or delete entries there freely.
//   2. Every sprite called "shelter..." in the scene (the hiding corals) becomes a Sea Fan.
// The text for each coral kind is in the Kinds list below, so it is easy to edit.
// Nothing is saved in the scene: this builds itself when the Reef loads.
public class ReefCoralGuide : MonoBehaviour
{
    // Fired when a coral's card is opened, with its kind ("brain", "tube"...). The reef quests listen.
    public static event Action<string> CardRead;

    // The nearest coral of a kind ("any" = every kind); for a named kind, ones ahead (to the right) come first.
    public bool Nearest(string kind, Vector2 from, out Vector2 centre, out Vector2 size)
    {
        centre = size = Vector2.zero;
        float best = float.MaxValue;
        foreach (Spot s in spots)
        {
            if (s.Gone) continue;
            if (kind != "any" && s.kind.key != kind) continue;
            float d = Vector2.Distance(from, s.center) + (kind != "any" && s.center.x < from.x - 4f ? 15f : 0f);
            if (d < best) { best = d; centre = s.center; size = s.size; }
        }
        return best < float.MaxValue;
    }

    // Which coral spot a point is at (for the Endless record of corals reached), or -1.
    public int SpotAt(Vector2 p)
    {
        for (int i = 0; i < spots.Count; i++)
        {
            Spot s = spots[i];
            if (!s.Gone && Mathf.Abs(p.x - s.center.x) <= s.size.x * 0.5f + 0.2f && Mathf.Abs(p.y - s.center.y) <= s.size.y * 0.5f + 0.2f) return i;
        }
        return -1;
    }

    // ------------------------------------------------------------------ the text
    [Serializable]
    public class Kind
    {
        public string key;
        public string name;
        public string latin;
        public string type;
        public string threat;
        [TextArea] public string fact;
    }

    public List<Kind> kinds = new List<Kind>
    {
        new Kind
        {
            key = "staghorn", name = "Staghorn Coral", latin = "Acropora cervicornis",
            type = "Hard coral, branching",
            threat = "Warming seas and disease",
            fact = "Its branches look like deer antlers. It can grow 10 to 20 cm a year, one of the fastest " +
                   "reef builders. Divers now grow it in underwater nurseries to replant damaged reefs.",
        },
        new Kind
        {
            key = "red", name = "Red Coral", latin = "Corallium rubrum",
            type = "Precious coral, branching",
            threat = "Over-harvesting for jewelry",
            fact = "Its red skeleton has been made into jewelry for thousands of years. A branch thickens by " +
                   "less than a millimetre a year, so old colonies are very slow to grow back.",
        },
        new Kind
        {
            key = "pillar", name = "Pillar Coral", latin = "Dendrogyra cylindrus",
            type = "Hard coral, tall columns",
            threat = "Disease and warming seas",
            fact = "Its columns can reach 3 metres tall. Most corals only feed at night, but this one keeps " +
                   "its tiny tentacles out in daylight, which gives it a fuzzy look.",
        },
        new Kind
        {
            key = "tube", name = "Tube Sponge", latin = "Callyspongia",
            type = "Sponge (an animal, not a coral)",
            threat = "Pollution and warming seas",
            fact = "A sponge has no brain, heart or mouth. It pulls water through its tubes and filters out " +
                   "food, and can pump thousands of times its own volume of water every day.",
        },
        new Kind
        {
            key = "brain", name = "Brain Coral", latin = "Pseudodiploria strigosa",
            type = "Hard coral, mound",
            threat = "Bleaching from warm water",
            fact = "The winding grooves look like a human brain. It grows only a few millimetres a year, " +
                   "and some colonies are thought to be 900 years old.",
        },
        new Kind
        {
            key = "seafan", name = "Sea Fan", latin = "Gorgonia ventalina",
            type = "Soft coral (gorgonian)",
            threat = "Disease and pollution",
            fact = "A sea fan is a colony of thousands of tiny polyps. It grows flat and faces across the " +
                   "current, like a net, to catch drifting food.",
        },
    };

    [Header("Look")]
    public float showDistance = 5f;
    [Tooltip("Gap between the top of the coral and its bubble, in world units.")]
    public float bubbleGap = 0.28f;
    [Tooltip("Extra reach around a coral where [F] works, on top of half its size.")]
    public float reach = 1.4f;
    [Tooltip("Bubble colour for a species the player hasn't read yet.")]
    public Color bubbleColor = new Color(1f, 0.86f, 0.25f, 1f);   // yellow: new species
    public Color readColor = new Color(0.3f, 0.45f, 0.66f, 1f);   // muted blue: already read

    [Header("Glow on the coral F will open")]
    [Tooltip("Soft pixel halo behind the coral that pressing F would open, plus a few twinkling sparkles.")]
    public bool glowTarget = true;
    public Color glowColor = new Color(1f, 0.95f, 0.62f, 0.6f);
    [Tooltip("Size of the halo compared with the coral.")]
    public float glowSize = 1.55f;
    [Tooltip("Pulses per second.")]
    public float glowPulseRate = 1.1f;
    public Color sparkleColor = new Color(1f, 1f, 0.85f, 1f);

    // ------------------------------------------------------------------ data
    [Serializable] class SpotData { public string type; public float x, y, w, h; public int tile, px, py, pw, ph; }
    [Serializable] class SpotFile { public List<SpotData> spots = new List<SpotData>(); }

    class Spot
    {
        public Kind kind;
        public Vector2 center;
        public Vector2 size;
        public bool fromScene;        // a coral object in the scene: gone if that object is destroyed
        public Transform live;
        public Sprite picture;
        public RectTransform root;
        public CanvasGroup group;
        public Image bubble;
        public Text letter;
        public float pop;             // 0 = far, 1 = in reach (the bubble swells a little)
        public SpriteRenderer art;    // what the coral is drawn by (its own sprite, or the decor tile)
        public PaintedCoralLife life; // a painted coral wears down and dies
        public bool Gone => (fromScene && live == null) || (life != null && life.Dead);
    }

    private SpriteRenderer glow;
    private readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    private Spot glowSpot;
    private readonly List<SpriteRenderer> rim = new List<SpriteRenderer>();   // the blue outline of the target coral
    private float glowAlpha;
    private SpriteRenderer behindFish;   // a decor tile: the halo goes on its layer so it never covers the fish

    private readonly List<Spot> spots = new List<Spot>();
    private PlayerMovement player;
    private Camera cam;
    private Canvas canvas;
    private RectTransform canvasRect;
    private Spot target;

    // ------------------------------------------------------------------ hook
    // Domain reload is off in this project, so unsubscribe before subscribing.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game) return;
        new GameObject("Reef Coral Guide").AddComponent<ReefCoralGuide>();
    }

    // ------------------------------------------------------------------ progress
    static string PrefKey(string key) => "Oceanus.CoralRead." + key;
    // Has the player read this kind of coral with F in the Reef? (The Catalog's coral pictures unlock with it.)
    public static bool IsKindRead(string key) => IsRead(key);
    static bool IsRead(string key) => PlayerPrefs.GetInt(PrefKey(key), 0) == 1;

    public int KindCount => kinds.Count;

    public int ReadCount()
    {
        int n = 0;
        foreach (Kind k in kinds) if (IsRead(k.key)) n++;
        return n;
    }

    // Forget which corals were read (used by the dev "Reset Progress" menu).
    public static void ResetAll()
    {
        foreach (string key in new[] { "staghorn", "red", "pillar", "tube", "brain", "seafan" })
            PlayerPrefs.DeleteKey(PrefKey(key));
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ setup
    Kind KindOf(string key)
    {
        foreach (Kind k in kinds) if (k.key == key) return k;
        return null;
    }

    void Awake()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        if (player == null || cam == null) { Destroy(gameObject); return; }
        LoadSpots();
        BuildMarkers();
        BuildGlow();
        BuildCatalogHint();
    }

    // The decor tiles are placed bottom-left at a fixed origin by ReefMazeSetup, at
    // Pixels-Per-Unit = 60 (see ReefMaze_Colliders.json). A coral's world position is
    // therefore tile origin + pixel / PPU. We compute it that way instead of reading the
    // sprite renderer's bounds: those sprites import with a tight mesh and a centre pivot,
    // so bounds no longer equal the full tile rect and can't be trusted for this.
    const float TilePPU = 60f;

    // Bottom-left world origin of each decor tile, keyed by the JSON "tile" index. Matches
    // decorTiles in ReefMaze_Colliders.json (indices follow the ReefMaze_Decor_<i>_0 names).
    static Vector2 TileOrigin(int tile)
    {
        switch (tile)
        {
            case 0: return new Vector2(-25.0f, -22.95f);   // ReefMaze_Decor_0_0
            case 1: return new Vector2(9.1333f, -22.95f);  // ReefMaze_Decor_1_0
            case 3: return new Vector2(43.2667f, -22.95f); // ReefMaze_Decor_2_0 (right extension)
            default: return new Vector2(-59.1333f, -22.95f); // tile 2 = ReefMaze_Decor_L_0
        }
    }

    // Where the corals painted on the map are, in world units. The hiding corals are kept off them
    // (see EcosystemKeeper), so no coral is ever drawn on top of another.
    public static List<Rect> PaintedAreas()
    {
        List<Rect> areas = new List<Rect>();
        TextAsset json = Resources.Load<TextAsset>("ReefCorals");
        if (json == null) return areas;
        foreach (SpotData d in JsonUtility.FromJson<SpotFile>(json.text).spots)
        {
            PlaceOf(d, out Vector2 center, out Vector2 size);
            areas.Add(new Rect(center - size * 0.5f, size));
        }
        return areas;
    }

    // Position and size from the pixel rect, using the fixed tile origin and PPU. This lines the F
    // bubble and the glow up with the coral exactly as painted. Falls back to the pre-baked x/y/w/h
    // if we somehow can't place it by tile.
    static void PlaceOf(SpotData d, out Vector2 center, out Vector2 size)
    {
        center = new Vector2(d.x, d.y);
        size = new Vector2(d.w, d.h);
        if (d.tile < 0) return;
        Vector2 origin = TileOrigin(d.tile);
        center = new Vector2(
            origin.x + (d.px + d.pw * 0.5f) / TilePPU,
            origin.y + (d.py + d.ph * 0.5f) / TilePPU);
        size = new Vector2(d.pw / TilePPU, d.ph / TilePPU);
    }

    void LoadSpots()
    {
        // Keep the tile renderers so the glow halo can borrow their sorting layer, and the
        // card can show the coral cropped straight from the tile texture.
        // JSON tile index -> scene object: 0 = Decor_0_0, 1 = Decor_1_0, 2 = Decor_L_0 (left extension).
        // 3 = Decor_2_0 (right extension).
        string[] tileNames = { "ReefMaze_Decor_0_0", "ReefMaze_Decor_1_0", "ReefMaze_Decor_L_0", "ReefMaze_Decor_2_0" };
        Texture2D[] tiles = new Texture2D[tileNames.Length];
        SpriteRenderer[] tileRenderers = new SpriteRenderer[tileNames.Length];
        for (int i = 0; i < tileNames.Length; i++)
        {
            GameObject go = GameObject.Find(tileNames[i]);
            SpriteRenderer sr = go != null ? go.GetComponent<SpriteRenderer>() : null;
            tileRenderers[i] = sr;
            if (sr != null && behindFish == null) behindFish = sr;
            if (sr != null && sr.sprite != null) tiles[i] = sr.sprite.texture;
        }

        TextAsset json = Resources.Load<TextAsset>("ReefCorals");
        if (json == null) return;

        SpotFile file = JsonUtility.FromJson<SpotFile>(json.text);
        foreach (SpotData d in file.spots)
        {
            Kind kind = KindOf(d.type);
            if (kind == null) continue;

            Texture2D tex = d.tile >= 0 && d.tile < tiles.Length ? tiles[d.tile] : null;

            PlaceOf(d, out Vector2 center, out Vector2 size);

            Spot s = new Spot { kind = kind, center = center, size = size };
            if (d.tile >= 0 && d.tile < tileRenderers.Length) s.art = tileRenderers[d.tile];
            if (tex != null)
                s.picture = Sprite.Create(tex, new Rect(d.px, d.py, d.pw, d.ph), new Vector2(0.5f, 0.5f), TilePPU);
            if (s.picture != null && s.art != null)
            {
                s.life = new GameObject("Coral Life (" + kind.key + ")").AddComponent<PaintedCoralLife>();
                s.life.transform.SetParent(transform, false);
                s.life.Init(s.art, s.picture, center, size, "t" + d.tile + "_" + d.px + "_" + d.py);
            }
            spots.Add(s);
        }
    }

    // The hiding corals in the scene (placed by hand, or spread around at random by the
    // EcosystemKeeper when the Reef loads). Runs in Start so the random ones exist by then.
    // A hiding coral whose [F] zone overlaps a coral painted on the map gets no [F] of its own,
    // so the two never fight over the same key press. It still works as a shelter.
    void AddSceneShelters()
    {
        int mapSpots = spots.Count;
        Kind fan = KindOf("seafan");
        if (fan != null)
        {
            foreach (SpriteRenderer sr in FindObjectsByType<SpriteRenderer>())
            {
                if (sr.sprite == null || !sr.sprite.name.StartsWith("shelter")) continue;
                Bounds b = sr.bounds;
                Vector2 center = b.center, size = b.size;
                // The sprite has empty margins; use only the painted part (measured from shelter.png)
                // so the bubble sits right on top of the coral.
                if (sr.sprite.name.StartsWith("shelter_0") || sr.sprite.name == "shelter")
                {
                    size = new Vector2(b.size.x * 0.80f, b.size.y * 0.79f);
                    center = new Vector2(b.min.x + b.size.x * 0.5f, b.min.y + b.size.y * 0.5057f);
                }
                if (OverlapsMapCoral(center, size, mapSpots)) continue;
                spots.Add(new Spot
                {
                    kind = fan, center = center, size = size, fromScene = true, live = sr.transform, picture = sr.sprite, art = sr,
                });
            }
        }
    }

    // True if a coral at (center, size) would have its [F] zone overlap one of the first
    // `count` spots (the corals painted on the map).
    bool OverlapsMapCoral(Vector2 center, Vector2 size, int count)
    {
        float r = Mathf.Max(size.x, size.y) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            Spot m = spots[i];
            float rm = Mathf.Max(m.size.x, m.size.y) * 0.5f;
            if (Vector2.Distance(center, m.center) < (r + reach) + (rm + reach)) return true;   // the two [F] circles touch
        }
        return false;
    }

    void Start()
    {
        int before = spots.Count;
        AddSceneShelters();
        for (int i = before; i < spots.Count; i++) MakeMarker(spots[i]);
    }

    private Sprite bubbleSprite;

    void BuildMarkers()
    {
        canvas = UIKit.NewCanvas("Coral Markers", 120, transform);
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;
        foreach (Spot s in spots) MakeMarker(s);
    }

    void MakeMarker(Spot s)
    {
        if (canvas == null) return;
        if (bubbleSprite == null) bubbleSprite = MakeMarkerBubble();
        Sprite bubble = bubbleSprite;
        {
            s.root = UIKit.Rect("Coral Marker", canvas.transform);
            s.root.anchorMin = s.root.anchorMax = new Vector2(0.5f, 0.5f);
            s.root.sizeDelta = Vector2.zero;
            s.group = s.root.gameObject.AddComponent<CanvasGroup>();
            s.group.alpha = 0f;

            s.bubble = UIKit.Image("Bubble", s.root, Color.white);
            s.bubble.sprite = bubble;
            s.bubble.rectTransform.sizeDelta = new Vector2(52f, 52f);

            s.letter = UIKit.Text("F", s.root, "F", 22, new Color(0.02f, 0.12f, 0.3f, 1f));
            UIKit.Center(s.letter.rectTransform, new Vector2(52f, 52f), Vector2.zero);

        }
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        if (cam == null || player == null) { return; }
        if (cardRoot != null) { UpdateGlow(null); UpdateCard(); return; }
        if (UpdateCatalog()) { UpdateGlow(null); return; }

        bool canInteract = Time.timeScale > 0f && player.inputEnabled && !player.IsDead && !CatalogUI.SwallowsKeys;
        if (catalogHint != null) catalogHint.gameObject.SetActive(canInteract);
        Vector2 p = player.transform.position;
        float now = Time.unscaledTime;
        Spot nearest = null;
        float nearestDist = float.MaxValue;

        foreach (Spot s in spots)
        {
            if (s.root == null) continue;
            bool alive = !s.Gone;
            float d = Vector2.Distance(p, s.center);
            float radius = Mathf.Max(s.size.x, s.size.y) * 0.5f + reach;
            bool near = d < radius;
            if (near && canInteract && alive && d < nearestDist) { nearest = s; nearestDist = d; }

            // Fade by distance; hidden while the player can't act (title card, dead, paused).
            float want = canInteract && alive ? Mathf.Clamp01((showDistance - d) / 2f) : 0f;
            s.group.alpha = Mathf.MoveTowards(s.group.alpha, want, 4f * Time.unscaledDeltaTime);
            s.pop = Mathf.MoveTowards(s.pop, near ? 1f : 0f, 6f * Time.unscaledDeltaTime);
            if (s.group.alpha <= 0.001f) { s.root.gameObject.SetActive(false); continue; }
            s.root.gameObject.SetActive(true);

            // Float above the coral, bobbing.
            Vector3 world = new Vector3(s.center.x, s.center.y + s.size.y * 0.5f + bubbleGap + Mathf.Sin(now * 3f + s.center.x) * 0.04f, 0f);
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) { s.group.alpha = 0f; continue; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
            s.root.anchoredPosition = local;

            bool read = IsRead(s.kind.key);
            Color tint = read ? readColor : bubbleColor;
            float throb = read ? 1f : 1f + Mathf.Sin(now * 6f) * 0.08f;
            s.bubble.color = tint;
            s.bubble.rectTransform.localScale = Vector3.one * (0.8f + 0.3f * s.pop) * throb;

        }

        target = nearest;
        UpdateGlow(target);
        if (target != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            OpenCard(target);
    }

    // ------------------------------------------------------------------ glow on the current target
    // A soft, stepped pixel halo just behind the coral F would open, pulsing gently, and a few
    // sparkles twinkling around its edge, drawn just in front of it. It fades between corals.
    void BuildGlow()
    {
        GameObject g = new GameObject("Coral Glow");
        g.transform.SetParent(transform, false);
        glow = g.AddComponent<SpriteRenderer>();
        glow.sprite = MakeHaloSprite();
        glow.enabled = false;
        // Eight copies of the coral's own picture in flat blue just behind it make the outline (2 screen pixels).
        Shader flat = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        Material flatMat = flat != null ? new Material(flat) : null;
        for (int i = 0; i < 8; i++)
        {
            GameObject rg = new GameObject("Coral Outline");
            rg.transform.SetParent(transform, false);
            SpriteRenderer rr = rg.AddComponent<SpriteRenderer>();
            if (flatMat != null) rr.sharedMaterial = flatMat;
            rr.enabled = false;
            rim.Add(rr);
        }
        Sprite star = MakeSparkleSprite();
        for (int i = 0; i < 5; i++)
        {
            GameObject sg = new GameObject("Sparkle");
            sg.transform.SetParent(g.transform, false);
            SpriteRenderer sr = sg.AddComponent<SpriteRenderer>();
            sr.sprite = star;
            sr.enabled = false;
            sparkles.Add(sr);
        }
    }

    void UpdateGlow(Spot t)
    {
        if (glow == null) return;
        if (!glowTarget) t = null;
        if (t != null && t != glowSpot)
        {
            if (glowAlpha < 0.05f || glowSpot == null) { glowSpot = t; PlaceGlow(t); }   // jump while invisible
            else t = null;                                                           // fade out first, then move
        }
        float want = t != null && t == glowSpot ? 1f : 0f;
        glowAlpha = Mathf.MoveTowards(glowAlpha, want, 5f * Time.unscaledDeltaTime);
        bool on = glowAlpha > 0.001f && glowSpot != null && !glowSpot.Gone;
        glow.enabled = on;
        foreach (SpriteRenderer sp in sparkles) sp.enabled = on;
        foreach (SpriteRenderer rr in rim) rr.enabled = false;
        if (!on) return;
        UpdateRim();

        float now = Time.unscaledTime;
        Vector2 c = glowSpot.center;
        Vector2 size = glowSpot.size * glowSize;
        float pulse = 1f + 0.06f * Mathf.Sin(now * glowPulseRate * Mathf.PI * 2f);
        glow.transform.position = new Vector3(c.x, c.y, 0f);
        Vector2 sprSize = glow.sprite.bounds.size;
        glow.transform.localScale = new Vector3(size.x / sprSize.x * pulse, size.y / sprSize.y * pulse, 1f);
        Color gc = glowColor;
        gc.a *= glowAlpha * (0.8f + 0.2f * Mathf.Sin(now * glowPulseRate * Mathf.PI * 2f));
        glow.color = gc;

        // Sparkles: fixed spots round the edge of the coral that twinkle in turn (they ignore the halo's scale).
        for (int i = 0; i < sparkles.Count; i++)
        {
            SpriteRenderer sp = sparkles[i];
            float a = i * 2.39996f + now * 0.25f;                      // golden-angle spread, drifting slowly
            Vector2 pos = c + new Vector2(Mathf.Cos(a) * glowSpot.size.x * 0.55f, Mathf.Sin(a) * glowSpot.size.y * 0.55f + glowSpot.size.y * 0.1f);
            float tw = Mathf.Max(0f, Mathf.Sin(now * 3.2f + i * 1.7f));
            sp.transform.position = new Vector3(pos.x, pos.y, 0f);
            Transform parent = sp.transform.parent;
            Vector3 ps = parent.lossyScale;
            float s = (0.6f + 0.5f * tw) * 0.16f / Mathf.Max(0.001f, sp.sprite.bounds.size.y);
            sp.transform.localScale = new Vector3(s / Mathf.Max(0.001f, ps.x), s / Mathf.Max(0.001f, ps.y), 1f);
            Color sc = sparkleColor;
            sc.a *= glowAlpha * tw;
            sp.color = sc;
        }
    }

    static readonly Vector2[] RimDirs =
    {
        new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.7071f, -0.7071f),
    };

    void UpdateRim()
    {
        Spot t = glowSpot;
        Sprite pic = t.picture;
        Vector3 pos = new Vector3(t.center.x, t.center.y, 0f), scale = Vector3.one;
        if (pic != null) { Vector2 b = pic.bounds.size; scale = new Vector3(t.size.x / b.x, t.size.y / b.y, 1f); }
        else if (t.art != null && t.art.sprite != null) { pic = t.art.sprite; pos = t.art.transform.position; scale = t.art.transform.lossyScale; }
        if (pic == null || cam == null) return;
        float reach = 2f * cam.orthographicSize / Mathf.Max(1, Screen.height) * 2.2f;
        for (int i = 0; i < rim.Count; i++)
        {
            SpriteRenderer rr = rim[i];
            rr.enabled = true;
            rr.sprite = pic;
            rr.flipX = t.art != null && t.picture == null && t.art.flipX;
            rr.transform.position = pos + (Vector3)(RimDirs[i] * reach);
            rr.transform.localScale = scale;
            rr.sortingLayerID = glow.sortingLayerID;
            rr.sortingOrder = glow.sortingOrder + 1;
            rr.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, glowAlpha);
        }
    }

    // Draw the halo right behind the coral's own art, and the sparkles right in front of it.
    void PlaceGlow(Spot t)
    {
        // Halo: just behind the painted corals (and behind the fish), even for the hiding corals,
        // which are drawn in front of the fish. Sparkles: just in front of the coral itself.
        SpriteRenderer art = t.art;
        SpriteRenderer under = behindFish != null ? behindFish : art;
        if (under != null)
        {
            glow.sortingLayerID = under.sortingLayerID;
            glow.sortingOrder = under.sortingOrder - 2;
            if (under.sharedMaterial != null) glow.sharedMaterial = under.sharedMaterial;
        }
        foreach (SpriteRenderer sp in sparkles)
        {
            sp.sortingLayerID = art != null ? art.sortingLayerID : glow.sortingLayerID;
            sp.sortingOrder = (art != null ? art.sortingOrder : glow.sortingOrder) + 1;
            sp.sharedMaterial = glow.sharedMaterial;
        }
    }

    // The F bubble: same pixel bubble as the scene-change wipe, but white, so bubbleColor and
    // readColor show as they are. (The wipe's bubble is blue, and tinting blue yellow gives green.)
    static Sprite markerBubble;
    static Sprite MakeMarkerBubble()
    {
        if (markerBubble != null) return markerBubble;
        const int n = 40;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color fill = Color.white, rim = new Color(0.72f, 0.72f, 0.72f, 1f), clear = new Color(0, 0, 0, 0);
        float c = (n - 1) * 0.5f, radius = n * 0.5f - 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                tex.SetPixel(x, y, d <= radius ? (d > radius - 2.2f ? rim : fill) : clear);
            }
        for (int k = 0; k < 7; k++) tex.SetPixel(9 + k, 29, rim);   // shine, upper left
        for (int k = 0; k < 5; k++) tex.SetPixel(8, 25 + k, rim);
        tex.Apply();
        markerBubble = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return markerBubble;
    }

    // A round halo in a few flat rings (pixel art, not a smooth blur), white so it takes glowColor.
    static Sprite MakeHaloSprite()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                byte a = d < 0.45f ? (byte)200 : d < 0.65f ? (byte)140 : d < 0.82f ? (byte)80 : d < 1f ? (byte)32 : (byte)0;
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // A tiny 5x5 pixel plus-shaped twinkle.
    static Sprite MakeSparkleSprite()
    {
        const int n = 5;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool center = x == 2 && y == 2;
                bool arm = (x == 2 || y == 2);
                px[y * n + x] = new Color32(255, 255, 255, center ? (byte)255 : arm ? (byte)190 : (byte)0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // ------------------------------------------------------------------ catalog
    // C opens the Catalog (the same screen as the main menu) and pauses the game. C or Esc closes it.
    [Header("Catalog")]
    public Key catalogKey = Key.C;
    private CatalogMenu catalogMenu;
    private Text catalogHint;
    private float catalogSavedScale = 1f;
    private float catalogOpenedAt;

    void BuildCatalogHint()
    {
        catalogHint = UIKit.Text("Catalog Hint", canvas.transform, "[C] CATALOG", 16, new Color(1f, 1f, 1f, 0.55f), TextAnchor.LowerLeft);
        RectTransform r = catalogHint.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0f);
        r.sizeDelta = new Vector2(400f, 30f);
        r.anchoredPosition = new Vector2(36f, 28f);
    }

    // Returns true while the catalog is open (so the rest of Update is skipped).
    bool UpdateCatalog()
    {
        Keyboard kb = Keyboard.current;
        if (catalogMenu != null && catalogMenu.IsOpen)
        {
            Time.timeScale = 0f;   // keep it paused even if another effect (slow-motion easing) tries to change it
            if (kb != null && kb[catalogKey].wasPressedThisFrame && Time.unscaledTime - catalogOpenedAt > 0.3f)
                catalogMenu.Close();
            return true;
        }
        bool free = Time.timeScale > 0f && player.inputEnabled && !player.IsDead && !CatalogUI.SwallowsKeys;
        if (free && kb != null && kb[catalogKey].wasPressedThisFrame)
        {
            if (catalogMenu == null)
            {
                catalogMenu = new GameObject("Catalog Menu").AddComponent<CatalogMenu>();
                catalogMenu.transform.SetParent(transform, false);
                catalogMenu.Closed += OnCatalogClosed;
            }
            catalogSavedScale = Time.timeScale;
            Time.timeScale = 0f;
            catalogOpenedAt = Time.unscaledTime;
            AudioManager.Sfx("card_show", 0.7f, 0.02f);
            catalogMenu.Open();
            return true;
        }
        return false;
    }

    void OnCatalogClosed()
    {
        Time.timeScale = catalogSavedScale > 0f ? catalogSavedScale : 1f;
    }

    // ------------------------------------------------------------------ the card
    private GameObject cardRoot;
    private float cardOpenedAt;
    private float savedTimeScale;

    void OpenCard(Spot s)
    {
        bool firstTime = !IsRead(s.kind.key);
        PlayerPrefs.SetInt(PrefKey(s.kind.key), 1);
        PlayerPrefs.Save();
        CardRead?.Invoke(s.kind.key);
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        cardOpenedAt = Time.unscaledTime;
        CatalogUI.CardOpened();   // a Catalog toast on screen steps aside, so this F press isn't read twice
        AudioManager.Sfx("card_show", 0.8f, 0.02f);
        if (firstTime) AudioManager.Sfx("achievement", 0.7f, 0f);

        Canvas c = UIKit.NewCanvas("Coral Card", 300, transform);
        cardRoot = c.gameObject;
        RectTransform root = (RectTransform)c.transform;

        Image dim = UIKit.Image("Dim", root, new Color(0f, 0.03f, 0.08f, 0.65f));
        UIKit.Stretch(dim.rectTransform);

        Image border;
        Image face = UIKit.Box("Panel", root, new Vector2(1200f, 660f), Vector2.zero, UIKit.Navy, 6f, out border);
        RectTransform f = face.rectTransform;

        // Picture, left.
        Image frame = UIKit.Image("Picture Frame", f, new Color(0.08f, 0.2f, 0.36f, 1f));
        UIKit.Center(frame.rectTransform, new Vector2(420f, 420f), new Vector2(-370f, 40f));
        if (s.picture != null)
        {
            Image pic = UIKit.Image("Picture", frame.rectTransform, Color.white);
            pic.sprite = s.picture;
            pic.preserveAspect = true;
            UIKit.Stretch(pic.rectTransform, 18f);
        }

        // Text, right.
        Text title = UIKit.Text("Title", f, s.kind.name.ToUpperInvariant(), 38, UIKit.LightBlue, TextAnchor.MiddleLeft);
        UIKit.Center(title.rectTransform, new Vector2(660f, 56f), new Vector2(190f, 245f));
        Text latin = UIKit.Text("Latin", f, s.kind.latin, 20, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(latin.rectTransform, new Vector2(660f, 30f), new Vector2(190f, 200f));
        // one line: a long kind steps the type down (the pixel font is one size wide per letter)
        Text type = UIKit.Text("Type", f, "TYPE   " + s.kind.type, Mathf.Min(20, 660 / ("TYPE   " + s.kind.type).Length), Color.white, TextAnchor.MiddleLeft);
        UIKit.Center(type.rectTransform, new Vector2(660f, 30f), new Vector2(190f, 150f));
        Text fact = UIKit.Text("Fact", f, s.kind.fact, 22, Color.white, TextAnchor.UpperLeft, true);
        fact.lineSpacing = 1.25f;
        UIKit.Center(fact.rectTransform, new Vector2(660f, 190f), new Vector2(190f, 15f));
        Text threat = UIKit.Text("Threat", f, "MAIN THREAT\n" + s.kind.threat, 20, new Color(1f, 0.6f, 0.55f, 1f), TextAnchor.MiddleLeft, true);
        threat.lineSpacing = 1.4f;                       // label over the words: side by side they broke mid-phrase
        UIKit.Center(threat.rectTransform, new Vector2(660f, 64f), new Vector2(190f, -135f));

        // Footer.
        int count = ReadCount();
        string progress = count >= kinds.Count ? "ALL " + kinds.Count + " CORALS FOUND!" : "DISCOVERED " + count + " / " + kinds.Count;
        Text prog = UIKit.Text("Progress", f, progress, 20, new Color(1f, 0.9f, 0.4f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(prog.rectTransform, new Vector2(520f, 30f), new Vector2(-320f, -280f));
        CloseButton.Add(border.rectTransform, () => { if (cardRoot != null) CloseCard(); });

        if (firstTime)
        {
            Text tag = UIKit.Text("New", f, "NEW!", 26, new Color(1f, 0.9f, 0.4f, 1f));
            UIKit.Center(tag.rectTransform, new Vector2(160f, 40f), new Vector2(-370f, 280f));
            newTag = tag;
        }
        else newTag = null;
    }

    private Text newTag;

    void UpdateCard()
    {
        Time.timeScale = 0f;   // same: stay paused while the coral card is open
        if (newTag != null)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f);
            newTag.color = new Color(1f, 0.9f, 0.4f, pulse);
        }
        if (Time.unscaledTime - cardOpenedAt < 0.3f) return;
        Keyboard kb = Keyboard.current;
        bool close = kb != null && (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame ||
                                    kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                                    kb.spaceKey.wasPressedThisFrame);
        if (close) CloseCard();
    }

    void CloseCard()
    {
        if (cardRoot != null) Destroy(cardRoot);
        cardRoot = null;
        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
        CatalogUI.CardClosed();
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
    }

    void OnDestroy()
    {
        // Never leave the game paused if this goes away with the card open.
        if (cardRoot != null) { Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f; CatalogUI.CardClosed(); }
        if (catalogMenu != null && catalogMenu.IsOpen) Time.timeScale = catalogSavedScale > 0f ? catalogSavedScale : 1f;
    }
}
