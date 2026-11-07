using System;
using UnityEngine;

// The shark in the chase: a "death wall" on the left of the screen.
//   Cruise : head poking in from the left edge, following the fish up and down,
//            snapping its jaws now and then.
//   Lunge  : warning first (mouth opens, it pulls back, the edge of the screen flashes),
//            then it commits to a height and surges forward, snaps, and drifts back.
//   Exit   : after a catch it swims on and leaves the screen.
// Only the mouth kills, and only while it is open. Touching the body or a closed mouth is safe.
// Select the shark in the Scene view to see the bite area (red) and body height (orange).
[DefaultExecutionOrder(10)]  // after the camera and the fish have moved this frame
public class ChaseShark : MonoBehaviour
{
    public enum Mode { Hidden, Scripted, Cruise, Lunge, Exit }

    // Options for one lunge (the tutorial uses a slower, guided one).
    public struct LungeOptions
    {
        public float overshoot;       // how far past the fish it aims (negative = stops short)
        public bool ignoreMaxReach;   // reach the fish wherever it is
        public bool trackDuringSurge; // keep following the fish's height while surging
        public float surgeTime;       // 0 = the default Surge Time

        public static LungeOptions Default => new LungeOptions { overshoot = float.NaN };
    }

    enum Phase { Telegraph, Surge, Hold, Retreat }

    [Header("Links (filled in by Oceanus > Create Shark Chase Level)")]
    public ChaseCamera chaseCamera;
    public PlayerMovement_chase player;  // CHANGED: the chase scene's player script
    public ChaseLevel level;
    public SpriteRenderer body;
    public Sprite closedMouth;
    public Sprite openMouth;

    [Header("Shape")]
    [Tooltip("Bite point relative to the shark's center, in the sprite's own units (before scale).")]
    public Vector2 mouthOffset = new Vector2(1.5f, -0.1f);
    [Tooltip("Size of the bite area, in world units.")]
    public float biteRadius = 0.4f;
    [Tooltip("Half the body height near the head, in world units. Being behind the mouth within this is fatal too.")]
    public float bodyHalfHeight = 0.5f;

    [Header("Cruise")]
    [Tooltip("How far the mouth sits in from the left edge of the screen.")]
    public float cruiseReach = 1.8f;
    [Tooltip("Seconds it takes to line up with the fish's height. Lower = more aggressive.")]
    public float followTime = 0.75f;
    [Tooltip("Random gap between idle jaw snaps (min, max seconds).")]
    public Vector2 chompInterval = new Vector2(2f, 4f);

    [Header("Lunge")]
    [Tooltip("Warning time before the surge. This is the player's reaction window.")]
    public float telegraphTime = 0.7f;
    [System.NonSerialized] public float telegraphBonus;   // extra warning time early on (set by the ChaseDirector)
    float Telegraph => telegraphTime + telegraphBonus;
    [Tooltip("How far it pulls back while winding up.")]
    public float pullBack = 0.6f;
    [Tooltip("Seconds the bite dash takes. Longer = slower dash (0.375 = 80% of the old 0.3 speed).")]
    public float surgeTime = 0.375f;
    public float holdTime = 0.25f;
    public float retreatTime = 1.1f;
    [Tooltip("Furthest the mouth can reach in from the left edge of the screen.")]
    public float maxReach = 5.6f;
    [Tooltip("Every normal lunge reaches at least this far across the screen (0.6 = 60% of the screen width), even if the fish is further back. Also lifts Max Reach if that is shorter.")]
    [Range(0f, 1f)] public float minReachFraction = 0.6f;
    [Tooltip("How far past the fish a normal lunge aims.")]
    public float overshoot = 0.4f;

    [Header("Exit")]
    public float exitAcceleration = 9f;

    [Header("Lunge Line (shown only while it winds up)")]
    [Tooltip("Thin line showing the height and how far the coming lunge reaches.")]
    public bool showLungeLine = true;
    public Color lungeLineColor = new Color(1f, 0.15f, 0.1f, 0.8f);
    public float lungeLineThickness = 0.04f;
    [Tooltip("Length of each dash and the gap between them, in world units.")]
    public float lungeDash = 0.22f;
    public float lungeGap = 0.14f;

