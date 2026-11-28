using UnityEngine;
using UnityEngine.InputSystem;

// The player in the Oceanus fight: the turtle.
//   WASD / arrows swim, SPACE dashes (nothing can hurt it mid-dash, and a dash pops bubbles).
//   Damage comes off the shield first, then health (FishHealth, so the shared Game Over menu opens).
public class TurtleController : MonoBehaviour
{
    [Header("Swimming")]
    public float speed = 5.2f;
    public float acceleration = 24f;
    public float dashSpeed = 14f;
    public float dashTime = 0.2f;
    public float dashCooldown = 0.65f;
    [Header("Defence")]
    public float maxShield = 50f;
    [Tooltip("Seconds it can't be hurt again after a hit.")]
    public float hurtGrace = 1.3f;
    [Tooltip("Size for hits, in world units.")]
    public float radius = 0.3f;
    public float width = 1.05f;

    public float Shield { get; private set; }
    public FishHealth Health { get; private set; }
    public bool IsDead => Health != null && Health.IsDead;
    public bool IsDashing => dashLeft > 0f;
    public bool Untouchable => IsDead || safe || IsDashing || Time.time < graceUntil;

    [System.NonSerialized] public bool locked;     // busy with a knot: can't swim
    [System.NonSerialized] public bool trapped;    // inside a bubble
    [System.NonSerialized] public bool safe;       // cutscene moments: nothing hurts
    [System.NonSerialized] public Vector2? autoTarget;   // cutscenes: swims there by itself
    public event System.Action Hurt;

    SpriteRenderer sprite;
    Vector2 velocity, dashDirection;
    float dashLeft, cooldown, graceUntil, deadTime;
    int facing = 1;
    Vector2 bounds = new Vector2(8.4f, 4.6f);

    public Vector2 Position => transform.position;

    public static TurtleController Create(Vector2 at, Transform parent)
    {
        GameObject go = new GameObject("Turtle");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        return go.AddComponent<TurtleController>();
    }

    void Awake()
    {
        sprite = LitSprites.Apply(gameObject.AddComponent<SpriteRenderer>());
        Texture2D art = Resources.Load<Texture2D>("Oceanus/turtle");
        if (art != null)
        {
            art.filterMode = FilterMode.Point;
            sprite.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0.5f, 0.5f), art.width / width, 0, SpriteMeshType.FullRect);
        }
        sprite.sortingOrder = 55;
        Health = gameObject.AddComponent<FishHealth>();
        Health.decayOverTime = false;
        Shield = maxShield;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Camera cam = Camera.main;
        if (cam != null) bounds = new Vector2(cam.orthographicSize * cam.aspect - width * 0.5f, cam.orthographicSize - 0.45f);

        if (IsDead)
        {
            // Rolls belly-up and drifts away upwards.
            deadTime += dt;
            transform.position += new Vector3(0f, Mathf.Min(1.2f, deadTime) * dt, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Min(180f, deadTime * 220f) * facing);
            sprite.color = Color.white;
            return;
        }

        Keyboard kb = Keyboard.current;
        Vector2 move = Vector2.zero;
        bool free = !locked && !trapped;
        if (free && kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
        }
        move = Vector2.ClampMagnitude(move, 1f);
        if (autoTarget.HasValue)
        {
            free = false;
            move = Vector2.ClampMagnitude((autoTarget.Value - Position) * 0.8f, 0.62f);
        }
        if (move.x > 0.1f) facing = 1; else if (move.x < -0.1f) facing = -1;

        cooldown -= dt;
        if (free && !autoTarget.HasValue && kb != null && kb.spaceKey.wasPressedThisFrame && cooldown <= 0f)
        {
            dashDirection = move.sqrMagnitude > 0.01f ? move.normalized : new Vector2(facing, 0f);
            dashLeft = dashTime;
            cooldown = dashCooldown;
            AudioManager.PlayDash();
        }

        if (dashLeft > 0f && free) { dashLeft -= dt; velocity = dashDirection * dashSpeed; }
        else
        {
            dashLeft = 0f;
            Vector2 want = move * speed;
            velocity = Vector2.MoveTowards(velocity, want, acceleration * dt);
        }
        if (!trapped)
        {
            Vector2 p = (Vector2)transform.position + velocity * dt;
            p.x = Mathf.Clamp(p.x, -bounds.x, bounds.x);
            p.y = Mathf.Clamp(p.y, -bounds.y, bounds.y);
            transform.position = p;
        }
        SwimSounds.Tick(free && move != Vector2.zero && dashLeft <= 0f, velocity.magnitude / speed);

        // Faces the way it swims, tipping up and down, with a gentle paddle.
        sprite.flipX = facing < 0;
        float tilt = Mathf.Clamp(velocity.y / speed, -1f, 1f) * 28f * facing + Mathf.Sin(Time.time * 3.2f) * 3f;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, 0f, tilt), 10f * dt);
        bool blink = Time.time < graceUntil && Mathf.Sin(Time.time * 30f) > 0f;
        sprite.color = blink ? new Color(1f, 0.45f, 0.55f, 0.55f) : Color.white;
    }

    // Carried along by a bubble.
    public void Drift(Vector2 to)
    {
        transform.position = new Vector3(Mathf.Clamp(to.x, -bounds.x, bounds.x), Mathf.Clamp(to.y, -bounds.y, bounds.y), 0f);
        velocity = Vector2.zero;
    }

    // Returns true if it landed. The shield takes damage first.
    public bool Hit(float damage, Vector2 from, string cause)
    {
        if (Untouchable) return false;
        graceUntil = Time.time + hurtGrace;
        Vector2 away = (Position - from).sqrMagnitude > 0.01f ? (Position - from).normalized : Vector2.down;
        velocity = away * 7f;
        float absorbed = Mathf.Min(Shield, damage);
        Shield -= absorbed;
        if (damage - absorbed > 0f) Health.Damage(damage - absorbed, cause);
        AudioManager.Sfx("predator_bite", 0.8f, 0.08f, 0.2f);
        HurtFlash.Play();
        Hurt?.Invoke();
        return true;
    }
}
