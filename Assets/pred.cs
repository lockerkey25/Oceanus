using UnityEngine;

public class Pred : MonoBehaviour
{
    // Every predator alive right now (PredatorWarning, CatalogWatcher read this instead of searching the scene).
    public static readonly System.Collections.Generic.List<Pred> All = new System.Collections.Generic.List<Pred>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetAll() => All.Clear();
    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() => All.Remove(this);
    // Shared, reused query results (the "...All" physics calls made a new array every search: garbage = hitches).
    static readonly System.Collections.Generic.List<Collider2D> nearby = new System.Collections.Generic.List<Collider2D>();
    static readonly System.Collections.Generic.List<RaycastHit2D> between = new System.Collections.Generic.List<RaycastHit2D>();
    static ContactFilter2D everything = new ContactFilter2D { useTriggers = true };

    [Header("Movement")]
    public float speed = 1f;
    public float minChangeTime = 1f;    // shortest time before picking a new direction
    public float maxChangeTime = 3f;    // longest time before picking a new direction
    public float turnSmoothness = 2f;   // higher = turns faster

    [Header("Border")]
    public string terrainTag = "terrain";

    [Header("Water Surface")]
    [Tooltip("World Y of the ocean surface. Set this to the same value as the player's Water Level Y.")]
    public float waterLevelY = 3.095151f;
    [Tooltip("How strongly gravity pulls the fish back down once it's above the surface.")]
    public float gravity = 10f;
    [Tooltip("Upward speed needed to break through the surface. Slower fish just stop at the surface.")]
    public float minLeapSpeed = 1.2f;
    [Range(0f, 1.5f)]
    [Tooltip("Scales the upward speed when breaching. Lower = smaller leaps.")]
    public float leapUpwardScale = 1f;
    [Tooltip("Terminal fall speed while in the air.")]
    public float maxFallSpeed = 8f;

    [Header("Area")]
    [Tooltip("Off: roams the whole map freely (walls and the water surface still stop it). On: stays within Wander Radius of where it started.")]
    public bool limitWander = false;
    public float wanderRadius = 5f;     // how far it can roam from its starting point (only when Limit Wander is on)

    [Header("Chasing")]
    public string preyTag = "prey";
    public string shelterTag = "shelter";
    public float detectionRadius = 2f;  // how close prey must be to notice it
    public float chaseSpeed = 1.3f;     // speed while chasing
    public float searchInterval = 0.2f; // how often to look for prey (seconds)
    public float giveUpCooldown = 1f;   // seconds before it can chase again after losing prey

    [Header("Facing")]
    public bool flipSprite = true;
    public bool spriteFacesRight = true;

    [Header("Eating")]
    public float growthPerPrey = 0f;    // set to 0 for no growth
    public float maxScale = 3f;
    public int preyEaten = 0;
    [Tooltip("HP a bite takes from the player (full health is 100).")]
    public float biteDamage = 40f;
    [Tooltip("After biting, seconds this predator leaves the player alone (it swims off and cannot bite or chase) so there is time to escape.")]
    public float biteCooldown = 3.5f;
    private float nextBiteTime;

    [Header("Swim Rotation")]
    public bool tiltWhileSwimming = true;
    public float maxTiltAngle = 40f;      // most the nose can pitch up/down, in degrees
    public float tiltSmoothTime = 0.15f;  // roughly how long the tilt takes to catch up (lower = snappier)

    private Vector3 startPosition;
    private Vector2 targetDirection;
    private Vector2 currentDirection;
    private float changeTimer;
    private float searchTimer;
    private Transform currentPrey;
    // What it's chasing right now (null when wandering). Read by PredatorWarning.
    public Transform CurrentTarget => currentPrey;
    private Vector3 lastPreyPosition;
    private float giveUpTimer;
    private float tiltAngle;     // current z rotation, in degrees
    private float tiltVelocity;  // used internally by SmoothDampAngle
    private int facing = 1;      // which way the nose points: 1 = right, -1 = left
    private bool airborne;
    private Vector2 airVelocity;

    void Awake()
    {
        // A kinematic Rigidbody2D lets Unity fire OnTriggerEnter2D when touching prey
        // that only have a Collider2D.
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
    }

    // Move this predator somewhere else and make that its new home (used to clear the player's start area).
    public void Relocate(Vector3 position)
    {
        transform.position = position;
        startPosition = position;
    }

    void Start()
    {
        startPosition = transform.position;
        facing = spriteFacesRight ? 1 : -1;
        PickNewDirection();
        currentDirection = targetDirection;
    }

