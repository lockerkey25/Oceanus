using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The Coral Reef's sub-goals (Resources/Quests.txt), one at a time: a single mint diamond marks where
// the current one is, over the spot when it is on screen and at the screen edge, with a pointer, when it
// is not. Doing it ticks it off and brings up the next. One already done on the way (a coral read before
// it was asked for) is skipped, so the marker always leads somewhere new. They guide; they don't block
// the stage.
public class ReefQuests : MonoBehaviour
{
    static readonly Color Mint = new Color(0.55f, 0.97f, 0.86f, 1f);

    struct Goal { public string what, arg, words; }
    readonly List<Goal> goals = new List<Goal>();
    int at;
    bool between;
    int asked = -1;                       // the goal the player has been shown
    PlayerMovement fish;
    ReefCoralGuide guide;
    Camera cam;
    RectTransform canvas, marker, diamond, pointer;
    CanvasGroup group;
    Text words;
    // What has been done this session (kept through TRY AGAIN; a new game starts over).
    static readonly HashSet<string> read = new HashSet<string>();
    static bool hidden;
    bool fishPage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        read.Clear();
        hidden = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (SceneFlow.IsMainMenu(scene.name)) { read.Clear(); hidden = false; }
        if (scene.name != SceneFlow.Game || SceneFlow.Endless) return;
        new GameObject("Reef Quests").AddComponent<ReefQuests>();
    }

    void OnEnable() => ReefCoralGuide.CardRead += OnRead;
    void OnDisable() => ReefCoralGuide.CardRead -= OnRead;

    void Start()
    {
        TextAsset file = Resources.Load<TextAsset>("Quests");
        if (file != null)
            foreach (string raw in file.text.Split('\n'))
            {
                string line = raw.Trim();
                int bar = line.IndexOf('|');
                if (line.StartsWith("#") || bar < 0) continue;
                string[] c = line.Substring(0, bar).Trim().Split(':');
                goals.Add(new Goal { what = c[0], arg = c.Length > 1 ? c[1] : "", words = line.Substring(bar + 1).Trim() });
            }
        fish = FindAnyObjectByType<PlayerMovement>();
        cam = Camera.main;
        if (goals.Count == 0 || fish == null || cam == null) { Destroy(gameObject); return; }
        Build();
    }

    void Build()
    {
        Canvas c = UIKit.NewCanvas("Quest Marker", 121, transform);      // just above the coral bubbles
        c.pixelPerfect = false;
        canvas = (RectTransform)c.transform;
        marker = UIKit.Rect("Marker", canvas);
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;
        group = marker.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image edge = UIKit.Image("Diamond", marker, UIKit.Ink);
        diamond = edge.rectTransform;
        diamond.sizeDelta = new Vector2(34f, 34f);
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image face = UIKit.Image("Face", diamond, Mint);
        UIKit.Stretch(face.rectTransform, 5f);
        // A little coral on it (the trapped-fish pointer wears a fish), turned back upright.
        Image glyph = UIKit.Image("Coral", face.rectTransform, Color.white);
        glyph.sprite = CoralIcon();
        glyph.preserveAspect = true;
        UIKit.Center(glyph.rectTransform, new Vector2(17f, 17f), Vector2.zero);
        glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image arrow = UIKit.Image("Pointer", marker, Mint);
        arrow.sprite = FishPointer.Arrow(Mint);       // the same pulsing triangle as the trapped-fish pointer
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(22f, 22f);
        words = UIKit.Text("Words", marker, "", 18, Color.white);
        UIKit.Center(words.rectTransform, new Vector2(520f, 30f), new Vector2(0f, 44f));
        Outline o = words.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
        find = PointerIcon(words, FindPixels);           // a magnifying glass: go and find it
    }

    Image find;
    static readonly string[] FindPixels =
    {
        "..kkkkk......",
        ".kwwwwwk.....",
        "kwwkkkwwk....",
        "kwk...kwk....",
        "kwk...kwk....",
        "kwk...kwk....",
        "kwwkkkwwk....",
        ".kwwwwwk.....",
        "..kkkkkwk....",
        "......kwwk...",
        ".......kwwk..",
        "........kwwk.",
        ".........kk..",
    };

    // A little one-colour pixel picture that rides to the left of a pointer's words (see Beside). k outline, w white.
    public static Image PointerIcon(Text words, string[] rows)
    {
        int w = rows[0].Length, h = rows.Length;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[y][x];
                t.SetPixel(x, h - 1 - y, c == 'k' ? UIKit.Ink : c == 'w' ? Color.white : Color.clear);
            }
        t.Apply();
        Image image = UIKit.Image("Icon", words.rectTransform, Color.white);
        image.sprite = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        UIKit.Center(image.rectTransform, new Vector2(w * 2f, h * 2f), Vector2.zero);
        return image;
    }

    // The words at height y over the marker, with their icon (if it shows) just left of them, the pair centred.
    public static void Beside(Text words, Image icon, float y)
    {
        const float Gap = 8f;
        float wide = icon.enabled ? icon.rectTransform.sizeDelta.x : 0f;
        words.rectTransform.anchoredPosition = new Vector2(icon.enabled ? (wide + Gap) * 0.5f : 0f, y);
        icon.rectTransform.anchoredPosition = new Vector2(-(words.preferredWidth * 0.5f + Gap + wide * 0.5f), 0f);
    }

    static readonly string[] CoralPixels =
    {
        "k...k...k..",
        "ok..ok.ok..",
        "ok.kok.ko..",
        ".okokk.ok..",
        "..kook.ok..",
        "...kkokok..",
        "....kook...",
        "....kook...",
        "..kkkookkk.",
    };

    public static Sprite CoralIconSprite() => CoralIcon();

    static Sprite CoralIcon()
    {
        int w = CoralPixels[0].Length, h = CoralPixels.Length;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = CoralPixels[y][x];
                t.SetPixel(x, h - 1 - y, c == 'k' ? new Color32(32, 34, 189, 255) : c == 'o' ? new Color32(236, 92, 96, 255) : new Color32(0, 0, 0, 0));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    static bool AlreadyDone(Goal g) =>
        (g.what == "read" && (g.arg == "any" ? read.Count > 0 : read.Contains(g.arg))) || (g.what == "hide" && hidden);

    void OnRead(string kind)
    {
        read.Add(kind);
        if (!between && at < goals.Count && goals[at].what == "read" && (goals[at].arg == "any" || goals[at].arg == kind))
            StartCoroutine(Done());
    }

    IEnumerator Done()
    {
        between = true;
        words.text = "DONE!";
        AudioManager.Sfx("achievement", 0.4f, 0f);
        for (float t = 0f; t < 1.4f; t += Time.unscaledDeltaTime)
        {
            diamond.localScale = Vector3.one * (1f + Mathf.Sin(Mathf.Clamp01(t * 3f) * Mathf.PI) * 0.7f);
            yield return null;
        }
        diamond.localScale = Vector3.one;
        group.alpha = 0f;
        at++;
        between = false;
    }

    // Where the current goal is. False if there's nowhere to point.
    Vector2 centre;                                           // the middle of the thing the marker is about
    bool Where(Goal g, out Vector2 spot, out float lift)
    {
        Vector2 from = fish.transform.position;
        spot = from;
        lift = 0.6f;
        if (g.what == "reach")
        {
            string[] n = g.arg.Split(',');
            if (n.Length < 2 || !float.TryParse(n[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(n[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return false;
            spot = new Vector2(x, y);
            centre = spot;
            return true;
        }
        if (guide == null) guide = FindAnyObjectByType<ReefCoralGuide>();
        if (guide == null) return false;
        if (!guide.Nearest(g.what == "hide" ? "seafan" : g.arg, from, out spot, out Vector2 size)) return false;
        lift = size.y * 0.5f + 1.15f;                       // above the coral's F bubble
        centre = spot;
        return true;
    }

    void Update()
    {
        if (group == null) return;
        if (ShelterZones.Contains(fish.transform.position) && fish.inputEnabled) hidden = true;
        // Past anything done before it was ever asked for (without fuss: it is done).
        while (!between && at < goals.Count && at != asked && AlreadyDone(goals[at])) { at++; group.alpha = 0f; }
        if (at >= goals.Count) { group.alpha = 0f; return; }
        bool playing = fish.inputEnabled && !fish.IsDead && Time.timeScale > 0f;
        if (playing && !fishPage) { fishPage = true; Catalog.Discover("mcfish", null, true); }      // fallback (quiet): the achievement itself pops at the end of escape_spirit
        group.alpha = Mathf.MoveTowards(group.alpha, playing ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        if (!playing) return;
        Goal g = goals[at];
        if (!Where(g, out Vector2 spot, out float lift)) { if (!between) at++; return; }
        Vector2 here = fish.transform.position;
        if (!between)
        {
            asked = at;
            words.text = g.words;
            if ((g.what == "hide" && ShelterZones.Contains(here)) || (g.what == "reach" && Vector2.Distance(here, spot) < 4f))
            {
                if (g.what == "reach") { group.alpha = 0f; at++; return; }   // the open sea is a lure: no cheer, no DONE!, it just goes
                StartCoroutine(Done());
            }
        }

        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 4f;
        Vector2 aim = Point(cam, canvas, marker, pointer, new Vector2(spot.x, spot.y + lift), centre, bob, 190f, 120f, 300f);
        find.enabled = !between && g.what == "read";
        Beside(words, find, aim.y > 0.3f ? -44f : 44f);     // under it when the triangle points up
    }

    // Places a quest marker, the same way for all of them. While its object is on screen the badge rides above it (at
    // `above`) and the pulsing triangle points down at the object's middle; off screen the badge waits at the edge with
    // the triangle toward it. side / bottom / top: the margins at the edge, in 1080-tall pixels (top clears the gauge).
    // Returns the way the triangle points.
    public static Vector2 Point(Camera cam, RectTransform canvas, RectTransform marker, RectTransform arrow, Vector2 above,
                                Vector2 middleOfIt, float bob, float side, float bottom, float top)
    {
        float k = Screen.height / 1080f, wide = Screen.width, tall = Screen.height;
        Vector2 target = cam.WorldToScreenPoint(middleOfIt);
        Vector2 pos = cam.WorldToScreenPoint(above);
        if (target.x > 0f && target.x < wide && target.y > 0f && target.y < tall)
        {
            pos.x = Mathf.Clamp(pos.x, 70f * k, wide - 70f * k);
            // kept under the HUD where it can be, but always above the thing itself
            pos.y = Mathf.Max(Mathf.Min(pos.y, tall - top * k), Mathf.Min(target.y + 90f * k, tall - 70f * k));
        }
        else
        {
            Vector2 middle = new Vector2(wide, tall) * 0.5f, dir = target - middle;
            float tx = Mathf.Abs(dir.x) > 0.001f ? ((dir.x > 0f ? wide - side * k : side * k) - middle.x) / dir.x : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.001f ? ((dir.y > 0f ? tall - top * k : bottom * k) - middle.y) / dir.y : float.MaxValue;
            pos = middle + dir * Mathf.Min(1f, Mathf.Min(tx, ty));
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pos, null, out Vector2 local);
        marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, target, null, out Vector2 at);
        Vector2 toward = at - marker.anchoredPosition;
        Vector2 aim = toward.sqrMagnitude > 1f ? toward.normalized : Vector2.down;
        arrow.anchoredPosition = aim * (44f + bob);
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);
        return aim;
    }
}
