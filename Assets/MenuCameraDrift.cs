using UnityEngine;

// Slow "observatory" camera for the main menu: glides back and forth across the
// level and bobs gently, staying inside the camera bounds.
[RequireComponent(typeof(Camera))]
public class MenuCameraDrift : MonoBehaviour
{
    [Tooltip("Area the camera stays inside (the level's CameraBounds).")]
    public Collider2D bounds;
    [Tooltip("Seconds for one full trip left to right and back.")]
    public float period = 120f;
    [Range(0f, 1f)]
    [Tooltip("Where in the trip it starts. 0 = far left, 0.5 = far right.")]
    public float startPhase = 0.2f;
    public float bobAmount = 0.12f;
    public float bobPeriod = 9f;

    private Camera cam;
    private float baseY;

    void Start()
    {
        cam = GetComponent<Camera>();
        baseY = transform.position.y;
    }

    void LateUpdate()
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;

        float minX = transform.position.x, maxX = transform.position.x;
        float minY = float.MinValue, maxY = float.MaxValue;
        if (bounds != null)
        {
            Bounds b = bounds.bounds;
            minX = b.min.x + halfW; maxX = b.max.x - halfW;
            if (minX > maxX) minX = maxX = b.center.x;
            minY = b.min.y + halfH; maxY = b.max.y - halfH;
            if (minY > maxY) minY = maxY = b.center.y;
        }

        // Ease in and out at each end, like a slow pan.
        float k = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * (Time.time / Mathf.Max(1f, period) + startPhase));
        float x = Mathf.Lerp(minX, maxX, k);
        float y = Mathf.Clamp(baseY + Mathf.Sin(2f * Mathf.PI * Time.time / Mathf.Max(0.1f, bobPeriod)) * bobAmount, minY, maxY);
        transform.position = new Vector3(x, y, transform.position.z);
    }
}
