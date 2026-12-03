using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The end of the Reef (story): after the fish has explored far enough, a fishing net comes down and
// closes round it, hauls it up to the surface, and a seabird dives and takes it. The camera climbs away
// with the bird and walks straight into the Overfishing stage (StageHandover): no cut. The Reef can't be
// won; this is how the fish moves on.
//   - "Far enough" is distance swum (Distance To Net), not time, so a slow explorer isn't punished.
//   - In World (default): the net (TrawlNet) and the bird are in the sea like everything else.
//   - In World off: the older ending, a net across the screen, then black and a placeholder card. Its net
//     art is Resources/Net/net.png if it exists, otherwise drawn in code.
//   - The Reef is marked complete (Reef ENDLESS unlocks). Without the bird scene in Build Settings it
//     goes to the main menu.
// Not in any scene: it builds itself when the Reef loads (story mode only, not Endless).
public class NetFinale : MonoBehaviour
{
    [Header("How it plays")]
    [Tooltip("The net and bird in the sea, flowing into the bird stage. Off = the net across the screen and a cutscene card.")]
    public bool inWorld = true;
    [Tooltip("The line shown as the bird climbs away (empty = none).")]
    [TextArea] public string caption = "To the main character's surprise, he turns into a bird.";
    [Header("When")]
    [Tooltip("How far the fish has to swim in total (world units) before the net comes. Dashes count too.")]
    public float distanceToNet = 140f;
    [Tooltip("The net also comes as soon as the fish gets this close to the right edge of the map (the right side of CameraBounds), however little it has swum. 0 = off.")]
    public float rightEdgeTrigger = 4f;
    [Header("The net")]
    public float dropSeconds = 4.4f;
    public Color netTint = new Color(1f, 1f, 1f, 0.92f);
    [Tooltip("How many times the drawn net repeats across the screen (ignored when Resources/Net/net.png is used).")]
    public Vector2 tiling = new Vector2(6f, 3.75f);
    [Header("Ending")]
    public string endTitle = "[cutscene placeholder]";
    [TextArea] public string endText = "A fishing net closes around the fish, and a seabird swoops down on it.";
    [TextArea] public string endText2 = "To the main character's surprise, he turns into a bird.";
    [Header("The bird")]
    [Tooltip("Once the struggle is lost, a seabird swoops down and eats the netted fish. Off = the net hauls it away.")]
    public bool birdEats = true;
    [Tooltip("Seconds the whole swoop takes.")]
    public float swoopSeconds = 2.1f;
    [Tooltip("How wide the bird is drawn (reference pixels, 1920 wide).")]
    public float birdSize = 440f;
    [Header("Struggle (looks breakable, isn't)")]
    [Tooltip("Seconds of the PRESS SPACE struggle before the net hauls the fish away anyway.")]
    public float struggleSeconds = 3.5f;
    [Tooltip("...or this many presses, whichever comes first.")]
    public int struggleMaxPresses = 12;

    // How close the net is, 0 to 1 (swum far enough, or reached the right end), for the journey card.
    public float StageProgress { get; private set; }
    float startX = float.NaN;

    private PlayerMovement player;
    private Vector2 last;
    private bool haveLast;
    private float travelled;
    private bool triggered;
    private float rightEdge = float.PositiveInfinity;   // world X of the map's right edge

    private Canvas canvas;
    private RectTransform netRect;
    private RawImage netImage;
    private Image dark, black;

