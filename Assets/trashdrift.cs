using UnityEngine;

public class Trashdrift : MonoBehaviour
{
    [Header("Movement")]
    public float speed = 1f;
    public float minChangeTime = 1f;    // shortest time before picking a new direction
    public float maxChangeTime = 3f;    // longest time before picking a new direction
    public float turnSmoothness = 2f;   // higher = turns faster

    [Header("Area")]
    public float wanderRadius = 5f;     // how far it can roam from its starting point
    public string terrainTag = "terrain";
    public float waterLevelY = 3.05f;

    [Header("Facing")]
    public bool flipSprite = true;
    public bool spriteFacesRight = true;

    private Vector3 startPosition;
    private Vector2 targetDirection;
    private Vector2 currentDirection;
    private float changeTimer;

    void Start()
    {
        startPosition = transform.position;
        PickNewDirection();
        currentDirection = targetDirection;
    }

    void Update()
    {
        // Pick a new random direction when the timer runs out
        changeTimer -= Time.deltaTime;
        if (changeTimer <= 0f)
        {
            PickNewDirection();
        }

        // If it wandered too far, steer back toward the start
        Vector2 offset = transform.position - startPosition;
        if (offset.magnitude > wanderRadius)
        {
            targetDirection = -offset.normalized;
        }

        // Turn smoothly toward the target direction, then move while respecting terrain borders
        currentDirection = Vector2.Lerp(currentDirection, targetDirection, turnSmoothness * Time.deltaTime);
        float blockRadius = TerrainBlocker.RadiusOf(this) + TerrainBlocker.PixelBufferWorld(this, 1f);
        Vector2 step = TerrainBlocker.Move(transform.position, currentDirection * speed * Time.deltaTime,
                                           blockRadius, terrainTag, out Vector2 wallNormal);

        if (transform.position.y + step.y > waterLevelY)
        {
            step.y = waterLevelY - transform.position.y;
            if (wallNormal == Vector2.zero) wallNormal = Vector2.down;
        }

        transform.position += (Vector3)step;

        if (wallNormal != Vector2.zero)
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
            float sign = currentDirection.x > 0 ? 1f : -1f;
            if (!spriteFacesRight) sign = -sign;

            Vector3 scale = transform.localScale;
            scale.x = Mathf.Abs(scale.x) * sign;
            transform.localScale = scale;
        }
    }

    void PickNewDirection()
    {
        targetDirection = Random.insideUnitCircle.normalized;
        changeTimer = Random.Range(minChangeTime, maxChangeTime);
    }
}