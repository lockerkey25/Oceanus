using UnityEngine;
using UnityEngine.InputSystem;

// The player in the Oceanus fight: the turtle.
//   WASD / arrows swim, SPACE dashes (nothing can hurt it mid-dash, and a dash pops bubbles).
//   It is a turtle: slow, heavy to get going, with a short lunge that takes a while to come back.
//   Damage comes off the shield first, then health (FishHealth, so the shared Game Over menu opens).
//   Jellyfish give shield back; a plastic bag takes some and slows it (OceanusSnacks). HP never comes back.
//   Art: Resources/Oceanus/turtle_swim_0..3 (the stroke) and turtle_dash, made by Tools/export_turtle.py.
public class TurtleController : MonoBehaviour, IDashCooldown
{
    [Header("Swimming")]
    public float speed = 3.4f;             // was 5.2
    public float acceleration = 11f;       // was 24
    public float dashSpeed = 8.5f;         // was 14
    public float dashTime = 0.28f;         // was 0.2: about 2.4 units (was 2.8)
    public float dashCooldown = 1.8f;      // was 0.65
    [Tooltip("Speed it keeps as the lunge ends, as a share of its top speed (1 = no extra glide).")]
    public float dashCarry = 1.2f;         // it used to coast on at full lunge speed
    [Tooltip("How hard a hit shoves it.")]
    public float knockback = 5f;           // was 7: it also takes longer to stop now
    [Header("Defence")]
    public float maxShield = 50f;
    [Tooltip("Seconds it can't be hurt again after a hit.")]
    public float hurtGrace = 1.3f;
    [Tooltip("Size for hits, in world units.")]
    public float radius = 0.3f;
    [Tooltip("Share of its speed left while it chokes on a plastic bag.")]
    public float chokedSpeed = 0.55f;
    [Tooltip("Length of its body (tail to nose), world units.")]
    public float width = 1.3f;
    [Header("Animation")]
    [Tooltip("Frames per second of the stroke: drifting, and at full speed.")]
    public Vector2 strokeRate = new Vector2(2.2f, 5f);
    [Tooltip("Seconds the dash picture stays after the lunge, as it glides.")]
    public float glideTime = 0.15f;

    public float Shield { get; private set; }
    public FishHealth Health { get; private set; }
    public bool IsDead => Health != null && Health.IsDead;
    public bool IsDashing => dashLeft > 0f;
    public bool Untouchable => IsDead || safe || IsDashing || Time.time < graceUntil;

    [System.NonSerialized] public bool locked;     // busy with a knot: can't swim
    [System.NonSerialized] public bool trapped;    // inside a bubble
    [System.NonSerialized] public bool safe;       // cutscene moments: nothing hurts
    [System.NonSerialized] public Vector2? autoTarget;   // cutscenes: swims there by itself
    [System.NonSerialized] public int holdFacing;        // cutscenes: 1 or -1 keeps it facing that way, 0 follows the swim
    public event System.Action Hurt;

