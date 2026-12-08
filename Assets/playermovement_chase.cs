using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement_chase : MonoBehaviour, IDashCooldown, INetCatchable
{
    public float speed = 2f;

    [Header("Border")]
    public string terrainTag = "terrain";

    [Header("Screen Limit")]
    [Tooltip("The chase camera. Leave empty to find it automatically. With no chase camera, there's no limit.")]
    public ChaseCamera chaseCamera;
    [Range(0f, 1f)]
    [Tooltip("Furthest right the fish can swim when not dashing, as a fraction of the screen width (0 = left edge, 1 = right edge).")]
    public float maxScreenFraction = 0.6f;
    [Tooltip("Roughly how long the fish takes to ease back to the limit after a dash carried it past (seconds).")]
    public float returnTime = 0.4f;
    [Tooltip("How quickly the leftover dash momentum is braked once the dash ends. Lower = longer glide past the line.")]
    public float returnBrake = 12f;

    [Header("Eating")]
    public string foodTag = "Food";
    public float growthPerFood = 0.03f;  // subtle grow per food; set to 0 for no growth
    public float maxFoodScale = 1.6f;    // how big the fish can get
    public int foodEaten = 0;

    [Header("Health: Food & Trash")]
    [Tooltip("HP restored per food eaten.")]
    public float healPerFood = 15f;
    [Tooltip("HP lost per trash eaten.")]
    public float damagePerTrash = 15f;

    [Header("Death")]
    [Tooltip("Animator on the fish. Leave empty to use the one on this object.")]
    public Animator animator;
    [Tooltip("Name of the Trigger parameter in the Animator that starts the death animation.")]
    public string deathTrigger = "Die";
    [Tooltip("Seconds it takes to roll over belly-up.")]
    public float deathRollTime = 0.6f;
    [Tooltip("Seconds the dead fish takes to float to the surface, from any depth. " +
             "The game over menu waits a little longer than this.")]
    public float deathFloatTime = 1.3f;

    [Header("Trash")]
    public string trashTag = "Trash";
    public float shrinkPerTrash = 0.03f; // subtle shrink per trash; set to 0 for no shrink
    public float minTrashScale = 0.6f;   // how small the fish can get
    public int trashEaten = 0;

    [Header("Floating")]
    public float floatAmplitude = 0.0003f;  // how far up/down it bobs
    public float floatFrequency = 0.5f;     // bobs per second

    [Header("Dash")]
    public float dashSpeed = 8f;        // speed during the dash (distance = speed x duration)
    public float dashDuration = 0.15f;  // how long the dash lasts
    public float dashCooldown = 0.5f;   // wait time before dashing again
    [Tooltip("How quickly you can steer the dash by holding a direction (0 = locked straight, higher = curves faster).")]
    public float dashSteerStrength = 6f;
    [Range(0f, 1f)]
    [Tooltip("Scales how much of a dash's upward speed carries out of the water. Lower = shorter leaps.")]
    public float airDashUpwardScale = 0.5f;

    [Header("Inertia")]
    public float acceleration = 5f;   // how quickly the fish reaches full speed
    public float deceleration = 3f;   // how quickly it slows when you let go (lower = more drift)

    [Header("Out of Water")]
    [Tooltip("Master switch. Leave OFF to swim freely everywhere. Turn ON once you've set " +
             "Water Level Y to the real surface, so the fish arcs under gravity above it.")]
    public bool enableGravityAboveWater = false;
    [Tooltip("World Y of the ocean surface. Above this the fish is airborne and gravity takes over. " +
             "Also where the fish floats to when it dies.")]
    public float waterLevelY = 3.095151f;
    [Tooltip("How strongly gravity pulls the fish down while it's above the surface.")]
    public float gravity = 20f;
    [Tooltip("How much swim control you keep in the air (0 = none, arc only; 1 = full control).")]
    [Range(0f, 1f)] public float airControl = 0.05f;
    [Tooltip("Terminal fall speed so the fish doesn't plummet unrealistically fast.")]
    public float maxFallSpeed = 15f;

    [Header("Facing")]
    public bool spriteFacesRight = true;  // untick if your fish art faces left

    [Header("Swim Rotation")]
    public bool tiltWhileSwimming = true;
    public float maxTiltAngle = 40f;      // most the nose can pitch up/down, in degrees
    public float tiltSmoothTime = 0.15f;  // roughly how long the tilt takes to catch up (lower = snappier)

    private Vector3 basePosition;
    private Vector3 dashDirection;
    private Vector3 velocity;
    private float dashTimer;
    private float cooldownTimer;
    [Header("Double Dash")]
    [Tooltip("Allow two dashes in a row. The cooldown after the pair is twice as long, so overall it is no easier than single dashes.")]
    public bool doubleDash = true;
    [Tooltip("Seconds after the first dash in which a second dash is allowed.")]
    public float doubleDashWindow = 0.6f;
    private float comboTimer;
    private bool comboReady;
    private float cooldownMax;
    private int dashCount;
    [Tooltip("A Space press this soon before the dash is ready is remembered and fires the moment it is, so quick presses don't get lost.")]
    public float dashBufferTime = 0.25f;
    private float dashBufferTimer;
    private float size;
    private int facing = 1;       // 1 = right, -1 = left
    private float tiltAngle;      // current z rotation, in degrees
    private float tiltVelocity;   // used internally by SmoothDampAngle
    private FishHealth health;    // HP system on this fish (optional)
    private bool isDead;
    private float deathTimer;
    private float deathStartTilt;
    private float deathStartY;
    private float deathRadius;      // body size for wall checks, measured before the roll shrinks the collider
    private bool deathBlocked;      // the body hit rock on the way up: it stays put and bobs
    private bool wasAirborne;
    const float SurfaceBand = 0.03f;  // world units of slack around the surface

    // ---- Hooks for scripted levels (the shark chase). Defaults leave the fish unchanged. ----

    // Extra world motion added on top of swimming, e.g. the auto-scroll carrying the fish along.
    [System.NonSerialized] public Vector2 carrierVelocity;

    // Optional rule that keeps the fish inside an area (applied after every move).
    [System.NonSerialized] public System.Func<Vector2, Vector2> constrainPosition;

    // When false, WASD and Space are ignored (cutscenes, tutorial prompts).
    [System.NonSerialized] public bool inputEnabled = true;

    // When false, Space does nothing (the chase turns this on at the dash lesson).
    [System.NonSerialized] public bool dashEnabled = true;

    // Always face right, even while backing up (fleeing a chaser from the left).
    [System.NonSerialized] public bool lockFacingRight;
    // Scripted: while facing is locked, look back to the left instead (the shark is heard behind).
    [System.NonSerialized] public bool lookBack;

    public bool IsDead => isDead;
    public float Radius => TerrainBlocker.RadiusOf(this);
    public bool IsDashing => dashTimer > 0f;

    // Caught in a fishing net (NetTrap): while set, WASD and Space do nothing and the net
    // decides where the fish is. Null = free.
    [System.NonSerialized] public System.Func<Vector2, Vector2> heldInNet;
    public System.Func<Vector2, Vector2> HeldInNet { get => heldInNet; set => heldInNet = value; }
    public bool InputEnabled => inputEnabled;

    // NEW: how much dash cooldown is left, for the cooldown bar (1 = just dashed, 0 = ready)
    public float DashCooldownFraction
    {
        get
        {
            float max = cooldownMax > 0f ? cooldownMax : dashCooldown;
            return max > 0f ? Mathf.Clamp01(cooldownTimer / max) : 0f;
        }
    }
    public int DashCount => dashCount;

    // Fired when a dash starts (bubbles, effects).
    public event System.Action Dashed;
    // Fired when the fish eats something: where it was, and true for food / false for trash.
    public event System.Action<Vector2, bool> Ate;

    // Puts the fish somewhere, at rest (the end of a scripted move).
    public void Place(Vector2 spot)
    {
        basePosition = new Vector3(spot.x, spot.y, transform.position.z);
        velocity = Vector3.zero;
        dashTimer = 0f;
        wasAirborne = false;
        transform.position = basePosition;
    }

    // Starts a dash in the given direction, as if Space was pressed.
    public void ForceDash(Vector2 direction)
    {
        if (isDead) return;
        dashDirection = direction.sqrMagnitude > 0.0001f
            ? (Vector3)direction.normalized
            : new Vector3(facing, 0f, 0f);
        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;  // also stops the same key press starting a second dash
        cooldownMax = dashCooldown;
        comboReady = false;
        dashCount++;
        AudioManager.PlayFishDash();
        Dashed?.Invoke();
    }

    void Awake()
    {
        // Grab references in Awake so they're ready before OnEnable subscribes
        health = GetComponent<FishHealth>();  // null is fine; eating just won't affect HP
        if (animator == null) animator = GetComponent<Animator>();
        if (chaseCamera == null) chaseCamera = FindAnyObjectByType<ChaseCamera>();
        // His full size, read here: the opening (SoulDrop) can be shrinking him before his Start runs.
        size = Mathf.Abs(transform.localScale.y);
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += Die;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= Die;
    }

    void Start()
    {
        basePosition = transform.position;
        ApplyScale();
    }

    void Update()
    {
        if (isDead)
        {
            UpdateDeathFloat();
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector3 move = Vector3.zero;

        if (inputEnabled && heldInNet == null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1;
            if (move.y > 0f && move.y > 1f) move.y = 1f;
            if (move.x > 1f) move.x = 1f; if (move.x < -1f) move.x = -1f;
            if (move.y < -1f) move.y = -1f;
        }

        move = move.normalized; // keeps diagonals from being faster

        // Face the direction of horizontal input
        if (lockFacingRight) facing = lookBack ? -1 : 1;
        else if (move.x > 0) facing = 1;
        else if (move.x < 0) facing = -1;
        ApplyScale();

        // Start a dash
        cooldownTimer -= Time.deltaTime;
        comboTimer -= Time.deltaTime;
        if (comboTimer <= 0f) comboReady = false;

        // Press Space to dash. It goes the way you're steering (WASD), or straight
        // ahead in the direction the fish is facing if no direction is held.
        bool dashInput = inputEnabled && heldInNet == null && dashEnabled && keyboard.spaceKey.wasPressedThisFrame;

        if (dashInput) dashBufferTimer = dashBufferTime;
        else dashBufferTimer -= Time.deltaTime;
        if (!inputEnabled) dashBufferTimer = 0f;
        bool dashWanted = dashBufferTimer > 0f;
        if (dashWanted && cooldownTimer <= 0f)
        {
            dashDirection = DashDirectionFor(move);
            dashTimer = dashDuration;
            cooldownTimer = dashCooldown;
            cooldownMax = dashCooldown;
            dashCount++;
            dashBufferTimer = 0f;
            comboReady = doubleDash;      // a second dash is allowed for a short moment
            comboTimer = doubleDashWindow;
            AudioManager.PlayFishDash();
            Dashed?.Invoke();
        }
        else if (dashWanted && comboReady)
        {
            // Second dash of the pair. The wait before the next pair is two cooldowns counted
            // from the first dash, so dashes per second stay the same as with a single dash.
            dashDirection = DashDirectionFor(move);
            dashTimer = dashDuration;
            cooldownTimer += dashCooldown;
            cooldownMax = cooldownTimer;
            dashBufferTimer = 0f;
            comboReady = false;
            dashCount++;
            AudioManager.PlayFishDash();
            Dashed?.Invoke();
        }

        // Let held input steer an in-progress dash so it can curve instead of being
        // locked to its launch direction.
        if (dashTimer > 0f && move != Vector3.zero)
        {
            dashDirection = Vector3.Slerp(dashDirection.normalized, move,
                                          dashSteerStrength * Time.deltaTime).normalized;
        }

        // Are we above the water? Only when the feature is switched on. Uses the moving
        // wave height (falls back to the flat Water Level Y with no WaterSurface), and
        // basePosition (without the cosmetic bob). The small band means a fish resting
        // right at the surface doesn't flip between swimming and falling as waves pass.
        float surfaceY = WaterSurface.SurfaceY(basePosition.x, waterLevelY);
        bool airborne = enableGravityAboveWater &&
                        basePosition.y > surfaceY + (wasAirborne ? -SurfaceBand : SurfaceBand);
        wasAirborne = airborne;

        // Apply movement with inertia
        if (dashTimer > 0f)
        {
            if (airborne)
            {
                // Out of water, a dash is an initial burst: set the launch velocity
                // once, then gravity eats the upward speed.
                if (dashTimer >= dashDuration)  // first frame of this dash
                {
                    velocity = dashDirection * dashSpeed;
                    if (velocity.y > 0f) velocity.y *= airDashUpwardScale;
                }

                velocity.y -= gravity * Time.deltaTime;
                velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
            }
            else
            {
                // Underwater: full-speed dash in the (possibly steered) direction.
                velocity = dashDirection * dashSpeed;

                // If gravity is on, tame the upward part of the dash so breaching the surface doesn't
                // rocket the fish sky-high, but only close to the surface (deeper down an upward dash
                // used to be cut in half too, so it looked like the dash didn't fire).
                if (enableGravityAboveWater && velocity.y > 0f && basePosition.y > surfaceY - 0.8f)
                    velocity.y *= airDashUpwardScale;
            }
            dashTimer -= Time.deltaTime;
        }
        else if (airborne)
        {
            // Out of water: gravity pulls the fish down and swim control is greatly
            // reduced, so it arcs back into the sea instead of flying around.
            Vector3 targetVelocity = move * speed * airControl;
            velocity.x = Mathf.MoveTowards(velocity.x, targetVelocity.x, acceleration * Time.deltaTime);

            // Only let weak upward input through; you can't power your way higher.
            velocity.y += targetVelocity.y * acceleration * Time.deltaTime;
            velocity.y -= gravity * Time.deltaTime;
            velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
        }
        else
        {
            // Underwater: full swim control with inertia.
            Vector3 targetVelocity = move * speed;
            float rate = (move != Vector3.zero) ? acceleration : deceleration;
            velocity = Vector3.MoveTowards(velocity, targetVelocity, rate * Time.deltaTime);
        }

        SwimSounds.Tick(inputEnabled && heldInNet == null && move != Vector3.zero && !airborne && dashTimer <= 0f,
                        velocity.magnitude / Mathf.Max(0.01f, speed));

        Vector3 carrier = carrierVelocity;
        Vector2 step = TerrainBlocker.Move(basePosition, (velocity + carrier) * Time.deltaTime,
                                           TerrainBlocker.RadiusOf(this), terrainTag, out Vector2 wallNormal);

        // Only lose momentum when actually hitting the border. The carrier is outside
        // the fish's own swimming, so take it back out of the remaining velocity.
        if (wallNormal != Vector2.zero && Time.deltaTime > 0f)
        {
            if (inputEnabled) PlayerBumps.Wall(wallNormal, velocity, IsDashing);
            velocity = (Vector3)(step / Time.deltaTime) - carrier;
        }

        float previousX = basePosition.x;
        basePosition += (Vector3)step;
        ApplyScreenLimit(previousX);

        // Held in a net: it pins the fish where it was caught (and pulls it along if dragged).
        if (heldInNet != null)
        {
            Vector2 held = heldInNet(basePosition);
            basePosition = new Vector3(held.x, held.y, basePosition.z);
            velocity = Vector3.zero;
            dashTimer = 0f;
        }

        if (constrainPosition != null)
        {
            Vector2 kept = constrainPosition(basePosition);
            if (inputEnabled && kept.y > basePosition.y + 0.001f) PlayerBumps.Wall(Vector2.up, velocity, IsDashing);   // sea floor
            basePosition = new Vector3(kept.x, kept.y, basePosition.z);
        }

        // Add the floating offset on top, but only while in the water.
        float bob = airborne ? 0f : Mathf.Sin(Time.time * floatFrequency * Mathf.PI * 2f) * floatAmplitude;
        transform.position = basePosition + new Vector3(0, bob, 0);

        UpdateTilt();
    }

    // Which way a dash goes. Holding only up or down used to dash straight up/down: half speed
    // upward, blocked by the floor downward, and useless against a lunge (which comes from the
    // side), so it felt like the dash didn't fire. Now a vertical dash also carries the fish
    // forward, diagonally, so it always visibly dashes and can clear the bite.
    Vector3 DashDirectionFor(Vector3 move)
    {
        if (move == Vector3.zero) return new Vector3(facing, 0f, 0f);
        if (Mathf.Abs(move.x) < 0.1f) return new Vector3(facing * verticalDashForward, move.y, 0f).normalized;
        return move;
    }

    [Tooltip("A dash while holding only up/down also goes this much forward (0 = straight up/down).")]
    public float verticalDashForward = 0.35f;   // was 0.9: the dash went mostly forward, so up/down dashes barely moved up/down

    // Keeps the fish within the left part of the screen unless it's dashing
    void ApplyScreenLimit(float previousX)
    {
        if (chaseCamera == null || IsDashing) return;  // no chase camera or dashing: no limit

        float maxX = Mathf.Lerp(chaseCamera.Left, chaseCamera.Right, maxScreenFraction);
        float over = basePosition.x - maxX;
        if (over <= 0f) return;

        if (previousX <= maxX)
        {
            // Swimming normally into the limit: stop right at it, like a wall
            basePosition.x = maxX;
            if (velocity.x > 0f) velocity.x = 0f;
            return;
        }

        // A dash carried it past: brake the leftover momentum and pull back like a spring.
        // The pull is proportional to how far past the line the fish is, so it starts firm
        // and eases off as the fish arrives, instead of snapping back at a fixed speed.
        float targetVx = -over / Mathf.Max(0.05f, returnTime);
        velocity.x = Mathf.MoveTowards(velocity.x, targetVx, returnBrake * Time.deltaTime);
    }

    // Pitches the nose up or down to follow the direction the fish is actually
    // travelling, so climbing and diving read as swimming instead of sliding.
    void UpdateTilt()
    {
        if (!tiltWhileSwimming) return;

        // Tilt follows the fish's real motion through the water, including any carrier
        // (being carried forward while swimming up reads as a gentle climb, not straight up).
        Vector3 motion = velocity + (Vector3)carrierVelocity;
        float currentSpeed = motion.magnitude;
        float targetTilt = 0f;

        if (currentSpeed > 0.001f)
        {
            // Share of the motion that is vertical: -1 straight down, +1 straight up.
            float verticalRatio = Mathf.Clamp(motion.y / currentSpeed, -1f, 1f);

            // Tilt fades as the fish slows: full tilt at swim speed, none when stopped.
            float speedFactor = Mathf.Clamp01(currentSpeed / speed);

            // Multiplying by 'facing' cancels the mirror from ApplyScale's negative x scale.
            targetTilt = verticalRatio * maxTiltAngle * facing * speedFactor;
        }

        // SmoothDampAngle eases in and out naturally and handles the 360 wrap.
        tiltAngle = Mathf.SmoothDampAngle(tiltAngle, targetTilt, ref tiltVelocity, tiltSmoothTime);
        transform.rotation = Quaternion.Euler(0f, 0f, tiltAngle);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead) return;  // dead fish don't eat

        if (other.CompareTag(foodTag))
        {
            foodEaten++;
            Ate?.Invoke(other.transform.position, true);
            AudioManager.SfxRandom(0.9f, "eat_food_1", "eat_food_2");
            float foodValue = FoodValue.Of(other.gameObject);   // floating clumps: 2 strands heal less than 3
            EatBite.Play(other.gameObject, transform, facing);       // the plant goes into its mouth
            Destroy(other.gameObject);
            size = Mathf.Min(size + growthPerFood, maxFoodScale);
            ApplyScale();
            if (health != null) health.Heal(healPerFood * foodValue, "Food");   // food restores HP
        }
        else if (other.CompareTag(trashTag))
        {
            trashEaten++;
            Ate?.Invoke(other.transform.position, false);
            // Microplastics (the bright dots) get a higher, lighter version of the trash sound.
            bool micro = Microplastic.Is(other.gameObject);
            AudioManager.Sfx("eat_trash", micro ? 0.6f : 0.9f, micro ? 0.02f : 0.06f);
            EatBite.Play(other.gameObject, transform, facing, EatBite.Kind.Trash);
            Destroy(other.gameObject);
            size = Mathf.Max(size - shrinkPerTrash, minTrashScale);
            ApplyScale();
            if (health != null) health.Damage(damagePerTrash, micro ? "Microplastic" : "Trash");  // trash hurts
        }
    }

    // Called by FishHealth's OnDied event when HP reaches 0
    void Die()
    {
        if (isDead) return;

        isDead = true;
        velocity = Vector3.zero;
        dashTimer = 0f;
        deathTimer = 0f;
        deathStartTilt = tiltAngle;
        deathStartY = basePosition.y;
        deathRadius = Mathf.Max(0.08f, TerrainBlocker.RadiusOf(this));
        deathBlocked = false;

        // Stop predators from chasing a dead fish
        gameObject.tag = "Untagged";

        AudioManager.PlayDied();

        StopAnimating();
    }

    // A dead fish holds still: it plays the death animation if the Animator has one (the Death Trigger
    // parameter); otherwise the swimming loop stops on its first frame (also clearing a dash pose).
    void StopAnimating()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
            if (parameter.name == deathTrigger && parameter.type == AnimatorControllerParameterType.Trigger)
            {
                animator.SetTrigger(deathTrigger);
                return;
            }
        animator.Play(0, 0, 0f);
        animator.Update(0f);
        animator.enabled = false;
    }

    // Rolls the dead fish belly-up and drifts it to the surface
    void UpdateDeathFloat()
    {
        deathTimer += Time.deltaTime;

        // Roll over belly-up: flip 180 degrees around the X axis, keeping the same facing,
        // while easing any swim tilt back to level
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(deathTimer / deathRollTime));
        float roll = Mathf.Lerp(0f, 180f, t);
        float tilt = Mathf.LerpAngle(deathStartTilt, 0f, t);
        transform.rotation = Quaternion.Euler(roll, 0f, tilt);

        // Drift to the surface in deathFloatTime from any depth: quick at first, then
        // easing gently into place (rises if below it, sinks if it died mid-leap above it)
        float k = deathFloatTime > 0f ? Mathf.Clamp01(deathTimer / deathFloatTime) : 1f;
        float rise = 1f - (1f - k) * (1f - k) * (1f - k);
        // The target is the moving wave, so once it arrives the body bobs on the waves.
        float surfaceY = WaterSurface.SurfaceY(basePosition.x, waterLevelY);
        float newY = Mathf.Lerp(deathStartY, surfaceY, rise);
        // Rolling belly-up squashes the collider flat for a moment, which used to shrink the wall check
        // to almost nothing and let the body slip into rock. Use the size measured at the moment of death,
        // and if rock is in the way, stay where it stopped instead of pushing against it.
        if (!deathBlocked)
        {
            Vector2 delta = new Vector2(0f, newY - basePosition.y);
            Vector2 step = TerrainBlocker.Move(basePosition, delta, deathRadius, terrainTag, out _);
            basePosition += (Vector3)step;
            if (Mathf.Abs(delta.y) > 0.02f && Mathf.Abs(step.y) < Mathf.Abs(delta.y) * 0.5f) deathBlocked = true;
        }

        // Gentle bob while floating
        float bob = Mathf.Sin(Time.time * floatFrequency * Mathf.PI * 2f) * floatAmplitude;
        transform.position = basePosition + new Vector3(0f, bob, 0f);
    }

    void ApplyScale()
    {
        float dir = spriteFacesRight ? facing : -facing;
        transform.localScale = new Vector3(size * dir, size, 1f);
    }
}