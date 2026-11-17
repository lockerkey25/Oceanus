using UnityEngine;

// A fish stuck in a fishing net (made by NetTrap.AddTrappedFish). It wriggles and turns
// back and forth, with the odd distress bubble. When the net rips it darts away and fades out.
public class TrappedFish : MonoBehaviour
{
    public float freeSpeed = 3.2f;
    public float freeSeconds = 1.8f;

    private NetTrap net;
    private Vector3 home;
    private float phase, turnTimer, bubbleTimer;
    private int dir = 1;
    private bool facesRight = true, free;
    private Vector2 velocity;
    private float freeAge;
    private SpriteRenderer sr;
    private float baseScale;

    public void Init(NetTrap owner, int facing, bool spriteFacesRight)
    {
        net = owner;
        dir = facing;
        facesRight = spriteFacesRight;
        home = transform.localPosition;
        phase = Random.value * 10f;
        turnTimer = Random.Range(0.6f, 2f);
        bubbleTimer = Random.Range(0.5f, 2.5f);
        sr = GetComponent<SpriteRenderer>();
        baseScale = Mathf.Abs(transform.localScale.y);
    }

    public void Free(Vector2 direction)
    {
        if (free) return;
        free = true;
        transform.SetParent(null, true);
        float s = Mathf.Abs(transform.lossyScale.y);
        baseScale = s;
        velocity = direction * freeSpeed * 0.4f;
        if (Mathf.Abs(direction.x) > 0.05f) dir = direction.x > 0f ? 1 : -1;
        Face(dir, s);
        transform.rotation = Quaternion.identity;
    }

    void Update()
    {
        if (free) { Swim(); return; }

        // Struggling: quick wiggle, short tugs, and turning to face the other way now and then.
        float t = Time.time * 9f + phase;
        transform.localPosition = home + new Vector3(Mathf.Sin(t) * 0.03f * dir, Mathf.Sin(t * 1.7f) * 0.02f, 0f);
        transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * 12f);
        turnTimer -= Time.deltaTime;
        if (turnTimer <= 0f)
        {
            turnTimer = Random.Range(0.8f, 2.2f);
            dir = -dir;
            Face(dir, baseScale);
        }
        bubbleTimer -= Time.deltaTime;
        if (bubbleTimer <= 0f)
        {
            bubbleTimer = Random.Range(1.2f, 3f);
            NetFX.RopeBurst(transform.position + Vector3.up * 0.15f, new Color(0.75f, 0.92f, 1f, 0.9f), 2, 0.1f);
        }
    }

    void Swim()
    {
        freeAge += Time.deltaTime;
        Vector2 heading = velocity.sqrMagnitude > 0.001f ? velocity.normalized : new Vector2(dir, 0f);
        velocity = Vector2.MoveTowards(velocity, heading * freeSpeed, freeSpeed * 2f * Time.deltaTime);
        transform.position += (Vector3)(velocity * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(freeAge * 14f) * 6f);
        if (sr != null)
        {
            Color c = sr.color;
            c.a = 1f - Mathf.Clamp01((freeAge - freeSeconds) / 0.6f);
            sr.color = c;
        }
        if (freeAge > freeSeconds + 0.6f) Destroy(gameObject);
    }

    void Face(int d, float scale)
    {
        // Scale in the parent's space: undo the parent's scale while still in the net.
        float sx = scale * d * (facesRight ? 1f : -1f);
        transform.localScale = new Vector3(sx, scale, 1f);
    }
}
