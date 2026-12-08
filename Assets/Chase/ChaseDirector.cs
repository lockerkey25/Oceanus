using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Runs the shark chase from start to finish:
//   1. Reveal   : the fish drops into the sea as a golden soul (SoulDrop); close-up in letterbox; (first time) its confused words, a growl,
//                 the shark's head noses in and it screams; the shark bursts in and
//                 snaps, the camera pulls out and the chase starts. "SWIM!"
//   2. Swim     : slow-motion to a stop, prompt "W A S D". Resumes on the first key.
//   3. Open     : a stretch of easy water with some food and trash.
//   4. Dash     : the shark lunges; slow-motion to a stop just before its jaws reach
//                 the fish, prompt "SPACE". The fish dashes clear and the jaws snap shut behind it.
//   5. Chase    : the road keeps coming, the scroll speeds up, the shark lunges more often.
//   6. Shelter  : after Shelter Time seconds a coral appears; slow-motion prompt "SHELTER!".
//                 The camera stops so the fish can reach it.
//   7. Cutscene : the fish hides in the coral, the shark snaps at it and gives up,
//                 then the next scene (the Reef) loads. Placeholder for now.
// First-time clip cards (ClipCard) stop the game along the way: food and trash (in 3), double dash (after 4), nets
// (when the first one is on screen), the bite's X (before the practice lunges).
// Retrying skips 1-4 (the tutorial plays once per session). Dying part way through never replays 1's cutscene. Oceanus > Test Shortcuts > Skip Chase Tutorial
// Tutorial skips it in the editor too.
// While scrolling, the fish is carried along with the camera (minus a small drift back
// toward the shark), so letting go means slowly falling into its reach.
[DefaultExecutionOrder(-60)]  // sets the scroll speed before the camera moves
public class ChaseDirector : MonoBehaviour
{
    // True once the tutorial has played: from then on every visit to the stage skips it (see Tutorials).
    static bool tutorialDone => Tutorials.Seen("chase");
    public static void ResetTutorial()
    {
        openingSeen = false;
        Tutorials.Forget("chase", "chase.net", "chase.food", "chase.trash", "chase.doubledash", "chase.sharkx",
                         "chase.swim", "chase.dash", "chase.shelter");
    }
    static bool openingSeen;    // the opening cutscene played this session: a retry does not play it again
    public static void PlayOpeningAgain() => openingSeen = false;    // the intro plays: a new story
    static bool netCardShown => Tutorials.Seen("chase.net");   // the NETS! card shows once, ever
    public static bool NetCardShown => netCardShown;   // the Reef skips its own net card if this one was seen

    // The project has domain reload off (faster Play), so statics survive between Play
    // sessions. Clear this one each time Play is pressed.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() { pauseAllowed = false; openingSeen = false; }

    // Esc pauses only once the dash has been taught (and not during the ending or after a death).
    static bool pauseAllowed;
    public static bool PauseAllowed => pauseAllowed;

    enum Stage { Intro, Tutorial, Endless, Shelter, Cutscene, Over }

    [Header("Links (filled in by Oceanus > Scene Setup (already done) > Create Shark Chase Level)")]
    public ChaseCamera chaseCamera;
    public ChaseShark shark;
    public ChaseLevel level;
    public ChaseTutorialUI ui;
    public PlayerMovement_chase player;
    public FishHealth health;
    public WaterSurface water;

    [Header("Speed")]
    public float tutorialSpeed = 2.3f;
    public float startSpeed = 2.6f;
    public float maxSpeed = 3.8f;
    [Tooltip("Seconds of endless chase to go from Start Speed to Max Speed (and difficulty 0 to 1).")]
    public float rampTime = 150f;
    [Tooltip("How fast the scroll speed changes, in units per second per second.")]
    public float acceleration = 1.5f;
    [Tooltip("Without swimming, the fish slips back toward the shark at this speed.")]
    public float idleDrift = 0.35f;
    [Tooltip("How fast the far ocean art passes, as a share of the scroll speed (lower = farther away).")]
    [Range(0f, 1f)] public float backgroundParallax = 0.3f;

    [Header("Fish")]
    [Tooltip("Where the fish starts, measured in from the left edge of the screen.")]
    public float fishStartReach = 3.6f;
    public float leftMargin = 0.6f;
    public float rightMargin = 0.8f;
    public float topMargin = 0.25f;

    [Header("Tutorial")]
    [Tooltip("Seconds of easy open water between the swim and dash lessons.")]
    public float openWaterTime = 16f;
    [Tooltip("Blinks per second for the coral during the shelter lesson. Lower = slower.")]
    public float trashFlashRate = 1.2f;
    [Tooltip("How dark the scene gets around the coral during the shelter lesson (0 = no dim, 1 = black).")]
    [Range(0f, 1f)] public float trashDim = 0.7f;
    [Tooltip("Sorting layer and order of the dim sheet. The coral is drawn just above it.")]
    public string dimSortingLayer = "overlay";
    public int dimSortingOrder = 50;
    public float revealZoom = 2.25f;
    public float promptZoom = 2.7f;
    public float chaseZoom = 3f;

    [Header("Tutorial warm-up (first-time tutorial only; never later in the stage or in Endless)")]
    [Tooltip("Practice lunges after the dash lesson.")]
    public int warmUpLunges = 4;
    [Tooltip("How many of them are fakes: the shark surges, slows down and stops short, and can't bite.")]
    public int warmUpFakes = 2;
    [Tooltip("Seconds between practice lunges.")]
    public float warmUpGap = 3.5f;
    [Tooltip("The practice lunges after the fakes still lock on to the fish, but the jaws stop this far short of it " +
             "(world units; the X on the screen shows where). 0 = they reach the fish.")]
    public float warmUpRealShortfall = 0.7f;
    [Tooltip("Extra warning before those lunges, in seconds: a slight lag between the lock-on and the strike.")]
    public float warmUpRealLag = 0.25f;

    [Header("Easy start (so the first moments are forgiving)")]
    [Tooltip("Seconds after the tutorial with no lunges at all.")]
    public float calmStartSeconds = 5f;
    [Tooltip("Seconds over which the chase eases up from the gentle start to full difficulty.")]
    public float easeInSeconds = 100f;
    [Tooltip("Lunges come this many times further apart at the start (1 = no change).")]
    public float earlyLungeSpacing = 1.15f;
    [Tooltip("Extra warning time before a lunge at the start, in seconds (fades to 0).")]
    public float earlyTelegraphBonus = 0.35f;
    [Tooltip("The chase scrolls this much slower at the start (0.88 = 12% slower, fades to normal).")]
    [Range(0.6f, 1f)] public float earlySpeedScale = 0.93f;
    [Header("Lunge pace")]
    [Tooltip("How often the shark lunges. 1 = the lunge intervals below, 1.5 = a third more often, 2 = twice as often.")]
    public float lungeFrequency = 2.4f;
    [Tooltip("How fast the chase climbs to full difficulty. 1 = Ramp Time, 1.5 = 50% faster.")]
    public float rampSpeedUp = 1.6f;
    [Tooltip("Chance, at difficulty 0 and at difficulty 1, that a lunge is followed almost at once by another.")]
    public Vector2 chainLungeChance = new Vector2(0.15f, 0.45f);
    [Header("Lunges (endless)")]
    [Tooltip("Seconds between lunges at the start (min, max).")]
    public Vector2 lungeInterval = new Vector2(6.5f, 10f);
    [Tooltip("Seconds between lunges at full difficulty (min, max).")]
    public Vector2 lungeIntervalLate = new Vector2(3.5f, 6f);

    [Header("Fishing Nets")]
    [Tooltip("Seconds of chase (after the tutorial) before fishing nets start to appear. 0 = no nets. " +
             "Nets and seabed hazards themselves are set on the ChaseLevel.")]
    public float netStartSeconds = 6f;
    [Tooltip("Pause and show the NETS! card the first time a net comes on screen.")]
    public bool netTutorial = true;
    [Tooltip("Introduce nets during the tutorial (right after the dash lesson, before the warm-up lunges) instead of\n" +
             "Net Start Seconds into the chase. Nets then keep coming from the start of the chase. Off = the old timing.")]
    public bool netsInTutorial = true;
    [Tooltip("A food or trash card the tutorial didn't get to shows later, the first time one comes into view.")]
    public bool lateCards = true;

