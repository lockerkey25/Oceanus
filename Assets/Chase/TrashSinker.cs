using UnityEngine;

// Trash dropped into the chase from above. It waits above the surface until the camera
// gets close, falls into the water with a splash, then sinks slowly with a sway and
// settles on the floor. Added by ChaseLevel's Trash Rain pattern.
public class TrashSinker : MonoBehaviour
{
    enum State { Waiting, Falling, Sinking, Resting }

    public ChaseLevel level;
    [Tooltip("Starts falling once the right edge of the screen passes this world X.")]
    public float triggerX;
    public float fallGravity = 10f;
    public float sinkSpeed = 0.55f;
    public float swayAmount = 0.2f;
    public float swaySpeed = 2.2f;
    [Tooltip("How hard it pushes the water down when it lands in it.")]
    public float splashStrength = 1.4f;

    private State state = State.Waiting;
    private float vy;
    private float swayPhase;
    private float baseX;
    private float spin;

    void Awake()
    {
        // Drifting in place would fight the fall.
        Trashdrift drift = GetComponent<Trashdrift>();
        if (drift != null) drift.enabled = false;
        swayPhase = Random.value * Mathf.PI * 2f;
        spin = Random.Range(-60f, 60f);
    }

    void Update()
    {
        if (level == null || level.chaseCamera == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 p = transform.position;
        float surface = WaterSurface.SurfaceY(p.x, level.surfaceY);

        switch (state)
        {
            case State.Waiting:
                if (level.chaseCamera.Right > triggerX)
                {
                    state = State.Falling;
                    baseX = p.x;
                }
                return;

            case State.Falling:
                vy -= fallGravity * dt;
                p.y += vy * dt;
                transform.Rotate(0f, 0f, spin * 2f * dt);
                if (p.y < surface)
                {
                    if (WaterSurface.Active != null) WaterSurface.Active.Splash(p.x, vy * 0.3f, 0.3f);
                    vy *= 0.25f;  // the water brakes it hard
                    state = State.Sinking;
                }
                break;

            case State.Sinking:
                vy = Mathf.MoveTowards(vy, -sinkSpeed, 3f * dt);
                p.y += vy * dt;
                swayPhase += swaySpeed * dt;
                p.x = baseX + Mathf.Sin(swayPhase) * swayAmount;
                transform.Rotate(0f, 0f, spin * dt);
                float floor = level.FloorY(p.x) + 0.12f;
                if (p.y <= floor)
                {
                    p.y = floor;
                    state = State.Resting;
                }
                break;

            case State.Resting:
                return;
        }

        transform.position = p;
    }
}
