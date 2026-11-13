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
//   - Every fish is food. Nothing bites back.
//   - Oil spreads over the sea as you fly (OilSurface). Diving into oil oils the bird. At full coverage
//     there are no fish left, the bird starves, and in story mode that ends the stage.
//   - Story mode: coverage grows over Story Meters. Endless mode: it grows towards a cap and never ends the
//     run by itself; the score is the distance flown.
// Fish species, speeds and the story length are all fields below, so they are easy to swap.
public class BirdStage : MonoBehaviour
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
    }
    [Header("Story / endless")]
    [Tooltip("Story: how far (metres) you fly before the whole sea is oil.")]
    public float storyMeters = 700f;
    [Tooltip("Endless: the most the sea is covered, however far you fly.")]
    public float endlessCap = 0.9f;
    [Tooltip("Endless: how quickly coverage approaches the cap (metres).")]
    public float endlessHalf = 500f;
    [Range(0.5f, 1f)] public float endCoverage = 0.97f;
    [Header("Flight")]
    public float minSpeed = 5f;
    public float maxSpeed = 8.2f;
    public float horizonY = -1f;
    [Header("Fish")]
    public float spawnInterval = 0.8f;
    public float spawnAhead = 1.6f;
    [Tooltip("Spawn rate is multiplied by (1 - coverage) to this power.")]
    public float coveragePower = 1.3f;
    public Species[] species = DefaultSpecies();
    [Header("Hunger")]
    public float baseHunger = 5f;
    [Header("Feel")]
    public float diveCameraDip = 0.9f;
    public string endText = "The bird falls into the dark water.";
    // ---- run state ----
    private Camera cam;
    private float camX, camY, startX, speed, runTime, shake, punch;
    private float spawnTimer;
    private bool ended;
    private BirdController bird;
    private FishHealth health;
    private OilSurface oil;
    private ParallaxLoop sky;
    private float skyBaseY;
    private Transform depthQuad;
    private Image oilFill, darken;
    private bool story;
    private float coverageNow;
    private Sprite pixel, ring;
    private readonly List<Fish> fish = new List<Fish>();
    private readonly List<Particle> particles = new List<Particle>();
    private readonly List<Ripple> ripples = new List<Ripple>();
    private Sprite[][] fishSprites;
    private float totalWeight;
    private class Fish
    {
        public Transform t; public SpriteRenderer sr; public Species sp; public float speed, baseY, phase, scale, pop; public bool alive;
    }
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
            new Species { name = "minnow", sprite = "npcfish1", width = 0.75f, food = 6f,  speed = new Vector2(1.8f, 3.0f), depth = new Vector2(-3.1f, -2.6f), weight = 3f },
            new Species { name = "fish",   sprite = "npcfish2", width = 1.0f,  food = 10f, speed = new Vector2(1.2f, 2.2f), depth = new Vector2(-3.5f, -2.9f), weight = 2.2f },
            new Species { name = "large",  sprite = "npcfish3", width = 1.4f,  food = 14f, speed = new Vector2(0.9f, 1.6f), depth = new Vector2(-3.9f, -3.3f), weight = 1.4f },
            new Species { name = "big",    sprite = "npcfish4", width = 1.9f,  food = 26f, speed = new Vector2(0.5f, 1.0f), depth = new Vector2(-4.3f, -3.7f), weight = 0.7f },
        };
    }
    // ------------------------------------------------------------------ hook
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Bird) return;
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
        BuildUi();
        // These two look for the bird's FishHealth, so they come last.
        new GameObject("Pause Menu").AddComponent<PauseMenu>();
        new GameObject("Hunger Indicator").AddComponent<HungerIndicator>();
        AudioManager.PlayAmbience();
        if (BubbleWipe.Exists) StartCoroutine(BubbleWipe.Get().Reveal(0.9f));   // arriving from the net cutscene
        float total = 0f;
        foreach (Species s in species) total += s.weight;
        totalWeight = total;
        spawnTimer = 1.2f;
        // Dev: start close to the end.
        if (SceneFlow.DevBirdNearEnd)
        {
            camX = story ? 0.85f * storyMeters : -endlessHalf * Mathf.Log(1f - 0.85f / endlessCap);
        }
        startX = camX;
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
        Sprite skySprite = FirstSprite("Bird/sky");
        if (skySprite != null)
        {
            GameObject go = new GameObject("Sky");
            sky = go.AddComponent<ParallaxLoop>();
            sky.sprite = skySprite;
            sky.factor = 0.15f;
            skyBaseY = horizonY + skySprite.bounds.size.y * 0.5f - 0.3f;
            sky.y = skyBaseY;
            sky.sortingLayer = "bg";
            sky.sortingOrder = -50;
        }
        // The sea: the reused water body, tint and the wave line, all at the horizon.
        GameObject w = new GameObject("Water");
        w.SetActive(false);
        WaterSurface water = w.AddComponent<WaterSurface>();
        water.restY = horizonY;
        water.followCamera = true;
        water.waterSprite = FirstSprite("Bird/water");
        water.tileSize = new Vector2(9.2f, 5.18f);
        water.scrollSpeed = 0f;
        water.tintBottomY = -12f;
        w.SetActive(true);
        // Depth: the sea gets darker the deeper it is.
        depthQuad = new GameObject("Depth").transform;
        SpriteRenderer dr = depthQuad.gameObject.AddComponent<SpriteRenderer>();
        dr.sprite = MakeDepthSprite();
        dr.sortingLayerName = "bg";
        dr.sortingOrder = -35;
        // The sea surface seen at an angle, with the oil on it.
        oil = new GameObject("Oil Surface").AddComponent<OilSurface>();
        oil.Build(cam, horizonY);
    }
    void BuildBird()
    {
        Sprite[] frames = new Sprite[7];
        for (int i = 0; i < frames.Length; i++) frames[i] = FirstSprite("Bird/bird_" + i);
        GameObject go = new GameObject("Bird");
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingLayerName = "Default";
        sr.sortingOrder = 10;
        health = go.AddComponent<FishHealth>();
        health.decayAmount = baseHunger;
        bird = go.AddComponent<BirdController>();
        bird.Init(frames, oil, health);
        DashCooldownBar bar = go.AddComponent<DashCooldownBar>();   // the stamina bar under the bird
        bar.addDashSprite = false;
        bird.WaterCrossed += OnWaterCrossed;
        bird.DiveStarted += () => { shake = Mathf.Max(shake, 0.02f); };
        health.OnDied += OnDied;
        // Fish art.
        fishSprites = new Sprite[species.Length][];
        for (int i = 0; i < species.Length; i++)
        {
            Sprite s = FirstSprite("Bird/" + species[i].sprite);
            fishSprites[i] = new[] { s };
        }
    }
    void BuildUi()
    {
        // Darkens the screen as the sea fills with oil.
        Canvas back = UIKit.NewCanvas("Oil Darkness", 10, transform);
        back.pixelPerfect = false;
        darken = UIKit.Image("Darken", back.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(darken.rectTransform);
        Canvas ui = UIKit.NewCanvas("Bird HUD", 100, transform);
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
        // How much of the sea is oil: a thin dark bar, top centre.
        Image border = UIKit.Image("Oil Meter", ui.transform, Color.black);
        UIKit.Center(border.rectTransform, new Vector2(360f, 18f), new Vector2(0f, 0f));
        border.rectTransform.anchorMin = border.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        border.rectTransform.anchoredPosition = new Vector2(0f, -40f);
        Image track = UIKit.Image("Track", border.rectTransform, new Color(0.62f, 0.8f, 0.95f, 1f));
        UIKit.Stretch(track.rectTransform, 3f);
        oilFill = UIKit.Image("Oil", track.rectTransform, new Color(0.06f, 0.04f, 0.1f, 1f));
        oilFill.rectTransform.anchorMin = Vector2.zero;
        oilFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        oilFill.rectTransform.offsetMin = oilFill.rectTransform.offsetMax = Vector2.zero;
    }
    // ------------------------------------------------------------------ running
    float ComputeCoverage()
    {
        if (story) return Mathf.Clamp01(camX / storyMeters);
        return endlessCap * (1f - Mathf.Exp(-camX / endlessHalf));
    }
    void Update()
    {
        UpdatePanel();                    // the panel runs while the game is paused
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        coverageNow = ComputeCoverage();
        runTime += dt;
        // Flight.
        float want = bird.IsDead ? 0f : Mathf.Lerp(minSpeed, maxSpeed, coverageNow) * Mathf.SmoothStep(0f, 1f, runTime / 2f);
        speed = Mathf.MoveTowards(speed, want, (bird.IsDead ? 10f : 6f) * dt);
        camX += speed * dt;
        // Camera dips when the bird dives, so the dive reveals more sea.
        float diveFrac = Mathf.Clamp01((bird.flyHeight - bird.transform.position.y) / Mathf.Max(0.1f, bird.flyHeight - bird.diveBottomY));
        float wantY = -diveCameraDip * Mathf.SmoothStep(0f, 1f, diveFrac);
        camY = Mathf.Lerp(camY, wantY, 1f - Mathf.Exp(-9f * dt));
        shake = Mathf.MoveTowards(shake, 0f, 0.25f * dt);
        punch = Mathf.MoveTowards(punch, 0f, 1.6f * dt);
        Vector2 s = Random.insideUnitCircle * shake;
        cam.transform.position = new Vector3(camX + s.x, camY + s.y, -10f);
        cam.orthographicSize = 5f - punch;
        if (sky != null) sky.y = skyBaseY + camY * 0.7f;      // the sky is far away, so it shifts less
        if (depthQuad != null)
        {
            float halfW = cam.orthographicSize * cam.aspect;
            const float h = 9f;
            depthQuad.position = new Vector3(camX, horizonY - h * 0.5f, 0f);
            depthQuad.localScale = new Vector3((halfW * 2f + 4f) / 2f, h / 128f, 1f);
        }
        // The sea fills with oil.
        oil.coverage = coverageNow;
        // Hunger bites harder when oiled and when the sea is nearly gone.
        health.decayAmount = baseHunger * (1f + 0.5f * bird.Oiled01) * (1f + Mathf.SmoothStep(0f, 1f, (coverageNow - 0.8f) / 0.2f));
        darken.color = new Color(0f, 0f, 0.02f, 0.4f * coverageNow * coverageNow);
        RectTransform f = oilFill.rectTransform;
        f.anchorMax = new Vector2(Mathf.Lerp(f.anchorMax.x, coverageNow, 1f - Mathf.Exp(-6f * dt)), 1f);
        // Fish.
        if (!bird.IsDead) Spawning(dt);
        MoveFish(dt);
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
        Species sp = species[index];
        Fish f = null;
        foreach (Fish candidate in fish) if (!candidate.alive) { f = candidate; break; }
        if (f == null)
        {
            GameObject go = new GameObject("Fish");
            f = new Fish { t = go.transform, sr = go.AddComponent<SpriteRenderer>() };
            f.sr.sortingLayerName = "Default";
            f.sr.sortingOrder = 2;
            fish.Add(f);
        }
        Sprite sprite = fishSprites[index][0];
        f.sp = sp;
        f.sr.sprite = sprite;
        f.scale = sprite != null ? sp.width / sprite.bounds.size.x : 1f;
        f.speed = Random.Range(sp.speed.x, sp.speed.y);
        f.baseY = Random.Range(sp.depth.x, sp.depth.y);
        f.phase = Random.value * 6.28f;
        f.pop = 0f;
        f.alive = true;
        float halfW = cam.orthographicSize * cam.aspect;
        f.t.position = new Vector3(camX + halfW + spawnAhead, f.baseY, 0f);
        f.t.gameObject.SetActive(true);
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
            f.pop = Mathf.MoveTowards(f.pop, 0f, 4f * dt);
            f.t.localScale = Vector3.one * f.scale;
            f.sr.color = Color.Lerp(Color.white, new Color(0.45f, 0.5f, 0.6f, 1f), coverageNow * 0.5f);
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
        Kill(f);
        health.Heal(f.sp.food, "Food");
        AudioManager.SfxRandom(1f, "eat_food_1", "eat_food_2");
        Emit(at, 12, new Color(0.85f, 0.95f, 1f, 0.9f), 3.2f, 0.5f, 0f, 0.07f, 0.6f);        // bubbles
        Emit(at, 6, new Color(1f, 0.85f, 0.4f, 1f), 2.6f, 0.3f, 0f, 0.06f, 0.4f);
        punch = Mathf.Max(punch, 0.12f);
    }
    // ------------------------------------------------------------------ water crossings
    void OnWaterCrossed(Vector2 pos, bool entering, bool oily)
    {
        Color drop = oily ? new Color(0.1f, 0.07f, 0.15f, 1f) : new Color(0.9f, 0.97f, 1f, 1f);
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
    // ------------------------------------------------------------------ the end
    void OnDied()
    {
        if (ended) return;
        ended = true;
        AudioManager.FadeOutMusic(1.5f, false);
        if (story && coverageNow >= endCoverage) StartCoroutine(StoryEnding());
        else StartCoroutine(GameOver());
    }
    IEnumerator StoryEnding()
    {
        yield return new WaitForSecondsRealtime(1.6f);
        Canvas c = UIKit.NewCanvas("Bird Ending", 600, transform);
        c.pixelPerfect = false;
        Image black = UIKit.Image("Black", c.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
        for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, t / 1.6f);
            yield return null;
        }
        black.color = Color.black;
        Text word = UIKit.Text("End", c.transform, endText, 36, Color.white);
        UIKit.Center(word.rectTransform, new Vector2(1600f, 80f), Vector2.zero);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            word.color = new Color(1f, 1f, 1f, t);
            yield return null;
        }
        word.color = Color.white;
        yield return new WaitForSecondsRealtime(2.8f);
        Progress.Complete(SceneFlow.Bird);   // unlocks Overfishing ENDLESS
        Time.timeScale = 1f;
        if (SceneFlow.CanLoad("Oceanus")) SceneManager.LoadScene("Oceanus");   // stage 4, when it exists
        else SceneFlow.LoadMainMenu();
    }
    // Game over panel: TRY AGAIN / MENU. Endless also shows the distance and the best.
    private GameObject panel;
    private RectTransform[] rows;
    private Image[] fills;
    private Text[] labels;
    private int selected;
    private float openedAt;
    private bool leaving;
    private Vector2 lastMouse;
    IEnumerator GameOver()
    {
        yield return new WaitForSecondsRealtime(1.6f);
        AudioManager.Sfx("lose_level", 0.9f, 0f);
        int metres = Mathf.RoundToInt(Mathf.Max(0f, camX - startX));
        int oldBest = Progress.BestDistance(SceneFlow.Bird);
        bool record = !story && Progress.SubmitDistance(SceneFlow.Bird, metres);
        Canvas c = UIKit.NewCanvas("Bird Game Over", 500, transform);
        c.pixelPerfect = false;
        panel = c.gameObject;
        Image dim = UIKit.Image("Dim", c.transform, new Color(0f, 0.03f, 0.08f, 0.6f));
        UIKit.Stretch(dim.rectTransform);
        if (!story)
        {
            Text score = UIKit.Text("Score", c.transform, record ? "NEW BEST  " + metres + " m" : metres + " m", 44, Color.white);
            UIKit.Center(score.rectTransform, new Vector2(1400f, 80f), new Vector2(0f, 230f));
            if (!record)
            {
                Text best = UIKit.Text("Best", c.transform, "BEST " + oldBest + " m", 24, UIKit.LightBlue);
                UIKit.Center(best.rectTransform, new Vector2(1400f, 50f), new Vector2(0f, 170f));
            }
        }
        string[] names = { "TRY AGAIN", "MENU" };
        rows = new RectTransform[2];
        fills = new Image[2];
        labels = new Text[2];
        for (int i = 0; i < 2; i++)
        {
            Image border;
            fills[i] = UIKit.Box("Option", c.transform, new Vector2(520f, 96f), new Vector2(0f, 40f - i * 130f), Color.white, 6f, out border);
            rows[i] = border.rectTransform;
            labels[i] = UIKit.Text("Label", fills[i].rectTransform, names[i], 32, Color.black);
            UIKit.Stretch(labels[i].rectTransform);
        }
        Time.timeScale = 0f;
        openedAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        Select(0);
    }
    void Select(int i)
    {
        if (selected != i) AudioManager.PlayHover();
        selected = i;
        for (int k = 0; k < 2; k++)
        {
            fills[k].color = k == selected ? UIKit.Blue : Color.white;
            labels[k].text = (k == selected ? "> " : "") + (k == 0 ? "TRY AGAIN" : "MENU");
        }
    }
    void UpdatePanel()
    {
        if (panel == null || leaving) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool ready = Time.unscaledTime - openedAt > 0.6f;
        if (kb != null)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(0);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(1);
        }
        bool pick = ready && kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
        if (mouse != null)
        {
            Vector2 m = mouse.position.ReadValue();
            bool moved = (m - lastMouse).sqrMagnitude > 4f;
            lastMouse = m;
            for (int i = 0; i < 2; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i], m, null)) continue;
                if (moved) Select(i);
                if (ready && mouse.leftButton.wasPressedThisFrame) { Select(i); pick = true; }
            }
        }
        if (!pick) return;
        leaving = true;
        AudioManager.PlaySelect();
        Time.timeScale = 1f;
        if (selected == 0) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        else SceneFlow.LoadMainMenu();
    }
    void OnDestroy()
    {
        if (panel != null) Time.timeScale = 1f;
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
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[w * h];
        Color top = new Color(0.02f, 0.3f, 0.65f, 0f), mid = new Color(0.02f, 0.2f, 0.5f, 0.35f), deep = new Color(0.01f, 0.06f, 0.22f, 0.8f);
        for (int y = 0; y < h; y++)
        {
            float k = 1f - y / (float)(h - 1);                 // 0 at the top (sprite top = y max)
            k = Mathf.Floor(k * 10f) / 10f;                    // banded, like pixel art
            Color c = k < 0.4f ? Color.Lerp(top, mid, k / 0.4f) : Color.Lerp(mid, deep, (k - 0.4f) / 0.6f);
            for (int x = 0; x < w; x++) px[y * w + x] = c;
        }
        t.SetPixels32(px);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }
}