    [Header("Ending: Shelter")]
    [Tooltip("Seconds of chase (after the tutorial) before the shelter coral appears.")]
    public float shelterTime = 20f;
    [Tooltip("Coral art. Empty = the first decor sprite of the level (the shelter coral).")]
    public Sprite coralSprite;
    [Tooltip("Height of the shelter coral in world units.")]
    public float coralHeight = 2f;
    [Tooltip("How far past the right edge of the screen the coral appears.")]
    public float coralAhead = 4f;
    [Tooltip("Room kept between the shelter coral and any net: unseen ones this close are removed when it appears, and it is set past ones already in view.")]
    public float shelterNetClearance = 5f;
    [Tooltip("The camera starts braking once the coral passes this point of the screen (0 = left, 1 = right).")]
    [Range(0f, 1f)] public float coralStopAt = 0.75f;
    [Tooltip("How close the fish must get to the coral's centre to hide in it.")]
    public float coralReachRadius = 0.8f;
    public Color coralFlashColor = new Color(1f, 0.85f, 0.1f, 1f);
    [Tooltip("The shark's last snap stops at the coral's near edge; this much of the coral's width it may overlap.")]
    [Range(0f, 0.4f)] public float coralBiteOverlap = 0.12f;

    [Header("Ending: Cutscene (placeholder)")]
    [Tooltip("Scene loaded after the cutscene.")]
    public string nextScene = "Reef";
    [Header("Shark Bite")]
    [Tooltip("HP a shark bite takes away.")]
    public float biteDamage = 50f;
    [Tooltip("Swimming into the shark when its jaws aren't biting (its body, or the shut mouth): share of the fish's max HP lost. 1 = all of it.")]
    [Range(0f, 1f)] public float touchDamageFraction = 1f;
    [Tooltip("Bumping into the shark within this many seconds after it bit (its jaws snapped on a lunge) costs Bite Damage\n" +
             "instead of all the HP: the player dodged the bite and touched the closing jaws. 0 = off.")]
    public float touchAfterBiteWindow = 1f;
    [Tooltip("On: bumping into the shark never costs more than a bite (Bite Damage). Off = Touch Damage Fraction alone (1 = the whole HP bar).\n" +
             "LOCKED BY BRUCE: keep this OFF. Touching the shark = 100% damage; only the open-jaw bite is 50.")]
    public bool touchCappedAtBite = false;   // locked off by Bruce: touch = 100%, bite = 50
    [Header("Ending")]
    public string safeText = "ESCAPED!";
    [Tooltip("After the chase: the fish swims out to the right, a bubble wipe covers the screen, and the Reef opens with the OCEANUS title card. Off = plain fade to black.")]
    public bool titleCardAfterChase = true;
    [Tooltip("Seconds the fish swims off before the bubble wipe starts.")]
    public float swimOutSeconds = 1.6f;
    [Tooltip("Extra speed of the fish on top of the camera scrolling (world units per second).")]
    public float swimOutFishSpeed = 3.5f;
    public float swimOutCameraSpeed = 3f;
    [Tooltip("Seconds for the bubbles to cover the screen.")]
    public float wipeSeconds = 1.1f;

    private Stage stage = Stage.Intro;
    private float speedTarget;
    private float endlessTime;
    private bool gentleRestart;                 // after a death: calmer opening, slower climb
    const float GentleRamp = 0.8f;
    float tutorialTime;

    // How far through the stage the player is, 0 to 1, for the journey card (the tutorial counts as the first part).
    // For the shelter marker: how long until the coral appears (-1 = not counting), the coral once it is there,
    // and whether this run has a shelter at all (the story's, not Endless's).
    public bool HasShelter => !endless && shelterTime > 0f && stage < Stage.Cutscene;
    // The same wait in metres: what is left of it at the speed the road is moving now (the metres the distance counter uses).
    public float ShelterMetres => ShelterCountdown < 0f ? -1f : ShelterCountdown * Mathf.Max(chaseCamera != null ? chaseCamera.speed : 0f, startSpeed);
    public float ShelterCountdown => HasShelter && stage == Stage.Endless ? Mathf.Max(0f, shelterTime - endlessTime) : -1f;
    public Transform ShelterCoral => coral;
    public float StoryProgress
    {
        get
        {
            float lesson = tutorialTime > 0f ? 0.45f : 0f;
            switch (stage)
            {
                case Stage.Intro: return 0f;
                case Stage.Tutorial: return 0.45f * (1f - Mathf.Exp(-tutorialTime / 40f));
                case Stage.Endless: return lesson + (0.92f - lesson) * Mathf.Clamp01(endlessTime / Mathf.Max(1f, shelterTime));
                case Stage.Shelter: return 0.94f;
                default: return 1f;
            }
        }
    }
    private float lungeTimer;
    [Tooltip("Show the distance counter (meant for the endless mode later, off for the tutorial chase).")]
    public bool showDistanceCounter = false;
    private float distanceStartX;
    private bool showDistance;
    private Transform coral;
    private bool tutorialRan;
    private bool foodCardShown;   // the food and trash card, shown when the first of either comes into view
    private bool lateCardRunning;
    private bool endless;  // started from ENDLESS in the main menu: no tutorial, no shelter, counts distance
    private bool netLessonRunning;

    void Awake()
    {
        if (player != null && health == null) health = player.GetComponent<FishHealth>();
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += OnFishDied;
        if (shark != null)
        {
            shark.Bit += OnBitten;
            shark.Touched += OnTouchedShark;
            shark.Chomped += OnChomped;
            shark.Telegraphed += OnTelegraphed;
        }
        NetTrap.AnyCaught -= OnNetCaught;
        NetTrap.AnyCaught += OnNetCaught;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= OnFishDied;
        if (shark != null)
        {
            shark.Bit -= OnBitten;
            shark.Touched -= OnTouchedShark;
            shark.Chomped -= OnChomped;
            shark.Telegraphed -= OnTelegraphed;
        }
        NetTrap.AnyCaught -= OnNetCaught;
        Time.timeScale = 1f;  // never leave the game paused or in slow motion
    }

