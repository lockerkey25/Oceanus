using UnityEngine;
using UnityEngine.UI;

// Shows the fish's health using your sliced hp sprites (full -> empty).
//
// Smooth mode (default): the EMPTY sprite is drawn as the background and the FULL
// sprite is layered on top, revealed left-to-right by the current HP. The shown HP
// eases toward the real HP, so the bar glides instead of jumping.
//
// Stepped mode (Smooth Fill off): swaps between the discrete state sprites.
[RequireComponent(typeof(Image))]
public class HPBar : MonoBehaviour
{
    [Tooltip("The fish whose health this bar shows. Drag your player fish here.")]
    public FishHealth health;

    [Tooltip("HP state sprites ordered FULL (index 0) to EMPTY (last). Your png sliced into 6.")]
    public Sprite[] states;

    [Header("Smooth Fill")]
    [Tooltip("Glide smoothly between HP values. Off = step between the 6 sprites.")]
    public bool smoothFill = true;

    [Tooltip("How fast the bar catches up to the real HP. Higher = snappier.")]
    public float animationSpeed = 4f;

    [Range(0f, 1f)]
    [Tooltip("Where the red fill starts, as a fraction of the sprite's width (just right of the heart).")]
    public float fillStart = 0.27f;

    [Range(0f, 1f)]
    [Tooltip("Where the red fill ends, as a fraction of the sprite's width (just before the tip).")]
    public float fillEnd = 0.92f;

    [Tooltip("Optional. The Image showing the full bar on top. Left empty, one is created for you.")]
    public Image fillImage;

    [Header("Hunger Pulse")]
    [Tooltip("The bar pulses each time HP drains from hunger, so the loss doesn't feel random.")]
    public bool pulseOnHunger = true;
    [Tooltip("How far the bar shakes, in reference pixels.")]
    public float shakeStrength = 7f;
    [Tooltip("Seconds the shake lasts.")]
    public float pulseTime = 0.35f;
    public Color pulseColor = new Color(1f, 0.55f, 0.45f, 1f);

    // Fired on every hunger pulse. Hook a sound effect here later, e.g. AudioManager.PlayX().
    public event System.Action HungerPulsed;

    private Image image;
    private TideGauge gauge;
    private float pulseStart = -10f;
    private Color baseColor = Color.white, baseFillColor = Color.white;
    private float targetFraction = 1f;
    private float displayedFraction = 1f;

    void Awake()
    {
        image = GetComponent<Image>();

        // If no fish was dragged in, use the one in the scene that has FishHealth.
        if (health == null) health = FindAnyObjectByType<FishHealth>();

        if (smoothFill) SetupSmoothFill();
        if (TideGauge.Enabled)
        {
            // The redrawn gauge covers this bar; the old sprites stay assigned but hidden.
            gauge = TideGauge.Create((RectTransform)transform, () => health != null ? health.Fraction : 0f);
            gauge.owner = health;
            gauge.hungerColor = pulseColor;
            image.enabled = false;
            if (fillImage != null) fillImage.enabled = false;
        }
    }

    void OnEnable()
    {
        if (health != null)
        {
            health.OnHealthChanged += HandleHealthChanged;
            health.OnDamaged += HandleDamaged;
        }
    }

    void OnDisable()
    {
        if (health != null)
        {
            health.OnHealthChanged -= HandleHealthChanged;
            health.OnDamaged -= HandleDamaged;
        }
        if (transform is RectTransform r) r.anchoredPosition -= shakeOffset;
        shakeOffset = Vector2.zero;
    }

    void Start()
    {
        if (health == null)
        {
            Debug.LogWarning("HPBar: no FishHealth assigned. Drag your fish into 'Health'.");
            return;
        }

        // Start already matching the real HP, so there's no animation on load.
        targetFraction = health.Fraction;
        displayedFraction = targetFraction;
        Refresh();
    }

