using UnityEngine;
using UnityEngine.InputSystem;

// The bird of the Overfishing stage. It flies forward on its own (the camera does the moving);
// Space makes it swoop down into the water along a parabola and back up, so it can catch fish.
//   - Underwater, let go of Space and press it again to dive down again from there (deeper each time, down to
//     Re-Dive Floor). Each one uses some BREATH, so you can keep diving until the breath runs out.
//   - Each swoop costs stamina (the bar under the bird), which refills while flying.
//   - Hunger drains its health, like the fish (FishHealth). Catching fish is the only way to eat.
//   - Swooping through an oil slick oils it: it turns dark, flaps slower, tires faster and swoops
//     shallower. A clean swoop washes some oil off.
// It implements IDashCooldown, so the same stamina bar the fish uses (DashCooldownBar) works.
// BirdStage builds and drives it.
[DefaultExecutionOrder(100)]   // after BirdStage has moved the camera this frame
public class BirdController : MonoBehaviour, IDashCooldown
{
    [Header("Flight")]
    public float flyHeight = 1.7f;
    public float bobAmount = 0.12f;
    [Tooltip("The bird stays this far in from the middle of the screen (negative = left).")]
    public float screenOffsetX = -4.2f;
    [Header("Swoop (the parabola)")]
    [Tooltip("Where the water is entered, in world Y: the near edge of the water surface, seen in perspective.")]
    public float surfaceY = -1.9f;
    public float diveBottomY = -6.6f;      // deeper water: fish live at all depths now
    public float diveTime = 1.55f;
    [Tooltip("How far forward the bird travels during a swoop (it arcs forward and back).")]
    public float forwardLunge = 1.3f;
    [Header("Stamina (shown as DIVES pips under the HP bar: one pip = one swoop)")]
    public float staminaMax = 100f;
    public float diveCost = 100f / 3f;      // exactly three swoops when full
    public float regenPerSecond = 22f;      // one pip back in about 1.5 s
    [Header("Hold underwater (BREATH)")]
    [Tooltip("Keep holding Space at the bottom of a swoop to stay underwater this many seconds at most.")]
    public float breathMax = 1.6f;
    [Tooltip("Breath back per second while flying.")]
    public float breathRegen = 0.55f;
    [Tooltip("A Space press this soon before a swoop is possible is remembered.")]
    public float inputBuffer = 0.25f;
    [Header("Oil")]
    public float oilPerDive = 38f;
    [Tooltip("How much a swoop through clean water washes off.")]
    public float washPerCleanDive = 25f;
    public float oilFadePerSecond = 2f;
    public Color oiledColor = new Color(0.16f, 0.14f, 0.18f, 1f);
    [Header("Death")]
    [Tooltip("When it dies the bird plunges into the water, comes back up and floats. Where its middle comes to rest against the surface line (negative = under it).")]
    public float deadFloatOffset = -0.6f;       // was 0.12 (sitting on top): now it lies in the sea, just under the waves
    [Tooltip("Angle the dead bird settles at while floating (degrees, negative = nose down).")]
    public float deadFloatAngle = -18f;
    [Header("Animation")]
    public float frameTime = 0.1f;
    [Tooltip("Which frame is shown while swooping (0-based; the 4th frame is 3).")]
    public int diveFrame = 3;

    // ---- read by the stage and the UI ----
    public Sprite[] frames;
    public bool inputEnabled = true;
    public bool IsDead { get; private set; }
    public bool IsDiving => diving;
    public bool IsUnderwater { get; private set; }
    public float Oiled01 => Mathf.Clamp01(oiled / 100f);
    public float Stamina01 => Mathf.Clamp01(stamina / staminaMax);
    public float Breath01 => Mathf.Clamp01(breath / Mathf.Max(0.01f, breathMax));
    public bool IsHolding => holding;
    [System.NonSerialized] public bool waitAtBottom;   // tutorial: stay at the bottom of the swoop until SPACE is held
    public int DivesFull => Mathf.FloorToInt(stamina / Mathf.Max(0.01f, diveCost) + 1e-3f);   // ready swoops
    public float NextDive01 => (stamina % Mathf.Max(0.01f, diveCost)) / Mathf.Max(0.01f, diveCost);   // the pip refilling
    public float DashCooldownFraction => 1f - Stamina01;       // IDashCooldown: 1 = just used, 0 = ready
    public int DashCount => dives;
    public Vector2 Velocity { get; private set; }