    // Collisions with other fish (see FishCollisions): a knock changes the swimming direction and speed for a
    // moment, and a push moves the fish out of the one it overlaps (without going into a wall).
    public void Bump(Vector2 deltaVelocity)
    {
        float s = Mathf.Max(0.3f, speed);
        currentDirection = Vector2.ClampMagnitude(currentDirection + deltaVelocity / s, 2.2f);
        // Head away from the impact for a moment, rather than straight back into it.
        if (deltaVelocity.sqrMagnitude > 0.0001f && !airborne)
            targetDirection = Vector2.Lerp(targetDirection, deltaVelocity.normalized, 0.6f).normalized;
    }
    public void PushBy(Vector2 offset)
    {
        Vector2 moved = TerrainBlocker.Move(transform.position, offset, TerrainBlocker.RadiusOf(this), terrainTag, out _);
        transform.position += (Vector3)moved;
    }
    void Update()
    {
        // Count down the give-up cooldown
        giveUpTimer -= Time.deltaTime;

        // Remember where the prey is while chasing
        if (currentPrey != null)
        {
            lastPreyPosition = currentPrey.position;
        }

        // Look for prey every so often (not every frame, to save performance)
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            Transform found = giveUpTimer > 0f ? null : FindNearestPrey();

            // Had a target, now it's hidden or out of range: hard stop and turn away
            if (currentPrey != null && found == null)
            {
                LoseTarget();
            }

            currentPrey = found;
            searchTimer = searchInterval;
        }

        bool chasing = currentPrey != null;

        if (chasing)
        {
            // Head straight for the prey
            targetDirection = ((Vector2)(currentPrey.position - transform.position)).normalized;
        }
        else
        {
            // Normal wandering
            changeTimer -= Time.deltaTime;
            if (changeTimer <= 0f)
            {
                PickNewDirection();
            }

            // If it wandered too far, steer back toward the start (only when the limit is on)
            Vector2 offset = transform.position - startPosition;
            if (limitWander && offset.magnitude > wanderRadius)
            {
                targetDirection = -offset.normalized;
            }
        }

        float currentSpeed = chasing ? chaseSpeed : speed;

        Vector2 step;
        Vector2 wallNormal;

        if (airborne)
        {
            // In the air: no steering, just momentum and gravity (same idea as the player)
            airVelocity.y -= gravity * Time.deltaTime;
            airVelocity.y = Mathf.Max(airVelocity.y, -maxFallSpeed);

            step = TerrainBlocker.Move(transform.position, airVelocity * Time.deltaTime,
                                       TerrainBlocker.RadiusOf(this), terrainTag, out wallNormal);

            // Lose momentum into terrain, like the player
            if (wallNormal != Vector2.zero && Time.deltaTime > 0f)
            {
                airVelocity = step / Time.deltaTime;
            }

            // Back in the water: carry the dive momentum into normal swimming
            if (transform.position.y + step.y <= waterLevelY)
            {
                airborne = false;
                currentDirection = Vector2.ClampMagnitude(airVelocity / Mathf.Max(currentSpeed, 0.01f), 1f);
            }
        }
        else
        {
            // Underwater: turn smoothly toward the target direction, then move
            currentDirection = Vector2.Lerp(currentDirection, targetDirection, turnSmoothness * Time.deltaTime);
            step = TerrainBlocker.Move(transform.position, currentDirection * currentSpeed * Time.deltaTime,
                                       TerrainBlocker.RadiusOf(this), terrainTag, out wallNormal);

            // Reaching the surface?
            if (transform.position.y + step.y > waterLevelY)
            {
                float upwardSpeed = Time.deltaTime > 0f ? step.y / Time.deltaTime : 0f;

                if (upwardSpeed >= minLeapSpeed)
                {
                    // Fast enough: breach and leap
                    airborne = true;
                    airVelocity = step / Time.deltaTime;
                    airVelocity.y *= leapUpwardScale;
                }
                else
                {
                    // Too slow: the surface acts like a ceiling
                    step.y = waterLevelY - transform.position.y;
                    if (wallNormal == Vector2.zero) wallNormal = Vector2.down;  // so wandering bounces off it
                }
            }
        }

        // Hiding corals are a safe space: a predator never swims into one. It stops at the edge and
        // turns away (and if it ever finds itself inside one, it is pushed straight out).
        float coralPad = Mathf.Max(0.1f, TerrainBlocker.RadiusOf(this) * 0.8f);
        Vector2 here = transform.position;
        if (ShelterZones.Contains(here + step, coralPad))
        {
            Vector2 away = ShelterZones.AwayFrom(here + step);
            if (ShelterZones.Contains(here, coralPad))
            {
                step = away * Mathf.Max(speed, chaseSpeed) * 1.5f * Time.deltaTime;   // already inside: out
            }
            else
            {
                step = Vector2.zero;                                                    // blocked at the edge
                targetDirection = away;
                currentDirection = away * 0.5f;
                if (currentPrey != null) { currentPrey = null; giveUpTimer = giveUpCooldown; }   // no use chasing in there
            }
        }
        transform.position += (Vector3)step;

        // Bounce off the border (and the surface) when wandering
        if (wallNormal != Vector2.zero && !chasing)
        {
            if (Vector2.Dot(targetDirection, wallNormal) < 0f)
                targetDirection = Vector2.Reflect(targetDirection, wallNormal);
            if (Vector2.Dot(currentDirection, wallNormal) < 0f)
                currentDirection = Vector2.Reflect(currentDirection, wallNormal);
            if (Vector2.Distance(transform.position, startPosition) > wanderRadius * 0.75f)
                startPosition = transform.position;
        }

