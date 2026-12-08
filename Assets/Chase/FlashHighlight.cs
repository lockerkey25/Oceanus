using UnityEngine;

// Makes an object blink red and pulse to point it out (the tutorial uses it on trash).
// Removes itself afterwards (or when you Destroy the component) and restores the
// original look.
//   FlashHighlight.Flash(someObject, 3f);                    // 3 seconds
//   var f = FlashHighlight.Flash(someObject, 0f, 1.2f, true); // until destroyed, works while paused
public class FlashHighlight : MonoBehaviour
{
    public Color flashColor = new Color(1f, 1f, 0f, 1f);
    [Tooltip("Seconds it flashes. 0 or less = keeps flashing until the component is destroyed.")]
    public float duration = 3f;
    [Tooltip("Blinks per second.")]
    public float rate = 1.2f;
    [Tooltip("How much bigger it gets at the peak of each blink.")]
    public float pulse = 0.18f;
    [Tooltip("Keep flashing while the game is paused.")]
    public bool unscaledTime;

    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private int[] baseLayers, baseOrders;
    private bool raised;

    // Draw the object on top of everything on this sorting layer (e.g. above a dimmed
    // screen) until the flash ends.
    public void BringToFront(string sortingLayer, int sortingOrder)
    {
        if (renderers == null) return;
        if (!raised)
        {
            baseLayers = new int[renderers.Length];
            baseOrders = new int[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                baseLayers[i] = renderers[i].sortingLayerID;
                baseOrders[i] = renderers[i].sortingOrder;
            }
            raised = true;
        }
        foreach (SpriteRenderer r in renderers)
        {
            if (r == null) continue;
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = sortingOrder;
        }
    }
    private Vector3 baseScale;
    private float time;

    public static FlashHighlight Flash(GameObject target, float seconds, float blinksPerSecond = 1.2f, bool whilePaused = false, Color? color = null)
    {
        if (target == null) return null;
        FlashHighlight f = target.GetComponent<FlashHighlight>();
        if (f == null) f = target.AddComponent<FlashHighlight>();
        if (color.HasValue) f.flashColor = color.Value;
        f.duration = seconds;
        f.rate = blinksPerSecond;
        f.unscaledTime = whilePaused;
        f.time = 0f;
        return f;
    }

    // Objects being flashed right now (ItemOutlines asks every frame; a set is cheaper than TryGetComponent).
    static readonly System.Collections.Generic.HashSet<GameObject> flashing = new System.Collections.Generic.HashSet<GameObject>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetFlashing() => flashing.Clear();
    public static bool IsFlashing(GameObject go) => go != null && flashing.Contains(go);

    void Awake()
    {
        flashing.Add(gameObject);
        // Every sprite on this object and its children, except the coloured outline copies
        // (ItemOutlines), which would otherwise blink and jump to the front with the item.
        var all = new System.Collections.Generic.List<SpriteRenderer>();
        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>())
            if (r.gameObject.name != "Outline") all.Add(r);
        renderers = all.ToArray();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
        baseScale = transform.localScale;
    }

    // LateUpdate, so it applies after scripts that flip the sprite (like trash drifting).
    void LateUpdate()
    {
        time += unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        bool forever = duration <= 0f;
        if (!forever && time >= duration)
        {
            Destroy(this);  // OnDestroy restores the look
            return;
        }

        float fadeOut = forever ? 1f : Mathf.Clamp01((duration - time) / 0.5f);
        // Starts fully red, then blinks: 1 = red, 0 = normal.
        float wave = (Mathf.Cos(time * rate * Mathf.PI * 2f) * 0.5f + 0.5f) * fadeOut;

        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = Color.Lerp(baseColors[i], flashColor, wave);

        float s = 1f + pulse * wave;
        Vector3 current = transform.localScale;  // keep whichever way it's currently facing
        transform.localScale = new Vector3(Mathf.Sign(current.x) * Mathf.Abs(baseScale.x) * s, baseScale.y * s, baseScale.z);
    }

    void OnDestroy() { flashing.Remove(gameObject); Restore(); }

    void Restore()
    {
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            renderers[i].color = baseColors[i];
            if (raised)
            {
                renderers[i].sortingLayerID = baseLayers[i];
                renderers[i].sortingOrder = baseOrders[i];
            }
        }
        raised = false;
        Vector3 current = transform.localScale;
        transform.localScale = new Vector3(Mathf.Sign(current.x) * Mathf.Abs(baseScale.x), baseScale.y, baseScale.z);
    }
}
