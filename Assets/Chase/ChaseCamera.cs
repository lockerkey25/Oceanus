using UnityEngine;

// Camera for the shark chase. It scrolls right on its own at Speed, keeps a fixed
// vertical framing (seafloor up to a strip of sky), zooms smoothly and shakes.
// Left / Right / Top / Bottom are the screen edges without the shake, which is what
// gameplay (the fish's limits, the shark) should use.
[DefaultExecutionOrder(-50)]  // moves before the fish, water and shark read its edges
[RequireComponent(typeof(Camera))]
public class ChaseCamera : MonoBehaviour
{
    [Header("Framing")]
    [Tooltip("Height the camera looks at during the chase.")]
    public float baseY = 1.25f;
    [Tooltip("The bottom of the screen never goes below this (keeps the view above the bottom of the ground art).")]
    public float minBottom = -1.9f;
    [Tooltip("Orthographic size the camera eases toward. Bigger = zoomed out.")]
    public float size = 3f;
    [Tooltip("Seconds to settle on a new size. Uses real time, so it also works while the game is paused.")]
    public float zoomTime = 0.6f;

    [Header("Scroll")]
    [Tooltip("Current scroll speed in units per second. Set by the ChaseDirector.")]
    public float speed;

    [Header("Follow the fish (playtest: the camera should move with the scene)")]
    [Tooltip("How much the camera rises and dips with the fish (0 = fixed height, 1 = fully centred on it).")]
    [Range(0f, 1f)] public float followFish = 0.35f;
    [Tooltip("Seconds to catch up. Higher = floatier.")]
    public float followTime = 0.45f;
    [Tooltip("The top of the screen never goes above this (keeps a strip of sky, not a sky full of nothing).")]
    public float maxTop = 5.2f;
    private Transform fish;
    private float followY, followVel;

    [Header("Close-up")]
    [Tooltip("0 = normal chase framing, 1 = centered on Focus Point (used for the intro close-up).")]
    [Range(0f, 1f)] public float focusWeight;
    public Vector2 focusPoint;

    private Camera cam;
    private float baseX;
    private Vector2 center;
    private float zoomVelocity;
    private float shakeStrength, shakeTimeLeft, shakeDuration;
    private float seed;

    public Camera Cam => cam;
    public Vector2 Center => center;
    public float HalfHeight => cam.orthographicSize;
    public float HalfWidth => cam.orthographicSize * cam.aspect;
    public float Left => center.x - HalfWidth;
    public float Right => center.x + HalfWidth;
    public float Top => center.y + HalfHeight;
    public float Bottom => center.y - HalfHeight;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        baseX = transform.position.x;
        seed = Random.value * 100f;
        Frame();
    }

    void Update()
    {
        baseX += speed * Time.deltaTime;
        if (followFish > 0f)
        {
            if (fish == null) { var p = FindAnyObjectByType<PlayerMovement_chase>(); if (p != null) fish = p.transform; }
            float want = fish != null ? (fish.position.y - baseY) * followFish : 0f;
            followY = Mathf.SmoothDamp(followY, want, ref followVel, Mathf.Max(0.05f, followTime), Mathf.Infinity, Time.deltaTime);
        }
        else followY = 0f;

        float realDt = Time.unscaledDeltaTime;
        cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, size, ref zoomVelocity,
                                                Mathf.Max(0.01f, zoomTime), Mathf.Infinity, realDt);
        Frame();

        Vector2 shake = Vector2.zero;
        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= realDt;
            float k = Mathf.Clamp01(shakeTimeLeft / shakeDuration);
            float amount = shakeStrength * k * k;  // strong at first, then settles
            float t = Time.unscaledTime * 28f;
            shake = new Vector2(Mathf.PerlinNoise(seed, t) - 0.5f, Mathf.PerlinNoise(seed + 9.1f, t) - 0.5f) * (2f * amount);
        }

        transform.position = new Vector3(center.x + shake.x, center.y + shake.y, transform.position.z);
    }

    void Frame()
    {
        float h = cam.orthographicSize;
        float y = Mathf.Min(baseY + followY, maxTop - h);           // gentle follow, but keep the sky strip
        Vector2 c = new Vector2(baseX, Mathf.Max(y, minBottom + h));
        if (focusWeight > 0f)
        {
            Vector2 f = new Vector2(focusPoint.x, Mathf.Max(focusPoint.y, minBottom + h));
            c = Vector2.Lerp(c, f, focusWeight);
        }
        center = c;
    }

    // Shake the screen. A stronger shake replaces a weaker one that's still going.
    public void Shake(float strength, float duration)
    {
        float current = shakeTimeLeft > 0f ? shakeStrength * Mathf.Pow(shakeTimeLeft / shakeDuration, 2f) : 0f;
        if (strength < current) return;
        shakeStrength = strength;
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeTimeLeft = shakeDuration;
    }

    // Jump the scroll position (used when placing the start of the level).
    public void SetScrollX(float x)
    {
        baseX = x;
        Frame();
    }

    // Snap the zoom instantly instead of easing.
    public void SetSizeImmediate(float orthographicSize)
    {
        size = orthographicSize;
        if (cam == null) cam = GetComponent<Camera>();
        cam.orthographicSize = orthographicSize;
        zoomVelocity = 0f;
        Frame();
    }
}
