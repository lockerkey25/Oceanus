using System;
using UnityEngine;

// The shark in the chase: a "death wall" on the left of the screen.
//   Cruise : head poking in from the left edge, following the fish up and down,
//            snapping its jaws now and then.
//   Lunge  : warning first (mouth opens, it pulls back, the edge of the screen flashes),
//            then it commits to a height and surges forward, snaps, and drifts back.
//   Exit   : after a catch it swims on and leaves the screen.
// The open mouth bites, and touching the snout counts the same (Bit: the ChaseDirector takes Bite
// Damage). Touching the body further back is a collision (Touched: all the fish's HP).
// A lunge's reach is fixed the moment it starts winding up, so dashing during the warning can't
// make it reach further (except the guided lunges that track the fish: the dash lesson, the ending).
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
        public float extraTelegraph;  // extra warning time for this lunge (tutorial warm-up)
        public float aimLag;          // 0 = normal; higher = slower to line up with the fish (tutorial warm-up)
        public bool useStopX;         // the jaws stop at this world X instead of at the fish (the snap at the coral)
        public float stopX;

        public static LungeOptions Default => new LungeOptions { overshoot = float.NaN };
    }

    enum Phase { Telegraph, Surge, Hold, Retreat }

    [Header("Links (filled in by Oceanus > Scene Setup (already done) > Create Shark Chase Level)")]
    public ChaseCamera chaseCamera;
    public PlayerMovement_chase player;  // CHANGED: the chase scene's player script
    public ChaseLevel level;
    public SpriteRenderer body;
    public Sprite closedMouth;
    public Sprite openMouth;
    [Tooltip("Second swimming frame (mouth shut). The shark alternates it with Closed Mouth. Empty = no swim animation.")]
    public Sprite swimFrame;
    [Tooltip("Seconds each swimming frame shows while cruising.")]
    public float swimFrameTime = 0.35f;
    [Tooltip("The same while it retreats or swims off (a faster tail).")]
    public float swimFrameTimeFast = 0.2f;
    private float swimClock;
    private bool swimSecond;

    [Header("Shape")]
    [Tooltip("Bite point relative to the shark's center, in the sprite's own units (before scale).")]
    public Vector2 mouthOffset = new Vector2(1.5f, -0.1f);
    [Tooltip("Size of the bite area, in world units.")]
    public float biteRadius = 0.4f;
    [Tooltip("Half the body height near the head, in world units. Being behind the mouth within this is fatal too.")]
    public float bodyHalfHeight = 0.5f;
    [Tooltip("Not used: touching the snout is a full collision (100%), locked by Bruce. Only the open jaws bite.")]
    public float snoutLength = 1.1f;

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
    float Telegraph => telegraphTime + telegraphBonus + (mode == Mode.Lunge ? lunge.extraTelegraph : 0f);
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
    [Tooltip("Playtest fix: the bite lands exactly where the fish is (the X is always on the fish), with no minimum\n" +
             "reach or overshoot, so swimming or dashing forward always dodges it, even close to the shark.")]
    public bool aimAtFish = true;
    [Tooltip("Playtest fix: during the warning the X keeps following the fish, a little behind it (the same lag as the\n" +
             "shark's height), then locks when the strike starts. Off = the X stays where the fish was when the warning began.")]
    public bool aimTracksFish = false;   // LOCKED BY BRUCE: keep off. The reach must not change once the warning starts (dashing used to stretch the lunge)

    [Header("Exit")]
    public float exitAcceleration = 9f;

    [Header("Lunge Line (shown only while it winds up)")]
    [Tooltip("Thin line showing the height and how far the coming lunge reaches.")]
    public bool showLungeLine = true;
    public Color lungeLineColor = new Color(UIKit.Danger.r, UIKit.Danger.g, UIKit.Danger.b, 0.9f);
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
    public event Action Bit;              // caught the fish in its open mouth
    public event Action Touched;          // the fish ran into the shark (body, or the mouth while shut)
    // When the jaws last snapped shut on a lunge (or on the fish). A collision just after this costs a bite,
    // not all the HP: the fish dodged the bite and bumped the closing jaws (ChaseDirector.touchAfterBiteWindow).
    public float LastBiteTime { get; private set; } = -10f;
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
    private float lockedReach = float.NaN;   // the lunge's reach, fixed when it starts winding up
    private float reachVelocity;             // for the X trailing the fish during the warning (Aim Tracks Fish)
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
        // Every lunge locks its reach now, from where the fish is at the start of the warning, so
        // swimming or dashing during the warning can't stretch it. That includes the tutorial's
        // warm-up lunges. Only the guided ones that track the fish all the way in (the dash lesson and
        // the snap at the coral at the end, Track During Surge) keep following it.
        lockedReach = options.trackDuringSurge ? float.NaN : LungeReachNow();
        reachVelocity = 0f;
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
        if (strength >= 0.5f)
        {
            AudioManager.Sfx("shark_chomp", strength, 0.08f);   // (the file itself was also made louder)
            AudioManager.Sfx("shark_monster_bite", 0.9f * strength, 0.05f, 0.5f);   // layered on lunge bites
        }
        else AudioManager.Sfx("shark_snap", 0.35f, 0.1f);
        Chomped?.Invoke(strength);
    }

    public void SetMouth(bool open)
    {
        if (open && !mouthOpen && mode != Mode.Hidden) AudioManager.Sfx("shark_open", 0.3f, 0.1f, 0.3f);
        mouthOpen = open;
        mouthOpenTimer = 0f;
        if (body != null) body.sprite = open && openMouth != null ? openMouth : SwimSprite;
    }

    Sprite SwimSprite => swimSecond && swimFrame != null ? swimFrame : closedMouth;

    // The tail beat: swaps the two shut-mouth frames. An open mouth (the bite frame) holds still.
    void AnimateSwim(float dt)
    {
        if (swimFrame == null || body == null) return;
        bool fast = mode == Mode.Exit || (mode == Mode.Lunge && phase == Phase.Retreat);
        swimClock += dt;
        if (swimClock >= Mathf.Max(0.05f, fast ? swimFrameTimeFast : swimFrameTime))
        {
            swimClock = 0f;
            swimSecond = !swimSecond;
        }
        if (!mouthOpen) body.sprite = SwimSprite;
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

        AnimateSwim(dt);
        Place();
        UpdateLungeLine();
        UpdateDanger();
        CheckBite();
        TearNets();
        SmashThings();
    }

    // ------------------------------------------------------------------ smashing

    [Header("Smashing")]
    [Tooltip("Everything else the shark swims into breaks too: seaweed, trash, sand mounds, coral on the floor.")]
    public bool smashesThings = true;
    [Tooltip("Half the height of the part of it that breaks things (world units).")]
    public float smashHalfHeight = 0.7f;
    [Tooltip("The sound of something small breaking (trash, seaweed; a name in Resources/SFX). Kept quiet on purpose:\n" +
             "the big crash is for nets (NetTrap plays it when the shark rips one).")]
    public string smashSound = "coral_break";
    [Range(0f, 1f)] public float smashVolume = 0.45f;

    void SmashThings()
    {
        if (!smashesThings || level == null || mode == Mode.Hidden) return;
        Vector2 mouth = MouthWorld;
        float left = chaseCamera.Left - 1f;
        if (mouth.x < left) return;                        // not on screen yet
        Rect body = Rect.MinMaxRect(left, mouth.y - smashHalfHeight, mouth.x + 0.15f, mouth.y + smashHalfHeight);
        if (level.Smash(body, mouth) == 0) return;
        // trash, seaweed and sand break with the ocean pack's break sounds (smash_1..3), else the old one
        if (!AudioManager.Sfx("smash_" + UnityEngine.Random.Range(1, 4), smashVolume, 0.06f, 0.18f)) AudioManager.Sfx(smashSound, smashVolume, 0.08f, 0.18f);
        if (mode == Mode.Cruise && !mouthOpen) Chomp(0.15f);
    }

    // ------------------------------------------------------------------ nets

    [Header("Nets")]
    [Tooltip("The shark rips through any fishing net it swims into (its jaws or its body): the net shatters.")]
    public bool tearsNets = true;

    // Any net overlapping the shark (the band from the left edge of the screen up to its mouth) shatters.
    // That includes a net holding the fish: the fish is let go as the shark tears through it.
    void TearNets()
    {
        if (!tearsNets || mode == Mode.Hidden || NetTrap.All.Count == 0) return;
        Vector2 mouth = MouthWorld;
        float left = chaseCamera.Left - 2f;
        float top = mouth.y + bodyHalfHeight, bottom = mouth.y - bodyHalfHeight;
        for (int i = NetTrap.All.Count - 1; i >= 0; i--)
        {
            NetTrap net = NetTrap.All[i];
            if (net == null || net.IsTorn) continue;
            Vector2 c = net.transform.position;
            Vector3 ls = net.transform.lossyScale;
            Vector2 h = net.HalfSize();
            h = new Vector2(Mathf.Abs(h.x * ls.x), Mathf.Abs(h.y * ls.y)) * 0.85f;   // the ropes, not the empty corners
            if (c.x - h.x > mouth.x + 0.1f || c.x + h.x < left) continue;
            if (c.y - h.y > top || c.y + h.y < bottom) continue;
            net.Tear(mouth, true);
            if (mode != Mode.Exit) Chomp(0.3f);   // a snap as it rips through
        }
    }

    // ------------------------------------------------------------------ lunge line

    private readonly System.Collections.Generic.List<SpriteRenderer> dashes = new System.Collections.Generic.List<SpriteRenderer>();
    private SpriteRenderer crossA, crossB;

    // Normal lunges: at least Min Reach Fraction of the screen width, at most Max Reach
    // (or the minimum, if Max Reach is shorter than it).
    float ClampToReach(float to)
    {
        float minReach = minReachFraction * chaseCamera.HalfWidth * 2f;
        return Mathf.Clamp(to, minReach, Mathf.Max(maxReach, minReach));
    }

    // Where (in from the left edge) the lunge will reach: the locked value for a normal lunge.
    float PredictReach() => float.IsNaN(lockedReach) ? LungeReachNow() : lockedReach;

    // Where the lunge would reach if it were aimed at the fish right now.
    float LungeReachNow()
    {
        if (lunge.useStopX) return Mathf.Max(lunge.stopX - chaseCamera.Left, cruiseReach + 0.8f);
        float fishReach = player.transform.position.x - chaseCamera.Left;
        if (aimAtFish && float.IsNaN(lunge.overshoot)) return fishReach;
        float over = float.IsNaN(lunge.overshoot) ? overshoot : lunge.overshoot;
        float to = fishReach + over;
        if (!lunge.ignoreMaxReach) to = ClampToReach(to);
        return Mathf.Max(to, cruiseReach + 0.8f);
    }

    // The X marks where the jaws really stop, for every lunge, the warm-up fakes included (they stop
    // short of the fish, and so does their X). LOCKED BY BRUCE: don't move the warm-up X onto the fish.
    float MarkerShift() => 0f;

    // Where the bite will land, drawn as pixel art: a row of chunky square dashes from the mouth and a
    // pixel X at the end, both with a dark outline, snapped to one art-pixel grid. It blinks in steps
    // while the shark winds up (faster as the strike nears) and is gone as the strike hits.
    [Header("Lunge marker (pixel art)")]
    [Tooltip("Size of one art pixel of the marker, in world units. Bigger = chunkier.")]
    public float markerPixel = 0.026f;
    [Tooltip("Length of one dash and the gap between dashes, in art pixels.")]
    public int dashPixels = 4;
    public int gapPixels = 3;
    private Sprite dashSprite, crossSprite;

    static float Snap(float v, float step) => Mathf.Round(v / step) * step;

    [Header("Last-moment flashes")]
    [Tooltip("At the end of the warning the line stops its normal blinking and flashes this many times, clearly, " +
             "with a rising tick each time; the strike comes right after the last one.")]
    public int finalFlashes = 3;
    [Tooltip("Longest the final flashes take (seconds). Shorter warnings squeeze them, down to Min.")]
    public float finalFlashTime = 0.54f;
    public float finalFlashMin = 0.33f;
    public string flashSound = "ui_hover";
    [Range(0f, 1f)] public float flashVolume = 0.8f;
    private int lastFlash = -1;
    private float flashThick = 1f;

    void UpdateLungeLine()
    {
        bool on = false;
        float endReach = 0f;
        if (showLungeLine && player != null && mode == Mode.Lunge)
        {
            if (phase == Phase.Telegraph)
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, Telegraph));
                float rate = Mathf.Lerp(5f, 11f, k);  // blinks faster as the strike nears
                on = Mathf.Sin(Time.unscaledTime * rate * Mathf.PI * 2f) > -0.2f;
                flashThick = 1f;
                // The last moment: a fixed count of big, clear flashes (fully off in between) with a tick on each.
                float window = Mathf.Clamp(Telegraph * 0.7f, finalFlashMin, finalFlashTime);
                float into = phaseTime - (Telegraph - window);
                if (finalFlashes > 0 && into >= 0f)
                {
                    float each = window / finalFlashes;
                    int flash = Mathf.Min(finalFlashes - 1, Mathf.FloorToInt(into / each));
                    float f = (into - flash * each) / each;
                    on = f < 0.55f;
                    flashThick = on ? Mathf.Lerp(2.2f, 1.4f, f / 0.55f) : 1f;   // slams in thick, settles
                    if (flash != lastFlash)
                    {
                        lastFlash = flash;
                        AudioManager.SfxPitched(flashSound, flashVolume, 1f + 0.18f * flash);
                    }
                }
                else lastFlash = -1;
                endReach = PredictReach() - MarkerShift();
            }
            else if (phase == Phase.Surge)
            {
                float surge = lunge.surgeTime > 0f ? lunge.surgeTime : surgeTime;
                on = phaseTime / Mathf.Max(0.01f, surge) < 0.55f;   // stays solid, then cuts off (no fading)
                flashThick = 1f;
                endReach = lungeTo - MarkerShift();
            }
        }
        if (!on) { HideLine(); return; }
        EnsureMarkerSprites();
        float px = Mathf.Max(0.02f, markerPixel);
        float y = Snap(MouthWorld.y, px);
        float x0 = Snap(MouthWorld.x + px * 2f, px);
        float x1 = Snap(Mathf.Max(x0, chaseCamera.Left + endReach), px);
        float lineEnd = x1 - 7f * px;                              // stop short of the X
        float dashLen = Mathf.Max(1, dashPixels) * px;
        float step = (Mathf.Max(1, dashPixels) + Mathf.Max(1, gapPixels)) * px;
        int i = 0;
        for (float x = x0; x + dashLen <= lineEnd; x += step, i++)
        {
            SpriteRenderer d = Dash(i);
            d.transform.position = new Vector3(x + dashLen * 0.5f, y, 0f);
            d.transform.localScale = new Vector3(1f, flashThick, 1f);
            d.color = Color.white;
            d.enabled = true;
        }
        for (; i < dashes.Count; i++) dashes[i].enabled = false;
        crossA.transform.position = new Vector3(x1, y, 0f);
        crossA.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.35f, (flashThick - 1f) / 1.2f);
        crossA.color = Color.white;
        crossA.enabled = true;
    }

    void HideLine()
    {
        foreach (SpriteRenderer d in dashes) if (d != null) d.enabled = false;
        if (crossA != null) crossA.enabled = false;
    }

    SpriteRenderer Dash(int i)
    {
        while (dashes.Count <= i) dashes.Add(NewLinePart("Lunge Dash", dashSprite));
        return dashes[i];
    }

    void EnsureMarkerSprites()
    {
        if (dashSprite != null) return;
        Color32 fill = new Color32((byte)(lungeLineColor.r * 255f), (byte)(lungeLineColor.g * 255f), (byte)(lungeLineColor.b * 255f), 255);
        Color32 edge = new Color32(0, 0, 0, 0);   // no dark outline on the marker
        float ppu = 1f / Mathf.Max(0.02f, markerPixel);

        // Dash: a thin block (dashPixels x 1) inside a one-pixel dark outline.
        int dw = Mathf.Max(1, dashPixels), dh = 2;
        Texture2D dt = NewPixelTexture(dw, dh);
        Color32[] dp = new Color32[dw * dh];
        for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
                dp[y * dw + x] = fill;
        dt.SetPixels32(dp);
        dt.Apply();
        dashSprite = Sprite.Create(dt, new Rect(0, 0, dw, dh), new Vector2(0.5f, 0.5f), ppu);

        // X: two crossing diagonals two pixels thick, in a one-pixel dark outline.
        const int n = 12;
        bool[] on = new bool[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int down = x - y, up = x + y - (n - 1);
                on[y * n + x] = (x > 0 && x < n - 1 && y > 0 && y < n - 1) && (down == 0 || down == 1 || up == 0 || up == -1);
            }
        Color32[] cp = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (on[y * n + x]) { cp[y * n + x] = fill; continue; }
                bool near = false;
                for (int dx = -1; dx <= 1 && !near; dx++)
                    for (int dy = -1; dy <= 1 && !near; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && nx < n && ny >= 0 && ny < n && on[ny * n + nx]) near = true;
                    }
                cp[y * n + x] = near ? edge : new Color32(0, 0, 0, 0);
            }
        Texture2D ct = NewPixelTexture(n, n);
        ct.SetPixels32(cp);
        ct.Apply();
        crossSprite = Sprite.Create(ct, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), ppu);
        crossA = NewLinePart("Lunge X", crossSprite);
    }

    static Texture2D NewPixelTexture(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
    }

    SpriteRenderer NewLinePart(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name);  // not a child, so the shark's tilt and scale don't affect it
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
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
                float aimTime = followTime * 0.35f;
                FollowHeight(dt, aimTime * (1f + lunge.aimLag), TargetY());   // warm-up lunges are slow to line up in height
                // The X trails the fish sideways with the normal lag (not the warm-up's slower one), so it
                // ends up on the fish unless the fish keeps moving (it locks when the strike starts).
                if (aimTracksFish && !float.IsNaN(lockedReach))
                    lockedReach = Mathf.SmoothDamp(lockedReach, LungeReachNow(), ref reachVelocity,
                                                   Mathf.Max(0.02f, aimTime), Mathf.Infinity, dt);
                if (phaseTime >= Telegraph)
                {
                    // Commit: from here the height is locked (unless tracking), so the
                    // player can dodge up or down, or dash past the aim point.
                    lungeTo = PredictReach();   // where the X is now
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
                    LastBiteTime = Time.time;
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

        bool inMouth = Vector2.Distance(mouth, fish) < biteRadius + r * 0.6f;
        if (mouthOpen && inMouth)
        {
            LastBiteTime = Time.time;
            Chomp(1f);
            Bit?.Invoke();
        }
        else
        {
            // Ran into the shark: the shut mouth, or anywhere along the head and body behind it
            // (the shark fills the screen from its left edge up to the mouth).
            bool onBody = fish.x - r * 0.3f < mouth.x && fish.x > chaseCamera.Left - 1f &&
                          Mathf.Abs(fish.y - mouth.y) < bodyHalfHeight + r * 0.5f;
            if (!inMouth && !onBody) return;
            Chomp(1f);
            // LOCKED BY BRUCE: only the OPEN jaws bite (50). Running into any other part of the shark, the shut
            // mouth and the snout included, is a Touched collision: 100% of the fish's HP. (A "snout counts as a
            // bite" rule had turned most collisions into 50-damage bites; don't bring it back.)
            Touched?.Invoke();
        }
        if (player.IsDead) Exit();   // it swims off with its meal
        else Recoil();               // a surviving fish keeps the shark in the chase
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