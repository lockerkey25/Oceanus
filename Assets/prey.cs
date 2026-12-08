using UnityEngine;

public class Prey : MonoBehaviour
{
    [Header("Movement")]
    public float speed = 1f;
    public float minChangeTime = 1f;    // shortest time before picking a new direction
    public float maxChangeTime = 3f;    // longest time before picking a new direction
    public float turnSmoothness = 2f;   // higher = turns faster

    [Header("Area")]
    [Tooltip("Off: roams the whole map freely (walls and the water surface still stop it). On: stays within Wander Radius of where it started.")]
    public bool limitWander = false;
    public float wanderRadius = 5f;     // how far it can roam from its starting point (only when Limit Wander is on)

    [Header("Border")]
    public string terrainTag = "terrain";
    [Tooltip("Extra buffer (in sprite pixels) kept between the fish and the terrain border.")]
    public float borderBufferPixels = 1f;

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

    [Header("Danger")]
    public string predTag = "pred";
    public float dangerRadius = 3f;     // predator this close = run and hide
    public float safeRadius = 5f;       // predator must be this far away to leave shelter
    public float calmDownTime = 1f;     // seconds to wait after it's safe before leaving
    public float fleeSpeed = 2f;        // speed while running to shelter
    public float searchInterval = 0.2f; // how often to check for predators (seconds)

    [Header("Shelter")]
    public string shelterTag = "shelter";
    public float hideOffset = 0.3f;     // how far behind the shelter's centre to hide
    public float pathBlockRadius = 1f;  // predator this close to the route = route is blocked

    [Header("Facing")]
    public bool flipSprite = true;
    public bool spriteFacesRight = true;

    [Header("Swim Rotation")]
    public bool tiltWhileSwimming = true;
    public float maxTiltAngle = 40f;      // most the nose can pitch up/down, in degrees
    public float tiltSmoothTime = 0.15f;  // roughly how long the tilt takes to catch up (lower = snappier)

    private Vector3 startPosition;
    private Vector2 targetDirection;
    private Vector2 currentDirection;
    private float changeTimer;

    private bool scared;
    private Transform threat;
    private Transform shelter;
    private Vector3 lastThreatPosition;
    private float searchTimer;
    private float calmTimer;

    private float tiltAngle;     // current z rotation, in degrees
    private float tiltVelocity;  // used internally by SmoothDampAngle
    private int facing = 1;      // which way the nose points: 1 = right, -1 = left
    private bool airborne;
    private Vector2 airVelocity;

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
        // Look for predators every so often
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            searchTimer = searchInterval;

            // Use the bigger safe radius once scared, so it doesn't flicker in and out
            float radius = scared ? safeRadius : dangerRadius;
            threat = FindNearestWithTag(predTag, radius);

