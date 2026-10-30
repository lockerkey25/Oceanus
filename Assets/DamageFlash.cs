using UnityEngine;

// Flashes the fish red for a moment whenever it takes damage (e.g. eating trash).
// Put this on the same object as FishHealth. It tints every SpriteRenderer on the
// fish (and its children), then fades back to the original colours.
[RequireComponent(typeof(FishHealth))]
public class DamageFlash : MonoBehaviour
{
    [Tooltip("Colour the fish flashes when hurt.")]
    public Color flashColor = new Color(1f, 0.25f, 0.25f, 1f);

    [Tooltip("How long the flash takes to fade back to normal, in seconds.")]
    public float flashDuration = 0.3f;

    [Tooltip("Also flash when HP drains from hunger over time. Off by default so the " +
             "fish doesn't blink every few seconds.")]
    public bool flashOnDecay = false;

    private FishHealth health;
    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private float timer;

    void Awake()
    {
        health = GetComponent<FishHealth>();

        // Remember each sprite's normal colour so we can fade back to it.
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            baseColors[i] = renderers[i].color;
    }

    void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
    }

    void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        RestoreColors();  // never leave the fish stuck red
    }

    private void HandleDamaged(float amount, bool fromDecay)
    {
        if (fromDecay && !flashOnDecay) return;
        timer = flashDuration;  // restart the flash, even if one is already playing
    }

    void Update()
    {
        if (timer <= 0f) return;

        timer -= Time.deltaTime;

        // 1 at the moment of the hit, fading to 0 as the flash ends.
        float strength = flashDuration > 0f ? Mathf.Clamp01(timer / flashDuration) : 0f;
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].color = Color.Lerp(baseColors[i], flashColor, strength);
    }

    private void RestoreColors()
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = baseColors[i];
    }
}
