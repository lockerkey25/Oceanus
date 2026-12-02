using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The combo counter, floating hit text and big banners. One per scene, built on first use.
//
//   ComboMeter.Hit("CLOSE!", worldPos);     // +1 combo: a ding a step higher each time, "x3" pops on screen
//   ComboMeter.End();                       // finish the combo now (e.g. the bird comes back up)
//   ComboMeter.Popup(worldPos, "+1", color) // text that flies up out of the action and fades
//   ComboMeter.Banner("NEW BEST!", color)   // a big title-font word in the middle of the screen
//
// A combo runs out if no hit comes within its window (a shrinking bar under the number shows how long
// is left). It all uses the game's title font (Jersey 10) with the same ink outline as the OCEANUS title.
public class ComboMeter : MonoBehaviour
{
    static ComboMeter instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; Ended = null; }

    // A combo ended: how many hits it had.
    public static event System.Action<int> Ended;
    public static int Count => instance != null ? instance.count : 0;

    public static readonly Color Gold = new Color(1f, 0.86f, 0.32f, 1f);
    public static readonly Color Hot = new Color(1f, 0.45f, 0.3f, 1f);

    [Tooltip("Where the combo sits on screen (0..1 of the screen width and height).")]
    public Vector2 anchor = new Vector2(0.84f, 0.66f);
    [Tooltip("Sound of each hit; it goes up a semitone per hit.")]
    public string dingSound = "ui_select";
    public float dingVolume = 0.75f;
    [Tooltip("Hits needed before the counter shows (a single hit only gets its floating text).")]
    public int showFrom = 2;

    Canvas canvas;
    RectTransform root, barFill;
    Text number, caption;
    CanvasGroup group;
    int count, shown;
    float window, left, pop, alpha, tick;
    string label = "";

    class Floater { public RectTransform rt; public Text text; public Vector3 world; public bool screen; public float age, life, rise, size; }
    readonly List<Floater> floaters = new List<Floater>();

    static ComboMeter Get()
    {
        if (instance != null) return instance;
        instance = new GameObject("Combo Meter").AddComponent<ComboMeter>();
        instance.Build();
        return instance;
    }

    // ------------------------------------------------------------------ API

    public static void Hit(string what, Vector3 world, float windowSeconds = 3f, Color? color = null)
    {
        ComboMeter m = Get();
        m.count++;
        m.label = what;
        m.window = Mathf.Max(0.5f, windowSeconds);
        m.left = m.window;
        m.pop = 1f;
        int step = Mathf.Min(m.count - 1, 14);
        AudioManager.SfxPitched(m.dingSound, m.dingVolume, Mathf.Pow(2f, step / 12f));   // up a semitone a hit
        Popup(world, what, color ?? Gold, 54 + Mathf.Min(m.count, 6) * 4);
    }

    // Ends the combo now. Returns how many hits it had.
    public static int End()
    {
        if (instance == null || instance.count == 0) return 0;
        int n = instance.count;
        instance.count = 0;
        instance.left = 0f;
        Ended?.Invoke(n);
        return n;
    }

    public static void Popup(Vector3 world, string text, Color color, int size = 52)
    {
        Get().AddFloater(text, color, size, world, false, 1.1f);
    }

    public static void Banner(string text, Color color, int size = 150)
    {
        Get().AddFloater(text, color, size, Vector3.zero, true, 2.2f);
    }

    // ------------------------------------------------------------------ build

    void Build()
    {
        canvas = UIKit.NewCanvas("Combo Canvas", 60, transform);
        root = UIKit.Rect("Combo", canvas.transform);
        root.anchorMin = root.anchorMax = anchor;
        root.sizeDelta = new Vector2(360f, 220f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        number = TitleText("Number", root, "x2", 150, Color.white);
        number.rectTransform.anchoredPosition = new Vector2(0f, 30f);
        caption = TitleText("Caption", root, "COMBO", 46, Gold);
        caption.rectTransform.anchoredPosition = new Vector2(0f, -52f);

        Image back = UIKit.Image("Timer", root, new Color(0.03f, 0.09f, 0.19f, 0.85f));
        UIKit.Center(back.rectTransform, new Vector2(200f, 12f), new Vector2(0f, -88f));
        Image fill = UIKit.Image("Fill", back.rectTransform, Gold);
        barFill = fill.rectTransform;
        barFill.anchorMin = new Vector2(0f, 0f);
        barFill.anchorMax = new Vector2(1f, 1f);
        barFill.offsetMin = new Vector2(2f, 2f);
        barFill.offsetMax = new Vector2(-2f, -2f);
    }

    static Text TitleText(string name, Transform parent, string content, int size, Color color)
    {
        Text t = UIKit.Text(name, parent, content, size, color);
        t.font = UIKit.TitleFont();
        t.rectTransform.sizeDelta = new Vector2(900f, size * 1.2f);
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(size / 30f, -size / 30f);
        Shadow s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0f, 0f, 0f, 0.55f);
        s.effectDistance = new Vector2(0f, -size / 14f);
        return t;
    }

    void AddFloater(string text, Color color, int size, Vector3 world, bool screen, float life)
    {
        Text t = TitleText("Popup", canvas.transform, text, size, color);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        floaters.Add(new Floater { rt = t.rectTransform, text = t, world = world, screen = screen, life = life, size = size, rise = screen ? 0f : 90f });
        Place(floaters[floaters.Count - 1]);
    }

    // ------------------------------------------------------------------ update

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        bool paused = Time.timeScale <= 0f;

        if (count > 0 && !paused)
        {
            left -= Time.deltaTime > 0f ? dt : 0f;
            if (left <= 0f) End();
        }
        // The number counts up to the real count (one step at a time, quickly) rather than jumping.
        tick -= dt;
        if (shown < count && tick <= 0f) { shown++; tick = 0.05f; }
        if (count == 0) shown = 0;

        bool show = count >= showFrom;
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, (show ? 10f : 3f) * dt);
        group.alpha = alpha;
        pop = Mathf.MoveTowards(pop, 0f, 6f * dt);
        if (show)
        {
            number.text = "x" + Mathf.Max(shown, 1);
            caption.text = string.IsNullOrEmpty(label) ? "COMBO" : label;
            barFill.anchorMax = new Vector2(Mathf.Clamp01(left / Mathf.Max(0.01f, window)), 1f);
            float urgent = left < 1f ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 30f) : 0f;   // blinks as it runs out
            barFill.GetComponent<Image>().color = Color.Lerp(Gold, Hot, urgent);
        }
        float s = (1f + 0.4f * pop * pop + Mathf.Min(count, 10) * 0.012f) * 0.62f;     // a smaller counter
        root.localScale = new Vector3(s, s, 1f);
        root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(pop * 20f) * 6f * pop);

        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            Floater f = floaters[i];
            f.age += dt;
            if (f.rt == null || f.age > f.life)
            {
                if (f.rt != null) Destroy(f.rt.gameObject);
                floaters.RemoveAt(i);
                continue;
            }
            Place(f);
        }
    }

    void Place(Floater f)
    {
        float k = f.age;
        if (f.screen)
            f.rt.anchoredPosition = new Vector2(0f, 120f + 30f * k);
        else if (ToCanvas(f.world, out Vector2 at))
            f.rt.anchoredPosition = at + new Vector2(0f, 50f + f.rise * Mathf.Sqrt(k));
        float punch = k < 0.12f ? Mathf.Lerp(1.8f, 1f, k / 0.12f) : 1f;      // slams in big, settles
        f.rt.localScale = Vector3.one * punch;
        Color c = f.text.color;
        c.a = 1f - Mathf.Clamp01((k - (f.life - 0.45f)) / 0.45f);
        f.text.color = c;
    }

    bool ToCanvas(Vector3 world, out Vector2 local)
    {
        local = Vector2.zero;
        Camera cam = Camera.main;
        if (cam == null || canvas == null) return false;
        Vector3 screen = cam.WorldToScreenPoint(world);
        return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, screen, null, out local);
    }
}
