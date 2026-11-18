using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Small effects for the fishing nets: rope bits flying when a net rips, and floating
// "+1 KARMA" text. Built on first use; nothing to set up.
public static class NetFX
{
    public static readonly Color KarmaColor = new Color(1f, 0.86f, 0.32f, 1f);

    static Sprite pixel;

    // Pixel-sized bits of rope bursting outward, sinking and fading.
    public static void RopeBurst(Vector3 center, Color rope, int count, float radius)
    {
        if (pixel == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Rope Bit (generated)" };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 60f);
        }
        GameObject root = new GameObject("Rope Bits");
        root.transform.position = center;
        RopeBits bits = root.AddComponent<RopeBits>();
        for (int i = 0; i < count; i++)
        {
            GameObject b = new GameObject("Bit");
            b.transform.SetParent(root.transform, false);
            Vector2 start = Random.insideUnitCircle * radius * 0.6f;
            b.transform.localPosition = start;
            float len = Random.Range(2f, 5f);
            b.transform.localScale = new Vector3(len, 1.5f, 1f);
            b.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));
            SpriteRenderer sr = b.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = Random.value < 0.3f ? new Color32(32, 34, 189, 255) : (Color)rope;
            sr.sortingLayerName = "shelter";
            sr.sortingOrder = 20;
            bits.Add(b.transform, sr, (start.sqrMagnitude > 0.001f ? start.normalized : Random.insideUnitCircle.normalized) * Random.Range(1.2f, 3f));
        }
    }

    // Floating text that rises and fades (e.g. "+1 KARMA").
    public static void Popup(Vector3 world, string text, Color color)
    {
        NetStruggleUI ui = NetStruggleUI.Get();
        if (ui != null) ui.AddPopup(world, text, color);
    }

    class RopeBits : MonoBehaviour
    {
        readonly List<Transform> t = new List<Transform>();
        readonly List<SpriteRenderer> r = new List<SpriteRenderer>();
        readonly List<Vector2> v = new List<Vector2>();
        readonly List<float> spin = new List<float>();
        float age;

        public void Add(Transform tr, SpriteRenderer sr, Vector2 vel)
        {
            t.Add(tr); r.Add(sr); v.Add(vel); spin.Add(Random.Range(-360f, 360f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            for (int i = 0; i < t.Count; i++)
            {
                v[i] = v[i] * Mathf.Exp(-3f * dt) + Vector2.down * 0.8f * dt;   // water drag, slow sink
                t[i].localPosition += (Vector3)(v[i] * dt);
                t[i].Rotate(0f, 0f, spin[i] * dt);
                Color c = r[i].color;
                c.a = 1f - Mathf.Clamp01((age - 0.5f) / 0.9f);
                r[i].color = c;
            }
            if (age > 1.5f) Destroy(gameObject);
        }
    }
}

// The "mash SPACE" prompt over a caught fish: a keycap that pops on every press and a bar
// that fills toward breaking free. Also shows the karma popups. One per scene, built on use.
public class NetStruggleUI : MonoBehaviour
{
    static NetStruggleUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public Vector2 offset = new Vector2(0f, 110f);   // reference pixels above the fish
    public Color keyOutline = new Color(0.78f, 0.84f, 0.9f, 1f);
    public Color keyFace = new Color(0.17f, 0.2f, 0.25f, 1f);
    public Color keyFacePressed = new Color(0.3f, 0.35f, 0.42f, 1f);
    public Color barFill = new Color(0.55f, 0.85f, 1f, 1f);

    private Canvas canvas;
    private RectTransform root, keycap, barFillRect;
    private Image face;
    private CanvasGroup group;
    private NetTrap net;
    private float pulse, alpha;

    class Pop { public RectTransform rt; public Text text; public Vector3 world; public float age; }
    private readonly List<Pop> pops = new List<Pop>();

    public static NetStruggleUI Get()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("Net Struggle UI");
        instance = go.AddComponent<NetStruggleUI>();
        instance.Build();
        return instance;
    }

    public static void Show(NetTrap trap) { Get().net = trap; }
    public static void Hide(NetTrap trap) { if (instance != null && instance.net == trap) instance.net = null; }
    public static void Pulse() { if (instance != null) instance.pulse = 1f; }

    // The same prompt for something that isn't a NetTrap (the Reef's big final net): follows target,
    // the bar shows fill(). Drawn above that scene's own overlay canvas (sorting order).
    private Transform customTarget;
    private System.Func<float> customFill;
    public static void ShowCustom(Transform target, System.Func<float> fill, int sortingOrder)
    {
        NetStruggleUI ui = Get();
        ui.customTarget = target;
        ui.customFill = fill;
        ui.canvas.sortingOrder = sortingOrder;
    }
    public static void HideCustom()
    {
        if (instance == null) return;
        instance.customTarget = null;
        instance.customFill = null;
        instance.canvas.sortingOrder = 55;
    }

    void Build()
    {
        canvas = UIKit.NewCanvas("Net Struggle Canvas", 55, transform);
        root = UIKit.Rect("Struggle", canvas.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(170f, 80f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        // Keycap like the tutorial cards: light outline, dark face, light label.
        Image outline = UIKit.Image("Key", root, keyOutline);
        UIKit.Center(outline.rectTransform, new Vector2(150f, 48f), new Vector2(0f, 12f));
        keycap = outline.rectTransform;
        face = UIKit.Image("Fill", keycap, keyFace);
        UIKit.Stretch(face.rectTransform, 4f);
        Text label = UIKit.Text("Label", keycap, "SPACE", 18, new Color(0.95f, 0.97f, 1f, 1f));
        UIKit.Stretch(label.rectTransform);

        // Break-free bar under the key.
        Image barBack = UIKit.Image("Bar", root, new Color(0.03f, 0.09f, 0.19f, 0.9f));
        UIKit.Center(barBack.rectTransform, new Vector2(150f, 14f), new Vector2(0f, -24f));
        Image fill = UIKit.Image("Fill", barBack.rectTransform, barFill);
        barFillRect = fill.rectTransform;
        barFillRect.anchorMin = new Vector2(0f, 0f);
        barFillRect.anchorMax = new Vector2(0f, 1f);
        barFillRect.pivot = new Vector2(0f, 0.5f);
        barFillRect.offsetMin = new Vector2(3f, 3f);
        barFillRect.offsetMax = new Vector2(3f, -3f);
    }

    public void AddPopup(Vector3 world, string text, Color color)
    {
        Text t = UIKit.Text("Popup", canvas.transform, text, 26, color);
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.03f, 0.05f, 0.2f, 1f);
        o.effectDistance = new Vector2(3f, -3f);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        t.rectTransform.sizeDelta = new Vector2(400f, 40f);
        pops.Add(new Pop { rt = t.rectTransform, text = t, world = world });
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        bool custom = customTarget != null;
        bool showing = custom || (net != null && net.IsHolding);
        alpha = Mathf.MoveTowards(alpha, showing ? 1f : 0f, 6f * dt);
        group.alpha = alpha;
        pulse = Mathf.MoveTowards(pulse, 0f, 5f * dt);

        if (custom)
        {
            if (ToCanvas(customTarget.position, out Vector2 local)) root.anchoredPosition = local + offset;
            float fill = customFill != null ? Mathf.Clamp01(customFill()) : 0f;
            barFillRect.sizeDelta = new Vector2((150f - 6f) * fill, barFillRect.sizeDelta.y);
        }
        else if (net != null && net.Player != null && net.Player is Object o && o != null)
        {
            if (ToCanvas(net.Player.transform.position, out Vector2 local)) root.anchoredPosition = local + offset;
            float fill = net.StruggleFraction;
            float w = 150f - 6f;
            barFillRect.sizeDelta = new Vector2(w * fill, barFillRect.sizeDelta.y);
        }
        // Pops on every press; between presses it nudges you to keep mashing.
        float idleBlink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
        keycap.localScale = Vector3.one * (1f + 0.25f * pulse + 0.04f * idleBlink);
        face.color = Color.Lerp(keyFace, keyFacePressed, pulse);

        for (int i = pops.Count - 1; i >= 0; i--)
        {
            Pop p = pops[i];
            p.age += dt;
            if (p.rt == null || p.age > 1.6f)
            {
                if (p.rt != null) Destroy(p.rt.gameObject);
                pops.RemoveAt(i);
                continue;
            }
            if (ToCanvas(p.world, out Vector2 at)) p.rt.anchoredPosition = at + new Vector2(0f, 40f + 70f * Mathf.Sqrt(p.age));
            float scale = p.age < 0.12f ? Mathf.Lerp(1.6f, 1f, p.age / 0.12f) : 1f;
            p.rt.localScale = Vector3.one * scale;
            Color c = p.text.color;
            c.a = 1f - Mathf.Clamp01((p.age - 1f) / 0.6f);
            p.text.color = c;
        }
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