    IEnumerator Start()
    {
        if (chaseCamera == null || shark == null || level == null || player == null)
        {
            Debug.LogError("ChaseDirector: missing links. Run Oceanus > Scene Setup (already done) > Create Shark Chase Level again.");
            yield break;
        }

        Time.timeScale = 1f;
        AudioManager.PreloadChaseTheme();   // decode it now so it can start instantly later
        player.lockFacingRight = true;
        player.constrainPosition = KeepFishInPlay;
        player.inputEnabled = false;
        level.content = ChaseLevel.Content.None;
        chaseCamera.speed = 0f;
        speedTarget = 0f;

        // Everything the first frame needs is set up here, before the first yield (this
        // runs before the fish's own Start, so it starts from the right spot).
        endless = SceneFlow.Endless && SceneFlow.EndlessRegion == SceneFlow.Chase;
        bool fullTutorial = !endless && !tutorialDone && !SceneFlow.DevSkipChaseTutorial;
        // The fish's first moments are story, not tutorial: they play every time the story starts here (after the intro,
        // from START or the stage select), tutorial learned or not. TRY AGAIN does not play them again.
        bool cinematic = !endless && !openingSeen && !SceneFlow.DevSkipChaseTutorial;
        pauseAllowed = !fullTutorial && !cinematic;   // no tutorial to wait for: pausing is available from the start
        player.dashEnabled = !fullTutorial;  // no dashing until the dash lesson teaches it
        ui.SetFade(1f);
        ui.SetLetterbox(cinematic ? 1f : 0f, true);
        HPBar bar = FindAnyObjectByType<HPBar>();
        if (bar != null) ui.HideHud(bar.transform as RectTransform);  // not shown in the cinematic
        chaseCamera.SetSizeImmediate(chaseZoom);
        chaseCamera.focusWeight = 0f;
        PlaceFish();
        FishFloorShadow.Create(level, player);
        // The two of them are shaded as bodies, not flat pictures, from their normal maps. (The shark's is gentle.)
        CharacterLight.Add(player.GetComponentInChildren<SpriteRenderer>(), 0.9f, 0.9f, 0.45f, 1.1f);
        CharacterLight.Add(shark.body != null ? shark.body : shark.GetComponent<SpriteRenderer>(), 1.1f, 1f, 0.35f, 2.8f);
        if (cinematic)
        {
            // Close-up on the fish, with room on the left for the shark to burst in.
            chaseCamera.SetSizeImmediate(revealZoom);
            chaseCamera.focusPoint = (Vector2)player.transform.position + new Vector2(0.9f, 0.1f);
            chaseCamera.focusWeight = 1f;
            shark.Hide();
            // He isn't in the sea yet: held above it, out of sight, until the opening drops him in.
            soulDrop = SoulDrop.Create(player, chaseCamera, chaseCamera.focusPoint,
                                       WaterSurface.Active != null ? WaterSurface.Active.restY : level.surfaceY, ui.letterboxHeight);
        }
        else
        {
            shark.SetScripted(-4f);
        }

        // Arriving from the opening under its bubble wipe (TitleCardSequence's scene hook pops it): no black
        // behind it, the bubbles open straight onto the chase.
        if (BubbleWipe.Exists) ui.SetFade(0f);

        if (fullTutorial)
        {
            tutorialRan = true;
            // Each card shows once, ever, even if the tutorial is played again after dying part way through.
            foodCardShown = Tutorials.Seen("chase.food") && Tutorials.Seen("chase.trash");
            if (cinematic) yield return Opening();
            else yield return SetOff();
            stage = Stage.Tutorial;
            yield return SwimLesson();
            yield return OpenWater();
            yield return DashLesson();
            yield return Teach("chase.doubledash", "double_dash", 0.8f);
            if (netsInTutorial && netTutorial && !netCardShown && netStartSeconds > 0f) yield return TutorialNet();
            yield return Teach("chase.sharkx", "shark_x", 0f);       // before the first lunges that mark where they will bite
            yield return WarmUp();
            Tutorials.Mark("chase");
            pauseAllowed = true;            // the tutorial is over: Esc can pause now
        }
        else if (cinematic)
        {
            yield return Opening();
            pauseAllowed = true;
            player.inputEnabled = true;
            speedTarget = startSpeed;
        }
        else
        {
            while (BubbleWipe.Exists) yield return null;     // let the bubbles clear before the shark sets off
            gentleRestart = true;           // a retry after dying: the chase starts over, a little gentler than the first time
            yield return QuickStart();
        }

        StartEndless();
    }

    // ------------------------------------------------------------------ every frame

    void Update()
    {
        if (chaseCamera == null || player == null) return;
        float dt = Time.deltaTime;

        if (stage == Stage.Tutorial) tutorialTime += dt;
        if (stage == Stage.Endless)
        {
            endlessTime += dt;
            float d = Mathf.Clamp01(endlessTime * rampSpeedUp * (gentleRestart ? GentleRamp : 1f) / Mathf.Max(1f, rampTime));
            level.difficulty = d;
            float easeT = Mathf.Clamp01(endlessTime / Mathf.Max(1f, easeInSeconds * (gentleRestart ? 1.3f : 1f)));
            shark.telegraphBonus = earlyTelegraphBonus * (1f - easeT);
            speedTarget = Mathf.Lerp(startSpeed, maxSpeed, d) * Mathf.Lerp(earlySpeedScale, 1f, easeT);

            // While the first net (and its card) is on its way, the shark holds off, so the card can show.
            bool waitingForNetCard = netTutorial && !netCardShown && level.netsAllowed;
            if (shark.CurrentMode == ChaseShark.Mode.Cruise && !waitingForNetCard)
            {
                lungeTimer -= dt;
                if (lungeTimer <= 0f)
                {
                    shark.StartLunge();
                    Vector2 a = lungeInterval, b = lungeIntervalLate;
                    float spacing = Mathf.Lerp(earlyLungeSpacing, 1f, easeT);
                    lungeTimer = Random.Range(Mathf.Lerp(a.x, b.x, d), Mathf.Lerp(a.y, b.y, d)) * spacing / Mathf.Max(0.1f, lungeFrequency);
                    if (Random.value < Mathf.Lerp(chainLungeChance.x, chainLungeChance.y, d))
                        lungeTimer = Random.Range(0.6f, 1.2f);   // a quick second strike
                }
            }

            // The food and trash card, if the tutorial never got to it (nothing came into view in time): show it
            // the first time something does. Only in the first-time tutorial run, never in Endless.
            if (lateCards && !endless && tutorialRan && !lateCardRunning && !netLessonRunning && !foodCardShown &&
                shark.CurrentMode == ChaseShark.Mode.Cruise && NetTrap.Holding == null && FoodOrTrashOnScreen())
                StartCoroutine(LateCard());

            // Fishing nets start coming after a while; the first one gets a card.
            if (!level.netsAllowed && netStartSeconds > 0f && endlessTime >= netStartSeconds)
            {
                level.netsAllowed = true;
                if (netTutorial && !netCardShown) level.forceNetNext = true;   // the first net comes right away
            }
            if (netTutorial && !netCardShown && level.netsAllowed && !netLessonRunning &&
                shark.CurrentMode == ChaseShark.Mode.Cruise && NetTrap.Holding == null)
            {
                NetTrap first = NetOnScreen();
                if (first != null) StartCoroutine(NetLesson(first));
            }

            // Time for the shelter
            if (!endless && !netLessonRunning && (netCardShown || !netTutorial || netStartSeconds <= 0f) &&
                shelterTime > 0f && endlessTime >= shelterTime)
            {
                StartCoroutine(ShelterSequence());
            }
        }

        chaseCamera.speed = Mathf.MoveTowards(chaseCamera.speed, speedTarget, acceleration * dt);
        float s = chaseCamera.speed;

        // Carry the fish along with the screen, minus a small slip back toward the shark.
        float slip = startSpeed > 0f ? idleDrift * Mathf.Clamp01(s / startSpeed) : 0f;
        player.carrierVelocity = player.IsDead ? Vector2.zero : new Vector2(s - slip, 0f);

        if (water != null) water.scrollSpeed = s * (1f - backgroundParallax);

        if (ui != null)
        {
            ui.SetDanger(shark.Danger);
            if (showDistance) ui.SetDistance(chaseCamera.Center.x - distanceStartX);
        }
        UpdateCloseCall();
        if (endless && showDistance && stage == Stage.Endless) UpdateDistanceRewards();
    }

    // ------------------------------------------------------------------ feel: combos, close calls, distance

    [Header("Combos")]
    [Tooltip("A lunge that snaps shut this close to the fish (world units, mouth to fish) without biting is a CLOSE! call.")]
    public float closeCallDistance = 1.5f;
    [Tooltip("Seconds a combo stays alive without a new hit.")]
    public float comboWindow = 4f;
    private float pendingSnap = -1f, lastBite = -10f;
    private int lastHundred, oldBest = -1;
    private bool bestBeaten;


    // The shark's lunge snapped shut: a moment later (the bite, if any, lands that same frame) check whether it
    // missed by a hair.
    void UpdateCloseCall()
    {
        if (pendingSnap < 0f || Time.time - pendingSnap < 0.05f) return;
        float at = pendingSnap;
        pendingSnap = -1f;
        // Near misses build a combo in Endless only (in the story it is one more thing to explain).
        if (lastBite >= at - 0.01f || player.IsDead || !endless || stage != Stage.Endless || !shark.biteEnabled) return;
        if (Vector2.Distance(shark.MouthWorld, player.transform.position) > closeCallDistance) return;
        ComboMeter.Hit("CLOSE!", player.transform.position, comboWindow, ComboMeter.Hot);
        EndlessRun.Add("close");
        GameFeel.HitStop(0.05f);
    }