        // Face the direction of movement
        if (flipSprite && Mathf.Abs(currentDirection.x) > 0.01f)
        {
            facing = currentDirection.x > 0 ? 1 : -1;  // remember which way the nose points

            float sign = facing;
            if (!spriteFacesRight) sign = -sign;

            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * sign;
            transform.localScale = scale;
        }

        // Tilt based on how it actually moved this frame (includes sliding and leaping)
        Vector2 velocity = Time.deltaTime > 0f ? step / Time.deltaTime : Vector2.zero;
        UpdateTilt(velocity);
    }

    void LoseTarget()
    {
        // Turn away from where the prey was, with a little randomness
        Vector2 away = ((Vector2)(transform.position - lastPreyPosition)).normalized;
        if (away == Vector2.zero) away = Random.insideUnitCircle.normalized;

        targetDirection = (away + Random.insideUnitCircle * 0.5f).normalized;
        currentDirection = Vector2.zero;  // hard stop: kill all momentum
        changeTimer = Random.Range(minChangeTime, maxChangeTime);
        giveUpTimer = giveUpCooldown;
    }

    void UpdateTilt(Vector2 velocity)
    {
        if (!tiltWhileSwimming) return;

        float currentSpeed = velocity.magnitude;
        float targetTilt = 0f;

        if (currentSpeed > 0.001f)
        {
            // Share of the motion that is vertical: -1 straight down, +1 straight up.
            float verticalRatio = Mathf.Clamp(velocity.y / currentSpeed, -1f, 1f);

            // Tilt fades as it slows: full tilt at wander speed, none when stopped.
            float speedFactor = Mathf.Clamp01(currentSpeed / speed);

            // Multiplying by 'facing' cancels the mirror from the negative x scale.
            targetTilt = verticalRatio * maxTiltAngle * facing * speedFactor;
        }

        // SmoothDampAngle eases in and out naturally and handles the 360 wrap.
        tiltAngle = Mathf.SmoothDampAngle(tiltAngle, targetTilt, ref tiltVelocity, tiltSmoothTime);
        transform.rotation = Quaternion.Euler(0f, 0f, tiltAngle);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(preyTag)) return;

        // Things with health (the player) get bitten instead of deleted
        FishHealth fishHealth = other.GetComponent<FishHealth>();
        if (fishHealth != null)
        {
            if (fishHealth.invulnerable) return;    // (a cutscene)
            if (Time.time < nextBiteTime) return;   // still recovering from the last bite
            nextBiteTime = Time.time + biteCooldown;
            AudioManager.Sfx("predator_bite", 1f);
            HurtFlash.Play();
            fishHealth.Damage(biteDamage, "Predator bite");
            // Back off: swim away from the fish and ignore it for the cooldown.
            lastPreyPosition = other.transform.position;
            currentPrey = null;
            LoseTarget();
            giveUpTimer = biteCooldown;
            return;
        }

        preyEaten++;
        Destroy(other.gameObject);
        currentPrey = null; // stop chasing and look for new prey next search

        // Grow while keeping the facing direction
        if (growthPerPrey > 0f)
        {
            float newSize = Mathf.Min(Mathf.Abs(transform.localScale.y) + growthPerPrey, maxScale);
            Vector3 scale = transform.localScale;
            scale.x = newSize * Mathf.Sign(scale.x); // keep the flip
            scale.y = newSize;
            transform.localScale = scale;
        }
    }

    Transform FindNearestPrey()
    {
        Physics2D.OverlapCircle(transform.position, detectionRadius, everything, nearby);
        Transform nearest = null;
        float closestDistance = detectionRadius;

        for (int i = 0; i < nearby.Count; i++)
        {
            Collider2D col = nearby[i];
            if (col == null || col.gameObject == gameObject || !col.CompareTag(preyTag)) continue;

            float distance = Vector2.Distance(transform.position, col.transform.position);
            if (distance <= closestDistance && !IsHiddenByShelter(col.transform))
            {
                closestDistance = distance;
                nearest = col.transform;
            }
        }

        return nearest;
    }

    bool IsHiddenByShelter(Transform prey)
    {
        if (ShelterZones.Contains(prey.position)) return true;      // inside a coral (painted ones have no collider)
        if (ShelterZones.Blocks(transform.position, prey.position)) return true;   // behind one: the coral is in the way
        // Check everything between the predator and the prey
        Physics2D.Linecast(transform.position, prey.position, everything, between);

        foreach (RaycastHit2D hit in between)
        {
            if (hit.collider.CompareTag(shelterTag))
            {
                return true; // a shelter is in the way
            }
        }

        return false;
    }

    void PickNewDirection()
    {
        targetDirection = Random.insideUnitCircle.normalized;
        changeTimer = Random.Range(minChangeTime, maxChangeTime);
    }

    // Shows the detection and wander areas in the Scene view when selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Gizmos.color = Color.cyan;
        Vector3 center = Application.isPlaying ? startPosition : transform.position;
        Gizmos.DrawWireSphere(center, wanderRadius);
    }
}