    SpriteRenderer sprite;
    Sprite[] stroke;
    Sprite lunge;
    float strokeAt, glideLeft;
    // The drawing is 105 x 80 with the body 80 pixels long; the middle of the shell is the pivot.
    const float BodyPixels = 80f;
    static readonly Vector2 Pivot = new Vector2(52f / 105f, 42f / 80f);
    Vector2 velocity, dashDirection;
    float dashLeft, cooldown, graceUntil, deadTime, chokedUntil;
    public bool Choked => Time.time < chokedUntil;
    int facing = 1;
    // Cutscenes (the finale). `unbounded`: the view is zoomed in, so don't fence it into what the camera sees.
    // Puppet: moved and posed by hand, in the lunge picture pointed along `direction`, until Release.
    [System.NonSerialized] public bool unbounded;
    bool puppet;
    public void Puppet(Vector2 position, Vector2 direction)
    {
        puppet = true;
        transform.position = position;
        velocity = Vector2.zero;
        if (Mathf.Abs(direction.x) > 0.01f) facing = direction.x > 0f ? 1 : -1;
        if (sprite == null) return;
        if (lunge != null) sprite.sprite = lunge;
        sprite.flipX = facing < 0;
        float angle = Mathf.Atan2(direction.y, Mathf.Abs(direction.x)) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle * facing);
    }
    public void Release() => puppet = false;
    Vector2 bounds = new Vector2(8.4f, 4.6f);

    public Vector2 Position => transform.position;
    // Speeds grow with the stage's scale, so it crosses the screen in the same time (OceanusStage.WorldScale).
    static float Pace => OceanusStage.WorldScale;

    // IDashCooldown: the shared dash bar under the player reads these.
    public float DashCooldownFraction => dashCooldown > 0f ? Mathf.Clamp01(cooldown / dashCooldown) : 0f;
    public int DashCount { get; private set; }
    [Header("HUD")]
    [Tooltip("The dash cooldown bar under the turtle (same bar as the fish stages).")]
    public bool dashBar = true;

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
        var frames = new System.Collections.Generic.List<Sprite>();
        for (int i = 0; ; i++)
        {
            Sprite s = Frame("turtle_swim_" + i);
            if (s == null) break;
            frames.Add(s);
        }
        if (frames.Count == 0) Debug.LogError("TurtleController: Resources/Oceanus/turtle_swim_0.png is missing.");
        stroke = frames.ToArray();
        lunge = Frame("turtle_dash");
        if (stroke.Length > 0) sprite.sprite = stroke[0];
        sprite.sortingOrder = 55;
        sprite.color = new Color(0.86f, 1f, 0.9f, 1f);          // a touch greener
        BuildGlow();
        Health = gameObject.AddComponent<FishHealth>();
        Health.decayOverTime = false;
        Shield = maxShield;
        if (dashBar)
        {
            DashCooldownBar bar = gameObject.AddComponent<DashCooldownBar>();
            bar.addDashSprite = false;                         // the fish's dash sprite swap isn't for the turtle
            bar.size = new Vector2(width * 0.6f, 0.08f);
            bar.gapBelow = -0.05f;                             // under the reach of the front flipper
        }
    }

    // The turtle glows a little, like the spirit, and wears an orange outline so it is never lost against Oceanus's blue.
    public float shapeAlpha = 1f;          // 0 while it is still only a spirit (the dive turns it into a turtle)
    SpriteRenderer halo;
    readonly SpriteRenderer[] rim = new SpriteRenderer[8];
    static readonly Vector2[] RimDirs =
    {
        new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.7071f, -0.7071f),
    };
    void BuildGlow()
    {
        halo = new GameObject("Turtle Glow").AddComponent<SpriteRenderer>();
        halo.transform.SetParent(transform, false);
        halo.sprite = Spirit.HaloSprite();
        Shader plain = Shader.Find("Sprites/Default");
        if (plain != null) halo.sharedMaterial = new Material(plain);
        halo.sortingLayerID = sprite.sortingLayerID;
        halo.sortingOrder = sprite.sortingOrder - 6;
        Shader flat = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        Material flatMat = flat != null ? new Material(flat) : null;
        for (int i = 0; i < rim.Length; i++)
        {
            rim[i] = new GameObject("Turtle Outline").AddComponent<SpriteRenderer>();
            rim[i].transform.SetParent(transform, false);
            if (flatMat != null) rim[i].sharedMaterial = flatMat;
            rim[i].sortingLayerID = sprite.sortingLayerID;
            rim[i].sortingOrder = sprite.sortingOrder - 1;
        }
    }

    void LateUpdate()
    {
        if (halo == null || sprite == null) return;
        if (shapeAlpha < 1f) { Color sc = sprite.color; sc.a = shapeAlpha; sprite.color = sc; }
        float t = Time.time;
        float width = sprite.sprite != null ? sprite.sprite.bounds.size.x * Mathf.Abs(transform.lossyScale.x) : 1.5f;
        halo.transform.localScale = Vector3.one * (width / 2f) * (1.05f + 0.06f * Mathf.Sin(t * 2.4f)) / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        halo.color = new Color(1f, 0.82f, 0.38f, (0.55f + 0.1f * Mathf.Sin(t * 2.4f)) * shapeAlpha);
        Camera cam = Camera.main;
        float per = cam != null ? 2f * cam.orthographicSize / Mathf.Max(1, Screen.height) : 0.01f;
        Vector3 s = transform.lossyScale;
        for (int i = 0; i < rim.Length; i++)
        {
            SpriteRenderer r = rim[i];
            r.sprite = sprite.sprite; r.flipX = sprite.flipX; r.flipY = sprite.flipY;
            r.transform.localPosition = new Vector3(RimDirs[i].x * per * 2f / Mathf.Max(0.0001f, Mathf.Abs(s.x)), RimDirs[i].y * per * 2f / Mathf.Max(0.0001f, Mathf.Abs(s.y)), 0f);
            r.color = new Color(1f, 0.74f, 0.2f, sprite.color.a);       // yellowish orange: the butterflyfish's colours
        }
    }

    Sprite Frame(string name)
    {
        Texture2D art = Resources.Load<Texture2D>("Oceanus/" + name);
        if (art == null) return null;
        art.filterMode = FilterMode.Point;
        return Sprite.Create(art, new Rect(0, 0, art.width, art.height), Pivot, BodyPixels / width, 0, SpriteMeshType.FullRect);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || puppet) return;
        Camera cam = Camera.main;
        if (cam != null) bounds = new Vector2(cam.orthographicSize * cam.aspect - width * 0.5f, cam.orthographicSize - 0.6f);

        if (IsDead)
        {
            // Rolls belly-up and drifts away upwards.
            deadTime += dt;
            transform.position += new Vector3(0f, Mathf.Min(1.2f, deadTime) * Pace * dt, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Min(180f, deadTime * 220f) * facing);
            sprite.color = new Color(0.86f, 1f, 0.9f, 1f);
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
        if (holdFacing != 0) facing = holdFacing;

        float vigour = Choked ? chokedSpeed : 1f;
        cooldown -= dt;
        if (free && !autoTarget.HasValue && kb != null && kb.spaceKey.wasPressedThisFrame && cooldown <= 0f)
        {
            dashDirection = move.sqrMagnitude > 0.01f ? move.normalized : new Vector2(facing, 0f);
            dashLeft = dashTime;
            cooldown = dashCooldown;
            DashCount++;
            AudioManager.PlayDash();
        }

        if (dashLeft > 0f && free)
        {
            dashLeft -= dt;
            velocity = dashDirection * dashSpeed * Pace * vigour;
            if (dashLeft <= 0f) velocity = dashDirection * speed * Pace * dashCarry * vigour;     // the water stops it
        }
        else
        {
            dashLeft = 0f;
            Vector2 want = move * speed * Pace * vigour;
            velocity = Vector2.MoveTowards(velocity, want, acceleration * Pace * dt);
        }
        if (!trapped)
        {
            Vector2 p = (Vector2)transform.position + velocity * dt;
            if (!unbounded)
            {
                p.x = Mathf.Clamp(p.x, -bounds.x, bounds.x);
                p.y = Mathf.Clamp(p.y, -bounds.y, bounds.y);
            }
            transform.position = p;
        }
        SwimSounds.Tick(free && move != Vector2.zero && dashLeft <= 0f, velocity.magnitude / (speed * Pace));

        // The stroke, quicker the faster it goes (and frantic in a bubble); the flat pose for the lunge.
        if (dashLeft > 0f) glideLeft = glideTime; else glideLeft -= dt;
        float effort = trapped ? 1.4f : Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.1f, speed * Pace));
        if (glideLeft > 0f && lunge != null) { sprite.sprite = lunge; strokeAt = 0f; }
        else if (stroke.Length > 0)
        {
            strokeAt += dt * Mathf.LerpUnclamped(strokeRate.x, strokeRate.y, effort);
            // the arms go up and come back down: 0 1 2 3 2 1, not 0 1 2 3 and snapping back
            int n = stroke.Length, loop = Mathf.Max(1, 2 * n - 2), at = (int)strokeAt % loop;
            sprite.sprite = stroke[at < n ? at : loop - at];
        }

        // Faces the way it swims, tipping up and down, with a gentle paddle.
        sprite.flipX = facing < 0;
        float tilt = Mathf.Clamp(velocity.y / (speed * Pace), -1f, 1f) * 28f * facing + Mathf.Sin(Time.time * 3.2f) * 3f;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, 0f, tilt), 10f * dt);
        bool blink = Time.time < graceUntil && Mathf.Sin(Time.time * 30f) > 0f;
        sprite.color = blink ? new Color(1f, 0.45f, 0.55f, 0.55f)
                     : Choked ? Color.Lerp(Color.white, new Color(0.66f, 0.55f, 0.85f), 0.6f + 0.4f * Mathf.Sin(Time.time * 14f))
                     : Color.white;
    }

    // Carried along by a bubble.
    public void Drift(Vector2 to)
    {
        transform.position = new Vector3(Mathf.Clamp(to.x, -bounds.x, bounds.x), Mathf.Clamp(to.y, -bounds.y, bounds.y), 0f);
        velocity = Vector2.zero;
    }

    // A jellyfish: shield back. False if there was no room for it.
    public bool Nourish(float amount)
    {
        if (IsDead || Shield >= maxShield - 0.5f) return false;
        float gained = Mathf.Min(amount, maxShield - Shield);
        Shield += gained;
        HpPopups popups = GetComponent<HpPopups>();
        if (popups != null) popups.ShowShieldGain(gained, "Jellyfish");
        return true;
    }

    // A plastic bag: costs shield (never HP) and slows it for a moment.
    public void Choke(float shieldLoss, float seconds)
    {
        if (IsDead) return;
        float lost = Mathf.Min(Shield, shieldLoss);
        Shield -= lost;
        chokedUntil = Time.time + seconds;
        HpPopups popups = GetComponent<HpPopups>();
        if (popups != null && lost > 0f) popups.ShowShield(lost, "Plastic bag");
        NetFX.Popup(transform.position + Vector3.up * 0.8f, "SLOWED!", new Color(0.86f, 0.62f, 1f));
        HurtFlash.Play();
    }

    // Returns true if it landed. The shield takes damage first.
    public bool Hit(float damage, Vector2 from, string cause)
    {
        if (Untouchable) return false;
        graceUntil = Time.time + hurtGrace * BossAssist.Ease(BossAssist.grace);
        damage = Mathf.Max(1f, Mathf.Round(damage * BossAssist.Ease(BossAssist.damage)));
        Vector2 away = (Position - from).sqrMagnitude > 0.01f ? (Position - from).normalized : Vector2.down;
        velocity = away * knockback * Pace;
        float absorbed = Mathf.Min(Shield, damage);
        Shield -= absorbed;
        // Damage details: what the shield soaked up (blue), then any HP lost (red, from FishHealth).
        HpPopups popups = GetComponent<HpPopups>();
        if (popups != null && absorbed > 0f) popups.ShowShield(absorbed, cause);
        if (damage - absorbed > 0f) Health.Damage(damage - absorbed, cause);
        AudioManager.Sfx("predator_bite", 0.8f, 0.08f, 0.2f);
        HurtFlash.Play();
        Hurt?.Invoke();
        return true;
    }
}
