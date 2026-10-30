using UnityEngine;

// Smoothly follows a target (your fish) so the camera glides after it instead of
// snapping. Put this on the Main Camera and drag the fish into 'target'.
// Works together with ParallaxDepth: as this camera moves, the depth layers
// separate and the scene reads as 3D.
//
// The negative execution order makes this run BEFORE ParallaxDepth's LateUpdate,
// so the parallax layers react to the camera's final position this same frame
// (no one-frame lag).
[DefaultExecutionOrder(-100)]
public class CameraFollow : MonoBehaviour
{
    [Tooltip("What the camera follows. Drag your fish (PlayerMovement) here.")]
    public Transform target;

    [Tooltip("How quickly the camera catches up. Higher = tighter, lower = more lazy drift.")]
    public float smoothness = 5f;

    [Tooltip("Offset from the target, e.g. sit a little above it. Z is kept from the camera.")]
    public Vector2 offset = Vector2.zero;

    [Header("Optional bounds")]
    [Tooltip("Stop the camera leaving a rectangle (so it never shows past your world edges).")]
    public bool useBounds = false;
    public Vector2 minPosition;
    public Vector2 maxPosition;

    private float fixedZ;

    void Start()
    {
        // Keep the camera's original Z; in 2D the camera sits back on -Z and moving
        // it in Z would zoom/clip, so we only ever follow on X and Y.
        fixedZ = transform.position.z;

        if (target == null)
            Debug.LogWarning("CameraFollow: no target assigned. Drag your fish into 'target'.");
    }

    // LateUpdate runs after the fish has moved this frame, so the camera follows the
    // fish's final position and never lags a frame behind or jitters.
    void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = new Vector3(
            target.position.x + offset.x,
            target.position.y + offset.y,
            fixedZ);

        if (useBounds)
        {
            desired.x = Mathf.Clamp(desired.x, minPosition.x, maxPosition.x);
            desired.y = Mathf.Clamp(desired.y, minPosition.y, maxPosition.y);
        }

        // Framerate-independent smoothing: eases toward the target a consistent
        // amount per second regardless of how fast the game is running.
        float t = 1f - Mathf.Exp(-smoothness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desired, t);
    }
}
