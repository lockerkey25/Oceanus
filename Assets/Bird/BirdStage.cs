using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
// Stage 3, Overfishing: the bird. The scene "Overfishing" is nearly empty (camera + light); this builds
// everything when it loads, so there is nothing to wire up by hand.
//   - The camera flies right on its own (like the offline dino game); Space swoops the bird into the water
//     along a parabola (BirdController). Fish swim towards it. Catching one feeds the bird (hunger + HP).
//   - Every fish is food. Fish caught in one dive (and the dives chained from underwater) count up as a combo.
//   - Early on, big shimmering schools come by (only at the start: later the sea is fished out).
//   - Trash drifts in the water: swooping into it hurts (Trash Damage) and breaks the fish combo.
//   - Oil spreads over the sea as you fly (OilSurface). Diving into oil oils the bird. At full coverage
//     there are no fish left, the bird starves, and in story mode that ends the stage.
//   - Story mode: coverage grows over Story Meters. Endless mode: it grows towards a cap and never ends the
//     run by itself; the score is the distance flown.
// Fish species, speeds and the story length are all fields below, so they are easy to swap.
public partial class BirdStage : MonoBehaviour
{
    [System.Serializable]
    public class Species
    {
        public string name = "fish";
        [Tooltip("Resources/Bird/<sprite>; the art is the same as the Reef's NPC fish.")]
        public string sprite = "npcfish1";
        [Tooltip("How wide it is drawn, in world units.")]
        public float width = 0.8f;
        [Tooltip("HP the bird gets for catching it (the hunger clock also starts over).")]
        public float food = 6f;
        public Vector2 speed = new Vector2(1.2f, 2.4f);
        [Tooltip("Swimming depth range (world Y). The bird's swoop bottoms out near -4.4.")]
        public Vector2 depth = new Vector2(-3.0f, -2.6f);
        public float weight = 1f;
        [Tooltip("The art faces right (the small reef fish); the npcfish face left.")]
        public bool facesRight = false;
    }
    [Header("Story / endless")]
    [Tooltip("Story: how far (metres) you fly before the whole sea is oil.")]
    public float storyMeters = 450f;   // was 700: playtest said the bird stage was far too long
    [Tooltip("Shown metres per world unit flown. 11.1 makes the whole story flight (Story Meters) read about 5000 m.")]
    public float metresPerUnit = 11.1f;
    [Tooltip("Endless: the most the sea is covered, however far you fly.")]
    public float endlessCap = 0.9f;
    [Tooltip("Endless: how quickly coverage approaches the cap (metres).")]
    public float endlessHalf = 500f;
    [Range(0.5f, 1f)] public float endCoverage = 0.97f;
    [Header("Ending: time swipes (story)")]
    [Tooltip("The flight you control ends with the sea only partly in oil. Then, as a cutscene, days and nights " +
             "swipe past: each leaves more oil, with a little flying in between, until there is no clean water left. " +
             "Then you have the bird again, over a sea with nothing to eat. Off: the sea fills as you fly.")]
    public bool timeSkips = false;   // off: the clock swipes now belong to the whale's part (WhaleStage)
    [Tooltip("Share of the sea in oil when the flight you control ends.")]
    [Range(0.3f, 0.75f)] public float flownOil = 0.5f;
    [Tooltip("How many swipes bring the rest.")]
    public int swipes = 3;
    [Tooltip("Seconds one swipe takes (night, then morning), and the flying seen between swipes.")]
    public float swipeSeconds = 1.7f;
    public float flyBetween = 2f;
    [Tooltip("Metres to the canister covered by all the swipes together (the journey's distance; see JourneyHud).")]
    public float skipMetres = 7400f;
    [Tooltip("Seconds after you get the bird back before the oiled sea starts to starve it.")]
    public float drainDelay = 1.2f;
    float swipedOil, skippedMetres, drainFrom;
    bool swiped;
    float endDip;
    float stageAudio = 1f;         // the sea's own sounds fade out through the ending
    bool oilGone;
    float oilClear = 1f;           // 1 = the oil's look on the sea and the screen, 0 = clean (it clears after the bird dies)                  // the camera looking down at the sea as the whale comes up (the ending)
    public bool Skipping { get; private set; }               // the cutscene of swipes is playing
    // Metres of the journey covered in this stage: flown (a metre each world unit) and swiped past.
    public float Travelled => Mathf.Max(0f, camX - startX) + skippedMetres;
    // How far the flight you control goes: as far as it did when the sea filled on the way.
    float FlightLength => storyMeters * successCoverage;
    // How worn the journey is, for the bird's speed and hunger: as the flight always had it.
    float Wear => story ? Mathf.Min(Flown / storyMeters, successCoverage) : coverageNow;
    // The flight that counts toward the sea filling: not what is flown while the opening lines are said.
    float Flown => camX - talkedX;
    [Header("Flight")]
    public float minSpeed = 5.6f;
    public float maxSpeed = 9f;
    [Header("Weight (oil on the feathers makes the bird heavier, so it flies lower)")]
    [Tooltip("How much lower the bird flies when fully oiled. It rises again as the oil washes off.")]
    public float maxHeightLoss = 2.6f;   // was 1.5: the drop was hard to see
    [Tooltip("Shape of the drop: below 1 makes even a little oil pull the bird down clearly.")]
    [Range(0.3f, 1f)] public float heightLossCurve = 0.6f;
    [Tooltip("However oiled, the bird never flies lower than this far above the water line.")]
    public float minAboveWater = 0.8f;
    public float horizonY = -1f;
    [Tooltip("The sea drawn in perspective, as in the fish stages: it recedes to a horizon that shifts as the camera moves, " +
             "with oil, litter and boats lying on it. Off = the old flat band of oil.")]
    public bool perspectiveSea = true;
    [Tooltip("Where the horizon sits between eye level (0) and the wave line (1). Smaller = more sea.")]
    [Range(0.04f, 0.4f)] public float seaHorizon = 0.1f;
    bool SeaInPerspective => perspectiveSea && VisualSettings.DepthFXOn;
    [Tooltip("How far below the wave line the darker far water takes to fade away (world units).")]
    public float farBandFade = 1.4f;
    [Header("Fish")]
    public float spawnInterval = 0.8f;
    public float spawnAhead = 1.6f;
    [Tooltip("Spawn rate is multiplied by (1 - coverage) to this power.")]
    public float coveragePower = 1.3f;
    public Species[] species = DefaultSpecies();
    [Header("Big schools (early only)")]
    [Tooltip("Story: schools only come in the first part of the flight (share of it). Endless: the first School Seconds.")]
    [Range(0f, 1f)] public float schoolUntil = 0.35f;
    public float schoolSeconds = 60f;
    [Tooltip("Seconds between schools (min, max).")]
    public Vector2 schoolInterval = new Vector2(7f, 11f);
    public Vector2Int schoolSize = new Vector2Int(7, 11);
    [Header("Trash in the water")]
    [Tooltip("HP lost when the bird swoops into trash.")]
    public float trashDamage = 18f;
    [Tooltip("Seconds between pieces of trash at the start and late in the flight (min..max each).")]
    public Vector2 trashIntervalEarly = new Vector2(1.5f, 2.4f);
    public Vector2 trashIntervalLate = new Vector2(0.6f, 1.2f);
    [Tooltip("No trash for this many seconds at the start.")]
    public float trashStartSeconds = 7f;
    public float trashWidth = 0.75f;
    [Header("Fish combo")]
    [Tooltip("Show the fish caught in one dive chain as a combo.")]
    public bool fishCombo = true;
    [Header("Hunger")]
    public float baseHunger = 5f;
    [Tooltip("Seconds between hunger bites on a clean sea, and on a fully oiled one.")]
    public float hungerIntervalClean = 4.5f;   // gentler (playtest: "hunger is a bit too fast")
    public float hungerIntervalOiled = 2f;
    [Tooltip("Story: HP lost per second once the whole sea is oil (100 HP gone in about 3 s).")]
    public float fullOilDrain = 0f;   // no forced starvation: the bird just has nothing to eat, and the hunger does the rest
    private float fullOilDebt;
    [Header("Feel")]
    public float diveCameraDip = 1.9f;
    [Tooltip("Story: dying once the sea is at least this much oil counts as finishing the stage (it looks all oil well before 100%).")]
    [Range(0.5f, 1f)] public float successCoverage = 0.72f;   // was 0.9, then 0.8: dying near the end should count
    [Tooltip("Story: the music starts to distort when this much of the sea is oil...")]
    [Range(0f, 1f)] public float musicSoursAt = 0.6f;
    [Tooltip("...and is fully distorted at this much.")]
    [Range(0f, 1f)] public float musicSouredAt = 0.85f;
    public string tbcText = "TO BE CONTINUED";
    [Header("Stage progress (story)")]
    [Tooltip("Oil track centred along the top: the bird rides the spreading oil; the stage is won two thirds along, and the track runs on and fades out.")]
    public bool showStageProgress = true;
    public Color progressColor = new Color(1f, 0.84f, 0.18f, 1f);
    [Tooltip("Bar length and thickness, in reference pixels (1920x1080).")]
    public Vector2 progressSize = new Vector2(900f, 18f);   // was 1180x24: smaller, so it doesn't crowd the HP bar and cards
    [Tooltip("The right end of the track fades out over this many reference pixels (instead of a SEA LOST flag).")]
    public float progressFadeWidth = 240f;
    [Tooltip("Old SEA LOST flag at the right end. Off: the track fades out instead.")]
    public bool showSeaLostFlag = false;
    [Tooltip("Fish icons under the track that fade as the oil passes them.")]
    public int progressFishCount = 7;
    [Tooltip("Size of the bird on the bar, in reference pixels.")]
    public float progressBirdSize = 60f;   // was 80
    // ---- run state ----
    private Camera cam;
    private float camX, camY, startX, speed, runTime, shake, punch;
    private float spawnTimer;
    private bool ended;
    private BirdController bird;
    private FishHealth health;
    private OilSurface oil;
    private CloudSky sky;
    private float skyBaseY;
    private Transform depthQuad;
    private Image oilFill, darken;
    private bool story;
    private float coverageNow;
    private int fishEaten;
    private int hungerSeenEaten;
    private float hungryFor;            // seconds since the last fish
    private float baseFlyHeight;
    private WaterSurface water;
    private Image[] divePips; private Image breathFill, breathBack;
    private Canvas hudCanvas;
    [Header("Dive pips")]
    [Tooltip("Show the dive pips under the HP bar too (they always ride under the bird).")]
    public bool divesOnHud = false;
    private Sprite pixel, ring;
    private Sprite[] birdFrames;
    private RectTransform progressFill, progressBird, progressRoot;
    private Image progressBirdImg;
    private float progressShown, progressAnim;
    private readonly List<Fish> fish = new List<Fish>();
    private readonly List<Particle> particles = new List<Particle>();
    private readonly List<Ripple> ripples = new List<Ripple>();
    private Sprite[][] fishSprites;
    private float totalWeight;
    private class Fish
    {
        public Transform t; public SpriteRenderer sr; public Species sp; public int kind; public float speed, baseY, phase, scale, pop; public bool alive, school;
    }
    private class Trash
    {
        public Transform t; public SpriteRenderer sr; public float speed, baseY, phase, spin, radius; public bool alive;
    }
    private const float BirdOutlineFade = 0.55f;     // the item outlines here are fainter than in the Reef
    private readonly List<Trash> trash = new List<Trash>();
    private Sprite[] trashSprites;
    private float trashTimer = 3f, schoolTimer = 3f;
    private bool chainOn, trashCardShown, tutorialRunning;
    private bool talking;                       // the opening lines are on
    private float talkedX;                      // how far it flew meanwhile
    // Said once per visit: not again after TRY AGAIN, but again on coming back from anywhere else.
    static bool openingSeen;
    private class Particle
    {
        public Transform t; public SpriteRenderer sr; public Vector2 v; public float age, life, gravity, size; public Color color; public bool alive;
    }
    private class Ripple
    {
        public Transform t; public SpriteRenderer sr; public float age, life, size; public Color color; public bool alive;
    }
    public static Species[] DefaultSpecies()
    {
        return new[]
        {
            new Species { name = "minnow", sprite = "npcfish1", width = 0.55f, food = 6f,  speed = new Vector2(1.8f, 3.0f), depth = new Vector2(-3.5f, -2.5f), weight = 3f },
            new Species { name = "fish",   sprite = "npcfish2", width = 0.75f, food = 10f, speed = new Vector2(1.2f, 2.2f), depth = new Vector2(-4.5f, -3.2f), weight = 2.2f },
            new Species { name = "large",  sprite = "npcfish3", width = 0.95f, food = 14f, speed = new Vector2(0.9f, 1.6f), depth = new Vector2(-5.6f, -4.2f), weight = 1.4f },
            new Species { name = "big",    sprite = "npcfish4", width = 1.2f,  food = 26f, speed = new Vector2(0.5f, 1.0f), depth = new Vector2(-6.5f, -5.0f), weight = 0.7f },
            // The small reef fish (SmallFish.cs), 2-frame swims, drawn at the bird's pixel size.
            new Species { name = "yellow",  sprite = "Prey/prey_yellow",  width = 0.95f, food = 9f, speed = new Vector2(1.3f, 2.3f), depth = new Vector2(-4.4f, -3.0f), weight = 1.2f, facesRight = true },
            new Species { name = "striped", sprite = "Prey/prey_striped", width = 1.05f, food = 7f, speed = new Vector2(1.5f, 2.6f), depth = new Vector2(-4.0f, -2.7f), weight = 1.2f, facesRight = true },
            new Species { name = "red",     sprite = "Prey/prey_red",     width = 0.68f, food = 4f, speed = new Vector2(1.9f, 3.1f), depth = new Vector2(-3.6f, -2.5f), weight = 1.0f, facesRight = true },
            new Species { name = "orange",  sprite = "Prey/prey_orange",  width = 0.6f,  food = 4f, speed = new Vector2(1.9f, 3.1f), depth = new Vector2(-3.6f, -2.5f), weight = 1.0f, facesRight = true },
        };
    }
    // ------------------------------------------------------------------ hook
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        openingSeen = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Bird) { openingSeen = false; return; }
        if (FindAnyObjectByType<BirdStage>() != null) return;
        new GameObject("Bird Stage").AddComponent<BirdStage>();
    }
    // ------------------------------------------------------------------ build
    void Awake()
    {
        Time.timeScale = 1f;
        story = !(SceneFlow.Endless && SceneFlow.EndlessRegion == SceneFlow.Bird);
        pixel = MakePixel();
        ring = MakeRing();
        BuildCamera();
        BuildWorld();
        BuildBird();
        BringShip();
        BuildUi();
        // These two look for the bird's FishHealth, so they come last.
        new GameObject("Pause Menu").AddComponent<PauseMenu>();
        HungerIndicator hunger = new GameObject("Hunger Indicator").AddComponent<HungerIndicator>();
        // No HUNGRY card here: hunger was taught in the earlier stages, and the bird's own FISH card covers
        // feeding (it popped up on top of the first bird card, and paused the slow-motion dive lesson).
        hunger.showTutorialCard = false;
        BuildStageAudio();
        // The same Game Over menu as the other stages (in Endless it shows the records). In the story it doesn't
        // open for the success ending (dying once the sea is all oil).
        GameOverMenu gom = GameOverMenu.CreateRuntime(health);
        if (story) gom.openWhen = () => coverageNow < successCoverage;
        // The bird stage's own music. Not while the spirit's talk runs beside the trawler: that is the ship's horns and engines
        // (the music comes in when the talk ends, see Opening).
        musicWaits = story && !SceneFlow.DevBirdNearEnd && !openingSeen;
        if (!musicWaits) StartMusic();
        else AudioManager.FadeOutMusic(0.6f, false);              // whatever was still playing (the menu's theme, coming here with CONTINUE) goes quiet
        if (BubbleWipe.Exists && !StageHandover.Arriving) StartCoroutine(BubbleWipe.Get().Reveal(0.9f));   // arriving from elsewhere with a wipe
        float total = 0f;
        foreach (Species s in species) total += s.weight;
        totalWeight = total;
        spawnTimer = 1.2f;
        // Dev: start close to the end.
        if (SceneFlow.DevBirdNearEnd)
        {
            if (story && timeSkips) camX = 0.93f * FlightLength;     // just before the swipes
            else camX = story ? 0.85f * storyMeters : -endlessHalf * Mathf.Log(1f - 0.85f / endlessCap);
        }
        startX = camX;
        if (SceneFlow.TakeDevCredits()) StartCoroutine(DevCreditsRoll(false));
        else if (SceneFlow.TakeDevGoodEnding()) StartCoroutine(DevCreditsRoll(true));
        else StartCoroutine(Opening());
    }

    bool musicWaits;

    void StartMusic()
    {
        musicWaits = false;
        AudioClip theme = Resources.Load<AudioClip>("Music/bird_theme");   // the bird stage's own music
        if (theme != null) AudioManager.EnsureMusic(theme, 0.6f, 1.2f); else AudioManager.PlayAmbience();
    }

    // The trawler's horn now and then while the talk is held beside it (its engines are already going: FishingShip).
    IEnumerator ShipHorns()
    {
        yield return new WaitForSeconds(1.4f);
        while (talking)
        {
            ShipHorn.Blow(() => bird != null ? bird.transform : null, 0.95f, 0.85f);
            yield return new WaitForSeconds(Random.Range(6.5f, 9f));
        }
    }

    // The main character finds they are a bird and the water spirit explains; then the first-time cards.
    IEnumerator Opening()
    {
        if (story && !SceneFlow.DevBirdNearEnd && !openingSeen)
        {
            openingSeen = true;
            talking = tutorialRunning = true;               // (no trash yet)
            bird.inputEnabled = false;                      // SPACE turns the pages, it doesn't dive
            bool hungered = health.decayOverTime;
            health.decayOverTime = false;
            bool carried = StageHandover.Arriving;
            while (StageHandover.Arriving) yield return null;   // after the old picture and its line of story
            yield return new WaitForSeconds(carried ? 0.3f : 1.2f);
            if (passing != null) StartCoroutine(ShipHorns());
            yield return StoryTalk.Run(this, "bird_spirit", bird.transform, false, true);
            if (musicWaits) StartMusic();
            bird.inputEnabled = true;
            health.decayOverTime = hungered;
            talking = tutorialRunning = false;
        }
        yield return Tutorial();
    }

    // Dev shortcut (Oceanus > Play > The Credits, or The Good Ending with its film first): at once.
    IEnumerator DevCreditsRoll(bool film)
    {
        // The bird scene is only a host: freeze it and silence it, so the bird can't get hurt (or die) behind the credits.
        Time.timeScale = 0f;
        enabled = false;
        if (waves != null) waves.volume = 0f;
        if (wings != null) wings.volume = 0f;
        PauseMenu.Block(true);
        yield return new WaitForSecondsRealtime(0.5f);
        if (film)
        {
            AudioManager.FadeOutMusic(0.05f, false);
            yield return GoodEnding.Play(transform, ok => { });     // nothing is saved: no karma, no clear
        }
        yield return Credits.Play(transform);
        PauseMenu.Block(false);
        Time.timeScale = 1f;
        SceneFlow.LoadMainMenu();
    }

    void BuildCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.78f, 0.95f, 1f);
        cam.transform.position = new Vector3(0f, 0f, -10f);
        if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
        EnsureGlobalLight();
    }
    // Sprites need a light in the 2D renderer. The scene builder adds one; this is the fallback.
    static void EnsureGlobalLight()
    {
        System.Type t = System.Type.GetType("UnityEngine.Rendering.Universal.Light2D, Unity.RenderPipelines.Universal.Runtime");
        if (t == null || FindAnyObjectByType(t) != null) return;
        try
        {
            GameObject go = new GameObject("Global Light 2D");
            Component light = go.AddComponent(t);
            System.Type kind = t.GetNestedType("LightType");
            System.Reflection.PropertyInfo p = t.GetProperty("lightType");
            if (kind != null && p != null) p.SetValue(light, System.Enum.Parse(kind, "Global"));
        }
        catch (System.Exception e) { Debug.LogWarning("Bird stage: could not add a Global Light 2D. " + e.Message); }
    }
    void BuildWorld()
    {
        // Sky.
        Sprite skySprite = FirstSprite("Bird/sky");     // the old single picture: only its height is used
        if (skySprite != null)
        {
            skyBaseY = horizonY + skySprite.bounds.size.y * 0.5f - 0.3f;
            sky = CloudSky.Create(skyBaseY, 0.15f);        // layered, drifting clouds
        }
        // The sea: the reused water body, tint and the wave line, all at the horizon.
        GameObject w = new GameObject("Water");
        w.SetActive(false);
        water = w.AddComponent<WaterSurface>();
        // The live wave line sits where the bird actually enters (the near edge of the perspective sea),
        // so its splashes, ripples and foam happen where the bird hits the water.
        water.restY = horizonY - 0.9f;
        water.followCamera = true;
        water.waterSprite = FirstSprite("Bird/water");
        water.tileSize = new Vector2(9.2f, 5.18f);
        water.scrollSpeed = 0f;
        water.tintBottomY = -80f;   // far below the dive: a tint that ended at -12 left a hard edge across the whale scene
        w.SetActive(true);
        // Plain water between the horizon and the wave line, behind the perspective rows. It fades out
        // below the line, so there is no hard edge where it ends over the water art.
        SpriteRenderer band = new GameObject("Far Water Band").AddComponent<SpriteRenderer>();
        band.sprite = MakeFadeSprite((horizonY - water.restY) / (horizonY - water.restY + farBandFade));
        band.color = new Color(0.10f, 0.42f, 0.62f, 1f);
        band.sortingLayerName = "bg"; band.sortingOrder = -39;
        farBand = band.transform;
        // The same water effects and light as the fish stages: splash waves, spray, bubbles and foam
        // (WaterFX), god rays, caustics and the deepening tint under the surface (DepthFX).
        BuildWaterEffects();
        BuildDeepFill();
        // Depth: the sea gets darker the deeper it is.
        depthQuad = new GameObject("Depth").transform;
        SpriteRenderer dr = depthQuad.gameObject.AddComponent<SpriteRenderer>();
        dr.sprite = MakeDepthSprite();
        dr.sortingLayerName = "bg";
        dr.sortingOrder = -35;
        // The sea surface seen at an angle, with the oil on it.
        oil = new GameObject("Oil Surface").AddComponent<OilSurface>();
        if (SeaInPerspective)
        {
            farBand.gameObject.SetActive(false);                        // the perspective sea replaces the flat band
            oil.BuildInPerspective(cam, water.restY, seaHorizon);
            new GameObject("Sea Life").AddComponent<SeaSurfaceLife>().Build(cam, water.restY, seaHorizon, oil, () => StoryProgress,
                () => bird != null ? bird.transform : null, () => farewell || ended || (bird != null && bird.IsDead));
        }
        else oil.Build(cam, horizonY);
    }
    Transform farBand;
    Transform deepFill;
    DepthFX depthFx;
    // The water art ends a few units under the line. When the camera sinks for the whale scene, this carries the
    // sea on below it: it fades in over the last of the art and is solid after, so there is no edge. It stays off
    // (the camera never sees that deep in play) until the farewell starts.
    void BuildDeepFill()
    {
        const int h = 64;
        Texture2D t = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            float down = 1f - y / (float)(h - 1);                     // 0 at the top of the sprite
            Color c = WhaleHandoff.Bottom;
            c.a = Mathf.SmoothStep(0f, 1f, down);
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        deepFill = new GameObject("Deep Fill").transform;
        for (int i = 0; i < 2; i++)
        {
            SpriteRenderer r = new GameObject(i == 0 ? "Fade" : "Solid").AddComponent<SpriteRenderer>();
            r.transform.SetParent(deepFill, false);
            r.sprite = i == 0 ? Sprite.Create(t, new Rect(0, 0, 2, h), new Vector2(0.5f, 1f), h)
                              : Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4f);
            r.color = i == 0 ? Color.white : WhaleHandoff.Bottom;
            r.sortingLayerName = "bg"; r.sortingOrder = -39;
            // fade: 3 units tall; solid: 60. Both hang from their top edge.
            r.transform.localScale = i == 0 ? new Vector3(1280f, 3f, 1f) : new Vector3(40f, 60f, 1f);
            r.transform.localPosition = new Vector3(0f, i == 0 ? 0f : -3f, 0f);
        }
        deepFill.gameObject.SetActive(false);
    }
    void PlaceDeepFill()
    {
        if (deepFill == null || water == null) return;
        // the top of the fade sits 2.2 units under the wave line: the art's bottom edge (5.1 under it) is inside the solid part
        deepFill.position = new Vector3(camX, water.restY - 2.2f - 0.0f, 0f);
    }

    // White, 1 world unit tall: solid from the top down to `solid` (0..1 of the height), then eases to clear.
    static Sprite MakeFadeSprite(float solid)
    {
        const int w = 4, h = 128;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float down = 1f - y / (float)(h - 1);                      // 0 at the top, 1 at the bottom
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(solid, 1f, down));
            for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
    }

    void BuildWaterEffects()
    {
        if (VisualSettings.WaterFXOn)
        {
            GameObject g = new GameObject("Water FX (bird)");
            g.SetActive(false);
            WaterFX fx = g.AddComponent<WaterFX>();
            fx.surfaceShader = Shader.Find("Oceanus/Water/SurfaceFX");
            fx.particleShader = Shader.Find("Oceanus/Water/Particle");
            fx.refractionAvailable = false;
            g.SetActive(true);
        }
        if (VisualSettings.DepthFXOn)
        {
            GameObject g = new GameObject("Depth FX (bird)");
            g.SetActive(false);
            DepthFX d = depthFx = g.AddComponent<DepthFX>();
            d.layerShader = Shader.Find("Oceanus/DepthFX/Layer");
            d.raysShader = Shader.Find("Oceanus/DepthFX/GodRays");
            d.causticsShader = Shader.Find("Oceanus/DepthFX/Caustics");
            d.tintShader = Shader.Find("Oceanus/DepthFX/DepthTint");
            d.particleShader = Shader.Find("Oceanus/DepthFX/SoftParticle");
            d.surfacePlane = perspectiveSea;      // the same layered sea surface as the fish stages
            d.planeOrder = -38;
            d.planeHorizon = seaHorizon;
            d.planeBlur = DepthFX.StageBlur;
            d.parallaxRidges = false; d.foregroundKelp = false; d.marineSnow = true; d.layeredTerrain = false;   // (a few specks, no more)
            d.diverLight = false; d.raysLightFish = false; d.spotLight = false; d.rayShadows = false;
            d.godRays = true; d.raysFan = false; d.raysIntensity = 0.22f; d.raysDepthFade = 0.2f;   // the Reef's textured shafts
            d.caustics = true; d.causticsIntensity = 0.1f;
            d.depthTint = true; d.maxTint = 0.4f; d.floorY = -11f;
            g.SetActive(true);
        }
    }

    void BuildBird()
    {
        Sprite[] frames = new Sprite[7];
        for (int i = 0; i < frames.Length; i++) { frames[i] = FirstSprite("Bird/bird_" + i); if (frames[i] != null) frames[i].texture.filterMode = FilterMode.Point; }   // pixel art: never smoothed
        birdFrames = frames;
        GameObject go = new GameObject("Bird");
        SpriteRenderer sr = LitSprites.Apply(go.AddComponent<SpriteRenderer>());   // lit: reacts to the light
        sr.sprite = frames[0];
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 10;
        health = go.AddComponent<FishHealth>();
        health.decayAmount = baseHunger;
        bird = go.AddComponent<BirdController>();
        bird.Init(frames, oil, health);
        bird.surfaceY = horizonY - 0.9f;
        baseFlyHeight = bird.flyHeight;
        // (Stamina is shown as DIVES pips under the HP bar now, not as a bar under the bird.)
        bird.WaterCrossed += OnWaterCrossed;
        bird.DiveStarted += () => { shake = Mathf.Max(shake, 0.02f); chainOn = true; };
        ComboMeter.Ended += OnComboEnded;
        bird.ReDived += () => { shake = Mathf.Max(shake, 0.05f); punch = Mathf.Max(punch, 0.08f); };
        health.OnDied += OnDied;
        // Fish art.
        fishSprites = new Sprite[species.Length][];
        for (int i = 0; i < species.Length; i++)
        {
            // "npcfish1" = Resources/Bird/npcfish1; a path with a slash is taken as-is. No single picture
            // there = an animation: <path>_0, _1, ... (the small reef fish).
            string path = species[i].sprite.Contains("/") ? species[i].sprite : "Bird/" + species[i].sprite;
            Sprite s = FirstSprite(path);
            if (s != null) { fishSprites[i] = new[] { s }; continue; }
            var anim = new List<Sprite>();
            for (int k = 0; k < 8; k++) { Sprite fr = FirstSprite(path + "_" + k); if (fr == null) break; anim.Add(fr); }
            fishSprites[i] = anim.Count > 0 ? anim.ToArray() : new Sprite[] { null };
        }
        // Trash art: the Oceanus stage's rubbish and bags.
        var ts = new List<Sprite>();
        foreach (string n in new[] { "trash_0", "trash_1", "trash_2", "trash_3", "bag_0", "bag_1" })
        {
            Texture2D t = Resources.Load<Texture2D>("Oceanus/" + n);
            if (t != null) ts.Add(Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f));
        }
        trashSprites = ts.ToArray();
    }
    void BuildUi()
    {
        // Darkens the screen as the sea fills with oil.
        Canvas back = UIKit.NewCanvas("Oil Darkness", 10, transform);
        back.pixelPerfect = false;
        darken = UIKit.Image("Darken", back.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(darken.rectTransform);
        Canvas ui = hudCanvas = UIKit.NewCanvas("Bird HUD", 100, transform);
        // HP bar (the reused one).
        Sprite[] hp = Resources.LoadAll<Sprite>("Bird/hp");
        System.Array.Sort(hp, (a, b) => string.CompareOrdinal(a.name, b.name));
        GameObject go = new GameObject("HP Bar", typeof(RectTransform), typeof(Image));
        go.SetActive(false);
        go.transform.SetParent(ui.transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        float aspect = hp.Length > 0 ? hp[0].rect.width / hp[0].rect.height : 3f;
        rt.sizeDelta = new Vector2(100f * aspect, 100f);
        rt.anchoredPosition = new Vector2(40f, -30f);
        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        if (hp.Length > 0) img.sprite = hp[0];
        HPBar hpBar = go.AddComponent<HPBar>();
        hpBar.health = health;
        hpBar.states = hp;
        go.SetActive(true);
        // The DIVES pips ride under the bird, where the player is looking (BuildBreathBar). Dives On Hud puts
        // them back under the HP bar.
        if (divesOnHud)
        {
            RectTransform panel = UIKit.Rect("Meters", ui.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(46f, -190f);
            panel.sizeDelta = new Vector2(420f, 130f);
            divePips = new Image[3];
            MeterLabel(panel, "DIVES", 0);
            for (int i = 0; i < divePips.Length; i++)
            {
                Image pipBack = UIKit.Image("Pip", panel, new Color(0.03f, 0.08f, 0.17f, 0.85f));
                pipBack.rectTransform.anchorMin = pipBack.rectTransform.anchorMax = pipBack.rectTransform.pivot = new Vector2(0f, 1f);
                pipBack.rectTransform.anchoredPosition = new Vector2(150f + i * 46f, -2f);
                pipBack.rectTransform.sizeDelta = new Vector2(38f, 22f);
                divePips[i] = UIKit.Image("Fill", pipBack.rectTransform, new Color(0.3f, 0.7f, 1f, 1f));
                divePips[i].rectTransform.anchorMin = Vector2.zero; divePips[i].rectTransform.anchorMax = Vector2.one;
                divePips[i].rectTransform.offsetMin = new Vector2(3f, 3f); divePips[i].rectTransform.offsetMax = new Vector2(-3f, -3f);
            }
        }
        // (The sea's oil is shown by the stage progress track along the top now.)
        if (story && showStageProgress) BuildStageProgress(ui.transform);
        BuildBreathBar();
        BuildOilBlind(ui.transform.parent != null ? ui.transform.parent : transform);

    }
    private Text hint;

    // The stage progress track, centred along the top: the sea as a long pixel track with a moving wave
    // line; oil spreads in from the left as the stage goes on, and the bird rides the edge of the oil
    // (flapping, darker the more oiled it is). The stage is won two thirds along: starve before that and
    // it's game over. The track runs on beyond and fades out, so anywhere that looks like the end counts.
    // Fish icons under the track fade as the oil passes them, the last of them just short of that point:
    // the sea running out of fish.
    // How far through the stage, 0 to 1 (for the journey card), and whether this is the story run.
    public float StoryProgress => Mathf.Clamp01(coverageNow / Mathf.Max(0.01f, successCoverage));

    RawImage progressWave;
    readonly System.Collections.Generic.List<Image> progressFish = new System.Collections.Generic.List<Image>();

    void BuildStageProgress(Transform parent)
    {
        Color navy = UIKit.Ink;
        RectTransform root = UIKit.Rect("Stage Progress", parent);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        root.anchoredPosition = new Vector2(0f, -122f);   // just under the HP bar, still centred
        root.sizeDelta = progressSize;
        progressRoot = root;

        // Everything but the bird sits in a soft-edged clip that fades the right end out. The clip reaches
        // past the left end by the fade width, so only the right end fades.
        float fade = showSeaLostFlag ? 0f : Mathf.Max(0f, progressFadeWidth);
        RectTransform clip = UIKit.Rect("Fade", root);
        clip.anchorMin = Vector2.zero; clip.anchorMax = Vector2.one;
        clip.offsetMin = new Vector2(-(fade + 6f), -40f);
        clip.offsetMax = new Vector2(4f, 8f);
        RectMask2D clipMask = clip.gameObject.AddComponent<RectMask2D>();
        clipMask.softness = new Vector2Int(Mathf.RoundToInt(fade), 0);
        RectTransform track = UIKit.Rect("Track", clip);
        track.anchorMin = Vector2.zero; track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(fade + 6f, 40f);
        track.offsetMax = new Vector2(-4f, -8f);

        Image frame = UIKit.Image("Frame", track, navy);                       // pixel outline
        UIKit.Stretch(frame.rectTransform, -4f);
        Image sea = UIKit.Image("Sea", track, new Color(0.16f, 0.60f, 0.82f, 1f));
        UIKit.Stretch(sea.rectTransform);
        progressWave = new GameObject("Wave", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        progressWave.transform.SetParent(track, false);
        UIKit.Stretch(progressWave.rectTransform);
        progressWave.texture = MakeWaveLine(64, 12, new Color(0.75f, 0.92f, 1f, 1f));
        progressWave.raycastTarget = false;

        Image fill = UIKit.Image("Oil", track, new Color(0.07f, 0.05f, 0.11f, 1f));
        progressFill = fill.rectTransform;
        progressFill.anchorMin = Vector2.zero; progressFill.anchorMax = new Vector2(0f, 1f);
        progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
        Image sheen = UIKit.Image("Sheen", progressFill, new Color(0.55f, 0.45f, 0.8f, 0.45f));   // oily gloss along the top
        sheen.rectTransform.anchorMin = new Vector2(0f, 1f); sheen.rectTransform.anchorMax = new Vector2(1f, 1f);
        sheen.rectTransform.pivot = new Vector2(0.5f, 1f);
        sheen.rectTransform.sizeDelta = new Vector2(0f, 4f); sheen.rectTransform.anchoredPosition = new Vector2(0f, -2f);

        // SEA LOST flag at the end (the full-oil point). Off by default: the track fades out instead.
        if (showSeaLostFlag)
        {
        Image pole = UIKit.Image("Pole", root, navy);
        pole.rectTransform.anchorMin = pole.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        pole.rectTransform.pivot = new Vector2(0.5f, 0f);
        pole.rectTransform.sizeDelta = new Vector2(4f, progressSize.y + 34f);
        pole.rectTransform.anchoredPosition = new Vector2(0f, -progressSize.y * 0.5f - 6f);
        Image tag = UIKit.Image("Flag", root, new Color(1f, 0.886f, 0.65f, 1f));
        tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        tag.rectTransform.pivot = new Vector2(1f, 0f);
        tag.rectTransform.sizeDelta = new Vector2(124f, 28f);
        tag.rectTransform.anchoredPosition = new Vector2(-2f, progressSize.y * 0.5f + 8f);
        Outline to = tag.gameObject.AddComponent<Outline>(); to.effectColor = navy; to.effectDistance = new Vector2(3f, -3f);
        Text tagText = UIKit.Text("Label", tag.rectTransform, "SEA LOST", 14, navy);
        UIKit.Stretch(tagText.rectTransform);
        }

        // Fish under the track.
        Sprite fishSprite = fishSprites != null && fishSprites.Length > 0 ? fishSprites[0][0] : null;
        for (int i = 0; i < progressFishCount && fishSprite != null; i++)
        {
            Image f = UIKit.Image("Fish", track, Color.white);
            f.sprite = fishSprite; f.preserveAspect = true;
            f.rectTransform.anchorMin = f.rectTransform.anchorMax = new Vector2((i + 0.6f) / progressFishCount * FinishAt, 0f);
            f.rectTransform.pivot = new Vector2(0.5f, 1f);
            f.rectTransform.sizeDelta = new Vector2(26f, 16f);
            f.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            progressFish.Add(f);
        }

        // The bird.
        progressBirdImg = UIKit.Image("Bird", root, Color.white);
        progressBirdImg.preserveAspect = true;
        progressBirdImg.sprite = birdFrames != null && birdFrames.Length > 0 ? birdFrames[0] : null;
        progressBirdImg.enabled = progressBirdImg.sprite != null;
        progressBird = progressBirdImg.rectTransform;
        progressBird.anchorMin = progressBird.anchorMax = new Vector2(0f, 0.5f);
        progressBird.pivot = new Vector2(0.5f, 0.2f);   // perched on the track
        progressBird.sizeDelta = new Vector2(progressBirdSize, progressBirdSize);
        Shadow sh = progressBirdImg.gameObject.AddComponent<Shadow>();
        sh.effectColor = UIKit.Ink; sh.effectDistance = new Vector2(2f, -2f);
    }

    // A tileable wave line for the track.
    static Texture2D MakeWaveLine(int w, int h, Color c)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color32[] px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            int y = Mathf.RoundToInt(h * 0.5f + Mathf.Sin(x / (float)w * Mathf.PI * 2f) * h * 0.22f);
            for (int dy = 0; dy < 2; dy++) { int yy = Mathf.Clamp(y + dy, 0, h - 1); px[yy * w + x] = c; }
        }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    const float FinishAt = 0.66f;                  // where along the track the stage is won (nothing marks it)

    // Along the track: evenly up to that point, then most of the rest of the way as the last of the sea goes.
    float TrackPosition(float coverage)
    {
        float s = Mathf.Clamp(successCoverage, 0.01f, 0.99f);
        if (coverage <= s) return coverage / s * FinishAt;
        return FinishAt + Mathf.Clamp01((coverage - s) / (1f - s)) * (1f - FinishAt) * 0.75f;
    }

    void UpdateStageProgress(float dt)
    {
        if (progressFill == null) return;
        float target = TrackPosition(coverageNow);
        progressShown = Mathf.Lerp(progressShown, target, 1f - Mathf.Exp(-6f * dt));
        progressFill.anchorMax = new Vector2(progressShown, 1f);
        progressBird.anchoredPosition = new Vector2(progressShown * progressSize.x, 0f);
        if (progressWave != null)
        {
            float tiles = progressSize.x / 64f;
            progressWave.uvRect = new Rect(-Time.time * 0.25f, 0f, tiles, 1f);   // the water on the track moves
        }
        for (int i = 0; i < progressFish.Count; i++)
        {
            float at = (i + 0.6f) / progressFish.Count * FinishAt;
            Color fc = progressFish[i].color;
            fc.a = Mathf.MoveTowards(fc.a, progressShown >= at ? 0.18f : 1f, dt * 2f);   // oiled-over fish fade out
            progressFish[i].color = fc;
        }
        if (birdFrames != null && birdFrames.Length > 0 && bird != null && !bird.IsDead)
        {
            progressAnim += dt;
            progressBirdImg.sprite = birdFrames[Mathf.FloorToInt(progressAnim / 0.09f) % birdFrames.Length];
        }
        if (bird != null) progressBirdImg.color = Color.Lerp(Color.white, new Color(0.42f, 0.39f, 0.46f, 1f), bird.Oiled01);
    }

    void MeterLabel(RectTransform panel, string text, int row)
    {
        Text t = UIKit.Text(text, panel, text, 18, Color.white, TextAnchor.MiddleLeft);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0f, 1f);
        t.rectTransform.anchoredPosition = new Vector2(0f, -row * 40f);
        t.rectTransform.sizeDelta = new Vector2(150f, 26f);
        Outline o = t.gameObject.AddComponent<Outline>(); o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(2f, -2f);
    }

    Image MeterBar(RectTransform panel, string label, int row, Color fill, out Image back)
    {
        MeterLabel(panel, label, row);
        back = UIKit.Image(label + " Bar", panel, new Color(0.03f, 0.08f, 0.17f, 0.85f));
        RectTransform r = back.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(150f, -row * 40f - 2f);
        r.sizeDelta = new Vector2(230f, 22f);
        Image track = UIKit.Image("Track", r, new Color(0.62f, 0.8f, 0.95f, 0.35f));
        UIKit.Stretch(track.rectTransform, 3f);
        Image f = UIKit.Image("Fill", track.rectTransform, fill);
        f.rectTransform.anchorMin = Vector2.zero; f.rectTransform.anchorMax = new Vector2(0f, 1f);
        f.rectTransform.offsetMin = f.rectTransform.offsetMax = Vector2.zero;
        return f;
    }

    // ------------------------------------------------------------------ stage sounds
    // Ocean waves under everything (on top of the usual ambience), and wing flaps while the bird flies.
    [Header("Sounds")]
    [Range(0f, 1f)] public float wavesVolume = 0.45f;
    [Range(0f, 1f)] public float wingsVolume = 0.35f;
    LoopingSource waves, wings;
    float wingsLevel;

    void BuildStageAudio()
    {
        waves = MakeLoop("Bird/ocean_waves");
        wings = MakeLoop("Bird/wings_flapping");
        if (waves != null) { waves.time = Random.value * waves.clip.length; waves.Play(); }
    }

    LoopingSource MakeLoop(string resource)
    {
        AudioClip clip = Resources.Load<AudioClip>(resource);
        if (clip == null) return null;
        LoopingSource a = LoopingSource.Create(clip.name, transform,
                                               AudioManager.Instance != null ? AudioManager.Instance.SfxGroup : null);
        a.clip = clip; a.volume = 0f;
        return a;
    }

    void UpdateStageAudio(float dt)
    {
        float baseVol = AudioManager.Instance != null ? AudioManager.Instance.SfxBaseVolume : 1f;
        if (waves != null) waves.volume = wavesVolume * baseVol * (bird != null && bird.IsUnderwater ? 0.5f : 1f) * stageAudio;
        if (wings == null || bird == null) return;
        bool flying = !bird.IsDead && !bird.IsDiving && !ended;           // flapping only while flying, not swooping
        wingsLevel = Mathf.MoveTowards(wingsLevel, flying ? 1f : 0f, dt / 0.25f);
        wings.volume = wingsVolume * baseVol * wingsLevel * (1f - 0.4f * bird.Oiled01);   // heavier, tired wings
        wings.pitch = 1f - 0.15f * bird.Oiled01;                                      // oiled wings flap slower
        if (wingsLevel > 0f && !wings.isPlaying) wings.Play();
        else if (wingsLevel <= 0f && wings.isPlaying) wings.Pause();
    }

    // ------------------------------------------------------------------ breath bar (follows the bird)
    // Small bar under the bird, only while breath is being used or refilling; hidden when full.
    SpriteRenderer breathBg, breathFg;
    float breathAlpha;
    const float BreathW = 0.8f, BreathH = 0.09f;

    void BuildBreathBar()
    {
        breathBg = new GameObject("Breath Bar").AddComponent<SpriteRenderer>();
        breathBg.sprite = pixel; breathBg.sortingLayerName = "Default"; breathBg.sortingOrder = 30;
        breathFg = new GameObject("Breath Fill").AddComponent<SpriteRenderer>();
        breathFg.sprite = pixel; breathFg.sortingLayerName = "Default"; breathFg.sortingOrder = 31;
        for (int i = 0; i < pipBacks.Length; i++)
        {
            pipRims[i] = BarPiece("Dive Pip Edge", 58);
            pipBacks[i] = BarPiece("Dive Pip", 59);
            pipFills[i] = BarPiece("Dive Pip Fill", 60);
        }
    }

    // The dive pips, one per swoop, just under where the breath bar shows: bright when ready, the next one
    // filling up. They sit back (fainter) while all are ready.
    readonly SpriteRenderer[] pipRims = new SpriteRenderer[3], pipBacks = new SpriteRenderer[3], pipFills = new SpriteRenderer[3];
    float pipAlpha;
    const float PipsW = 1.05f, PipGap = 0.08f, PipH = 0.085f;      // thin, like the fish's dash bar

    SpriteRenderer BarPiece(string name, int order)
    {
        SpriteRenderer r = new GameObject(name).AddComponent<SpriteRenderer>();
        r.sprite = pixel; r.sortingLayerName = "Default"; r.sortingOrder = order;
        r.color = Color.clear;
        return r;
    }

    void UpdateDivePips(float dt)
    {
        if (pipBacks[0] == null || bird == null) return;
        int full = bird.DivesFull, count = pipBacks.Length;
        bool show = !bird.IsDead && bird.inputEnabled;
        pipAlpha = Mathf.MoveTowards(pipAlpha, !show ? 0f : full >= count ? 0.75f : 1f, dt / 0.2f);
        float width = (PipsW - PipGap * (count - 1)) / count;
        Vector3 at = bird.transform.position + new Vector3(-PipsW * 0.5f, -0.86f, 0f);
        for (int i = 0; i < count; i++)
        {
            float k = i < full ? 1f : i == full ? Mathf.Clamp01(bird.NextDive01) : 0f;
            Vector3 middle = at + new Vector3(i * (width + PipGap) + width * 0.5f, 0f, 0f);
            pipRims[i].transform.position = middle;                          // a pale edge, to stand out on water and oil
            pipRims[i].transform.localScale = new Vector3(width + 0.05f, PipH + 0.05f, 1f);
            pipRims[i].color = new Color(0.9f, 0.97f, 1f, 0.9f * pipAlpha);
            pipBacks[i].transform.position = middle;
            pipBacks[i].transform.localScale = new Vector3(width + 0.03f, PipH + 0.03f, 1f);
            Color back = i == 0 && full == 0 ? new Color(0.55f, 0.1f, 0.18f) : (Color)UIKit.Ink;   // none left: it warns
            back.a = 0.95f * pipAlpha;
            pipBacks[i].color = back;
            pipFills[i].transform.position = middle + new Vector3(-width * 0.5f * (1f - k), 0f, 0f);
            pipFills[i].transform.localScale = new Vector3(Mathf.Max(0.001f, width * k), PipH - 0.012f, 1f);
            Color c = i < full ? new Color(0.45f, 1f, 0.95f) : new Color(0.3f, 0.55f, 0.95f);
            c.a = (k > 0f ? 1f : 0f) * pipAlpha;
            pipFills[i].color = c;
        }
    }

    // No dives left: little stars circle over the bird's head (it is dizzy) until one is ready again.
    SpriteRenderer[] dizzy;
    float dizzyAlpha;
    void UpdateDizzy(float dt)
    {
        if (bird == null) return;
        if (dizzy == null)
        {
            Texture2D t = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            string[] star = { "..y..", ".yyy.", "yyyyy", ".yyy.", "..y.." };
            for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++) t.SetPixel(x, 4 - y, star[y][x] == 'y' ? Color.white : Color.clear);
            t.Apply();
            Sprite sp = Sprite.Create(t, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 40f);
            dizzy = new SpriteRenderer[3];
            for (int i = 0; i < 3; i++)
            {
                dizzy[i] = new GameObject("Dizzy Star").AddComponent<SpriteRenderer>();
                dizzy[i].sprite = sp; dizzy[i].sortingLayerName = "Default"; dizzy[i].sortingOrder = 62; dizzy[i].color = Color.clear;
            }
        }
        bool out_ = bird.DivesFull == 0 && !bird.IsDead && bird.inputEnabled && !bird.IsUnderwater;
        dizzyAlpha = Mathf.MoveTowards(dizzyAlpha, out_ ? 1f : 0f, dt / 0.15f);
        for (int i = 0; i < 3; i++)
        {
            float a = Time.time * 5f + i * 2.094f;
            Vector3 p = bird.transform.position + new Vector3(Mathf.Cos(a) * 0.5f, 0.52f + Mathf.Sin(a) * 0.12f, 0f);
            dizzy[i].transform.position = p;
            dizzy[i].transform.localScale = Vector3.one * (0.9f + 0.25f * Mathf.Sin(a * 1.7f));
            dizzy[i].color = new Color(1f, 0.9f, 0.35f, dizzyAlpha * (Mathf.Sin(a) > 0f ? 1f : 0.65f));
        }
    }

    void UpdateBreathBar(float dt)
    {
        if (breathBg == null || bird == null) return;
        float b = bird.Breath01;
        bool show = !bird.IsDead && bird.inputEnabled && (b < 0.995f || bird.IsHolding);
        breathAlpha = Mathf.MoveTowards(breathAlpha, show ? 1f : 0f, dt / 0.25f);
        Vector3 at = bird.transform.position + new Vector3(0f, -0.62f, 0f);
        breathBg.transform.position = at;
        breathBg.transform.localScale = new Vector3(BreathW + 0.06f, BreathH + 0.06f, 1f);
        breathBg.color = new Color(0.03f, 0.08f, 0.17f, 0.85f * breathAlpha);
        breathFg.transform.position = at + new Vector3(-BreathW * 0.5f * (1f - b), 0f, 0f);
        breathFg.transform.localScale = new Vector3(Mathf.Max(0.001f, BreathW * b), BreathH, 1f);
        Color c = b < 0.25f ? new Color(1f, 0.45f, 0.35f) : new Color(0.55f, 0.95f, 0.9f);
        if (bird.IsHolding) c = Color.Lerp(c, Color.white, 0.4f + 0.4f * Mathf.Sin(Time.time * 18f));
        c.a = breathAlpha;
        breathFg.color = c;
    }

    // A small "hold SPACE" under the bird while it's underwater, until the player has held once
    // (playtest: nobody held Space to stay under longer).
    Text holdHint; bool everHeld; float holdHintAlpha;
    void UpdateHoldHint(float dt)
    {
        if (bird == null) return;
        if (bird.IsHolding) everHeld = true;
        bool cardUp = cardRect != null && cardRect.gameObject.activeSelf;   // the HOLD SPACE card already says it
        bool show = !everHeld && bird.IsUnderwater && !bird.IsDead && !cardUp;
        if (holdHint == null)
        {
            if (!show) return;
            Canvas c = UIKit.NewCanvas("Hold Hint", 95, transform);
            holdHint = UIKit.Text("Hint", c.transform, "hold SPACE", 18, Color.white);
            holdHint.rectTransform.sizeDelta = new Vector2(300f, 30f);
            Outline o = holdHint.gameObject.AddComponent<Outline>(); o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(2f, -2f);
        }
        holdHintAlpha = Mathf.MoveTowards(holdHintAlpha, show ? 1f : 0f, dt * 5f);
        holdHint.color = new Color(1f, 1f, 1f, holdHintAlpha * (0.75f + 0.25f * Mathf.Sin(Time.time * 8f)));
        Vector2 sp = cam.WorldToScreenPoint(bird.transform.position + new Vector3(0f, -1.25f, 0f));
        RectTransform cr = (RectTransform)holdHint.canvas.transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cr, sp, null, out Vector2 lp)) holdHint.rectTransform.anchoredPosition = lp;
        if (everHeld && holdHintAlpha <= 0f) { Destroy(holdHint.canvas.gameObject); holdHint = null; }
    }

    // ------------------------------------------------------------------ oil blindness
    // As oil builds up on the bird (and over the sea), dark oily smears close in from the edges of the
    // screen and cover more of it: the player is partly blinded.
    RawImage oilBlind;
    float blindAmount;
    [Header("Oil blindness")]
    [Tooltip("How much of the screen oil can cover at most (0 = never, 1 = can black it out).")]
    [Range(0f, 1f)] public float maxBlind = 0.85f;

    void BuildOilBlind(Transform parent)
    {
        Canvas c = UIKit.NewCanvas("Oil Blindness", 60, transform);
        c.pixelPerfect = false;
        oilBlind = new GameObject("Smear", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        oilBlind.transform.SetParent(c.transform, false);
        UIKit.Stretch(oilBlind.rectTransform);
        oilBlind.raycastTarget = false;
        oilBlind.texture = MakeOilSmear(512, 288);
        oilBlind.color = new Color(1f, 1f, 1f, 0f);
    }

    void UpdateOilBlind(float dt)
    {
        if (oilBlind == null || bird == null) return;
        float want = Mathf.Clamp01(bird.Oiled01 * 0.85f + Mathf.Max(0f, coverageNow - 0.35f) * 0.6f) * oilClear;
        blindAmount = Mathf.MoveTowards(blindAmount, want, dt * (want > blindAmount ? 2.5f : (oilClear < 1f ? 3f : 0.4f)));   // fast to smear, slow to clear (but fast once the bird has died)
        // Show the middle part of a wide smear texture; more oil shows more of it, so it closes in.
        // The window always stays inside the texture (no clamped edge pixels = no streaks).
        float zoom = Mathf.Lerp(0.5f, 0.96f, blindAmount);
        float wob = Mathf.Sin(Time.time * 0.3f) * 0.015f * (1f - zoom);
        oilBlind.uvRect = new Rect(0.5f - zoom * 0.5f + wob, 0.5f - zoom * 0.5f, zoom, zoom);
        oilBlind.color = new Color(1f, 1f, 1f, Mathf.Clamp01(blindAmount * 1.4f) * maxBlind);
    }

    // Dark, glossy oil: solid at the edges, broken blotches further in, clear in the middle.
    static Texture2D MakeOilSmear(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // The texture spans twice the screen each way: zooming in only ever shows its middle.
                float u = ((x + 0.5f) / w * 2f - 1f) * 2f, v = ((y + 0.5f) / h * 2f - 1f) * 2f;
                float r = Mathf.Sqrt(u * u * 0.8f + v * v);
                float n = Mathf.PerlinNoise(x * 0.0225f, y * 0.03f) * 0.6f + Mathf.PerlinNoise(x * 0.06f + 7f, y * 0.06f) * 0.4f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, r + (n - 0.5f) * 0.55f));
                float sheen = Mathf.PerlinNoise(x * 0.04f + 3f, y * 0.025f) > 0.72f ? 0.12f : 0f;   // a little gloss
                px[y * w + x] = new Color(0.03f + sheen * 0.6f, 0.02f + sheen * 0.4f, 0.05f + sheen, a);
            }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    // ------------------------------------------------------------------ tutorial (story mode, first time)
    Text cardTitle, cardBody; RectTransform cardRect; CanvasGroup cardGroup;

    void ShowCard(string title, string body)
    {
        if (cardRect == null)
        {
            Canvas c = UIKit.NewCanvas("Bird Tutorial", 120, transform);
            Image face = CardStyle.Panel(c.transform, new Vector2(980f, 170f), new Vector2(0f, 330f));
            cardRect = face.rectTransform;
            cardGroup = face.gameObject.AddComponent<CanvasGroup>();
            cardTitle = UIKit.Text("Title", face.rectTransform, "", CardStyle.TitleSize, CardStyle.TitleColor);
            UIKit.Center(cardTitle.rectTransform, new Vector2(940f, 50f), new Vector2(0f, 40f));
            cardBody = UIKit.Text("Body", face.rectTransform, "", CardStyle.BodySize, CardStyle.BodyColor, TextAnchor.MiddleCenter, true);
            cardBody.lineSpacing = 1.4f;
            UIKit.Center(cardBody.rectTransform, new Vector2(900f, 80f), new Vector2(0f, -25f));
        }
        cardTitle.text = title; cardBody.text = body;
        cardGroup.alpha = 1f;
        cardRect.gameObject.SetActive(true);
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
    }

    void HideCard() { if (cardRect != null) cardRect.gameObject.SetActive(false); }

    // A card with its words from Resources/Tutorials/cards.json.
    void ShowBook(string id)
    {
        string title = "", body = "";
        TutorialBook.Words(id, ref title, ref body);
        ShowCard(title, body);
    }

    IEnumerator WaitReal(float seconds) { for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null; }

    // Coming straight from the Reef, the trawler that took the fish is still there, just where it was in the view; the
    // bird flies on past it. (Flight waits for the old picture to melt away, or the ship would be seen double.)
    FishingShip passing;

    // Where its stern lies from the middle of the view when the stage is begun directly (CONTINUE, a stage pick). Measured from the
    // story's own handover (the user's screenshot of the talk): the stern ladder is at the very left edge of the view (about 8.7 units
    // left of the middle) and the bird, 4.2 left of the middle, hangs over the hull near that end. Same place, so both starts match.
    const float ShipStartsAt = -8.7f;

    void BringShip()
    {
        float? at = FishingShip.CarriedOver;
        FishingShip.CarriedOver = null;
        if (water == null) return;
        if (!StageHandover.Arriving || !at.HasValue)
        {
            if (!story) return;
            at = ShipStartsAt;
        }
        passing = FishingShip.Create(new Vector2(cam.transform.position.x + at.Value, water.restY), true);
        if (passing != null) passing.listener = () => bird != null ? bird.transform : null;
    }

    // Gone once it is well astern.
    void LeaveShip()
    {
        if (passing == null || cam.transform.position.x - cam.orthographicSize * cam.aspect < passing.Stern + passing.Length + 6f) return;
        Destroy(passing.gameObject);
        passing = null;
    }

    // The tutorial plays once, ever: not again after TRY AGAIN, or on any later visit (see Tutorials).
    public static void ResetTutorial()
    {
        openingSeen = false;
        Tutorials.Forget("bird.dive", "bird.trash", "bird.fish", "bird.oil");
    }

    IEnumerator Tutorial()
    {
        if (!story || SceneFlow.DevBirdNearEnd || Tutorials.Seen("bird.dive")) yield break;
        Tutorials.Mark("bird.dive");
        Catalog.Discover("bird", null, true);                   // fallback (quiet): the story talk normally pops the Gannet achievement
        tutorialRunning = true;
        yield return WaitReal(1.2f);
        ShowBook("bird_swoop");
        while (bird != null && !bird.IsDiving && !bird.IsDead) yield return null;
        HideCard();
        while (bird != null && !bird.IsUnderwater && !bird.IsDead) yield return null;
        if (bird == null || bird.IsDead) { tutorialRunning = false; yield break; }
        // Slow motion while it's explained, so the first dive can be held. The bird waits at the bottom of
        // the swoop until SPACE is held (a released first press used to let it pop straight back up).
        Time.timeScale = 0.35f;
        bird.waitAtBottom = true;
        ShowBook("bird_hold");
        // Ends when SPACE is held at the bottom, or when SPACE is let go after being held during the lesson
        // (holding through from the dive and releasing used to leave the game in slow motion until SPACE was pressed again).
        bool heldDuring = false;
        for (float t = 0f; t < 8f && bird.IsUnderwater && !bird.IsHolding && !bird.IsDead; t += Time.unscaledDeltaTime)
        {
            bool down = Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
            if (down) heldDuring = true;
            else if (heldDuring) break;
            yield return null;
        }
        bird.waitAtBottom = false;
        Time.timeScale = 1f;
        yield return WaitReal(1.6f);
        ShowBook("bird_dives");
        yield return WaitReal(3.5f);
        HideCard();
        yield return WaitReal(0.6f);
        ShowBook("bird_again");
        yield return WaitReal(3.5f);
        HideCard();
        tutorialRunning = false;
        for (float t = 0f; t < 30f && fishEaten == 0 && !bird.IsDead; t += Time.deltaTime) yield return null;
        if (fishEaten > 0 && !bird.IsDead)
        {
            Tutorials.Mark("bird.fish");
            ShowBook("bird_fish");
            yield return WaitReal(3.5f);
            HideCard();
        }
        while (!bird.IsDead && bird.Oiled01 <= 0f && coverageNow < 0.25f) yield return null;
        if (!bird.IsDead)
        {
            Catalog.Discover("oil", null, true);                // quietly: the Oil Spills page
            Tutorials.Mark("bird.oil");
            ShowBook("bird_oil");
            yield return WaitReal(4f);
            HideCard();
        }
    }

    void OnDisable()
    {
        if (Time.timeScale > 0f && Time.timeScale < 1f) Time.timeScale = 1f;
        if (bird != null) bird.waitAtBottom = false;
    }

    // ------------------------------------------------------------------ running
    float ComputeCoverage()
    {
        if (story && timeSkips) return Mathf.Clamp01(Mathf.Min(Flown / FlightLength, 1f) * flownOil + swipedOil);
        if (story) return Mathf.Clamp01(Flown / storyMeters);
        return endlessCap * (1f - Mathf.Exp(-camX / endlessHalf));
    }
    // Only the story's end: the endless flight has none.
    void SourMusic()
    {
        if (story && AudioManager.Instance != null)
            AudioManager.Instance.OilMusic(Mathf.InverseLerp(musicSoursAt, musicSouredAt, coverageNow));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)                                                                    // paused: no flapping,
        {                                                                                // but the volume still answers
            if (wings != null && wings.isPlaying) wings.Pause();
            if (waves != null && AudioManager.Instance != null) waves.volume = wavesVolume * AudioManager.Instance.SfxBaseVolume;
            SourMusic();                                                                 // (and the music stays as it was)
            return;
        }
        coverageNow = ComputeCoverage();
        SourMusic();
        if (story && timeSkips && !swiped && Flown >= FlightLength &&
            !bird.IsDead && !bird.IsDiving && !bird.IsUnderwater && Time.timeScale > 0.99f &&
            (cardRect == null || !cardRect.gameObject.activeSelf))          // not over a tutorial card
        {
            swiped = true;
            StartCoroutine(Swipes());
        }
        // It flaps in place by the ship while the opening lines are on, and only then sets off.
        if (!talking && (passing == null || !StageHandover.Melting)) runTime += dt;
        LeaveShip();
        if (passing != null) passing.Loud = talking ? 1.5f : 1f;      // the talk is held beside its engines: they are heard over it
        // Flight.
        float want = bird.IsDead ? 0f : Mathf.Lerp(minSpeed, maxSpeed, Wear) * Mathf.SmoothStep(0f, 1f, runTime / 2f);
        speed = Mathf.MoveTowards(speed, want, (bird.IsDead ? 10f : 6f) * dt);
        if (farewell) speed = farewellSpeed;          // carried on over the sea
        camX += speed * dt;
        if (talking) talkedX += speed * dt;
        // Camera dips when the bird dives, so the dive reveals more sea.
        float diveFrac = Mathf.Clamp01((bird.flyHeight - bird.transform.position.y) / Mathf.Max(0.1f, bird.flyHeight - bird.diveBottomY));
        float wantY = -diveCameraDip * Mathf.SmoothStep(0f, 1f, diveFrac) - endDip;
        // Dive on down (letting go a moment at the bottom and diving again) and the scene follows: the bird never leaves the screen.
        if (!bird.IsDead) wantY = Mathf.Min(wantY, bird.transform.position.y + 3.6f);
        camY = Mathf.Lerp(camY, wantY, 1f - Mathf.Exp(-9f * dt));
        shake = Mathf.MoveTowards(shake, 0f, 0.25f * dt);
        punch = Mathf.MoveTowards(punch, 0f, 1.6f * dt);
        Vector2 s = Random.insideUnitCircle * shake;
        cam.transform.position = new Vector3(camX + s.x, camY + s.y, -10f);
        cam.orthographicSize = 5f - punch;
        if (sky != null)
        {
            // The sky stands on the horizon; in perspective that moves with the eye.
            if (SeaInPerspective) sky.y = skyBaseY - horizonY + Mathf.Lerp(camY, water.restY, seaHorizon);
            else sky.y = skyBaseY + camY * 0.7f;              // the sky is far away, so it shifts less
        }
        if (farewell || endDip > 0.01f) { if (deepFill != null && !deepFill.gameObject.activeSelf) deepFill.gameObject.SetActive(true); PlaceDeepFill(); }
        if (depthQuad != null)
        {
            float halfW = cam.orthographicSize * cam.aspect;
            const float h = 9f;
            float seaTop = SeaInPerspective && water != null ? water.restY : horizonY;
            depthQuad.position = new Vector3(camX, seaTop - h * 0.5f, 0f);
            depthQuad.localScale = new Vector3((halfW * 2f + 4f) / 2f, h / 128f, 1f);
        }
        // The sea fills with oil.
        oil.coverage = coverageNow * oilClear;
        if (oilClear < 1f)
        {   // the clean cells are pale squares too: they fade with the rest, and go once it is clear
            oil.cleanColor = new Color(1f, 1f, 1f, 0.35f * oilClear);
            oil.oilColor = new Color(1f, 1f, 1f, 0.6f * oilClear);
            if (oilClear <= 0.01f && !oilGone) { oilGone = true; KillRenderers("Oil Surface"); }
        }
        // Hunger bites harder when oiled and when the sea is nearly gone.
        // Hunger bites harder and more often as the sea fills with oil (and when the bird is oiled), so HP
        // runs out around the time the sea is gone instead of staying full.
        health.decayInterval = Mathf.Lerp(hungerIntervalClean, hungerIntervalOiled, Wear);
        health.decayAmount = baseHunger * (1f + 0.5f * bird.Oiled01) * (1f + 0.8f * Wear);
        // The longer it goes with nothing to eat (or if you are just away), the faster the hunger bites: up to four times as hard.
        if (fishEaten != hungerSeenEaten) { hungerSeenEaten = fishEaten; hungryFor = 0f; }
        else if (!Skipping && !talking && !bird.IsDead) hungryFor += dt;
        health.decayAmount *= 1f + Mathf.Clamp(hungryFor / 20f, 0f, 3f);
        // A fully oiled sea: nothing left to eat, the bird dies within a few seconds.
        // (in 5 HP bites, so the hurt flash and the -HP numbers don't fire every frame)
        if (story && !bird.IsDead && !Skipping && Time.time >= drainFrom && coverageNow >= successCoverage)
        {
            fullOilDebt += fullOilDrain * dt;
            if (fullOilDebt >= 5f) { health.Damage(5f, "Hunger"); fullOilDebt -= 5f; }
        }
        darken.color = new Color(0f, 0f, 0.02f, 0.4f * coverageNow * coverageNow * oilClear);
        if (oilFill != null)
        {
            RectTransform f = oilFill.rectTransform;
            f.anchorMax = new Vector2(Mathf.Lerp(f.anchorMax.x, coverageNow, 1f - Mathf.Exp(-6f * dt)), 1f);
        }
        // Oil weighs the bird down: the more it's coated, the closer it flies to the water.
        if (bird != null && !bird.IsDead)
        {
            float wantFly = baseFlyHeight - maxHeightLoss * Mathf.Pow(bird.Oiled01, heightLossCurve);
            wantFly = Mathf.Max(wantFly, bird.surfaceY + minAboveWater);
            bird.flyHeight = Mathf.Lerp(bird.flyHeight, wantFly, 1f - Mathf.Exp(-3f * dt));
        }
        // Meters.
        if (divePips != null)
        {
            int full = bird.DivesFull;
            for (int i = 0; i < divePips.Length; i++)
            {
                RectTransform pr = divePips[i].rectTransform;
                float k = i < full ? 1f : (i == full ? bird.NextDive01 : 0f);
                pr.anchorMax = new Vector2(k, 1f);
                divePips[i].color = i < full ? new Color(0.3f, 0.7f, 1f, 1f) : new Color(0.3f, 0.7f, 1f, 0.45f);
            }
        }
        UpdateBreathBar(dt);
        UpdateDivePips(dt);
        UpdateDizzy(dt);
        UpdateHoldHint(dt);
        UpdateStageProgress(dt);
        UpdateStageAudio(dt);
        UpdateOilBlind(dt);
        if (farBand != null)
        {
            float halfW = cam.orthographicSize * cam.aspect, top = horizonY, bottom = water != null ? water.restY - farBandFade : horizonY - 2.2f;
            farBand.position = new Vector3(camX, (top + bottom) * 0.5f, 0f);
            Vector2 unit = farBand.GetComponent<SpriteRenderer>().sprite.bounds.size;
            farBand.localScale = new Vector3((halfW * 2f + 4f) / unit.x, (top - bottom) / unit.y, 1f);
        }
        // Fish.
        if (!bird.IsDead) { Spawning(dt); SpawnSchools(dt); SpawnTrash(dt); }
        MoveFish(dt);
        MoveTrash(dt);
        UpdateParticles(dt);
    }
    void LateUpdate()
    {
        if (bird == null || bird.IsDead || !bird.IsUnderwater) return;
        Vector2 bp = bird.transform.position;
        for (int i = 0; i < fish.Count; i++)
        {
            Fish f = fish[i];
            if (!f.alive) continue;
            float reach = f.sp.width * 0.45f + 0.45f;
            if (((Vector2)f.t.position - bp).sqrMagnitude < reach * reach) Eat(f);
        }
        for (int i = 0; i < trash.Count; i++)
        {
            Trash t = trash[i];
            if (!t.alive) continue;
            float reach = t.radius + 0.3f;
            if (((Vector2)t.t.position - bp).sqrMagnitude < reach * reach) HitTrash(t);
        }
    }
    // ------------------------------------------------------------------ fish
    void Spawning(float dt)
    {
        float rate = Mathf.Pow(Mathf.Clamp01(1f - coverageNow), coveragePower);
        if (coverageNow >= endCoverage) return;
        spawnTimer -= dt * rate;
        if (spawnTimer > 0f) return;
        spawnTimer = spawnInterval * Random.Range(0.7f, 1.3f);
        float pick = Random.value * totalWeight;
        int index = 0;
        for (int i = 0; i < species.Length; i++)
        {
            pick -= species[i].weight;
            if (pick <= 0f) { index = i; break; }
        }
        SpawnFish(index, camX + cam.orthographicSize * cam.aspect + spawnAhead, float.NaN, float.NaN, false);
    }

    // One fish of species[index] at x. y and speed NaN = its species' random depth and speed.
    Fish SpawnFish(int index, float x, float y, float swimSpeed, bool inSchool)
    {
        Species sp = species[index];
        Fish f = null;
        foreach (Fish candidate in fish) if (!candidate.alive) { f = candidate; break; }
        if (f == null)
        {
            GameObject go = new GameObject("Fish");
            f = new Fish { t = go.transform, sr = LitSprites.Apply(go.AddComponent<SpriteRenderer>()) };
            f.sr.sortingLayerName = "Default";
            f.sr.sortingOrder = 2;
            fish.Add(f);
        }
        Sprite sprite = fishSprites[index][0];
        f.sp = sp;
        f.kind = index;
        f.sr.sprite = sprite;
        f.sr.flipX = sp.facesRight;   // they all swim left
        ItemOutlines.Track(f.t.gameObject, ItemOutlines.FoodGreen);                       // faint green: food (a no-op after the first time)
        f.scale = sprite != null ? sp.width / sprite.bounds.size.x : 1f;
        f.speed = float.IsNaN(swimSpeed) ? Random.Range(sp.speed.x, sp.speed.y) : swimSpeed;
        f.baseY = float.IsNaN(y) ? Random.Range(sp.depth.x, sp.depth.y) : y;
        f.phase = inSchool ? (x * 1.7f) % 6.28f : Random.value * 6.28f;
        f.pop = 0f;
        f.alive = true;
        f.school = inSchool;
        f.t.position = new Vector3(x, f.baseY, 0f);
        f.t.gameObject.SetActive(true);
        return f;
    }

    bool SchoolsNow => story ? Flown < FlightLength * schoolUntil : runTime < schoolSeconds;

    // Early on: now and then a big school of small fish swims by in a tight shoal, shimmering. Worth chaining
    // dives through. Only at the start of the flight (later the sea is fished out and oiled).
    void SpawnSchools(float dt)
    {
        if (!SchoolsNow || coverageNow >= endCoverage) return;
        schoolTimer -= dt;
        if (schoolTimer > 0f) return;
        schoolTimer = Random.Range(schoolInterval.x, schoolInterval.y);
        int n = Random.Range(schoolSize.x, schoolSize.y + 1);
        Species sp = species[0];
        float halfW = cam.orthographicSize * cam.aspect;
        float x0 = camX + halfW + spawnAhead, y0 = Random.Range(sp.depth.x - 0.6f, sp.depth.y), v = Random.Range(sp.speed.x, sp.speed.y);
        for (int i = 0; i < n; i++)
        {
            // A loose oval shoal: rows of fish offset like bricks.
            float col = i / 3, row = i % 3;
            SpawnFish(0, x0 + col * 0.7f + (row == 1 ? 0.35f : 0f) + Random.Range(-0.1f, 0.1f),
                      Mathf.Clamp(y0 + (row - 1f) * 0.42f + Random.Range(-0.06f, 0.06f), bird.diveBottomY + 0.3f, bird.surfaceY - 0.35f), v, true);
        }
        ComboMeter.Popup(new Vector3(camX + halfW - 2.2f, y0 + 0.9f, 0f), "BIG SCHOOL!", new Color(0.6f, 0.95f, 1f, 1f), 60);
        AudioManager.Sfx("card_show", 0.5f, 0.05f);
    }

    // ------------------------------------------------------------------ trash

    void SpawnTrash(float dt)
    {
        if (trashSprites == null || trashSprites.Length == 0 || runTime < trashStartSeconds || Skipping) return;
        if (tutorialRunning) return;   // let the first cards finish
        trashTimer -= dt;
        if (trashTimer > 0f) return;
        Vector2 a = Vector2.Lerp(trashIntervalEarly, trashIntervalLate, Wear);
        trashTimer = Random.Range(a.x, a.y);
        Trash t = null;
        foreach (Trash c in trash) if (!c.alive) { t = c; break; }
        if (t == null)
        {
            GameObject go = new GameObject("Trash");
            t = new Trash { t = go.transform, sr = LitSprites.Apply(go.AddComponent<SpriteRenderer>()) };
            t.sr.sortingLayerName = "Default";
            t.sr.sortingOrder = 3;
            trash.Add(t);
        }
        Sprite sprite = trashSprites[Random.Range(0, trashSprites.Length)];
        t.sr.sprite = sprite;
        ItemOutlines.Track(t.t.gameObject, UIKit.Danger, BirdOutlineFade);               // red: it hurts
        float w = trashWidth * Random.Range(0.85f, 1.2f);
        float scale = w / Mathf.Max(0.01f, sprite.bounds.size.x);
        t.t.localScale = new Vector3(scale, scale, 1f);
        t.radius = w * 0.4f;
        // Mostly at the depths the fish swim (where the swoop goes), sometimes right under the surface.
        t.baseY = Random.value < 0.25f ? bird.surfaceY - 0.45f : Random.Range(bird.diveBottomY + 0.2f, bird.surfaceY - 0.6f);
        t.speed = Random.Range(0.2f, 0.7f);
        t.phase = Random.value * 6.28f;
        t.spin = Random.Range(-40f, 40f);
        t.alive = true;
        float halfW = cam.orthographicSize * cam.aspect;
        t.t.position = new Vector3(camX + halfW + spawnAhead, t.baseY, 0f);
        t.t.gameObject.SetActive(true);
    }

    void MoveTrash(float dt)
    {
        float halfW = cam.orthographicSize * cam.aspect;
        foreach (Trash t in trash)
        {
            if (!t.alive) continue;
            Vector3 p = t.t.position;
            p.x -= t.speed * dt;
            p.y = t.baseY + Mathf.Sin(Time.time * 1.3f + t.phase) * 0.08f;
            t.t.position = p;
            t.t.Rotate(0f, 0f, t.spin * dt);
            t.sr.color = Color.Lerp(Color.white, new Color(0.55f, 0.55f, 0.6f, 1f), coverageNow * 0.5f);
            if (!trashCardShown && story && !Tutorials.Seen("bird.trash") && p.x < camX + halfW - 1f && !bird.IsDead && (cardRect == null || !cardRect.gameObject.activeSelf))
            {
                trashCardShown = true;
                Tutorials.Mark("bird.trash");
                StartCoroutine(TrashCard());
            }
            if (p.x < camX - halfW - 3f) { t.alive = false; t.t.gameObject.SetActive(false); }
        }
    }

    IEnumerator TrashCard()
    {
        Catalog.Discover("trash", null, true);
        ShowBook("bird_trash");
        yield return WaitReal(3f);
        HideCard();
    }

    void HitTrash(Trash t)
    {
        Vector3 at = t.t.position;
        EatBite.Play(t.t.gameObject, bird.transform, 0, EatBite.Kind.Trash);
        t.alive = false;
        t.t.gameObject.SetActive(false);
        health.Damage(trashDamage, "Trash");
        AudioManager.Sfx("eat_trash", 1f, 0.06f, 0.1f);
        AudioManager.Sfx("bump_dash", 0.9f, 0.06f, 0.1f);
        Emit(at, 8, new Color(0.25f, 0.22f, 0.25f, 1f), 3f, 0.4f, 0f, 0.07f, 0.6f);
        shake = Mathf.Max(shake, 0.14f);
        GameFeel.HitStop(0.06f);
        if (fishCombo && ComboMeter.Count > 0) { ComboMeter.End(); ComboMeter.Popup(at, "OUCH!", ComboMeter.Hot, 52); }
        else ComboMeter.Popup(at, "OUCH!", ComboMeter.Hot, 52);
    }

    // The dive chain is over (the bird is back in the air): a big CHAIN xN! if it caught several.
    // The combo runs on across dives and ends when this short time passes without a fish (or on trash).
    const float ComboSeconds = 2.2f;
    void OnComboEnded(int n)
    {
        chainOn = false;
        if (!fishCombo) return;
        // (no "CHAIN x" banner any more: the counter just goes when the time runs out)
    }
    void MoveFish(float dt)
    {
        float halfW = cam.orthographicSize * cam.aspect;
        foreach (Fish f in fish)
        {
            if (!f.alive) continue;
            Vector3 p = f.t.position;
            p.x -= f.speed * dt;
            p.y = f.baseY + Mathf.Sin(Time.time * 2f + f.phase) * 0.1f;
            f.t.position = p;
            f.t.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 4f + f.phase) * 4f);
            Sprite[] wag = fishSprites[f.kind];
            if (wag.Length > 1)   // tail wag
            {
                int n = Mathf.FloorToInt((Time.time + f.phase) * 2.5f) % wag.Length;
                if (n < 0) n += wag.Length;
                if (wag[n] != null) f.sr.sprite = wag[n];
            }
            f.pop = Mathf.MoveTowards(f.pop, 0f, 4f * dt);
            f.t.localScale = Vector3.one * f.scale;
            f.sr.color = Color.Lerp(Color.white, new Color(0.45f, 0.5f, 0.6f, 1f), coverageNow * 0.5f);
            if (f.school)   // a silver shimmer rolling through the shoal
                f.sr.color = Color.Lerp(f.sr.color, new Color(1f, 1f, 0.8f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 6f - p.x * 1.5f));
            if (p.x < camX - halfW - 3f) Kill(f);
        }
    }
    void Kill(Fish f)
    {
        f.alive = false;
        f.t.gameObject.SetActive(false);
    }
    void Eat(Fish f)
    {
        Vector3 at = f.t.position;
        EatBite.Play(f.t.gameObject, bird.transform, 0, EatBite.Kind.Fish);
        Kill(f);
        health.Heal(f.sp.food, "Food");
        fishEaten++;
        if (fishCombo) ComboMeter.Hit("FISH!", at, ComboSeconds);          // a time window across dives, not one dive
        EndlessRun.Add("fish");
        EndlessRun.Max("chain", fishCombo ? ComboMeter.Count : 0);
        AudioManager.SfxRandom(1f, "eat_food_1", "eat_food_2");
        Emit(at, 12, new Color(0.85f, 0.95f, 1f, 0.9f), 3.2f, 0.5f, 0f, 0.07f, 0.6f);        // bubbles
        punch = Mathf.Max(punch, 0.12f);
    }
    // ------------------------------------------------------------------ water crossings
    void OnWaterCrossed(Vector2 pos, bool entering, bool oily)
    {
        Color drop = oily ? new Color(0.1f, 0.07f, 0.15f, 1f) : new Color(0.9f, 0.97f, 1f, 1f);
        // The water reacts like it does to the fish: the surface is pushed (waves spread), and WaterFX
        // throws spray, a burst of bubbles and foam.
        Vector2 v = new Vector2(0f, entering ? -6f : 4.5f);
        if (water != null) water.Splash(pos.x, entering ? -2.4f : 1.6f, 0.7f);
        if (!oily) WaterSurface.RaiseCrossed(pos, v, 0.45f, entering, true);
        AudioManager.Sfx(entering ? "splash_in" : "splash_out", entering ? 0.8f : 0.55f, 0.08f);
        Emit(new Vector3(pos.x, pos.y, 0f), entering ? 16 : 10, drop, entering ? 4.5f : 3.4f, 1f, 9f, 0.08f, 0.7f);
        SpawnRipple(new Vector3(pos.x, pos.y, 0f), drop);
        if (entering) shake = Mathf.Max(shake, oily ? 0.1f : 0.06f);
    }
    // ------------------------------------------------------------------ particles and ripples
    void Emit(Vector3 at, int count, Color color, float speed, float upBias, float gravity, float size, float life)
    {
        for (int i = 0; i < count; i++)
        {
            Particle p = null;
            foreach (Particle c in particles) if (!c.alive) { p = c; break; }
            if (p == null)
            {
                GameObject go = new GameObject("Particle");
                go.transform.SetParent(transform, false);
                p = new Particle { t = go.transform, sr = go.AddComponent<SpriteRenderer>() };
                p.sr.sprite = pixel;
                p.sr.sortingLayerName = "Default";
                p.sr.sortingOrder = 12;
                particles.Add(p);
            }
            Vector2 dir = Random.insideUnitCircle;
            dir.y = Mathf.Abs(dir.y) * upBias + dir.y * (1f - upBias) * 0.5f + upBias * 0.4f;
            p.v = dir * speed * Random.Range(0.5f, 1f);
            p.age = 0f;
            p.life = life * Random.Range(0.6f, 1f);
            p.gravity = gravity;
            p.size = size * Random.Range(0.7f, 1.3f);
            p.color = color;
            p.alive = true;
            p.t.position = at;
            p.t.gameObject.SetActive(true);
        }
    }
    void SpawnRipple(Vector3 at, Color color)
    {
        Ripple r = null;
        foreach (Ripple c in ripples) if (!c.alive) { r = c; break; }
        if (r == null)
        {
            GameObject go = new GameObject("Ripple");
            go.transform.SetParent(transform, false);
            r = new Ripple { t = go.transform, sr = go.AddComponent<SpriteRenderer>() };
            r.sr.sprite = ring;
            r.sr.sortingLayerName = "bg";
            r.sr.sortingOrder = -30;
            ripples.Add(r);
        }
        r.age = 0f; r.life = 0.8f; r.size = 0.6f; r.color = color; r.alive = true;
        r.t.position = at;
        r.t.gameObject.SetActive(true);
    }
    void UpdateParticles(float dt)
    {
        foreach (Particle p in particles)
        {
            if (!p.alive) continue;
            p.age += dt;
            if (p.age >= p.life) { p.alive = false; p.t.gameObject.SetActive(false); continue; }
            p.v.y -= p.gravity * dt;
            p.t.position += (Vector3)(p.v * dt);
            p.t.localScale = Vector3.one * p.size;
            Color c = p.color;
            c.a *= 1f - p.age / p.life;
            p.sr.color = c;
        }
        foreach (Ripple r in ripples)
        {
            if (!r.alive) continue;
            r.age += dt;
            float k = r.age / r.life;
            if (k >= 1f) { r.alive = false; r.t.gameObject.SetActive(false); continue; }
            r.t.localScale = new Vector3(r.size * (1f + k * 3f), r.size * (1f + k * 3f) * 0.5f, 1f);
            Color c = r.color;
            c.a = (1f - k) * 0.8f;
            r.sr.color = c;
        }
    }
    // ------------------------------------------------------------------ the swipes
    // A cutscene: the bird flies on by itself while days swipe past, each leaving more of the sea in oil.
    IEnumerator Swipes()
    {
        Skipping = true;
        bird.inputEnabled = false;                      // (the hunger clock waits too)
        if (hudCanvas != null) hudCanvas.enabled = false;
        Canvas bars = UIKit.NewCanvas("Cutscene Bars", 250, transform);
        var edges = new RectTransform[2];
        for (int i = 0; i < 2; i++)
        {
            edges[i] = UIKit.Image("Bar", bars.transform, Color.black).rectTransform;
            edges[i].anchorMin = new Vector2(0f, i); edges[i].anchorMax = new Vector2(1f, i);
            edges[i].pivot = new Vector2(0.5f, i);
            edges[i].sizeDelta = Vector2.zero;
        }
        for (float t = 0f; t < flyBetween * 0.7f; t += Time.deltaTime)
        {
            foreach (RectTransform r in edges) r.sizeDelta = new Vector2(0f, 90f * Mathf.SmoothStep(0f, 1f, t / 0.5f));
            yield return null;
        }

        int count = Mathf.Max(1, swipes);
        float step = (1f - flownOil) / count;
        for (int i = 0; i < count; i++)
        {
            TimeSkipView view = TimeSkipView.Create(transform);
            AudioManager.Sfx("card_show", 0.5f, 0.05f);
            float oilFrom = flownOil + step * i, metresFrom = skippedMetres;
            bool turned = false;
            float length = Mathf.Max(0.6f, swipeSeconds);
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                float k = t / length;
                // Night sweeps over, holds a moment, and morning sweeps it off.
                float day = k < 0.42f ? k / 0.42f * 0.5f : k < 0.58f ? 0.5f : 0.5f + (k - 0.58f) / 0.42f * 0.5f;
                if (!turned && k >= 0.46f)
                {   // under cover of night the oil has spread
                    turned = true;
                    swipedOil = step * (i + 1);
                    oil.Snap(Mathf.Clamp01(flownOil + swipedOil));
                }
                float roll = Mathf.SmoothStep(0f, 1f, k);
                skippedMetres = metresFrom + skipMetres / count * roll;
                float fade = Mathf.Clamp01(Mathf.Min(t / 0.25f, (length - t) / 0.25f));
                view.Show(day, fade, JourneyHud.MetresText, Mathf.Clamp01(oilFrom + step * roll));
                yield return null;
            }
            skippedMetres = metresFrom + skipMetres / count;
            swipedOil = step * (i + 1);
            Destroy(view.gameObject);
            // The bird flies on a little over what's left.
            for (float t = 0f; t < flyBetween; t += Time.deltaTime) yield return null;
        }
        swipedOil = 1f - flownOil;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            foreach (RectTransform r in edges) r.sizeDelta = new Vector2(0f, 90f * Mathf.SmoothStep(0f, 1f, 1f - t / 0.5f));
            yield return null;
        }
        Destroy(bars.gameObject);
        if (hudCanvas != null) hudCanvas.enabled = true;
        bird.inputEnabled = true;                       // yours again: and there is nothing left to eat
        drainFrom = Time.time + drainDelay;
        Skipping = false;
    }

    // ------------------------------------------------------------------ the end
    void OnDied()
    {
        if (ended) return;
        ended = true;
        AudioManager.FadeOutMusic(story && coverageNow >= successCoverage ? 5f : 1.5f, false);   // slow only for the ending (a long fade would still be running when the retry starts its music)
        if (story && coverageNow >= successCoverage) StartCoroutine(StoryEnding());   // the sea is gone: that was the point
        else if (!story) EndlessRun.Set("distance", Mathf.RoundToInt(Mathf.Max(0f, camX - startX) * metresPerUnit));   // for the records
        // (the shared Game Over menu opens by itself)
    }
    IEnumerator StoryEnding()
    {
        StartCoroutine(FadeProgressAway(5f));
        StartCoroutine(ClearSea());                    // the track along the top goes, slowly, in a drift of sparks
        yield return new WaitForSecondsRealtime(3f);            // it plunges, and comes up to float
        yield return WhaleRises();
        yield return Farewell();
        if (SceneFlow.CanLoad(SceneFlow.Whale))
        {   // out through black: the whale swims on while the picture goes, and the whale's scene fades up from it
            Progress.Complete(SceneFlow.Bird);   // unlocks Overfishing ENDLESS
            Time.timeScale = 1f;
            Canvas veil = UIKit.NewCanvas("Bird To Whale", 600, transform);
            Image dark = UIKit.Image("Black", veil.transform, Color.clear);
            UIKit.Stretch(dark.rectTransform);
            float outFor = WhaleHandoff.Skipped ? 0.3f : 1.5f;
            for (float t = 0f; t < outFor; t += Time.deltaTime)
            {
                dark.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, t / outFor));
                FarewellFrame(Time.deltaTime);
                yield return null;
            }
            dark.color = Color.black;
            yield return null;
            SceneManager.LoadScene(SceneFlow.Whale);
            yield break;
        }
        Canvas c = UIKit.NewCanvas("Bird Ending", 600, transform);
        c.pixelPerfect = false;
        Image black = UIKit.Image("Black", c.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)   // a cut, not a long fade
        {
            black.color = new Color(0f, 0f, 0f, t / 0.5f);
            yield return null;
        }
        black.color = Color.black;
        if (SceneFlow.CanLoad(SceneFlow.Whale))
        {
            Progress.Complete(SceneFlow.Bird);   // unlocks Overfishing ENDLESS
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneFlow.Whale);   // the screen is black; the whale scene fades in
            yield break;
        }
        Text tbc = UIKit.Text("TBC", c.transform, tbcText, 72, Color.white);
        tbc.font = UIKit.TitleFont();
        UIKit.Center(tbc.rectTransform, new Vector2(1600f, 140f), Vector2.zero);
        for (float t = 0f; t < 1.2f; t += Time.unscaledDeltaTime)
        {
            tbc.color = new Color(1f, 1f, 1f, t / 1.2f);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(3.5f);
        Progress.Complete(SceneFlow.Bird);   // unlocks Overfishing ENDLESS
        Time.timeScale = 1f;
        if (SceneFlow.CanLoad("Oceanus")) SceneManager.LoadScene("Oceanus");   // stage 4, when it exists
        else SceneFlow.LoadMainMenu();
    }
    // Fish and trash still in the water fade away at the ending, so nothing pulls the eye from the cutscene.
    IEnumerator ClearSea()
    {
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            float k = 1f - t / 1.4f;
            foreach (Fish f in fish) if (f.alive && f.sr != null) { Color c = f.sr.color; c.a = Mathf.Min(c.a, k); f.sr.color = c; }
            foreach (Trash r in trash) if (r.alive && r.sr != null) { Color c = r.sr.color; c.a = Mathf.Min(c.a, k); r.sr.color = c; }
            yield return null;
        }
        foreach (Fish f in fish) { f.alive = false; if (f.t != null) f.t.gameObject.SetActive(false); }
        foreach (Trash r in trash) { r.alive = false; if (r.t != null) r.t.gameObject.SetActive(false); }
    }

    // The progress track fades out slowly while little squares of it drift up and away.
    IEnumerator FadeProgressAway(float seconds)
    {
        if (progressRoot == null) yield break;
        CanvasGroup g = progressRoot.GetComponent<CanvasGroup>();
        if (g == null) g = progressRoot.gameObject.AddComponent<CanvasGroup>();
        RectTransform host = (RectTransform)progressRoot.parent;
        var bits = new System.Collections.Generic.List<RectTransform>();
        var vel = new System.Collections.Generic.List<Vector2>();
        var age = new System.Collections.Generic.List<float>();
        float carry = 0f;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = t / seconds;
            g.alpha = 1f - Mathf.SmoothStep(0f, 1f, k);
            carry += Time.unscaledDeltaTime * 26f * (1f - k * 0.6f);
            while (carry >= 1f)
            {
                carry -= 1f;
                Image b = UIKit.Image("Fade Bit", host, Random.value < 0.5f ? new Color(1f, 0.84f, 0.18f, 1f) : new Color(0.75f, 0.92f, 1f, 1f));
                RectTransform r = b.rectTransform;
                r.anchorMin = r.anchorMax = progressRoot.anchorMin; r.pivot = new Vector2(0.5f, 0.5f);
                float s = Random.value < 0.7f ? 6f : 10f;
                r.sizeDelta = new Vector2(s, s);
                r.anchoredPosition = progressRoot.anchoredPosition + new Vector2(Random.Range(-0.5f, 0.5f) * progressSize.x, Random.Range(-progressSize.y * 0.5f, progressSize.y * 0.5f));
                bits.Add(r); vel.Add(new Vector2(Random.Range(-22f, 22f), Random.Range(30f, 80f))); age.Add(0f);
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                age[i] += Time.unscaledDeltaTime;
                if (age[i] > 1.3f) { Destroy(bits[i].gameObject); bits.RemoveAt(i); vel.RemoveAt(i); age.RemoveAt(i); continue; }
                bits[i].anchoredPosition += vel[i] * Time.unscaledDeltaTime;
                Image im = bits[i].GetComponent<Image>(); Color c = im.color; c.a = 1f - age[i] / 1.3f; im.color = c;
            }
            yield return null;
        }
        g.alpha = 0f;
        foreach (RectTransform r in bits) if (r != null) Destroy(r.gameObject);
    }

    void OnDestroy()
    {
        ComboMeter.Ended -= OnComboEnded;
    }
    // ------------------------------------------------------------------ art made in code
    static Sprite FirstSprite(string path)
    {
        Sprite[] all = Resources.LoadAll<Sprite>(path);
        if (all != null && all.Length > 0) return all[0];
        return Resources.Load<Sprite>(path);
    }
    static Sprite MakePixel()
    {
        Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        t.SetPixel(0, 0, Color.white);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }
    // A thin ellipse of pixels, for the ripple where the bird meets the water.
    static Sprite MakeRing()
    {
        const int w = 32, h = 16;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f - w * 0.5f) / (w * 0.5f), v = (y + 0.5f - h * 0.5f) / (h * 0.5f);
                float d = u * u + v * v;
                if (d > 0.7f && d < 1f) px[y * w + x] = new Color32(255, 255, 255, 255);
            }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);   // 1 unit wide
    }
    // 2 x 128 vertical gradient, clear at the top, dark blue at the bottom. Stretched in Update.
    static Sprite MakeDepthSprite()
    {
        const int w = 2, h = 128;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        Color top = new Color(0.02f, 0.3f, 0.65f, 0f), mid = new Color(0.02f, 0.2f, 0.5f, 0.35f), deep = new Color(0.01f, 0.06f, 0.22f, 0.8f);
        for (int y = 0; y < h; y++)
        {
            float k = 1f - y / (float)(h - 1);                 // 0 at the top (sprite top = y max)
            // (Smooth: the old 10 bands drew hard edges across the sea, one right on the wave line.)
            Color c = k < 0.4f ? Color.Lerp(top, mid, k / 0.4f) : Color.Lerp(mid, deep, (k - 0.4f) / 0.6f);
            for (int x = 0; x < w; x++) px[y * w + x] = c;
        }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }
}