    // pos, true when entering the water, true when the water there is oily
    public System.Action<Vector2, bool, bool> WaterCrossed;
    public System.Action DiveStarted;
    // Dived again from underwater (Space released and pressed again).
    public System.Action ReDived;
    [Header("Dive again underwater")]
    [Tooltip("Underwater, releasing Space and pressing it again dives down again from there. Uses breath, not dive pips.")]
    public bool reDive = true;
    [Tooltip("How far below where the bird is now a dive-again goes (at least down to the normal swoop bottom).")]
    public float reDiveDrop = 1.1f;
    [Tooltip("The deepest a dive-again can go, below the normal swoop bottom.")]
    public float reDiveFloor = 1.2f;
    [Tooltip("Breath (seconds) each dive-again uses.")]
    public float reDiveBreath = 0.3f;
    private bool releasedSinceDive;
    private float curDepth = 1f;   // this swoop's depth (a dive-again makes it deeper)
    private float dxBias;          // keeps the sideways swoop smooth when a dive-again restarts the arc

    private SpriteRenderer sr;
    private FishHealth health;
    private float stamina, oiled, breath;
    private bool holding;
    private bool diving, crossedDown, crossedUp, oilyEntry;
    private float diveT, animTime, bufferTimer, flash, deadVy, deadAngle;
    private int dives;
    private float lastY;
    private bool deadFloating, plunged;
    private float deadFloatT, deadBob;
    [Tooltip("How strongly the water pushes the plunging body back up (lower = it goes deeper).")]
    public float buoyancy = 20f;
    private OilSurface oil;

    public void Init(Sprite[] birdFrames, OilSurface oilSurface, FishHealth h)
    {
        frames = birdFrames;
        oil = oilSurface;
        health = h;
        sr = GetComponent<SpriteRenderer>();
        stamina = staminaMax;
        breath = breathMax;
        health.OnDied += Die;
        health.OnDamaged += (amount, fromDecay) => flash = 1f;
        health.controlOverride = () => inputEnabled && !IsDead;
        lastY = flyHeight;
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= Die;
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        diving = false;
        deadVy = 0.5f;
        AudioManager.PlayDied();
    }

