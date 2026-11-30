using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// RuneScape-style floating numbers over the fish whenever its HP changes:
//   - "-15" in red for damage, "+10" in green for healing,
//   - the cause written smaller right after it on the same line, same colour ("Trash", "Microplastic", "Hunger", "Food", ...),
//   - it pops in, floats up a little and fades. Several at once spread out side by side.
// FishHealth adds this to itself automatically, so there is nothing to set up. The cause
// comes from whoever changed the HP (FishHealth.Heal / Damage with a cause string).
[RequireComponent(typeof(FishHealth))]
public class HpPopups : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Number and cause text for damage.")]
    public Color damageColor = new Color(1f, 0.22f, 0.2f, 1f);
    [Tooltip("Number and cause text for healing.")]
    public Color healColor = new Color(0.35f, 0.95f, 0.35f, 1f);
    [Tooltip("Number and cause text for damage the turtle's shield took (Oceanus stage).")]
    public Color shieldColor = new Color(0.45f, 0.8f, 1f, 1f);
    [Tooltip("Dark edge round the text so it reads over water and rock.")]
    public Color outlineColor = new Color(32f / 255f, 34f / 255f, 189f / 255f, 0.95f);
    [Tooltip("Size of the number, in reference pixels (1080 tall screen).")]
    public int numberSize = 24;
    public int causeSize = 14;
    [Tooltip("Space each popup takes, in reference pixels (used to spread popups that show at once).")]
    public Vector2 popupSize = new Vector2(150f, 34f);

    [Header("Motion")]
    [Tooltip("Seconds each popup stays.")]
    public float lifetime = 1.3f;
    [Tooltip("Height above the fish's centre where popups appear, in world units.")]
    public float headOffset = 0.5f;
    [Tooltip("How far a popup floats up over its life, in world units.")]
    public float rise = 0.55f;
    [Tooltip("Changes with the same cause this close together (seconds) add up into one popup.")]
    public float mergeWindow = 0.15f;

    class Pop
    {
        public RectTransform root;
        public CanvasGroup group;
        public Text label;
        public float age, amount;
        public string causeText;
        public float slot;
        public Color color;
    }

    private FishHealth health;
    private Canvas canvas;
    private RectTransform canvasRect;
    private readonly List<Pop> pops = new List<Pop>();

    void OnEnable()
    {
        health = GetComponent<FishHealth>();
        if (health != null) health.OnHpChangedBy += Show;
    }

    void OnDisable()
    {
        if (health != null) health.OnHpChangedBy -= Show;
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Show(float delta, string cause) => Show(delta, cause, delta < 0f ? damageColor : healColor);

    // Damage the shield soaked up (the turtle): same popup, in the shield colour, "(SHIELD)" after the cause.
    public void ShowShield(float damage, string cause)
    {
        if (damage <= 0f) return;
        Show(-damage, (string.IsNullOrEmpty(cause) ? "Hit" : cause) + " (Shield)", shieldColor);
    }

    // Shield coming back (the turtle's jellyfish).
    public void ShowShieldGain(float amount, string cause)
    {
        if (amount <= 0f) return;
        Show(amount, (string.IsNullOrEmpty(cause) ? "Food" : cause) + " (Shield)", shieldColor);
    }

    void Show(float delta, string cause, Color c)
    {
        if (Mathf.Approximately(delta, 0f)) return;
        if (string.IsNullOrEmpty(cause)) cause = delta > 0f ? "Heal" : "Hurt";

        // Same cause, same direction, a moment ago: add to that popup instead of stacking a new one.
        foreach (Pop p in pops)
            if (p.age < mergeWindow && p.causeText == cause && Mathf.Sign(p.amount) == Mathf.Sign(delta) && p.color == c)
            {
                p.amount += delta;
                p.label.text = Label(p.amount, p.causeText);
                return;
            }

        EnsureCanvas();
        Pop pop = new Pop { amount = delta, causeText = cause, color = c };
        pop.root = UIKit.Rect("HP Popup", canvas.transform);
        pop.root.anchorMin = pop.root.anchorMax = new Vector2(0.5f, 0.5f);
        pop.root.sizeDelta = popupSize;
        pop.group = pop.root.gameObject.AddComponent<CanvasGroup>();
        pop.group.blocksRaycasts = false;
        pop.group.interactable = false;

        // One line: the number, then the cause in smaller letters, both in the damage/heal (or shield) colour.
        pop.label = UIKit.Text("Label", pop.root, Label(delta, cause), numberSize, c);
        pop.label.supportRichText = true;
        UIKit.Center(pop.label.rectTransform, new Vector2(400f, 40f), Vector2.zero);
        AddOutline(pop.label, 2f);

        // Spread popups that are up at the same time: centre, left, right, further left...
        int young = 0;
        foreach (Pop p in pops) if (p.age < lifetime * 0.6f) young++;
        int k = young % 5;
        pop.slot = k == 0 ? 0f : (k % 2 == 1 ? -1f : 1f) * ((k + 1) / 2) * (popupSize.x * 0.85f);

        pops.Add(pop);
        Place(pop);
    }

    void LateUpdate()
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            Pop p = pops[i];
            p.age += Time.unscaledDeltaTime;
            float t = p.age / Mathf.Max(0.01f, lifetime);
            if (t >= 1f || p.root == null)
            {
                if (p.root != null) Destroy(p.root.gameObject);
                pops.RemoveAt(i);
                continue;
            }
            Place(p);
        }
    }

    void Place(Pop p)
    {
        Camera cam = Camera.main;
        if (cam == null || canvasRect == null) return;
        float t = Mathf.Clamp01(p.age / Mathf.Max(0.01f, lifetime));
        float up = rise * (1f - (1f - t) * (1f - t));                      // eases out
        Vector3 world = transform.position + Vector3.up * (headOffset + up);
        Vector3 sp = cam.WorldToScreenPoint(world);
        if (sp.z < 0f) { p.group.alpha = 0f; return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
        p.root.anchoredPosition = local + new Vector2(p.slot, 0f);

        float popIn = p.age < 0.1f ? Mathf.Lerp(1.35f, 1f, p.age / 0.1f) : 1f; // a little punch when it appears
        p.root.localScale = Vector3.one * popIn;
        p.group.alpha = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
    }

    void EnsureCanvas()
    {
        if (canvas != null) return;
        canvas = UIKit.NewCanvas("HP Popups", 115);   // root canvas, so the fish flipping can't mirror it
        canvas.pixelPerfect = false;
        canvasRect = (RectTransform)canvas.transform;
    }

    static string Format(float amount)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(amount)));
        return (amount < 0f ? "-" : "+") + n;
    }

    string Label(float amount, string cause) =>
        Format(amount) + " <size=" + causeSize + ">" + cause.ToUpperInvariant() + "</size>";

    void AddOutline(Text text, float distance)
    {
        Outline o = text.gameObject.AddComponent<Outline>();
        o.effectColor = outlineColor;
        o.effectDistance = new Vector2(distance, -distance);
    }
}
