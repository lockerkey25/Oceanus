using UnityEngine;

// Anything the bar can read a dash cooldown from (both player scripts).
public interface IDashCooldown
{
    float DashCooldownFraction { get; }  // 1 = just dashed, 0 = dash ready
    bool IsDead { get; }
}

// A mini grey bar under the fish that fills up while the dash recharges.
// Put it on the player fish. It builds its own bar object, so it doesn't
// flip, tilt or roll with the fish.
public class DashCooldownBar : MonoBehaviour
{
    [Header("Size & Position")]
    [Tooltip("Width and height of the bar in world units.")]
    public Vector2 size = new Vector2(0.6f, 0.06f);
    [Tooltip("Gap between the bottom of the fish and the bar.")]
    public float gapBelow = 0.1f;

    [Header("Look")]
    public Color backColor = new Color(0.12f, 0.12f, 0.12f, 0.75f);
    public Color fillColor = new Color(0.7f, 0.7f, 0.7f, 1f);
    [Tooltip("Colour the fill flashes when the dash is ready again.")]
    public Color readyColor = Color.white;
    [Tooltip("Hide the bar while the dash is ready.")]
    public bool hideWhenReady = true;
    [Tooltip("Seconds to fade the bar in or out.")]
    public float fadeTime = 0.2f;
    [Tooltip("Seconds the 'ready' flash lasts before the bar fades.")]
    public float readyFlashTime = 0.25f;

    [Header("Drawing Order")]
    public string sortingLayer = "overlay";
    public int sortingOrder = 20;

    private IDashCooldown source;
    private SpriteRenderer fishRenderer;
    private Transform bar;
    private SpriteRenderer back, fill;
    private float alpha;
    private float flash;
    private float lastFraction;

    void Start()
    {
        source = GetComponent<IDashCooldown>();
        if (source == null)
        {
            Debug.LogWarning("DashCooldownBar: put this on the fish that has PlayerMovement or PlayerMovement_chase.");
            enabled = false;
            return;
        }
        fishRenderer = GetComponent<SpriteRenderer>();

        // A plain 1 x 1 unit white square, tinted for the background and the fill.
        Texture2D white = Texture2D.whiteTexture;
        Sprite square = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                                      new Vector2(0.5f, 0.5f), white.width);

        bar = new GameObject("Dash Cooldown Bar").transform;  // not a child, so it doesn't flip or tilt
        back = MakePart("Back", square, sortingOrder);
        fill = MakePart("Fill", square, sortingOrder + 1);
        SetAlpha(0f);
    }

    SpriteRenderer MakePart(string partName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(partName);
        go.transform.SetParent(bar, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return sr;
    }

    void LateUpdate()
    {
        if (bar == null) return;

        float fraction = source.DashCooldownFraction;  // 1 = just dashed, 0 = ready
        float progress = 1f - fraction;                // fills up as the cooldown runs out
        float dt = Time.unscaledDeltaTime;             // keeps animating during slow motion

        // Just became ready: flash
        if (lastFraction > 0f && fraction <= 0f) flash = readyFlashTime;
        lastFraction = fraction;
        flash = Mathf.Max(0f, flash - dt);

        // Fade in while recharging (or flashing), out when ready or dead
        bool show = !source.IsDead && (!hideWhenReady || fraction > 0f || flash > 0f);
        float speed = fadeTime > 0f ? dt / fadeTime : 1f;
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, speed);

        // Sit just under the fish, centred
        Vector3 p = transform.position;
        float bottom = p.y - HalfHeight() - gapBelow - size.y * 0.5f;
        bar.position = new Vector3(p.x, bottom, p.z);

        // Background: full width. Fill: grows from the left edge.
        back.transform.localPosition = Vector3.zero;
        back.transform.localScale = new Vector3(size.x, size.y, 1f);

        float w = size.x * Mathf.Clamp01(flash > 0f ? 1f : progress);
        fill.transform.localPosition = new Vector3(-size.x * 0.5f + w * 0.5f, 0f, 0f);
        fill.transform.localScale = new Vector3(w, size.y, 1f);

        Color f = flash > 0f ? Color.Lerp(fillColor, readyColor, flash / Mathf.Max(0.01f, readyFlashTime)) : fillColor;
        fill.color = new Color(f.r, f.g, f.b, f.a * alpha);
        back.color = new Color(backColor.r, backColor.g, backColor.b, backColor.a * alpha);
    }

    // Half the fish's height, ignoring its tilt, so the bar doesn't bob as it turns
    float HalfHeight()
    {
        if (fishRenderer == null || fishRenderer.sprite == null) return 0.25f;
        return fishRenderer.sprite.bounds.extents.y * Mathf.Abs(transform.lossyScale.y);
    }

    void SetAlpha(float a)
    {
        alpha = a;
        if (back != null) back.color = new Color(backColor.r, backColor.g, backColor.b, backColor.a * a);
        if (fill != null) fill.color = new Color(fillColor.r, fillColor.g, fillColor.b, fillColor.a * a);
    }

    void OnDestroy()
    {
        if (bar != null) Destroy(bar.gameObject);
    }
}