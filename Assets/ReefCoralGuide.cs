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
    public Color bubbleColor = new Color(0.55f, 0.82f, 1f, 1f);
    public Color readColor = new Color(0.55f, 0.65f, 0.75f, 1f);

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
    }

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
    static bool IsRead(string key) => PlayerPrefs.GetInt(PrefKey(key), 0) == 1;

    int ReadCount()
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
        BuildCatalogHint();
    }

    void LoadSpots()
    {
        // The two decor tiles, so the card can show the coral exactly as painted on the map.
        Texture2D[] tiles = new Texture2D[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject go = GameObject.Find("ReefMaze_Decor_" + i + "_0");
            SpriteRenderer sr = go != null ? go.GetComponent<SpriteRenderer>() : null;
            if (sr != null && sr.sprite != null) tiles[i] = sr.sprite.texture;
        }

        TextAsset json = Resources.Load<TextAsset>("ReefCorals");
        if (json != null)
        {
            SpotFile file = JsonUtility.FromJson<SpotFile>(json.text);
            foreach (SpotData d in file.spots)
            {
                Kind kind = KindOf(d.type);
                if (kind == null) continue;
                Spot s = new Spot { kind = kind, center = new Vector2(d.x, d.y), size = new Vector2(d.w, d.h) };
                Texture2D tex = d.tile >= 0 && d.tile < tiles.Length ? tiles[d.tile] : null;
                if (tex != null)
                    s.picture = Sprite.Create(tex, new Rect(d.px, d.py, d.pw, d.ph), new Vector2(0.5f, 0.5f), 60f);
                spots.Add(s);
            }
        }

        // The hiding corals placed in the scene.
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
                spots.Add(new Spot
                {
                    kind = fan, center = center, size = size, fromScene = true, live = sr.transform, picture = sr.sprite,
                });
            }
        }
    }

    void BuildMarkers()
    {
        canvas = UIKit.NewCanvas("Coral Markers", 120, transform);
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;
        Sprite bubble = BubbleWipe.MakeBubbleSprite();
        foreach (Spot s in spots)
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
        if (cardRoot != null) { UpdateCard(); return; }
        if (UpdateCatalog()) return;

        bool canInteract = Time.timeScale > 0f && player.inputEnabled && !player.IsDead && !CatalogUI.SwallowsKeys;
        if (catalogHint != null) catalogHint.gameObject.SetActive(canInteract);
        Vector2 p = player.transform.position;
        float now = Time.unscaledTime;
        Spot nearest = null;
        float nearestDist = float.MaxValue;

        foreach (Spot s in spots)
        {
            if (s.root == null) continue;
            bool alive = !s.fromScene || s.live != null;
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
        if (target != null && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            OpenCard(target);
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
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        cardOpenedAt = Time.unscaledTime;
        AudioManager.Sfx("card_show", 0.8f, 0.02f);
        if (firstTime) AudioManager.Sfx("catalog_add", 0.7f, 0f);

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
        Text type = UIKit.Text("Type", f, "TYPE   " + s.kind.type, 20, Color.white, TextAnchor.MiddleLeft, true);
        UIKit.Center(type.rectTransform, new Vector2(660f, 30f), new Vector2(190f, 150f));
        Text fact = UIKit.Text("Fact", f, s.kind.fact, 22, Color.white, TextAnchor.UpperLeft, true);
        fact.lineSpacing = 1.25f;
        UIKit.Center(fact.rectTransform, new Vector2(660f, 190f), new Vector2(190f, 15f));
        Text threat = UIKit.Text("Threat", f, "MAIN THREAT   " + s.kind.threat, 20, new Color(1f, 0.6f, 0.55f, 1f), TextAnchor.MiddleLeft, true);
        UIKit.Center(threat.rectTransform, new Vector2(660f, 30f), new Vector2(190f, -125f));

        // Footer.
        int count = ReadCount();
        string progress = count >= kinds.Count ? "ALL " + kinds.Count + " CORALS FOUND!" : "DISCOVERED " + count + " / " + kinds.Count;
        Text prog = UIKit.Text("Progress", f, progress, 20, new Color(1f, 0.9f, 0.4f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(prog.rectTransform, new Vector2(520f, 30f), new Vector2(-320f, -280f));
        Text close = UIKit.Text("Close", f, "[F] CLOSE", 20, UIKit.LightBlue, TextAnchor.MiddleRight);
        UIKit.Center(close.rectTransform, new Vector2(400f, 30f), new Vector2(400f, -280f));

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
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
    }

    void OnDestroy()
    {
        // Never leave the game paused if this goes away with the card open.
        if (cardRoot != null) Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
        if (catalogMenu != null && catalogMenu.IsOpen) Time.timeScale = catalogSavedScale > 0f ? catalogSavedScale : 1f;
    }
}