    void Update()
    {
        AnimatePulse();
        if (!smoothFill || fillImage == null) return;

        // Framerate-independent easing toward the real HP.
        // Unscaled time, so the bar still drains to empty while the game over screen
        // has the game paused.
        float t = 1f - Mathf.Exp(-animationSpeed * Time.unscaledDeltaTime);
        displayedFraction = Mathf.Lerp(displayedFraction, targetFraction, t);
        if (Mathf.Abs(displayedFraction - targetFraction) < 0.001f)
            displayedFraction = targetFraction;

        Refresh();
    }

    private void HandleDamaged(float amount, bool fromDecay)
    {
        if (!fromDecay || !pulseOnHunger) return;
        if (pulseStart < 0f || Time.unscaledTime - pulseStart > pulseTime)
        {
            baseColor = image.color;
            if (fillImage != null) baseFillColor = fillImage.color;
        }
        pulseStart = Time.unscaledTime;
        if (gauge != null) gauge.Hunger(1f);
        AudioManager.Sfx("hunger", 0.45f, 0.03f);
        HungerPulsed?.Invoke();
    }

    // Quick shake and red tint, then back to normal.
    private RectTransform rect;
    private Vector2 shakeOffset, shakeApplied;

    private void AnimatePulse()
    {
        if (rect == null) rect = transform as RectTransform;
        if (rect == null) return;

        // Take off last frame's shake. If something else moved the bar since
        // (like the slide-in reveal), its position is already clean.
        if (rect.anchoredPosition == shakeApplied) rect.anchoredPosition -= shakeOffset;
        shakeOffset = Vector2.zero;

        if (pulseStart >= 0f)
        {
            float t = (Time.unscaledTime - pulseStart) / Mathf.Max(0.01f, pulseTime);
            if (t >= 1f)
            {
                pulseStart = -10f;
                image.color = baseColor;
                if (fillImage != null) fillImage.color = baseFillColor;
            }
            else
            {
                float k = (1f - t) * (1f - t);  // hard hit, then settles
                shakeOffset = Random.insideUnitCircle.normalized * shakeStrength * k;
                Color tint = Color.Lerp(baseColor, pulseColor, k);
                image.color = tint;
                if (fillImage != null) fillImage.color = Color.Lerp(baseFillColor, pulseColor, k);
            }
        }

        rect.anchoredPosition += shakeOffset;
        shakeApplied = rect.anchoredPosition;
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetFraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (!smoothFill) Refresh();  // stepped mode updates instantly
    }

    private void SetupSmoothFill()
    {
        if (states == null || states.Length < 2)
        {
            Debug.LogWarning("HPBar: smooth fill needs at least the full and empty sprites. " +
                             "Falling back to stepped mode.");
            smoothFill = false;
            return;
        }

        // Background = empty bar.
        image.sprite = states[states.Length - 1];

        // Create the top layer if none was assigned, stretched to cover this Image exactly.
        if (fillImage == null)
        {
            GameObject go = new GameObject("HP Fill", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);

            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            fillImage = go.GetComponent<Image>();
            fillImage.raycastTarget = false;
            fillImage.preserveAspect = image.preserveAspect;
        }

        // Top layer = full bar, cropped from the left by the fill amount.
        fillImage.sprite = states[0];
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    private void Refresh()
    {
        if (smoothFill && fillImage != null)
        {
            // Map HP onto just the red part of the sprite, so 0 HP stops right after
            // the heart and full HP shows the whole sprite.
            fillImage.fillAmount = displayedFraction >= 0.999f
                ? 1f
                : Mathf.Lerp(fillStart, fillEnd, displayedFraction);
            return;
        }

        if (states == null || states.Length == 0 || image == null) return;

        // Stepped: index 0 is full, last is empty, so higher HP -> lower index.
        int lastIndex = states.Length - 1;
        int index = Mathf.Clamp(Mathf.RoundToInt((1f - targetFraction) * lastIndex), 0, lastIndex);
        image.sprite = states[index];
    }
}