            if (threat != null)
            {
                lastThreatPosition = threat.position;
                calmTimer = calmDownTime;
                scared = true;

                // Keep the current shelter only if it's still safe to reach
                if (shelter == null || !IsShelterSafe(shelter, threat.position))
                {
                    shelter = FindBestShelter(threat.position);
                }
            }
        }

        // Calm down once no predator is within the safe radius
        if (scared && threat == null)
        {
            calmTimer -= Time.deltaTime;
            if (calmTimer <= 0f)
            {
                scared = false;
                shelter = null;
                PickNewDirection();
            }
        }

        float currentSpeed = speed;

        if (scared)
        {
            if (shelter != null)
            {
                // Hide on the side of the shelter facing away from the predator
                Vector2 awayFromThreat = ((Vector2)(shelter.position - lastThreatPosition)).normalized;
                Vector2 hidePoint = (Vector2)shelter.position + awayFromThreat * hideOffset;
                Vector2 toHide = hidePoint - (Vector2)transform.position;

                targetDirection = toHide.normalized;
                // Slow down smoothly as it arrives, so it settles instead of jittering
                currentSpeed = Mathf.Min(fleeSpeed, toHide.magnitude * 4f);
            }
            else
            {
                // No shelter available: just swim away from the predator
                targetDirection = ((Vector2)(transform.position - lastThreatPosition)).normalized;
                currentSpeed = fleeSpeed;
            }
        }
        else
        {
            // Pick a new random direction when the timer runs out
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

        Vector2 step;
        Vector2 wallNormal;
        float blockRadius = TerrainBlocker.RadiusOf(this) + TerrainBlocker.PixelBufferWorld(this, borderBufferPixels);

        if (airborne)
        {
            // In the air: no steering, just momentum and gravity (same idea as the player)
            airVelocity.y -= gravity * Time.deltaTime;
            airVelocity.y = Mathf.Max(airVelocity.y, -maxFallSpeed);

            step = TerrainBlocker.Move(transform.position, airVelocity * Time.deltaTime,
                                       blockRadius, terrainTag, out wallNormal);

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
                                       blockRadius, terrainTag, out wallNormal);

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

        transform.position += (Vector3)step;

        // Bounce or slide off the border (and the surface) so the fish never gets stuck on walls
        if (wallNormal != Vector2.zero)
        {
            if (!scared)
            {
                if (Vector2.Dot(targetDirection, wallNormal) < 0f)
                    targetDirection = Vector2.Reflect(targetDirection, wallNormal);
                if (Vector2.Dot(currentDirection, wallNormal) < 0f)
                    currentDirection = Vector2.Reflect(currentDirection, wallNormal);

                // If a maze wall is between the fish and its old startPosition, re-anchor here
                if (Vector2.Distance(transform.position, startPosition) > wanderRadius * 0.75f)
                    startPosition = transform.position;
            }
            else
            {
                if (Vector2.Dot(targetDirection, wallNormal) < 0f)
                    targetDirection = (targetDirection - Vector2.Dot(targetDirection, wallNormal) * wallNormal + wallNormal * 0.25f).normalized;
                if (Vector2.Dot(currentDirection, wallNormal) < 0f)
                    currentDirection = (currentDirection - Vector2.Dot(currentDirection, wallNormal) * wallNormal + wallNormal * 0.25f).normalized;
            }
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

    Transform FindNearestWithTag(string tagName, float maxDistance)
    {
        Physics2D.OverlapCircle(transform.position, maxDistance, everything, nearby);
        Transform nearest = null;
        float closestDistance = maxDistance;

        for (int i = 0; i < nearby.Count; i++)
        {
            Collider2D col = nearby[i];
            if (col == null || !col.CompareTag(tagName)) continue;
            float distance = Vector2.Distance(transform.position, col.transform.position);
            if (distance <= closestDistance)
            {
                closestDistance = distance;
                nearest = col.transform;
            }
        }

        return nearest;
    }

    // Shared, reused query results and a shelter list refreshed at most twice a second for all prey
    // (each search used to allocate new arrays: garbage that makes the game hitch).
    static readonly System.Collections.Generic.List<Collider2D> nearby = new System.Collections.Generic.List<Collider2D>();
    static ContactFilter2D everything = new ContactFilter2D { useTriggers = true };
    static GameObject[] shelterCache = new GameObject[0];
    static float shelterCacheAt = -10f;
    static string shelterCacheTag;
    static GameObject[] Shelters(string tag)
    {
        if (Time.time - shelterCacheAt > 0.5f || tag != shelterCacheTag)
        {
            try { shelterCache = GameObject.FindGameObjectsWithTag(tag); } catch (UnityException) { shelterCache = new GameObject[0]; }
            shelterCacheAt = Time.time; shelterCacheTag = tag;
        }
        return shelterCache;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetShelterCache() { shelterCache = new GameObject[0]; shelterCacheAt = -10f; shelterCacheTag = null; }

    Transform FindBestShelter(Vector3 threatPosition)
    {
        GameObject[] shelters = Shelters(shelterTag);
        Transform best = null;
        float bestDistance = Mathf.Infinity;

        foreach (GameObject s in shelters)
        {
            if (s == null || !IsShelterSafe(s.transform, threatPosition)) continue;     // (a coral may have crumbled since the list was made)

            float myDistance = Vector2.Distance(transform.position, s.transform.position);
            if (myDistance < bestDistance)
            {
                bestDistance = myDistance;
                best = s.transform;
            }
        }

        return best; // null = no safe shelter, so the prey flees instead
    }

    bool IsShelterSafe(Transform s, Vector3 threatPosition)
    {
        float myDistance = Vector2.Distance(transform.position, s.position);
        float threatDistance = Vector2.Distance(threatPosition, s.position);

        // Predator would get there first
        if (threatDistance <= myDistance) return false;

        // Already hiding at this shelter: stay put
        if (myDistance < 0.5f) return true;

        // Predator is sitting on the route
        float distanceToPath = DistanceToSegment(threatPosition, transform.position, s.position);
        return distanceToPath > pathBlockRadius;
    }

    // Shortest distance from point p to the line segment between a and b
    float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSquared = ab.sqrMagnitude;
        if (lengthSquared < 0.0001f) return Vector2.Distance(p, a);

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSquared);
        Vector2 closestPoint = a + ab * t;
        return Vector2.Distance(p, closestPoint);
    }

    void PickNewDirection()
    {
        targetDirection = Random.insideUnitCircle.normalized;
        changeTimer = Random.Range(minChangeTime, maxChangeTime);
    }

    // Shows the danger, safe and wander areas in the Scene view when selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dangerRadius);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, safeRadius);

        Gizmos.color = Color.cyan;
        Vector3 center = Application.isPlaying ? startPosition : transform.position;
        Gizmos.DrawWireSphere(center, wanderRadius);
    }
}