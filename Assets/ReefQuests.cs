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
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(5f, 22f);     // a thin line
        words = UIKit.Text("Words", marker, "", 18, Color.white);
        UIKit.Center(words.rectTransform, new Vector2(520f, 30f), new Vector2(0f, 44f));
        Outline o = words.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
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
                StartCoroutine(Done());
        }

        Vector3 screen = cam.WorldToScreenPoint(new Vector3(spot.x, spot.y + lift, 0f));
        float k = Screen.height / 1080f;
        float left = 190f * k, right = Screen.width - 190f * k, bottom = 120f * k, top = Screen.height - 300f * k;   // clear of the gauge
        bool onScreen = screen.x > left && screen.x < right && screen.y > bottom && screen.y < top;
        Vector2 middle = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 pos = screen, aim = Vector2.down;
        if (!onScreen)
        {
            Vector2 dir = (Vector2)screen - middle;
            float tx = Mathf.Abs(dir.x) > 0.001f ? ((dir.x > 0f ? right : left) - middle.x) / dir.x : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > 0.001f ? ((dir.y > 0f ? top : bottom) - middle.y) / dir.y : float.MaxValue;
            pos = middle + dir * Mathf.Min(1f, Mathf.Min(tx, ty));
            aim = dir.normalized;
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pos, null, out Vector2 local);
        marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        words.rectTransform.anchoredPosition = new Vector2(0f, aim.y > 0.3f ? -44f : 44f);     // under it when it points up
        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 4f;
        float len = 22f;
        if (onScreen)
        {
            // Straight at the middle of the thing: a thin line from the diamond that reaches toward its centre.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, cam.WorldToScreenPoint(new Vector3(centre.x, centre.y, 0f)), null, out Vector2 target);
            Vector2 toward = target - local;
            if (toward.magnitude > 30f) { aim = toward.normalized; len = Mathf.Clamp(toward.magnitude - 44f, 18f, 150f); }
        }
        pointer.sizeDelta = new Vector2(5f, len);
        pointer.anchoredPosition = aim * (26f + len * 0.5f + bob * 0.5f);
        pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);
    }
}