    // Endless: a chime and a pop of the counter every 100 m, and NEW BEST! the moment you pass your record.
    void UpdateDistanceRewards()
    {
        int metres = Mathf.Max(0, Mathf.FloorToInt(chaseCamera.Center.x - distanceStartX));
        if (oldBest < 0) { oldBest = Progress.BestDistance(SceneFlow.Chase); lastHundred = metres / 100; }
        if (metres / 100 > lastHundred)
        {
            lastHundred = metres / 100;
            ui.PulseDistance();
            AudioManager.SfxPitched("ui_select", 0.8f, 1.5f);
        }
        if (!bestBeaten && oldBest > 0 && metres > oldBest)
        {
            bestBeaten = true;
            ui.PulseDistance();
            ComboMeter.Banner("NEW BEST!", ComboMeter.Gold);
            AudioManager.Sfx("achievement", 0.8f, 0f);
        }
    }

    // Keeps the fish on screen and above the ground.
    Vector2 KeepFishInPlay(Vector2 p)
    {
        float r = player.Radius;
        p.x = Mathf.Clamp(p.x, chaseCamera.Left + leftMargin, chaseCamera.Right - rightMargin);
        p.y = Mathf.Max(p.y, level.FloorY(p.x) + r * 0.6f);
        p.y = Mathf.Min(p.y, chaseCamera.Top - topMargin);
        return p;
    }

    // ------------------------------------------------------------------ stages

    class Runner : MonoBehaviour { }        // holds the opening's coroutines, so SKIP can drop all of them at once
    DialogueUI openingTalk;
    Canvas growl;
    SoulDrop soulDrop;
    Runner openingHost;
    SpriteRenderer notice;             // the "!" over his head when he hears what is behind him

    // The opening, with its SKIP: skipped, the shark simply swims in and the chase is on.
    IEnumerator Opening()
    {
        Runner host = openingHost = new GameObject("Opening").AddComponent<Runner>();
        bool done = false, skipped = false;
        SkipButton skip = SkipButton.Create(transform, () => skipped = true, 1f);   // (not so soon that the click that skipped the intro lands on it)
        host.StartCoroutine(Then(Reveal(), () => done = true));
        while (!done && !skipped) yield return null;
        skip.Remove();
        Destroy(host.gameObject);
        if (done) yield break;

        openingSeen = true;
        if (soulDrop != null) soulDrop.End();          // skipped before or during the drop: he is simply there
        if (openingTalk != null) Destroy(openingTalk.gameObject);
        if (growl != null) Destroy(growl.gameObject);
        if (notice != null) Destroy(notice.gameObject);
        player.lookBack = false;
        ui.SetLetterbox(0f);
        chaseCamera.size = chaseZoom;
        shark.SetMouth(false);
        shark.SetScripted(-4f);
        StartCoroutine(PullBack(0.6f));
        yield return SetOff();
    }

    static IEnumerator Then(IEnumerator first, System.Action after)
    {
        yield return first;
        after();
    }

    // From the close-up on the fish back to the chase view.
    IEnumerator PullBack(float seconds)
    {
        float from = chaseCamera.focusWeight;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            chaseCamera.focusWeight = from * (1f - Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        chaseCamera.focusWeight = 0f;
    }

    IEnumerator Reveal()
    {
        stage = Stage.Intro;
        ui.FadeTo(0f, 0.9f);
        openingSeen = true;
        while (BubbleWipe.Exists) yield return null;
        // He comes down into the sea as a soul, and is a fish by the time it lets him go (SoulDrop).
        if (soulDrop != null)
        {
            yield return soulDrop.Play();
            yield return new WaitForSeconds(0.45f);                // alone in the water
        }
        else yield return new WaitForSeconds(1.4f);
        float fishReach = player.transform.position.x - chaseCamera.Left;   // (read once he is where he rests)

        // The fish's moment to itself: it has just woken up like this.
        DialogueUI talk = openingTalk = DialogueUI.Create(null);
        talk.SetBottom(145f);                                      // clear of the bottom bar
        yield return talk.Say(PlayerName.Plate, "Huh...?", "mc");
        yield return talk.Say(PlayerName.Plate, "What's going on?", "mc");
        talk.autoAdvance = 0.05f;
        yield return talk.Say(PlayerName.Plate, "Why am I-", "mc");          // cut off
        talk.Hide();

        // A growl from somewhere off to the left.
        AudioManager.Sfx("shark_growl_opening", 1f, 0f);
        chaseCamera.Shake(0.12f, 1.4f);
        ui.FlashWarning();
        yield return GrowlWords(1.6f);

        // What is it? The shark itself is still out of sight.
        talk.autoAdvance = 0.9f;
        openingHost.StartCoroutine(Notice());                      // as he says it: a start, then he looks round
        yield return talk.Say(PlayerName.Plate, "Is that a... grey reef shark?", "mc");
        talk.autoAdvance = 10f;                                    // it never gets to finish this one
        talk.StartCoroutine(talk.Say(PlayerName.Plate, "AHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH", "mc"));
        ui.FlashWarning();
        yield return new WaitForSeconds(0.85f);

        // Only now the shark, all at once: it bursts in from the left, mouth open, as "SWIM!" comes up.
        Destroy(talk.gameObject);                                  // the scream stops mid-letter
        if (notice != null) Destroy(notice.gameObject);
        shark.SetScripted(-3f);
        shark.SetMouth(true);
        AudioManager.Sfx("shark_passby", 0.9f, 0f);
        ui.Punch("SWIM!", 1.2f);
        const float Charge = 0.28f;
        for (float t = 0f; t < Charge; t += Time.deltaTime)
        {
            float k = t / Charge;
            shark.reach = Mathf.Lerp(-3f, fishReach - 0.9f, k * k);   // accelerating
            yield return null;
        }

        // Snap, just short of the fish.
        shark.Chomp(1f);
        AudioManager.Sfx("shark_growl", 1f, 0.02f);
        yield return Turn(false, 0.2f);                            // he whips round to flee

        // Pull out to the chase view and go.
        chaseCamera.size = chaseZoom;
        ui.SetLetterbox(0f);
        speedTarget = tutorialSpeed;
        chaseCamera.speed = tutorialSpeed * 0.4f;
        shark.Cruise();
        AudioManager.Sfx("chase_start", 0.8f, 0f);
        AudioManager.PlayChaseMusic();   // the chase theme kicks in right as the chase starts
        ui.RevealHud(0.5f);  // slides in as the letterbox opens
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            chaseCamera.focusWeight = 1f - Mathf.SmoothStep(0f, 1f, t / 0.8f);
            yield return null;
        }
        chaseCamera.focusWeight = 0f;
    }

    // He notices: a "!" pops over him and he starts; a beat, and he turns to face where the growl came from.
    IEnumerator Notice()
    {
        SpriteRenderer body = player.GetComponentInChildren<SpriteRenderer>();
        Transform fish = player.transform;
        notice = new GameObject("Notice").AddComponent<SpriteRenderer>();
        notice.sprite = TrappedFish.HelpSprite();
        notice.sortingLayerID = body.sortingLayerID;
        notice.sortingOrder = body.sortingOrder + 5;
        float above = body.bounds.size.y * 0.5f + 0.06f;
        const float Start = 0.5f;
        for (float t = 0f; t < Start && notice != null; t += Time.deltaTime)
        {
            // (his own update puts him back each frame, so this is only how he is drawn)
            fish.position += new Vector3(0f, Mathf.Sin(Mathf.Clamp01(t / 0.22f) * Mathf.PI) * 0.12f, 0f);
            float k = Mathf.Clamp01(t / 0.2f), u = k - 1f;
            notice.transform.position = fish.position + new Vector3(0f, above, 0f);
            notice.transform.localScale = Vector3.one * (1f + 3.2f * u * u * u + 2.2f * u * u);   // pops past its size
            yield return null;
        }
        yield return Turn(true, 0.24f);
    }

