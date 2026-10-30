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

        // Turn smoothly toward the target direction, then move
        currentDirection = Vector2.Lerp(currentDirection, targetDirection, turnSmoothness * Time.deltaTime);
        transform.position += (Vector3)(currentDirection * speed * Time.deltaTime);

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