    // ------------------------------------------------------------------ hook
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game || SceneFlow.Endless) return;
        new GameObject("Net Finale").AddComponent<NetFinale>();
    }

    void Awake()
    {
        if (SceneFlow.DevQuickNet) distanceToNet = 8f;   // editor test switch
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null) { Destroy(gameObject); return; }
        GameObject boundsObject = GameObject.Find("CameraBounds");
        Collider2D bounds = boundsObject != null ? boundsObject.GetComponent<Collider2D>() : null;
        if (bounds != null) rightEdge = bounds.bounds.max.x;
    }

    // ------------------------------------------------------------------ watching the fish
    void Update()
    {
        if (player == null || triggered) return;
        if (!player.inputEnabled || player.IsDead) { haveLast = false; return; }   // title card, pauses, death
        Vector2 p = player.transform.position;
        if (haveLast)
        {
            float d = Vector2.Distance(p, last);
            if (d < 1.5f) travelled += d;                  // a big jump is a teleport, not swimming
        }
        last = p;
        haveLast = true;
        bool atRightEdge = rightEdgeTrigger > 0f && p.x >= rightEdge - rightEdgeTrigger;   // reached the end of the map
        if (float.IsNaN(startX)) startX = p.x;
        float along = float.IsInfinity(rightEdge) ? 0f : Mathf.InverseLerp(startX, rightEdge - rightEdgeTrigger, p.x);
        StageProgress = Mathf.Max(StageProgress, Mathf.Clamp01(Mathf.Max(travelled / Mathf.Max(1f, distanceToNet), along)));
        if (travelled >= distanceToNet || atRightEdge) StartCoroutine(Sequence());
    }

    // ------------------------------------------------------------------ the net
    IEnumerator Sequence()
    {
        triggered = true;
        Time.timeScale = 1f;                       // never run the ending paused
        PauseMenu.Block(true);                    // no pausing during the ending
        // The shelters stop decaying: their crack/break sounds kept playing over the ending and the black cutscene.
        foreach (ShelterDecay decay in FindObjectsByType<ShelterDecay>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            decay.StopAllCoroutines();
            decay.enabled = false;
        }
        FishHealth health = player.GetComponent<FishHealth>();
        if (health != null) health.invulnerable = true;     // a predator mustn't end the ending
        Sprite[] seabird = inWorld ? BirdFrames() : null;
        if (seabird != null && Camera.main != null) { yield return InTheSea(health, seabird); yield break; }
        BuildUi();
        AudioManager.Sfx("chase_start", 0.9f, 0f);
        AudioManager.Sfx("splash_in", 0.8f, 0.04f);

        // The net drops from above the screen. Once it is half down, the fish can't act any more.
        float startY = 1900f;
        bool caught = false;
        for (float t = 0f; t < dropSeconds; t += Time.deltaTime)
        {
            float k = t / dropSeconds;
            float e = k * k * (3f - 2f * k);
            netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 9f) * 6f * k, Mathf.Lerp(startY, 0f, e));
            dark.color = new Color(0f, 0.04f, 0.1f, 0.35f * e);
            if (!caught && k > 0.55f)
            {
                caught = true;
                player.inputEnabled = false;
                if (health != null) health.decayOverTime = false;
                // Caught: the fish can't move at all.
                Vector2 held = player.transform.position;
                player.constrainPosition = pos => held;
            }
            yield return null;
        }
        netRect.anchoredPosition = Vector2.zero;
        AudioManager.Sfx("predator_bite", 0.9f, 0f);
        HurtFlash.Play();

        // Struggle: the same SPACE keycap and break-free bar as the small nets make it look breakable, but
        // the bar never quite fills (it can't actually be broken).
        float punch = 0f; int presses = 0;
        NetStruggleUI.ShowCustom(player.transform, () => 0.9f * presses / Mathf.Max(1f, struggleMaxPresses), 410);
        for (float t = 0f; t < struggleSeconds && presses < struggleMaxPresses; t += Time.deltaTime)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                presses++;
                punch = 1f;
                NetStruggleUI.Pulse();
                AudioManager.Sfx("ui_hover", 0.55f, 0.15f);   // the small nets' press sound
                AudioManager.Sfx(presses % 2 == 0 ? "splash_in" : "splash_out", 0.6f, 0.12f, 0.05f);
                if (WaterSurface.Active != null) WaterSurface.Active.Splash(player.transform.position.x, -1.2f, 0.6f);
            }
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 5f);
            netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 45f) * 18f * punch, Mathf.Sin(t * 37f) * 10f * punch);
            yield return null;
        }
        NetStruggleUI.HideCustom();
        AudioManager.FadeOutMusic(3f, false);
        // ...but the net holds, and hauls the fish away.
        Vector2 heldAt = player.transform.position;
        float haulStart = Time.time;
        player.constrainPosition = pos => heldAt + Vector2.up * 1.4f * (Time.time - haulStart);

        Sprite[] bird = birdEats ? BirdFrames() : null;
        if (bird != null)
        {
            // ...the net holds, and a bird comes down for it.
            heldAt = player.transform.position;
            player.constrainPosition = pos => heldAt;
            yield return Swoop(bird);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                black.color = new Color(0f, 0f, 0f, t / 0.9f);
                yield return null;
            }
        }
        else
        {
            // The net shudders, then everything fades to black.
            for (float t = 0f; t < 1.8f; t += Time.deltaTime)
            {
                float k = t / 1.8f;
                netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 30f) * 8f * (1f - k), Mathf.Lerp(0f, 160f, k * k));
                black.color = new Color(0f, 0f, 0f, Mathf.Clamp01((k - 0.25f) / 0.75f));
                yield return null;
            }
        }
        black.color = Color.black;

        // Placeholder cutscene card: a title line and what happens.
        Text title = UIKit.Text("Cutscene", canvas.transform, endTitle, 40, new Color(0.7f, 0.85f, 1f));
        UIKit.Center(title.rectTransform, new Vector2(1500f, 70f), new Vector2(0f, 50f));
        Text word = UIKit.Text("End", canvas.transform, endText, 30, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Center(word.rectTransform, new Vector2(1300f, 120f), new Vector2(0f, -40f));
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            title.color = new Color(0.7f, 0.85f, 1f, t);
            word.color = new Color(1f, 1f, 1f, t);
            yield return null;
        }
        word.color = Color.white;
        yield return new WaitForSecondsRealtime(2.8f);
        // Then the surprise.
        Text word2 = UIKit.Text("End 2", canvas.transform, endText2, 30, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter, true);
        UIKit.Center(word2.rectTransform, new Vector2(1300f, 120f), new Vector2(0f, -130f));
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            word2.color = new Color(1f, 0.85f, 0.4f, t);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(3f);

        Karma.Commit(SceneFlow.Game);        // the reef was survived: the fish freed in it count
        Progress.Complete(SceneFlow.Game);   // unlocks Reef ENDLESS
        Time.timeScale = 1f;
        PauseMenu.Block(false);
        if (SceneFlow.CanLoad(SceneFlow.Bird))
        {
            // The screen is already black: load the bird stage straight away (the bubble wipe could
            // stall the hand-over, which is why the bird stage sometimes never came).
            SceneManager.LoadScene(SceneFlow.Bird);
        }
        else
        {
            Debug.LogError("NetFinale: the Overfishing (bird) scene isn't in Build Settings, going to the menu instead.");
            SceneFlow.LoadMainMenu();
        }
    }

    // ------------------------------------------------------------------ the ending, in the sea
    // Where the bird stage starts: the view's half height, and how the bird and the water sit in it.
    const float BirdView = 5f, BirdBack = 4.2f, WaterBelow = 1.9f, FlightAbove = 3.6f;

    // The rest of the Reef's screen furniture steps aside.
    void Quiet()
    {
        foreach (PredatorWarning w in FindObjectsByType<PredatorWarning>()) w.circleOpacity = w.chasingOpacity = w.maxVignette = 0f;
        foreach (ReefTutorial t in FindObjectsByType<ReefTutorial>()) { t.StopAllCoroutines(); t.enabled = false; }
        foreach (ReefCoralGuide g in FindObjectsByType<ReefCoralGuide>()) g.gameObject.SetActive(false);
        foreach (ReefQuests q in FindObjectsByType<ReefQuests>()) Destroy(q.gameObject);
        foreach (CanisterGoal g in FindObjectsByType<CanisterGoal>()) Destroy(g.gameObject);
        foreach (Canvas c in FindObjectsByType<Canvas>())
            if (c.isRootCanvas && c.name != "Net Struggle Canvas") c.enabled = false;
        Time.timeScale = 1f;
    }

    IEnumerator InTheSea(FishHealth health, Sprite[] frames)
    {
        Camera cam = Camera.main;
        WaterSurface water = WaterSurface.Active;
        float surface = water != null ? water.restY : player.waterLevelY;
        Quiet();
        TrawlNet net = TrawlNet.Create();
        AudioManager.Sfx("chase_start", 0.9f, 0f);

        // 1. Down it comes, a heavy sheet over the whole screen; then it is gathered up, rolled in from the sides
        // and the foot, into a bag round the fish.
        Vector2 held = player.transform.position;
        bool caught = false;
        // What steers the camera lets go once the fish is caught: the ending moves it itself.
        CameraFollow follow = cam.GetComponent<CameraFollow>();
        var brain = cam.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        float drop = Mathf.Max(1f, dropSeconds);
        Vector2 hold = held;
        float viewHeight = cam.orthographicSize;
        // Held from the moment the ending triggers (it used to keep swimming for the first 40% of the drop, so
        // the bag chased it and then yanked it up). The net now comes down on a fish that is already still.
        Catch();
        void Catch()
        {
            caught = true;
            player.inputEnabled = false;
            if (health != null) health.decayOverTime = false;
            hold = held;
            player.constrainPosition = pos => hold;
            TrappedFish.CatchFollowers(() => hold);   // the fish you freed are caught with you
            if (follow != null) follow.enabled = false;
            if (brain != null) brain.enabled = false;
        }
        for (float t = 0f; t < drop; t += Time.deltaTime)
        {
            float k = t / drop;
            // Falls in the first third and then stays down. (The curve wasn't clamped, so past k 0.34 it ran back
            // up: the sheet rose off the screen and left the fish behind, and the bag popped in only afterwards.)
            float f = Mathf.Clamp01(k / 0.34f);
            float fall = 1f - (1f - f) * (1f - f);
            float lift = (viewHeight * 2f + 4f) * (1f - Mathf.Clamp01(fall));        // the sheet starts above the screen
            Vector2 at = held + new Vector2(0f, lift);
            net.Cover((Vector2)cam.transform.position + new Vector2(0f, lift), new Vector2(viewHeight * cam.aspect, viewHeight));
            // The gathering starts as soon as the sheet lands and slows as it closes into the bag. (It was eased in
            // twice, so for about a second after the sheet landed nothing moved: it looked like a lag.)
            float gather = Mathf.InverseLerp(0.3f, 1f, k);
            gather = 1f - (1f - gather) * (1f - gather);
            net.Shape(at, gather, 0f, at.y + 14f, 1f);
            yield return null;
        }
        AudioManager.Sfx("predator_bite", 0.8f, 0f);

        // 2. The struggle: the SPACE keycap and bar of the small nets make it look breakable. It isn't.
        float punch = 0f; int presses = 0;
        NetStruggleUI.ShowCustom(player.transform, () => 0.9f * presses / Mathf.Max(1f, struggleMaxPresses), 410);
        for (float t = 0f; t < struggleSeconds && presses < struggleMaxPresses; t += Time.deltaTime)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                presses++;
                punch = 1f;
                NetStruggleUI.Pulse();
                AudioManager.Sfx("ui_hover", 0.55f, 0.15f);
                AudioManager.Sfx(presses % 2 == 0 ? "splash_in" : "splash_out", 0.45f, 0.12f, 0.05f);
            }
            punch = Mathf.MoveTowards(punch, 0f, Time.deltaTime * 4f);
            hold = held + new Vector2(Mathf.Sin(t * 31f) * 0.22f * punch, Mathf.Sin(t * 23f) * 0.14f * punch);
            net.Shape(held, 1f, punch, held.y + 14f, 1f);
            yield return null;
        }
        NetStruggleUI.HideCustom();
        AudioManager.FadeOutMusic(3f, false);

        // 3. Hauled up to the surface, the view widening to take in the sky. (It is drawn along sideways if
        // need be, so the sea doesn't run out where the bird is going to take the view.)
        float aspect = cam.aspect;
        GameObject boundsObject = GameObject.Find("CameraBounds");
        Collider2D map = boundsObject != null ? boundsObject.GetComponent<Collider2D>() : null;
        float mapLeft = map != null ? map.bounds.min.x : water != null ? water.left : held.x - 100f;
        float mapRight = map != null ? map.bounds.max.x : water != null ? water.right : held.x + 100f;
        float leftMost = mapLeft + 0.5f + BirdView * aspect;
        float rightMost = mapRight - 0.5f - BirdView * aspect - 6.6f;
        var top = new Vector2(Mathf.Clamp(held.x - 1f, Mathf.Min(leftMost, rightMost), rightMost), surface + 0.25f);
        var arrive = new Vector3(top.x, surface + WaterBelow, cam.transform.position.z);
        Vector3 viewFrom = cam.transform.position;
        float sizeFrom = cam.orthographicSize;
        float haul = Mathf.Clamp(Vector2.Distance(held, top) / 3.6f, 2.4f, 4.8f);
        bool broke = false;
        // The ship that is hauling it in lies at the surface, its crane out over the net's place.
        FishingShip ship = Resources.Load<Sprite>("Nets/ship") != null ? FishingShip.Create(new Vector2(top.x + 4.2f, surface)) : null;   // only once the real ship art exists
        net.hoistAt = () => ship != null ? ship.CraneTip : new Vector2(top.x, surface + 4f);
        AudioManager.Sfx("net_break", 0.35f, 0.02f);               // the ropes take the strain
        for (float t = 0f; t < haul; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / haul);
            hold = Vector2.Lerp(held, top, k) + new Vector2(Mathf.Sin(t * 3.4f) * 0.18f * (1f - k), 0f);
            net.Shape(hold, 1f, 0.12f, surface + 18f, 1f);
            // The view stays with the catch, and settles where the bird will come.
            float v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / haul * 1.15f));
            cam.transform.position = Vector3.Lerp(viewFrom, arrive, v);
            cam.orthographicSize = Mathf.Lerp(sizeFrom, BirdView, v);
            if (!broke && hold.y > surface - 1.1f)
            {   // the mouth of the net breaks the surface
                broke = true;
                if (water != null) water.Splash(hold.x, 2.5f, 1.6f);
                WaterSurface.RaiseCrossed(new Vector2(hold.x, surface), new Vector2(0f, 4f), 0.7f, false, true);
                AudioManager.Sfx("splash_out", 0.9f, 0.03f);
            }
            yield return null;
        }
        cam.transform.position = arrive;
        cam.orthographicSize = BirdView;

        // 4. The bird: dives from up on the left, takes the fish, climbs away.
        SpriteRenderer bird = LitSprites.Apply(new GameObject("Seabird").AddComponent<SpriteRenderer>());
        bird.sortingLayerName = "Default";
        bird.sortingOrder = 40;
        bird.sprite = frames[3];
        Vector2 half = frames[3].bounds.extents;
        var beak = new Vector2(half.x * 0.78f, -half.y * 0.1f);
        Vector2 meet = top + new Vector2(0f, 0.15f) - beak;
        var start = new Vector2(arrive.x - BirdView * aspect - 1.5f, surface + 6.2f);
        var cruise = new Vector2(top.x + 2.4f, surface + FlightAbove);
        var leave = new Vector3(cruise.x + BirdBack, arrive.y, arrive.z);
        bird.transform.position = start;
        AudioManager.Sfx("predator_alert", 0.45f, 0.02f);

        const float dive = 1.25f;
        Vector2 last = start;
        for (float t = 0f; t < dive; t += Time.deltaTime)
        {
            float u = t / dive;
            u = u * u * (1.6f - 0.6f * u);                          // gathering speed
            Vector2 at = Bezier(start, new Vector2(meet.x - 3.4f, meet.y - 0.1f), meet, u);
            Fly(bird, frames, 3, at, ref last, -50f, 20f);
            hold = top + new Vector2(Mathf.Sin(t * 9f) * 0.07f, 0f);
            net.Shape(hold, 1f, 0.2f, surface + 18f, 1f);
            yield return null;
        }

        // The grab: the net bursts open, and the fish goes with the bird.
        bird.transform.position = meet;
        SpriteRenderer fish = player.GetComponentInChildren<SpriteRenderer>();
        SpriteRenderer carried = null;
        if (fish != null && fish.sprite != null)
        {
            carried = LitSprites.Apply(new GameObject("Caught Fish").AddComponent<SpriteRenderer>());
            carried.sprite = fish.sprite;
            carried.flipX = fish.flipX;
            carried.sortingLayerName = "Default";
            carried.sortingOrder = 41;
            carried.transform.SetParent(bird.transform, false);
            carried.transform.localPosition = beak;
            carried.transform.localRotation = Quaternion.Euler(0f, 0f, -55f);
            carried.transform.localScale = fish.transform.lossyScale * 0.85f;
        }
        foreach (SpriteRenderer r in player.GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
        AudioManager.Sfx("shark_chomp", 0.5f, 0.03f);
        AudioManager.Sfx("splash_in", 0.9f, 0.04f);
        if (water != null) water.Splash(top.x, -3f, 1.2f);
        WaterSurface.RaiseCrossed(new Vector2(top.x, surface), new Vector2(0f, -5f), 0.7f, true, true);
        NetFX.RopeBurst(top, new Color(0.84f, 0.68f, 0.42f, 1f), 22, 1.2f);
        net.hoistAt = null;                                      // the ropes let go
        TrappedFish.DropFollowers(top);
        for (float t = 0f; t < 0.28f; t += Time.deltaTime)      // a tug
        {
            bird.transform.position = meet + new Vector2(Mathf.Sin(t * 55f) * 0.09f, Mathf.Cos(t * 43f) * 0.06f);
            net.Shape(top, 1f - t, 1f, surface + 18f, 1f);
            yield return null;
        }

        Canvas screen = UIKit.NewCanvas("Net Finale", 400, transform);
        screen.pixelPerfect = false;
        Text words = string.IsNullOrEmpty(caption) ? null : StageHandover.Caption(screen.transform, caption);
        if (words != null) words.color = Color.clear;

        const float climb = 2.5f;
        last = meet;
        bool gulped = false;
        for (float t = 0f; t < climb + 1.1f; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / climb);
            // Up and away, then level flight, bobbing as it will in the next stage.
            Vector2 at = t < climb ? Bezier(meet, new Vector2(meet.x + 1.9f, meet.y + 0.1f), cruise, u) : cruise;
            at.y += Mathf.Sin(Time.time * 2.2f) * 0.12f * u;
            Fly(bird, frames, (int)(Time.time / 0.1f) % frames.Length, at, ref last, -12f, 35f * Mathf.Clamp01((1f - u) * 2f));
            if (carried != null)
            {   // tossed back and swallowed
                float gulp = Mathf.InverseLerp(0.35f, 0.9f, t);
                carried.transform.localPosition = Vector2.Lerp(beak, beak * 0.55f, gulp);
                carried.transform.localScale *= 1f - Mathf.Clamp01(Time.deltaTime * 6f * (gulp > 0f ? 1f : 0f));
                if (!gulped && gulp > 0.6f) { gulped = true; AudioManager.SfxRandom(0.8f, "eat_food_1", "eat_food_2"); }
                if (gulp >= 1f) { Destroy(carried.gameObject); carried = null; }
            }
            if (net != null)
            {   // the torn net falls back into the sea
                float fall = t / 1.4f;
                net.Shape(top + new Vector2(0f, -2.4f * fall * fall), Mathf.Lerp(1f, 0.8f, fall), 0.3f * (1f - fall), surface + 18f, Mathf.Clamp01(1f - fall));
                if (fall >= 1f) { Destroy(net.gameObject); net = null; }
            }
            cam.transform.position = Vector3.Lerp(arrive, leave, Mathf.SmoothStep(0f, 1f, t / (climb + 0.4f)));
            if (ship != null) ship.velocity = 7f * Mathf.SmoothStep(0f, 1f, t / 1.2f);       // it steams away, to the right
            if (words != null) words.color = new Color(1f, 1f, 1f, Mathf.Clamp01((t - 0.9f) / 0.7f));
            yield return null;
        }

        // 5. On, into the next stage, which opens on this same view.
        Karma.Commit(SceneFlow.Game);        // the reef was survived: the fish freed in it count
        Progress.Complete(SceneFlow.Game);   // unlocks Reef ENDLESS
        Time.timeScale = 1f;
        PauseMenu.Block(false);
        if (SceneFlow.CanLoad(SceneFlow.Bird))
        {
            if (words != null) words.enabled = false;            // the hand-over carries the line on
            StageHandover.Go(SceneFlow.Bird, cam, caption);
        }
        else
        {
            Debug.LogError("NetFinale: the Overfishing (bird) scene isn't in Build Settings, going to the menu instead.");
            SceneFlow.LoadMainMenu();
        }
    }

    // Puts the bird there, showing this frame, leaning the way it is moving (between these angles).
    static void Fly(SpriteRenderer bird, Sprite[] frames, int frame, Vector2 at, ref Vector2 last, float lowest, float highest)
    {
        Vector2 way = at - last;
        last = at;
        bird.transform.position = at;
        bird.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
        float tilt = way.sqrMagnitude > 0.00001f ? Mathf.Clamp(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, lowest, highest) : 0f;
        bird.transform.rotation = Quaternion.Slerp(bird.transform.rotation, Quaternion.Euler(0f, 0f, tilt), 1f - Mathf.Exp(-10f * Time.deltaTime));
    }

    static Sprite[] BirdFrames()
    {
        var frames = new Sprite[7];
        for (int i = 0; i < frames.Length; i++)
        {
            Sprite[] found = Resources.LoadAll<Sprite>("Bird/bird_" + i);
            if (found.Length == 0) return null;
            frames[i] = found[0];
        }
        return frames;
    }

    // The bird dives in from above on the left, snatches the fish where it is held, gulps it and climbs away
    // to the right. Drawn on the finale's own screen layer, so it passes in front of the net.
    IEnumerator Swoop(Sprite[] frames)
    {
        Image bird = UIKit.Image("Bird", canvas.transform, Color.white);
        bird.sprite = frames[3];
        RectTransform rect = bird.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(birdSize, birdSize * frames[3].rect.height / frames[3].rect.width);
        black.transform.SetAsLastSibling();

        Camera cam = Camera.main;
        RectTransform screen = (RectTransform)canvas.transform;
        Vector2 half = screen.rect.size * 0.5f;
        Vector2 fish = Vector2.zero;
        if (cam != null)
        {
            Vector2 onScreen = cam.WorldToScreenPoint(player.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(screen, onScreen, null, out fish);
        }
        // The beak, from the bird's middle, as a share of its size.
        var beak = new Vector2(0.43f * rect.sizeDelta.x, -0.14f * rect.sizeDelta.y);
        Vector2 meet = fish - beak;
        Vector2 from = new Vector2(Mathf.Min(meet.x - 760f, -half.x - birdSize), half.y + birdSize * 0.6f);
        Vector2 to = new Vector2(Mathf.Max(meet.x + 900f, half.x + birdSize), half.y + birdSize * 0.8f);

        AudioManager.Sfx("predator_alert", 0.5f, 0.02f);
        const float grab = 0.5f;                           // the share of the swoop at which it takes the fish
        bool taken = false;
        Vector2 last = from;
        for (float t = 0f; t < swoopSeconds; t += Time.deltaTime)
        {
            float k = t / swoopSeconds;
            Vector2 at;
            if (k < grab)
            {   // down: faster and faster, levelling out onto the fish
                float u = k / grab; u *= u;
                at = Bezier(from, new Vector2(meet.x - 340f, meet.y - 60f), meet, u);
            }
            else
            {   // a moment's tug, then up and away
                float u = Mathf.Clamp01((k - grab - 0.08f) / (1f - grab - 0.08f)); u *= u;
                at = Bezier(meet, new Vector2(meet.x + 380f, meet.y - 40f), to, u);
                if (u <= 0f) at += new Vector2(Mathf.Sin(t * 60f) * 12f, Mathf.Cos(t * 47f) * 9f);
            }
            Vector2 way = at - last;
            last = at;
            rect.anchoredPosition = at;
            float tilt = way.sqrMagnitude > 1f ? Mathf.Clamp(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg, -45f, 35f) : 0f;
            rect.localRotation = Quaternion.Slerp(rect.localRotation, Quaternion.Euler(0f, 0f, tilt), 1f - Mathf.Exp(-14f * Time.deltaTime));
            bird.sprite = k < grab + 0.08f ? frames[3] : frames[(int)(t / 0.09f) % frames.Length];     // wings back to dive, then beating

            if (!taken && k >= grab)
            {
                taken = true;
                foreach (SpriteRenderer r in player.GetComponentsInChildren<SpriteRenderer>()) r.enabled = false;
                AudioManager.Sfx("shark_chomp", 0.7f, 0.03f);
                AudioManager.Sfx("splash_in", 0.9f, 0.04f);
                HurtFlash.Play();
                if (cam != null) NetFX.RopeBurst(player.transform.position, new Color(0.92f, 0.97f, 1f, 1f), 26, 1f);
                StartCoroutine(SpiritIntoBird(rect, meet + beak));   // the soul slips out of the fish and into the bird: that is why it turns into one
            }
            if (taken)
            {
                float shake = Mathf.Clamp01(1f - (k - grab) * 4f);
                netRect.anchoredPosition = new Vector2(Mathf.Sin(t * 50f) * 30f * shake, Mathf.Cos(t * 41f) * 20f * shake);
            }
            yield return null;
        }
        AudioManager.Sfx("splash_out", 0.7f, 0.04f);
        Destroy(bird.gameObject);
    }

    // The main character's spirit (a golden flame) rises out of the fish, hangs there glowing for a moment, then
    // streaks into the bird that took it.
    IEnumerator SpiritIntoBird(RectTransform birdRect, Vector2 from)
    {
        Image halo = UIKit.Image("Spirit Halo", canvas.transform, new Color(1f, 1f, 1f, 0f));
        halo.sprite = Spirit.HaloSprite();
        halo.rectTransform.sizeDelta = new Vector2(49f * 7f, 49f * 7f);
        Image star = UIKit.Image("Spirit Star", canvas.transform, new Color(1f, 1f, 1f, 0f));      // the faint four-pointed star over the glow
        star.sprite = Spirit.StarSprite();
        star.rectTransform.sizeDelta = new Vector2(64f * 7f, 64f * 7f);
        Image body = UIKit.Image("Spirit", canvas.transform, new Color(1f, 1f, 1f, 0f));
        body.sprite = Spirit.BodySprite();
        body.rectTransform.sizeDelta = new Vector2(11f * 7f, 11f * 7f);
        // the same faint "+" twinkles it has everywhere
        var plus = new Image[3];
        for (int i = 0; i < plus.Length; i++)
        {
            plus[i] = UIKit.Image("Spirit Twinkle", canvas.transform, Color.clear);
            plus[i].rectTransform.sizeDelta = new Vector2(5f * 4.5f, 5f * 4.5f);
        }
        float born = Time.time;
        void Twinkle(Vector2 centre, float alpha)
        {
            for (int i = 0; i < plus.Length; i++)
            {
                float turns = (Time.time - born) / 1.1f + i / (float)plus.Length;
                float k = turns - Mathf.Floor(turns), seed = Mathf.Floor(turns) * 2.4f + i * 2.4f;
                plus[i].sprite = Spirit.PlusSprites()[Spirit.TwinkleFrame(k)];
                plus[i].rectTransform.anchoredPosition = centre + new Vector2(Mathf.Cos(seed), Mathf.Sin(seed)) * (75f + 50f * Mathf.Repeat(seed * 0.37f, 1f)) + Vector2.up * 24f * k;
                plus[i].color = new Color(1f, 0.86f, 0.48f, 0.55f * Mathf.Sin(k * Mathf.PI) * alpha);
            }
        }
        void Star(Vector2 centre, float scale, float alpha)
        {
            Spirit.StarPose(Time.time, out Vector3 stretch, out Quaternion turn, out float shine);
            star.rectTransform.anchoredPosition = centre;
            star.rectTransform.localScale = stretch * scale;
            star.rectTransform.localRotation = turn;
            star.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.32f * shine * alpha));
        }
        black.transform.SetAsLastSibling();
        Vector2 at = from;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)               // out of the fish, hanging there
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.9f);
            at = from + new Vector2(Mathf.Sin(t * 5f) * 8f, 70f * k);
            body.rectTransform.anchoredPosition = halo.rectTransform.anchoredPosition = at;
            body.color = new Color(1f, 1f, 1f, k);
            halo.color = new Color(1f, 1f, 1f, k);
            Star(at, 1f, k);
            Twinkle(at, k);
            yield return null;
        }
        Vector2 start = at;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)               // and into the bird
        {
            float k = t / 0.7f; k *= k;
            Vector2 target = birdRect != null ? birdRect.anchoredPosition : start + Vector2.up * 300f;
            at = Vector2.Lerp(start, target, k);
            body.rectTransform.anchoredPosition = halo.rectTransform.anchoredPosition = at;
            body.rectTransform.localScale = halo.rectTransform.localScale = Vector3.one * (1f - 0.6f * k);
            Star(at, 1f - 0.6f * k, 1f);
            Twinkle(at, 1f - k);
            yield return null;
        }
        for (float t = 0f; t < 0.25f; t += Time.deltaTime)              // a flash as it goes in
        {
            float k = t / 0.25f;
            halo.rectTransform.localScale = Vector3.one * (0.4f + 1.4f * k);
            halo.color = new Color(1f, 1f, 1f, 1f - k);
            Twinkle(at, 0f);
            body.color = new Color(1f, 1f, 1f, 1f - k);
            if (birdRect != null) halo.rectTransform.anchoredPosition = birdRect.anchoredPosition;
            Star(halo.rectTransform.anchoredPosition, halo.rectTransform.localScale.x, 1f - k);
            yield return null;
        }
        Destroy(body.gameObject); Destroy(halo.gameObject); Destroy(star.gameObject);
        foreach (Image p in plus) Destroy(p.gameObject);
    }

    static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t) =>
        a * ((1f - t) * (1f - t)) + b * (2f * (1f - t) * t) + c * (t * t);

    void BuildUi()
    {
        canvas = UIKit.NewCanvas("Net Finale", 400, transform);
        canvas.pixelPerfect = false;

        dark = UIKit.Image("Dark", canvas.transform, new Color(0f, 0.04f, 0.1f, 0f));
        UIKit.Stretch(dark.rectTransform);

        GameObject go = new GameObject("Net", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(canvas.transform, false);
        netRect = (RectTransform)go.transform;
        netRect.anchorMin = netRect.anchorMax = new Vector2(0.5f, 0.5f);
        netImage = go.GetComponent<RawImage>();
        netImage.raycastTarget = false;
        netImage.color = netTint;

        Texture2D art = Resources.Load<Texture2D>("Net/net");
        if (art != null)
        {
            netImage.texture = art;
            netRect.sizeDelta = new Vector2(2500f, 2500f);
        }
        else
        {
            netImage.texture = MakeNetTexture();
            netImage.uvRect = new Rect(0f, 0f, tiling.x, tiling.y);
            netRect.sizeDelta = new Vector2(2500f, 1560f);
        }
        netRect.anchoredPosition = new Vector2(0f, 1900f);

        black = UIKit.Image("Black", canvas.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
    }

    // A seamless pixel net: a slightly wobbly 6 x 6 mesh of cords with knots where they cross.
    static Texture2D MakeNetTexture()
    {
        const int n = 240, cells = 6, cell = n / cells;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color32[] px = new Color32[n * n];
        System.Random rng = new System.Random(11);
        Vector2[,] node = new Vector2[cells, cells];
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
                node[i, j] = new Vector2(i * cell + rng.Next(-7, 8), j * cell + rng.Next(-7, 8));

        Color32 cord = new Color32(40, 110, 135, 255), knot = new Color32(70, 150, 175, 255);
        System.Action<Vector2, Vector2> line = (a, b) =>
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int x = ((Mathf.RoundToInt(p.x) + dx) % n + n) % n;
                        int y = ((Mathf.RoundToInt(p.y) + dy) % n + n) % n;
                        px[y * n + x] = cord;
                    }
            }
        };
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
            {
                Vector2 a = node[i, j];
                Vector2 right = node[(i + 1) % cells, j] + (i == cells - 1 ? new Vector2(n, 0f) : Vector2.zero);
                Vector2 up = node[i, (j + 1) % cells] + (j == cells - 1 ? new Vector2(0f, n) : Vector2.zero);
                line(a, right);
                line(a, up);
            }
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
                for (int dx = -3; dx <= 3; dx++)
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        if (dx * dx + dy * dy > 10) continue;
                        int x = ((Mathf.RoundToInt(node[i, j].x) + dx) % n + n) % n;
                        int y = ((Mathf.RoundToInt(node[i, j].y) + dy) % n + n) % n;
                        px[y * n + x] = knot;
                    }
        // Outline in the small nets' style: a 1-pixel saturated blue (2022BD) edge round every cord and knot.
        Color32 outline = new Color32(32, 34, 189, 255);
        Color32[] withEdge = (Color32[])px.Clone();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (px[y * n + x].a != 0) continue;
                bool touches = false;
                for (int k = 0; k < 4 && !touches; k++)
                {
                    int xx = (x + (k == 0 ? 1 : k == 1 ? -1 : 0) + n) % n, yy = (y + (k == 2 ? 1 : k == 3 ? -1 : 0) + n) % n;
                    touches = px[yy * n + xx].a != 0;
                }
                if (touches) withEdge[y * n + x] = outline;
            }
        px = withEdge;
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