    // Turns him round, through edge-on: left (back) or right.
    IEnumerator Turn(bool back, float seconds)
    {
        Transform fish = player.transform;
        float art = player.spriteFacesRight ? 1f : -1f;
        float from = player.lookBack ? -1f : 1f, to = back ? -1f : 1f;
        player.lookBack = back;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            float size = Mathf.Abs(fish.localScale.y);             // as his update has just set it
            fish.localScale = new Vector3(size * art * Mathf.Lerp(from, to, k), size * (1f + 0.12f * Mathf.Sin(k * Mathf.PI)), 1f);
            if (notice != null) notice.transform.position = fish.position + new Vector3(0f, notice.transform.position.y - fish.position.y, 0f);
            yield return null;
        }
    }

    // A retry part way through the tutorial: no cutscene, the shark swims in and the chase is on.
    IEnumerator SetOff()
    {
        stage = Stage.Intro;
        ui.FadeTo(0f, 0.5f);
        while (BubbleWipe.Exists) yield return null;
        speedTarget = tutorialSpeed;
        chaseCamera.speed = tutorialSpeed * 0.4f;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            shark.reach = Mathf.Lerp(-4f, shark.cruiseReach, Mathf.SmoothStep(0f, 1f, t / 0.7f));
            yield return null;
        }
        shark.Cruise();
        ui.Punch("SWIM!", 1f);
        AudioManager.Sfx("chase_start", 0.8f, 0f);
        AudioManager.PlayChaseMusic();
        ui.RevealHud(0.1f);
    }

    // "GRRRRRR..." in trembling red letters on the side the sound comes from.
    IEnumerator GrowlWords(float seconds)
    {
        Canvas canvas = growl = UIKit.NewCanvas("Growl", 290);
        Text words = UIKit.Text("Words", canvas.transform, "", 88, UIKit.Danger, TextAnchor.MiddleLeft);
        words.horizontalOverflow = HorizontalWrapMode.Overflow;
        Outline edge = words.gameObject.AddComponent<Outline>();
        edge.effectColor = UIKit.Ink;
        edge.effectDistance = new Vector2(6f, -6f);
        const string Sound = "GRRRRRRR...";
        Vector2 at = new Vector2(-380f, 170f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            words.text = Sound.Substring(0, Mathf.Clamp(Mathf.CeilToInt(t / 0.7f * Sound.Length), 1, Sound.Length));
            float shake = 14f * (1f - t / seconds);
            UIKit.Center(words.rectTransform, new Vector2(1000f, 120f),
                         at + new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake)));
            words.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1.12f, t / seconds);
            Color c = UIKit.Danger;
            c.a = Mathf.Clamp01((seconds - t) / 0.35f);
            words.color = c;
            yield return null;
        }
        Destroy(canvas.gameObject);
    }

    IEnumerator SwimLesson()
    {
        yield return new WaitForSeconds(0.5f);
        if (Tutorials.Seen("chase.swim")) { player.inputEnabled = true; yield break; }   // its card shows once, ever
        Tutorials.Mark("chase.swim");

        yield return SlowTo(0f, 0.35f);
        chaseCamera.size = promptZoom;
        ui.ShowPrompt(ChaseTutorialUI.Prompt.Swim);

        // Resume on the first swim key (after a moment, so the card is actually read).
        while (!(ui.PromptAge > 0.4f && AnyPressed(Key.W, Key.A, Key.S, Key.D))) yield return null;

        ui.HidePrompt();
        chaseCamera.size = chaseZoom;
        player.inputEnabled = true;
        yield return SlowTo(1f, 0.25f);
    }

    IEnumerator OpenWater()
    {
        level.content = ChaseLevel.Content.Easy;
        speedTarget = tutorialSpeed;
        float start = Time.time;

        // One card for food and trash, the moment the first of either swims into view. (If the fish eats one
        // before the card shows, the card still shows, so it can't be missed.)
        int foodAtStart = player.foodEaten, trashAtStart = player.trashEaten;
        for (float until = Time.time + 30f; Time.time < until && !foodCardShown; )
        {
            if (player.IsDead) yield break;
            if (FoodOrTrashOnScreen() || player.foodEaten > foodAtStart || player.trashEaten > trashAtStart)
                yield return FoodCard();
            else yield return null;
        }
        // If neither showed up here, the card comes later, when the first one comes into view.

        float left = openWaterTime - (Time.time - start);
        if (left > 0f) yield return new WaitForSeconds(left);
    }

    IEnumerator LateCard()
    {
        lateCardRunning = true;
        yield return FoodCard();
        lungeTimer = Mathf.Max(lungeTimer, 2.5f);   // a moment before the next lunge
        lateCardRunning = false;
    }

    bool FoodOrTrashOnScreen() => OnScreen(player.foodTag).Length > 0 || OnScreen(player.trashTag).Length > 0;

    IEnumerator FoodCard()
    {
        foodCardShown = true;
        Tutorials.Mark("chase.food");
        Tutorials.Mark("chase.trash");
        DiscoverShown("seaweed", player.foodTag);          // their "added to catalog" notes follow the card
        DiscoverShown("trash", player.trashTag);
        yield return ShowClips("food_trash");
    }

    void DiscoverShown(string id, string tag)
    {
        Sprite seen = null;
        foreach (GameObject t in OnScreen(tag))
        {
            SpriteRenderer r = t.GetComponent<SpriteRenderer>();
            if (r != null && r.sprite != null) { seen = r.sprite; break; }
        }
        Catalog.Discover(id, seen);
    }

    // A clip card that shows once, ever, after a short wait.
    IEnumerator Teach(string seenId, string card, float after)
    {
        if (Tutorials.Seen(seenId)) yield break;
        for (float t = 0f; t < after; t += Time.deltaTime) yield return null;
        if (player.IsDead) yield break;
        Tutorials.Mark(seenId);
        yield return ShowClips(card);
    }

    // The game stops for a card with a looping clip of the move (see ClipCard), then goes on.
    IEnumerator ShowClips(string id)
    {
        ClipCard card = ClipCard.Create(transform, 150, id);
        if (card == null) yield break;
        player.inputEnabled = false;
        yield return SlowTo(0f, 0.3f);
        yield return card.Run();
        player.inputEnabled = true;
        yield return SlowTo(1f, 0.25f);
    }

    // A black sheet covering the whole view, drawn above the game world (but below the
    // UI), so the screen can be dimmed while chosen objects are lifted above it.
    private SpriteRenderer worldDimmer;
    SpriteRenderer WorldDimmer()
    {
        if (worldDimmer == null)
        {
            Texture2D white = Texture2D.whiteTexture;
            Sprite sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
            GameObject go = new GameObject("World Dimmer");
            worldDimmer = go.AddComponent<SpriteRenderer>();
            worldDimmer.sprite = sprite;  // 1 x 1 world units
            worldDimmer.sortingLayerName = dimSortingLayer;
            worldDimmer.sortingOrder = dimSortingOrder;
            worldDimmer.color = new Color(0f, 0f, 0f, 0f);
        }
        // Cover the view with plenty to spare.
        Vector2 c = chaseCamera.Center;
        worldDimmer.transform.position = new Vector3(c.x, c.y, 0f);
        worldDimmer.transform.localScale = new Vector3(chaseCamera.HalfWidth * 2f + 4f, chaseCamera.HalfHeight * 2f + 4f, 1f);
        return worldDimmer;
    }

    IEnumerator FadeDimmer(SpriteRenderer dimmer, float target, float seconds)
    {
        if (dimmer == null) yield break;
        Color c = dimmer.color;
        float from = c.a;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            c.a = Mathf.Lerp(from, target, t / seconds);
            dimmer.color = c;
            yield return null;
        }
        c.a = target;
        dimmer.color = c;
    }

    // Objects with this tag that are visible right now (a little in from the right edge).
    GameObject[] OnScreen(string tag)
    {
        var found = new System.Collections.Generic.List<GameObject>();
        foreach (GameObject t in GameObject.FindGameObjectsWithTag(tag))
        {
            Vector3 p = t.transform.position;
            if (p.x > chaseCamera.Left + 0.5f && p.x < chaseCamera.Right - 1f &&
                p.y > chaseCamera.Bottom && p.y < chaseCamera.Top)
                found.Add(t);
        }
        return found.ToArray();
    }

    IEnumerator DashLesson()
    {
        if (Tutorials.Seen("chase.dash")) { player.dashEnabled = true; yield break; }    // its card shows once, ever
        // A guided lunge: it always reaches the fish, and can't bite during the lesson.
        shark.biteEnabled = false;
        shark.StartLunge(new ChaseShark.LungeOptions
        {
            overshoot = -0.15f,
            ignoreMaxReach = true,
            trackDuringSurge = true,
            surgeTime = 0.6f,
        });

        // Wait until the jaws are almost on the fish.
        while (shark.IsLunging &&
               !(shark.IsSurging && Vector2.Distance(shark.MouthWorld, player.transform.position) < 1.3f))
            yield return null;

        player.inputEnabled = false;
        yield return SlowTo(0f, 0.2f);
        chaseCamera.size = promptZoom;
        ui.ShowPrompt(ChaseTutorialUI.Prompt.Dash);
        Tutorials.Mark("chase.dash");

        while (!(ui.PromptAge > 0.4f && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame))  // only Space dashes
            yield return null;

        // Dash! Forward, and a little up or down if the player is steering.
        ui.HidePrompt();
        chaseCamera.size = chaseZoom;
        Time.timeScale = 1f;
        player.inputEnabled = true;
        float steer = 0f;
        if (Keyboard.current.wKey.isPressed) steer += 0.5f;
        if (Keyboard.current.sKey.isPressed) steer -= 0.5f;
        player.dashEnabled = true;
        player.ForceDash(new Vector2(1f, steer));

        // Let the jaws snap shut behind the fish, then put the danger back.
        for (float t = 0f; t < 2.5f && shark.IsLunging; t += Time.deltaTime) yield return null;
        shark.biteEnabled = true;
    }

    // A gentle warm-up so the tutorial doesn't jump straight into the real chase: the shark is slow to
    // line up with the fish and gives extra warning; the first lunges are fakes that surge, slow down and
    // stop short (and can't bite). Only in the first-time tutorial: not later in the stage, not in Endless.
    IEnumerator WarmUp()
    {
        speedTarget = tutorialSpeed;
        for (float t = 0f; t < 2.5f; t += Time.deltaTime) yield return null;
        ui.Punch("DODGE!", 1.2f);
        for (int i = 0; i < warmUpLunges; i++)
        {
            if (player.IsDead) yield break;
            bool fake = i < warmUpFakes;
            shark.biteEnabled = !fake;
            shark.StartLunge(new ChaseShark.LungeOptions
            {
                // Fakes stop well short of the fish. The ones after them lock on just the same but still fall a
                // little short (the X shows where), and wait a moment longer before they strike.
                overshoot = fake ? -1.4f : -warmUpRealShortfall,
                ignoreMaxReach = true,
                surgeTime = fake ? 1.0f : 0.7f,         // slower surges, easing off at the end
                extraTelegraph = fake ? 0.9f : 0.6f + warmUpRealLag,    // more warning
                aimLag = 3f,                            // slow to line up: moving up/down dodges easily
            });
            while (shark.IsLunging) yield return null;
            shark.biteEnabled = true;
            for (float t = 0f; t < warmUpGap; t += Time.deltaTime) yield return null;
        }
        shark.biteEnabled = true;
    }

    IEnumerator QuickStart()
    {
        ui.FadeTo(0f, 0.5f);
        player.inputEnabled = true;
        speedTarget = startSpeed;
        chaseCamera.speed = startSpeed * 0.5f;

        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            shark.reach = Mathf.Lerp(-4f, shark.cruiseReach, Mathf.SmoothStep(0f, 1f, t / 0.7f));
            yield return null;
        }
        shark.Cruise();
        ui.Punch("SWIM!", 1f);
        AudioManager.Sfx("chase_start", 0.8f, 0f);
        AudioManager.PlayChaseMusic();
        ui.RevealHud(0.1f);
    }

    void StartEndless()
    {
        if (stage == Stage.Over) return;
        stage = Stage.Endless;
        level.content = ChaseLevel.Content.Full;
        player.inputEnabled = true;
        lungeTimer = calmStartSeconds + (gentleRestart ? 3f : 0f) + Random.Range(lungeInterval.x * 0.6f, lungeInterval.y * 0.6f) / Mathf.Max(0.1f, lungeFrequency);
        distanceStartX = chaseCamera.Center.x;
        showDistance = showDistanceCounter || endless;
        ui.ShowDistance(showDistance);
    }

    // ------------------------------------------------------------------ nets

    // The first net comes during the tutorial: one net on its own, the NETS! card when it's on screen,
    // then a moment to get through it (or struggle free) before the warm-up lunges start.
    IEnumerator TutorialNet()
    {
        speedTarget = tutorialSpeed;
        level.netsAllowed = true;
        level.forceNetNext = true;
        NetTrap net = null;
        for (float t = 0f; t < 15f && net == null; t += Time.deltaTime)
        {
            if (player.IsDead) yield break;
            net = NetOnScreen();
            yield return null;
        }
        if (net == null) yield break;   // never showed up: the endless-stage card will catch the first one
        // Caught in this first net (not dashing through it): slow motion while the fish struggles free.
        NetTrap lessonNet = level.LessonNet != null ? level.LessonNet : net;
        if (lessonNet != null) lessonNet.Caught += OnFirstNetCaught;
        yield return NetLesson(net);
        // Wait until the fish is past the net (or free of it) before the shark starts again.
        for (float t = 0f; t < 12f; t += Time.deltaTime)
        {
            if (player.IsDead) yield break;
            bool held = NetTrap.Holding != null;
            bool behind = net != null && !net.IsTorn && net.transform.position.x > player.transform.position.x - 0.5f;
            if (!held && !behind) break;
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
    }

    [Tooltip("Time scale while the fish is held in the tutorial's first net (like the dash lesson's slow motion). First net only.")]
    [Range(0.05f, 1f)] public float firstNetSlow = 0.3f;

    // Only the first net, only when it catches the fish (dashing through it never calls this).
    void OnFirstNetCaught(NetTrap net)
    {
        net.Caught -= OnFirstNetCaught;   // once
        if (stage == Stage.Over || endless) return;
        StartCoroutine(FirstNetSlowMo(net));
    }

    IEnumerator FirstNetSlowMo(NetTrap net)
    {
        chaseCamera.size = promptZoom;
        yield return SlowTo(firstNetSlow, 0.2f);
        while (net != null && net.IsHolding && !player.IsDead && stage != Stage.Over)
        {
            if (Time.timeScale > 0f) Time.timeScale = firstNetSlow;   // keep it slow (a card may pause and restore)
            yield return null;
        }
        chaseCamera.size = chaseZoom;
        if (stage != Stage.Over && !player.IsDead) yield return SlowTo(1f, 0.25f);
    }

    // The first net on screen: the card with both ways out of one.
    IEnumerator NetLesson(NetTrap net)
    {
        netLessonRunning = true;
        Tutorials.Mark("chase.net");
        Catalog.Discover("net"); Catalog.Discover("fishing");      // the Fishing Nets page, and Industrial Fishing it sits in
        lungeTimer = Mathf.Max(lungeTimer, 2.5f);   // a moment to deal with the net before the next lunge
        yield return ShowClips("nets");
        netLessonRunning = false;
    }

    NetTrap NetOnScreen()
    {
        foreach (NetTrap n in NetTrap.All)
        {
            if (n == null || n.IsTorn) continue;
            float x = n.transform.position.x;
            if (x > chaseCamera.Left + 1f && x < chaseCamera.Right - 1.5f) return n;
        }
        return null;
    }

    void OnNetCaught(NetTrap net)
    {
        if (chaseCamera != null) chaseCamera.Shake(0.12f, 0.25f);
    }

    // ------------------------------------------------------------------ ending

    // The coral appears ahead, a slow-motion lesson points it out, then the camera
    // brakes so the fish can reach it. Reaching it starts the cutscene.
    IEnumerator ShelterSequence()
    {
        stage = Stage.Shelter;                 // stops lunges and the speed ramp
        level.content = ChaseLevel.Content.None;  // clear water ahead
        coral = SpawnCoral(level.PastSeenNets(chaseCamera.Right + coralAhead, shelterNetClearance));
        if (coral != null) level.ClearNetsNear(coral.position.x, shelterNetClearance);
        if (coral == null)
        {
            Debug.LogWarning("ChaseDirector: no coral sprite for the shelter. Assign Coral Sprite.");
            yield break;
        }
        SpriteRenderer coralRenderer = coral.GetComponent<SpriteRenderer>();

        // Wait until the coral is properly on screen.
        while (coralRenderer.bounds.center.x > chaseCamera.Right - 1.5f) yield return null;
        if (stage != Stage.Shelter) yield break;  // died on the way

        Catalog.Discover("coral", coralRenderer.sprite);
        if (!Tutorials.Seen("chase.shelter"))      // the lesson shows once, ever
        {
            Tutorials.Mark("chase.shelter");
            // Lesson: slow to a stop, dim the scene, flash the coral.
            player.inputEnabled = false;
            yield return SlowTo(0f, 0.3f);

            SpriteRenderer dimmer = WorldDimmer();
            FlashHighlight flash = FlashHighlight.Flash(coral.gameObject, 0f, trashFlashRate, true);
            flash.flashColor = coralFlashColor;
            flash.BringToFront(dimSortingLayer, dimSortingOrder + 1);
            StartCoroutine(FadeDimmer(dimmer, trashDim, 0.3f));

            bool coralHigh = coralRenderer.bounds.center.y > chaseCamera.Center.y;
            ui.ShowPrompt(ChaseTutorialUI.Prompt.Shelter, coralHigh ? -280f : 280f);

            while (!(ui.PromptAge > 0.8f && ContinueIndicator.Pressed()))
                yield return null;

            ui.HidePrompt();
            yield return FadeDimmer(dimmer, 0f, 0.25f);
            if (flash != null) Destroy(flash);

            yield return null;  // let this key press go by
            player.inputEnabled = true;
            yield return SlowTo(1f, 0.25f);
        }

        // Brake the camera once the coral is far enough in, then wait for the fish to reach it.
        while (stage == Stage.Shelter)
        {
            Vector2 c = coralRenderer.bounds.center;
            if (c.x <= Mathf.Lerp(chaseCamera.Left, chaseCamera.Right, coralStopAt)) speedTarget = 0f;

            if (Vector2.Distance(player.transform.position, c) <= coralReachRadius)
            {
                yield return Cutscene(c);
                yield break;
            }
            yield return null;
        }
    }

    // Placeholder cutscene: fish hides, shark snaps at the coral and leaves, fade, next scene.
    IEnumerator Cutscene(Vector2 hidePoint)
    {
        stage = Stage.Cutscene;
        pauseAllowed = false;
        CutsceneRun run = Cutscenes.Begin("chase.escape", transform);   // SKIP once seen: the hiding, ESCAPED!, the spirit's talk and the swim out
        AudioManager.FadeOutMusic(3f, false);   // the chase theme dies away as the fish hides
        bool firstClear = !Progress.IsCompletedSaved(SceneFlow.Chase);
        Progress.Complete(SceneFlow.Chase);  // unlocks Shark Chase in ENDLESS
        SceneFlow.ClearEndless();
        player.inputEnabled = false;
        shark.biteEnabled = false;
        if (health != null) health.decayOverTime = false;  // can't starve during the cutscene
        speedTarget = 0f;
        ui.SetLetterbox(1f);
        ui.ShowDistance(false);

        // Glide the fish into the coral (constrainPosition runs every frame on the fish).
        player.constrainPosition = p => Vector2.MoveTowards(p, hidePoint, 1.5f * Time.deltaTime);

        yield return new WaitForSeconds(0.6f);

        // The shark lunges at the coral and snaps on nothing. Its jaws can't go into the coral, so they stop
        // just at the coral's near edge (a little overlap, for the art's soft edge).
        SpriteRenderer coralArt = coral != null ? coral.GetComponent<SpriteRenderer>() : null;
        shark.StartLunge(new ChaseShark.LungeOptions
        {
            overshoot = -0.8f,
            useStopX = coralArt != null,
            stopX = coralArt != null ? coralArt.bounds.min.x + coralArt.bounds.size.x * coralBiteOverlap : 0f,
            ignoreMaxReach = true,
            trackDuringSurge = true,
            surgeTime = 0.5f,
        });
        for (float t = 0f; t < 3f && shark.IsLunging; t += Time.deltaTime)
        {
            if (shark.CurrentMode == ChaseShark.Mode.Lunge && !shark.IsTelegraphing && !shark.IsSurging) break;  // snapped
            yield return null;
        }
        chaseCamera.Shake(0.2f, 0.4f);

        yield return new WaitForSeconds(0.5f);

        // The shark gives up and swims back out of view.
        shark.SetScripted(shark.reach);
        float from = shark.reach;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            shark.reach = Mathf.Lerp(from, -6f, Mathf.SmoothStep(0f, 1f, t / 1.5f));
            yield return null;
        }
        shark.Hide();

        ui.Punch(safeText, 1.8f);
        AudioManager.Sfx("level_clear", 1f, 0f);
        if (firstClear) ui.Hint("ENDLESS MODE UNLOCKED", 3f);
        yield return new WaitForSeconds(2.2f);

        yield return SpiritVisit(coralArt);

        if (titleCardAfterChase)
        {
            yield return SwimOutAndWipe();
            run.End();
            Time.timeScale = 1f;
            SceneManager.LoadScene(nextScene);
            yield break;
        }

        // Fade out and load the next level.
        ui.FadeTo(1f, 1f);
        yield return new WaitForSecondsRealtime(1.2f);
        run.End();
        Time.timeScale = 1f;
        SceneManager.LoadScene(nextScene);
    }

    [Header("The water spirit, after ESCAPED!")]
    [Tooltip("The talk in Resources/Dialogue. Empty = no visit.")]
    public string spiritTalk = "escape_spirit";
    [Tooltip("How solid the coral stays while the fish is seen through it.")]
    [Range(0.1f, 1f)] public float coralSeeThrough = 0.4f;
    [Tooltip("Where on the screen the coral ends up after the camera has moved right (0 = left edge, 1 = right).")]
    [Range(0.1f, 0.5f)] public float visitCoralAt = 0.28f;
    [Tooltip("Seconds the camera takes to move over.")]
    public float visitPanSeconds = 1.4f;
    [Tooltip("How high up the screen the fish sits during the talk (0 = bottom edge), to be clear of the dialogue box. " +
             "The camera comes closer to get it there.")]
    [Range(0.2f, 0.5f)] public float visitFishAt = 0.4f;

    // Still in the coral: it turns see-through, the camera moves right and comes closer, and the water spirit appears
    // there to talk. The fish's name plate is on the left and the spirit's on the right, as they are in the scene.
    // The fish is down on the sea floor, so the closer view is what lifts it clear of the dialogue box.
    // Then the camera and the coral are handed back for the swim out.
    IEnumerator SpiritVisit(SpriteRenderer coralArt)
    {
        if (string.IsNullOrEmpty(spiritTalk) || coralArt == null) yield break;
        float x = coralArt.bounds.center.x;
        level.ClearNetsNear(x, 14f);                              // none comes into view as the camera moves over
        Color solid = coralArt.color;
        Vector2 from = chaseCamera.Center;
        chaseCamera.focusPoint = from;
        chaseCamera.focusWeight = 1f;
        float zoom = chaseCamera.size;
        float close = Mathf.Clamp((coralArt.bounds.center.y - chaseCamera.minBottom) / (2f * visitFishAt), 1.7f, zoom);
        chaseCamera.size = close;
        // (a focus this low is held at the lowest view the camera allows, whatever the zoom is on the way)
        Vector2 to = new Vector2(x + (0.5f - visitCoralAt) * 2f * close * chaseCamera.Cam.aspect, chaseCamera.minBottom);
        for (float t = 0f; t < visitPanSeconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / visitPanSeconds);
            chaseCamera.focusPoint = Vector2.Lerp(from, to, k);
            coralArt.color = new Color(solid.r, solid.g, solid.b, solid.a * Mathf.Lerp(1f, coralSeeThrough, k));
            yield return null;
        }
        chaseCamera.focusPoint = to;

        yield return StoryTalk.Run(this, spiritTalk, player.transform, true);

        chaseCamera.size = zoom;
        Vector2 back = chaseCamera.Center;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.7f);
            chaseCamera.focusPoint = new Vector2(back.x, Mathf.Lerp(back.y, from.y, k));
            coralArt.color = new Color(solid.r, solid.g, solid.b, solid.a * Mathf.Lerp(coralSeeThrough, 1f, k));
            yield return null;
        }
        coralArt.color = solid;
        chaseCamera.SetScrollX(chaseCamera.Center.x);             // the scroll carries on from where the camera is
        chaseCamera.focusWeight = 0f;
    }

    // The fish leaves the coral and swims off to the right while the camera scrolls on, the
    // title theme fades in, and a bubble wipe sweeps across and covers the screen. The Reef
    // then plays the OCEANUS title card from under the same bubbles (see TitleCardSequence).
    IEnumerator SwimOutAndWipe()
    {
        SceneFlow.TitleCardPending = true;
        AudioManager.MusicLocked = true;
        AudioManager.FadeMusicTo(AudioManager.TitleTheme, 0.8f, 2.5f);

        speedTarget = swimOutCameraSpeed;
        float swimTime = 0f;
        player.constrainPosition = p =>
        {
            swimTime += Time.deltaTime;
            float push = Mathf.Lerp(0.8f, swimOutFishSpeed, Mathf.Clamp01(swimTime / 1.2f));
            float bob = Mathf.Sin(swimTime * 3f) * 0.25f;
            return p + new Vector2(chaseCamera.speed + push, bob) * Time.deltaTime;
        };

        yield return new WaitForSeconds(swimOutSeconds);

        BubbleWipe wipe = BubbleWipe.Get();
        wipe.SetBars(ui.letterboxHeight);   // same bars the chase already shows
        yield return wipe.Cover(wipeSeconds);
        yield return new WaitForSecondsRealtime(0.15f);
    }

    Transform SpawnCoral(float x)
    {
        Sprite sprite = coralSprite;
        if (sprite == null && level.decorSprites != null && level.decorSprites.Length > 0)
            sprite = level.decorSprites[0];
        if (sprite == null) return null;

        float scale = coralHeight / Mathf.Max(0.01f, sprite.bounds.size.y);
        float bottom = -sprite.bounds.min.y * scale;

        GameObject go = new GameObject("Shelter Coral");
        go.transform.position = new Vector3(x, level.FloorY(x) + bottom - 0.1f, 0f);
        go.transform.localScale = new Vector3(scale, scale, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (level.spriteMaterial != null) sr.sharedMaterial = level.spriteMaterial;
        sr.sortingLayerName = "shelter";  // drawn in front of the fish, so it hides inside
        sr.sortingOrder = 5;
        // The same glow the Reef's corals get: a pulsing halo behind it and twinkling sparkles.
        CoralGlow glow = go.AddComponent<CoralGlow>();
        glow.haloLayer = level.groundSortingLayer;        // behind the fish
        glow.haloOrder = level.groundSortingOrder + 1;
        glow.sparkleLayer = "shelter";                    // in front of the coral
        glow.sparkleOrder = 6;
        glow.material = level.spriteMaterial;
        return go.transform;
    }

    // ------------------------------------------------------------------ events

    void OnBitten()
    {
        lastBite = Time.time;
        ComboMeter.End();   // a bite breaks the combo
        chaseCamera.Shake(0.45f, 0.7f);
        ui.FlashWarning();
        ui.FlashHurt();
        // A bite hurts a lot but is not instant death (unless the fish was already low).
        if (health != null) health.Damage(biteDamage, "Shark bite");
    }

    // Swimming into the shark (not its open jaws): the same as a bite (Touch Capped At Bite).
    void OnTouchedShark()
    {
        lastBite = Time.time;
        ComboMeter.End();
        chaseCamera.Shake(0.45f, 0.7f);
        ui.FlashWarning();
        ui.FlashHurt();
        float damage = health != null ? health.Max * touchDamageFraction : 0f;
        if (touchCappedAtBite) damage = Mathf.Min(damage, biteDamage);
        // Just dodged a bite and bumped the shark (within 1 s of its jaws snapping): a bite's damage, not death.
        if (touchAfterBiteWindow > 0f && Time.time - shark.LastBiteTime <= touchAfterBiteWindow) damage = Mathf.Min(damage, biteDamage);
        GameTips.TouchedShark();
        if (health != null) health.Damage(damage, "Shark bite");
    }

    void OnFishDied()
    {
        if (stage == Stage.Cutscene) return;  // safe in the coral

        bool counted = endless && stage == Stage.Endless;
        stage = Stage.Over;
        pauseAllowed = false;
        AudioManager.FadeOutMusic(1.6f, true);   // chase theme fades out, reef ambience returns
        StopAllCoroutines();
        if (worldDimmer != null) worldDimmer.color = new Color(0f, 0f, 0f, 0f);  // a lesson may have been dimming
        Time.timeScale = 1f;  // the game over menu waits in game time, so time has to run
        ui.HidePrompt();
        ui.SetLetterbox(0.6f);
        ui.ShowDistance(showDistance);
        if (counted) ReportEndlessResult();
        speedTarget = 0f;  // the camera coasts to a stop
        if (shark.CurrentMode != ChaseShark.Mode.Exit) shark.Exit();
    }

    // Endless: the distance, for the records on the Game Over screen (which saves a new best).
    void ReportEndlessResult() => EndlessRun.Set("distance", Mathf.Max(0, Mathf.FloorToInt(chaseCamera.Center.x - distanceStartX)));

    void OnChomped(float strength)
    {
        if (strength >= 0.9f && shark.IsLunging) pendingSnap = Time.time;
        if (strength >= 0.5f)
        {
            chaseCamera.Shake(0.18f * strength, 0.35f);
        }
    }

    void OnTelegraphed()
    {
        ui.FlashWarning();
        AudioManager.Sfx("shark_lunge", 0.85f, 0.06f, 0.5f);
    }

    // ------------------------------------------------------------------ helpers

    // Mid-water, Fish Start Reach in from the left edge of the chase view.
    void PlaceFish()
    {
        Vector3 p = player.transform.position;
        p.x = chaseCamera.Left + fishStartReach;
        p.y = Mathf.Lerp(level.FloorY(p.x), level.surfaceY, 0.5f);
        player.transform.position = p;
    }

    // Eases the game speed to a target over real time (slow motion in and out of prompts).
    IEnumerator SlowTo(float target, float seconds)
    {
        float from = Time.timeScale;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            if (stage == Stage.Over) yield break;
            Time.timeScale = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        Time.timeScale = target;
    }

    static bool AnyPressed(params Key[] keys)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return false;
        foreach (Key k in keys)
            if (kb[k].wasPressedThisFrame || kb[k].isPressed) return true;
        return false;
    }
}