    [Tooltip("Off while the tutorial is showing a lunge.")]
    public bool biteEnabled = true;
    [Tooltip("After a bite the fish survives, the shark cannot bite again for this many seconds.")]
    public float recoilSeconds = 2.2f;
    private float biteLock;

    public event Action Telegraphed;      // a lunge is winding up
    public event Action<float> Chomped;   // jaws snapped shut, with a strength 0..1
    public event Action Bit;              // caught the fish
    public event Action LungeFinished;

    public Mode CurrentMode => mode;
    public bool IsLunging => mode == Mode.Lunge;
    public bool IsSurging => mode == Mode.Lunge && phase == Phase.Surge;
    public bool IsTelegraphing => mode == Mode.Lunge && phase == Phase.Telegraph;
    public Vector2 MouthWorld => transform.TransformPoint(mouthOffset);
    // 0..1: how close the fish is to being eaten. Drives the red vignette.
    public float Danger { get; private set; }

    // Mouth distance in from the left edge of the screen. Scripted mode sets it directly.
    [NonSerialized] public float reach = -6f;
    [NonSerialized] public float scriptedY = float.NaN;

    private Mode mode = Mode.Hidden;
    private Phase phase;
    private float phaseTime;
    private float y, yVelocity, smoothedVy, tilt;
    private float lungeFrom, lungeTo, lungeY;
    private LungeOptions lunge;
    private float chompTimer, mouthOpenTimer;
    private bool mouthOpen;
    private float exitSpeed;

    void Awake()
    {
        if (body == null) body = GetComponent<SpriteRenderer>();
        y = transform.position.y;
        chompTimer = UnityEngine.Random.Range(chompInterval.x, chompInterval.y);
        SetMouth(false);
    }

    // ------------------------------------------------------------------ control

    public void Hide() { mode = Mode.Hidden; reach = -6f; SetMouth(false); }

    // The director drives Reach (and optionally the height) itself, e.g. for the reveal.
    public void SetScripted(float startReach)
    {
        mode = Mode.Scripted;
        reach = startReach;
        if (player != null) y = TargetY();
    }

    public void Cruise()
    {
        mode = Mode.Cruise;
        scriptedY = float.NaN;
    }

    public void StartLunge() => StartLunge(LungeOptions.Default);

    public void StartLunge(LungeOptions options)
    {
        if (mode == Mode.Exit || player == null || player.IsDead) return;
        lunge = options;
        mode = Mode.Lunge;
        phase = Phase.Telegraph;
        phaseTime = 0f;
        lungeFrom = reach;
        SetMouth(true);
        Telegraphed?.Invoke();
    }

    public void Exit()
    {
        if (mode == Mode.Hidden) return;
        mode = Mode.Exit;
        exitSpeed = Mathf.Max(1f, chaseCamera != null ? chaseCamera.speed : 1f);
        SetMouth(false);
    }

    // Snap the jaws shut (open first if they're closed, so the snap reads).
    public void Chomp(float strength)
    {
        SetMouth(false);
        // Hard bites crunch, idle snaps just click.
        if (strength >= 0.5f) AudioManager.Sfx("shark_chomp", 0.9f * strength, 0.08f);
        else AudioManager.Sfx("shark_snap", 0.35f, 0.1f);
        Chomped?.Invoke(strength);
    }

    public void SetMouth(bool open)
    {
        if (open && !mouthOpen && mode != Mode.Hidden) AudioManager.Sfx("shark_open", 0.3f, 0.1f, 0.3f);
        mouthOpen = open;
        mouthOpenTimer = 0f;
        if (body != null) body.sprite = open && openMouth != null ? openMouth : closedMouth;
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        if (chaseCamera == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) { Place(); UpdateLungeLine(); return; }

        switch (mode)
        {
            case Mode.Hidden: reach = -6f; break;
            case Mode.Scripted: FollowHeight(dt, followTime * 0.5f, !float.IsNaN(scriptedY) ? scriptedY : TargetY()); break;
            case Mode.Cruise: UpdateCruise(dt); break;
            case Mode.Lunge: UpdateLunge(dt); break;
            case Mode.Exit:
                exitSpeed += exitAcceleration * dt;
                reach += (exitSpeed - chaseCamera.speed) * dt + 2f * dt;
                if (reach > chaseCamera.HalfWidth * 2f + 8f) Hide();
                break;
        }

        Place();
        UpdateLungeLine();
        UpdateDanger();
        CheckBite();
    }

