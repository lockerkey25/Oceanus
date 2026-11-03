using UnityEngine;
// Shows a special sprite on the fish for a moment when it dashes.
// Auto-added by DashCooldownBar, so there is nothing to set up in the scene.
// To swap the art: replace Assets/Resources/Fish/fish_dash.png (or drag a Sprite into
// "Dash Sprite" on this component to override it).
public class FishDashSprite : MonoBehaviour
{
    [Tooltip("Optional. Leave empty to use Resources/Fish/fish_dash.")]
    public Sprite dashSprite;
    [Tooltip("Seconds the dash sprite stays on after a dash starts.")]
    public float showTime = 0.5f;

    private IDashCooldown source;
    private SpriteRenderer sr;
    private int last;
    private float until = -1f;

    void Start()
    {
        source = GetComponent<IDashCooldown>();
        sr = GetComponent<SpriteRenderer>();
        if (dashSprite == null) dashSprite = Resources.Load<Sprite>("Fish/fish_dash");
        if (source == null || sr == null || dashSprite == null) { enabled = false; return; }
        last = source.DashCount;
    }

    void LateUpdate()
    {
        int n = source.DashCount;
        if (n != last) until = Time.time + showTime;   // a dash began
        last = n;
        if (!source.IsDead && Time.time < until) sr.sprite = dashSprite;  // after the Animator, so it wins
    }
}