    float CamX => Camera.main != null ? Camera.main.transform.position.x : 0f;

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || sr == null) return;
        Keyboard kb = Keyboard.current;

        // ---- input and stamina ----
        bool paused = Time.timeScale < 0.01f;
        if (!IsDead && !paused && inputEnabled && kb != null && kb.spaceKey.wasPressedThisFrame) bufferTimer = inputBuffer;
        else bufferTimer -= dt;
        if (!IsUnderwater) breath = Mathf.Min(breathMax, breath + breathRegen * dt);
        if (!diving && !IsDead)
        {
            float regen = regenPerSecond * (1f - 0.6f * Oiled01);
            stamina = Mathf.Min(staminaMax, stamina + regen * dt);
            if (bufferTimer > 0f && inputEnabled && stamina >= diveCost) StartDive();
        }
        oiled = Mathf.Max(0f, oiled - oilFadePerSecond * dt);
        flash = Mathf.MoveTowards(flash, 0f, 3f * dt);

        // ---- movement ----
        float y, dx = 0f, tilt = 0f;
        if (IsDead)
        {
            // Falls nose first, plunges under (or is already under, if it died mid-swoop), and the water
            // pushes it back up to float there.
            float floatY = surfaceY + deadFloatOffset;
            if (!deadFloating)
            {
                if (!plunged && lastY > surfaceY)
                {
                    deadVy -= 9f * dt;
                    y = lastY + deadVy * dt;
                    deadAngle = Mathf.MoveTowards(deadAngle, -80f, 220f * dt);
                    if (y <= surfaceY)
                    {
                        plunged = true;
                        WaterCrossed?.Invoke(new Vector2(transform.position.x, surfaceY), true, oil != null && oil.IsOilAt(transform.position.x));
                    }
                }
                else
                {
                    plunged = true;
                    deadVy += (floatY - lastY) * buoyancy * dt;
                    deadVy *= Mathf.Exp(-2.8f * dt);                                       // the water drags
                    y = lastY + deadVy * dt;
                    deadAngle = Mathf.MoveTowards(deadAngle, deadVy < -1f ? -70f : deadFloatAngle, 90f * dt);
                    if (Mathf.Abs(y - floatY) < 0.05f && Mathf.Abs(deadVy) < 0.4f) { deadFloating = true; deadBob = floatY - y; }
                }
                tilt = deadAngle;
            }
            else
            {
                deadFloatT += dt;
                deadBob = Mathf.MoveTowards(deadBob, 0.03f, 0.25f * dt);                 // the plop settles into a gentle bob
                y = floatY - Mathf.Cos(deadFloatT * 4f) * deadBob;
                deadAngle = Mathf.MoveTowards(deadAngle, deadFloatAngle, 140f * dt);
                tilt = deadAngle + Mathf.Sin(deadFloatT * 1.7f) * 4f;                    // rocks on the waves
            }
            dx = 0f;
        }
        else if (diving)
        {
            // Dive again: Space let go since this dive began, and pressed again while under the water.
            if (kb != null && !kb.spaceKey.isPressed) releasedSinceDive = true;
            if (reDive && inputEnabled && !paused && !waitAtBottom && releasedSinceDive && kb != null && kb.spaceKey.wasPressedThisFrame &&
                crossedDown && !crossedUp && lastY < surfaceY && breath > 0f)
                ReDive();
            // Hold Space at the bottom of the swoop to stay underwater while there's breath.
            // Holding works from the bottom of the swoop for as long as the bird is still underwater, so
            // letting go on the way down and pressing again still catches it (it stays at that depth).
            bool holdKey = inputEnabled && kb != null && kb.spaceKey.isPressed && !paused;
            bool stillUnder = crossedDown && !crossedUp && lastY < surfaceY;
            holding = holdKey && diveT >= 0.5f && stillUnder && breath > 0f;
            if (holding) breath = Mathf.Max(0f, breath - dt);
            else if (waitAtBottom && diveT >= 0.5f && stillUnder && breath > 0f) diveT = 0.5f;   // tutorial: wait for the hold
            else diveT += dt / diveTime;
            float u = Mathf.Clamp01(diveT);
            float depth = curDepth;                                                      // set when the swoop starts
            y = flyHeight - depth * 4f * u * (1f - u);                                   // the parabola
            dxBias = Mathf.MoveTowards(dxBias, 0f, 1.2f * dt);
            dx = forwardLunge * Mathf.Sin(Mathf.PI * u) + dxBias;
            float vy = -depth * 4f * (1f - 2f * u) / diveTime;
            tilt = Mathf.Clamp(vy * 4f, -50f, 40f);
            float worldX = CamX + screenOffsetX + dx;
            if (!crossedDown && y <= surfaceY)
            {
                crossedDown = true;
                oilyEntry = oil != null && oil.IsOilAt(worldX);
                if (oilyEntry) oiled = Mathf.Min(100f, oiled + oilPerDive);
                else oiled = Mathf.Max(0f, oiled - washPerCleanDive);
                WaterCrossed?.Invoke(new Vector2(worldX, surfaceY), true, oilyEntry);
            }
            if (crossedDown && !crossedUp && u > 0.5f && y >= surfaceY)
            {
                crossedUp = true;
                WaterCrossed?.Invoke(new Vector2(worldX, surfaceY), false, oilyEntry);
            }
            if (holding || (waitAtBottom && diveT == 0.5f)) y += Mathf.Sin(Time.time * 5f) * 0.05f;   // treading water
            if (u >= 1f) { diving = false; holding = false; y = flyHeight; }
        }
        else
        {
            y = flyHeight + Mathf.Sin(Time.time * 2.2f) * bobAmount;
            tilt = Mathf.Sin(Time.time * 2.2f + 1f) * 4f;
        }
        Velocity = new Vector2(0f, (y - lastY) / dt);
        lastY = y;
        IsUnderwater = y < surfaceY;
        transform.position = new Vector3(CamX + screenOffsetX + dx, y, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, tilt);

        // ---- look ----
        if (!IsDead) animTime += dt / (1f + Oiled01 * 0.9f);                                          // oiled wings flap slower
        if (frames != null && frames.Length > 0)
        {
            // Dead: always the same picture, the first one, whatever it was doing.
            int index = IsDead ? 0 : diving ? Mathf.Min(diveFrame, frames.Length - 1) : Mathf.FloorToInt(animTime / frameTime) % frames.Length;
            sr.sprite = frames[Mathf.Max(0, index)];
        }
        Color c = Color.Lerp(Color.white, oiledColor, Oiled01 * 0.9f);
        if (flash > 0f) c = Color.Lerp(c, new Color(1f, 0.35f, 0.3f, 1f), flash * 0.7f);
        if (IsDead)
        {
            c = Color.Lerp(c, new Color(0.5f, 0.5f, 0.55f, 1f), 0.5f);
            // Under the line it takes the water's blue, so it reads as in the sea and not laid over it.
            c = Color.Lerp(c, new Color(0.2f, 0.4f, 0.68f, 1f), 0.45f * Mathf.Clamp01((surfaceY + 0.1f - transform.position.y) / 0.6f));
        }
        sr.color = c;
    }

    float NormalDepth => (flyHeight - diveBottomY) * (1f - 0.25f * Oiled01);     // oil makes the swoop shallower

    // Dives down again from where the bird is: a new, deeper parabola through this point, so it heads down to
    // a new bottom (Re-Dive Drop below here, at least the normal bottom, at most Re-Dive Floor below it) and
    // then comes up. Costs breath.
    void ReDive()
    {
        float normalBottom = flyHeight - NormalDepth;
        float floor = normalBottom - reDiveFloor * (1f - 0.25f * Oiled01);
        float bottom = Mathf.Max(floor, Mathf.Min(lastY - reDiveDrop, normalBottom));
        if (bottom >= lastY - 0.05f) return;                                          // already at the floor
        curDepth = flyHeight - bottom;
        float h = Mathf.Clamp01((flyHeight - lastY) / Mathf.Max(0.01f, curDepth));   // 4u(1-u) at this height
        float newT = (1f - Mathf.Sqrt(1f - h)) * 0.5f;                                // back on the way down
        dxBias += forwardLunge * (Mathf.Sin(Mathf.PI * Mathf.Clamp01(diveT)) - Mathf.Sin(Mathf.PI * newT));
        diveT = newT;
        breath = Mathf.Max(0f, breath - reDiveBreath);
        bufferTimer = 0f;
        releasedSinceDive = false;
        holding = false;
        dives++;
        AudioManager.PlayDash();
        ReDived?.Invoke();
    }

    void StartDive()
    {
        releasedSinceDive = false;
        diving = true;
        diveT = 0f;
        curDepth = NormalDepth;
        dxBias = 0f;
        crossedDown = crossedUp = false;
        stamina -= diveCost;
        bufferTimer = 0f;
        dives++;
        AudioManager.PlayDash();
        DiveStarted?.Invoke();
    }
}