    // ------------------------------------------------------------------ lunge line

    private readonly System.Collections.Generic.List<SpriteRenderer> dashes = new System.Collections.Generic.List<SpriteRenderer>();
    private SpriteRenderer crossA, crossB;
    private Sprite lineSprite;

    // Normal lunges: at least Min Reach Fraction of the screen width, at most Max Reach
    // (or the minimum, if Max Reach is shorter than it).
    float ClampToReach(float to)
    {
        float minReach = minReachFraction * chaseCamera.HalfWidth * 2f;
        return Mathf.Clamp(to, minReach, Mathf.Max(maxReach, minReach));
    }

    // Where (in from the left edge) the lunge would reach if it fired now.
    float PredictReach()
    {
        float fishReach = player.transform.position.x - chaseCamera.Left;
        float over = float.IsNaN(lunge.overshoot) ? overshoot : lunge.overshoot;
        float to = fishReach + over;
        if (!lunge.ignoreMaxReach) to = ClampToReach(to);
        return Mathf.Max(to, cruiseReach + 0.8f);
    }

    // Dashed line from the mouth to where the bite lands, with an X at the end.
    // Blinks on and off while the shark winds up, then fades as it strikes.
    void UpdateLungeLine()
    {
        float alpha = 0f, endReach = 0f;
        if (showLungeLine && player != null && mode == Mode.Lunge)
        {
            if (phase == Phase.Telegraph)
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, Telegraph));
                float rate = Mathf.Lerp(5f, 11f, k);  // blinks faster as the strike nears
                alpha = Mathf.Sin(Time.unscaledTime * rate * Mathf.PI * 2f) > -0.2f ? 1f : 0.15f;
                endReach = PredictReach();
            }
            else if (phase == Phase.Surge)
            {
                float surge = lunge.surgeTime > 0f ? lunge.surgeTime : surgeTime;
                alpha = 1f - Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, surge));
                endReach = lungeTo;
            }
        }

        if (alpha <= 0.001f) { HideLine(); return; }
        EnsureCross();

        float y = MouthWorld.y;
        float x0 = MouthWorld.x;
        float x1 = Mathf.Max(x0, chaseCamera.Left + endReach);
        float cross = Mathf.Max(0.15f, bodyHalfHeight * 0.55f);
        float lineEnd = x1 - cross * 0.6f;  // stop short of the X

        int i = 0;
        for (float x = x0; x + lungeDash * 0.5f < lineEnd; x += lungeDash + lungeGap, i++)
        {
            float len = Mathf.Min(lungeDash, lineEnd - x);
            SpriteRenderer d = Dash(i);
            d.transform.SetPositionAndRotation(new Vector3(x + len * 0.5f, y, 0f), Quaternion.identity);
            d.transform.localScale = new Vector3(len, lungeLineThickness, 1f);
            Tint(d, alpha);
        }
        for (; i < dashes.Count; i++) dashes[i].enabled = false;

        Vector3 end = new Vector3(x1, y, 0f);
        Vector3 armScale = new Vector3(cross * 1.4f, lungeLineThickness * 1.6f, 1f);
        crossA.transform.SetPositionAndRotation(end, Quaternion.Euler(0f, 0f, 45f));
        crossB.transform.SetPositionAndRotation(end, Quaternion.Euler(0f, 0f, -45f));
        crossA.transform.localScale = crossB.transform.localScale = armScale;
        Tint(crossA, alpha);
        Tint(crossB, alpha);
    }

    void Tint(SpriteRenderer r, float alpha)
    {
        Color c = lungeLineColor;
        c.a *= alpha;
        r.color = c;
        r.enabled = true;
    }

    void HideLine()
    {
        foreach (SpriteRenderer d in dashes) if (d != null) d.enabled = false;
        if (crossA != null) { crossA.enabled = false; crossB.enabled = false; }
    }

    SpriteRenderer Dash(int i)
    {
        while (dashes.Count <= i) dashes.Add(NewLinePart("Lunge Dash"));
        return dashes[i];
    }

    void EnsureCross()
    {
        if (crossA != null) return;
        crossA = NewLinePart("Lunge X");
        crossB = NewLinePart("Lunge X");
    }

    SpriteRenderer NewLinePart(string name)
    {
        if (lineSprite == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            lineSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
        }
        GameObject go = new GameObject(name);  // not a child, so the shark's tilt and scale don't affect it
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = lineSprite;
        if (body != null)
        {
            sr.sharedMaterial = body.sharedMaterial;
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder - 1;  // just behind the shark
        }
        sr.enabled = false;
        return sr;
    }

    void OnDestroy()
    {
        foreach (SpriteRenderer d in dashes) if (d != null) Destroy(d.gameObject);
        if (crossA != null) Destroy(crossA.gameObject);
        if (crossB != null) Destroy(crossB.gameObject);
    }

    void UpdateCruise(float dt)
    {
        reach = Mathf.MoveTowards(reach, cruiseReach, 3f * dt);
        FollowHeight(dt, followTime, TargetY());

        // Idle jaw snaps, for menace.
        if (mouthOpen)
        {
            mouthOpenTimer += dt;
            if (mouthOpenTimer > 0.28f) Chomp(0.15f);
        }
        else
        {
            chompTimer -= dt;
            if (chompTimer <= 0f)
            {
                chompTimer = UnityEngine.Random.Range(chompInterval.x, chompInterval.y);
                SetMouth(true);
            }
        }
    }

    void UpdateLunge(float dt)
    {
        phaseTime += dt;
        float surge = lunge.surgeTime > 0f ? lunge.surgeTime : surgeTime;

        switch (phase)
        {
            case Phase.Telegraph:
            {
                // Wind up: pull back with the mouth open, aiming quickly at the fish.
                float k = Mathf.SmoothStep(0f, 1f, phaseTime / Telegraph);
                reach = Mathf.Lerp(lungeFrom, cruiseReach - pullBack, k);
                FollowHeight(dt, followTime * 0.35f, TargetY());
                if (phaseTime >= Telegraph)
                {
                    // Commit: from here the height is locked (unless tracking), so the
                    // player can dodge up or down, or dash past the aim point.
                    float fishReach = player.transform.position.x - chaseCamera.Left;
                    float over = float.IsNaN(lunge.overshoot) ? overshoot : lunge.overshoot;
                    lungeTo = fishReach + over;
                    if (!lunge.ignoreMaxReach) lungeTo = ClampToReach(lungeTo);
                    lungeTo = Mathf.Max(lungeTo, cruiseReach + 0.8f);
                    lungeFrom = reach;
                    lungeY = y;
                    NextPhase(Phase.Surge);
                }
                break;
            }
            case Phase.Surge:
            {
                float k = Mathf.Clamp01(phaseTime / surge);
                float ease = 1f - (1f - k) * (1f - k) * (1f - k);
                reach = Mathf.Lerp(lungeFrom, lungeTo, ease);
                if (lunge.trackDuringSurge) FollowHeight(dt, followTime * 0.3f, TargetY());
                else FollowHeight(dt, 0.08f, lungeY);
                if (k >= 1f)
                {
                    Chomp(1f);
                    NextPhase(Phase.Hold);
                }
                break;
            }
            case Phase.Hold:
                FollowHeight(dt, followTime, y);
                if (phaseTime >= holdTime) { lungeFrom = reach; NextPhase(Phase.Retreat); }
                break;
            case Phase.Retreat:
            {
                float k = Mathf.SmoothStep(0f, 1f, phaseTime / retreatTime);
                reach = Mathf.Lerp(lungeFrom, cruiseReach, k);
                FollowHeight(dt, followTime, TargetY());
                if (phaseTime >= retreatTime)
                {
                    mode = Mode.Cruise;
                    chompTimer = UnityEngine.Random.Range(chompInterval.x, chompInterval.y);
                    LungeFinished?.Invoke();
                }
                break;
            }
        }
    }

    void NextPhase(Phase next)
    {
        phase = next;
        phaseTime = 0f;
    }

    // Height that lines the mouth up with the fish, kept inside the water.
    float TargetY()
    {
        float scaleY = Mathf.Abs(transform.lossyScale.y);
        float target = player != null ? player.transform.position.y - mouthOffset.y * scaleY : y;
        return ClampHeight(target);
    }

    float ClampHeight(float target)
    {
        if (level == null) return target;
        float floor = level.FloorY(transform.position.x) + bodyHalfHeight * 0.8f;
        float ceiling = WaterSurface.SurfaceY(transform.position.x, level.surfaceY) - bodyHalfHeight * 0.5f;
        return ceiling > floor ? Mathf.Clamp(target, floor, ceiling) : floor;
    }

    void FollowHeight(float dt, float smoothTime, float target)
    {
        float before = y;
        y = Mathf.SmoothDamp(y, ClampHeight(target), ref yVelocity, Mathf.Max(0.02f, smoothTime), Mathf.Infinity, dt);
        smoothedVy = Mathf.Lerp(smoothedVy, (y - before) / dt, 1f - Mathf.Exp(-8f * dt));
    }

    // Put the shark where Reach says, pointing slightly up or down as it moves.
    void Place()
    {
        float scaleX = Mathf.Abs(transform.lossyScale.x);
        float x = chaseCamera.Left + reach - mouthOffset.x * scaleX;

        float targetTilt = Mathf.Clamp(smoothedVy * 7f, -14f, 14f) + Mathf.Sin(Time.time * 2.3f) * 1.5f;
        float dt = Time.deltaTime;
        tilt = dt > 0f ? Mathf.Lerp(tilt, targetTilt, 1f - Mathf.Exp(-6f * dt)) : tilt;

        transform.SetPositionAndRotation(new Vector3(x, y, transform.position.z), Quaternion.Euler(0f, 0f, tilt));
    }

    void UpdateDanger()
    {
        if (player == null || player.IsDead || mode == Mode.Hidden || mode == Mode.Exit)
        {
            Danger = 0f;
            return;
        }

        Vector2 mouth = MouthWorld;
        Vector2 fish = player.transform.position;
        float ahead = fish.x - mouth.x;
        float closeness = 1f - Mathf.Clamp01((ahead - 0.3f) / 2.6f);
        float lined = 1f - Mathf.Clamp01((Mathf.Abs(fish.y - mouth.y) - 0.3f) / 1.6f);
        float danger = ahead < 0f ? 1f : closeness * Mathf.Lerp(0.35f, 1f, lined);
        if (IsTelegraphing) danger = Mathf.Max(danger, 0.45f);
        Danger = Mathf.Clamp01(danger);
    }

    void CheckBite()
    {
        if (biteLock > 0f) { biteLock -= Time.deltaTime; return; }
        if (!biteEnabled || player == null || player.IsDead) return;
        if (mode != Mode.Cruise && mode != Mode.Lunge) return;

        Vector2 mouth = MouthWorld;
        Vector2 fish = player.transform.position;
        float r = player.Radius;

        if (!mouthOpen) return;   // a closed mouth (and the body) can't hurt
        bool inMouth = Vector2.Distance(mouth, fish) < biteRadius + r * 0.6f;
        if (!inMouth) return;

        Chomp(1f);
        Bit?.Invoke();
        if (player.IsDead) Exit();   // it swims off with its meal
        else Recoil();               // the fish survived: it backs off for a moment, then hunts again
    }

    // After a bite the fish lived. Drop out of the lunge, close the jaws and fall back toward the
    // cruise position (UpdateCruise pulls the reach back); no bites for a short time so it cannot
    // chew the fish twice in a row.
    void Recoil()
    {
        SetMouth(false);
        mode = Mode.Cruise;
        biteLock = recoilSeconds;
        chompTimer = UnityEngine.Random.Range(chompInterval.x, chompInterval.y);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(mouthOffset), biteRadius);
        Gizmos.color = new Color(1f, 0.55f, 0f);
        Vector3 p = transform.position;
        Gizmos.DrawLine(p + new Vector3(-2f, bodyHalfHeight), p + new Vector3(2f, bodyHalfHeight));
        Gizmos.DrawLine(p + new Vector3(-2f, -bodyHalfHeight), p + new Vector3(2f, -bodyHalfHeight));
    }
}