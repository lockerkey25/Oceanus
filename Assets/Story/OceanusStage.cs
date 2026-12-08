using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The Oceanus phase, after the whale. The scene "Oceanus" is nearly empty (camera + light); this
// builds it when it loads: the goddess fills the screen and emerges from the dark as light finds her.
//   - She is a Live2D-style puppet (OceanusRig): swaying hair, a moving head, breathing and depth
//     between the layers, with normal maps so the moving lights pick out hair and face.
//     (Live Rig off = the two drawn frames, oceanus_0 and _1, alternating.)
//   - Then the fight: phase 1, untangling her hair as a turtle (Boss/OceanusPhase1). There is no phase 2: after the
//     last ATONE trash a cutscene with a quick time event at the canister plays (Boss/OceanusFinale); the
//     ending chosen by karma (StoryEndings) follows.
//   - Endless (from the main menu): she appears and the fight alone goes on until the turtle dies.
public class OceanusStage : MonoBehaviour
{
    // How much bigger Oceanus is than everything else, compared with the original layout (1 = as first made).
    // The camera takes in this much more of the sea and she is drawn this much larger, so she still fills
    // the screen while the turtle, trash, snacks and creatures all look this much smaller. Her hair, lights
    // and the camera moves scale with it, and so do speeds, so everything crosses the screen in the same
    // time as before. The one number to tune.
    public const float WorldScale = 1.3f;

    // Half the height of the view in the fight. The picture and lights are sized by this, so the camera can
    // zoom in on her (the conversation) without them resizing to fit.
    public const float ViewSize = 5f * WorldScale;

    [Header("Fight")]
    [Tooltip("Off: no phase 1, just her appearance and then the ending.")]
    public bool fight = true;
    [Tooltip("The first time: swim down into the dark, meet her as she emerges, and talk (OceanusDescent). " +
             "Off, or on a retry: she simply fades in.")]
    public bool descent = true;
    [Header("Reveal")]
    [Tooltip("Seconds of complete darkness before she starts to appear.")]
    public float darkSeconds = 1.2f;
    public float fadeSeconds = 7f;
    [Tooltip("Animate her as a puppet from the drawing's layers. Off = swap the two drawn frames.")]
    public bool liveRig = true;
    [Tooltip("Without the rig: seconds each of the two animation frames shows.")]
    public float frameSeconds = 1f;
    [Tooltip("A little larger than the screen, so moving hair never shows an edge.")]
    public float overscan = 1.07f;
    [Header("Light (once fully revealed)")]
    [Range(0f, 1.5f)] public float ambient = 0.86f;      // softer shading (was 0.62)
    public Color ambientColor = new Color(0.92f, 0.92f, 1f);   // shade leans blue-purple
    [Tooltip("The main light drifting above her.")]
    [Range(0f, 3f)] public float keyLight = 0.55f;
    public Color keyColor = new Color(0.86f, 0.96f, 1f);
    [Tooltip("A cooler glow rising from below.")]
    [Range(0f, 3f)] public float underLight = 0.28f;
    public Color underColor = new Color(0.55f, 0.42f, 1f);

    Camera cam;
    SpriteRenderer goddess;
    readonly Sprite[] frames = new Sprite[2];
    Light2D global, key, under;
    OceanusRig rig;
    float reveal;                  // 0 = dark, 1 = fully lit
    float motesAlpha;
    float floorLight;              // the least general light (the dive needs to see the turtle)
    OceanusDescent dive;
    OceanusPhase1 phase;           // made before she appears, so the trash is already in her hair

    class Mote { public SpriteRenderer r; public float speed, phase, alpha; }
    readonly List<Mote> motes = new List<Mote>();

    static bool revealed;          // she has appeared once already: TRY AGAIN fades in quickly
    public static bool finaleRetry;   // the canister's quick time event was reached: TRY AGAIN goes straight back to it

    public static void DevForget() { revealed = false; finaleRetry = false; }   // the dev tools jumped here: as if new

    // The finale lights the turtle by itself (see OceanusFinale).
    public void SetLighting(float revealAmount, float floor) { reveal = revealAmount; floorLight = floor; }
    public float Ambient => ambient;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        revealed = false;
        finaleRetry = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Oceanus) { if (SceneFlow.IsMainMenu(scene.name)) { revealed = false; finaleRetry = false; } return; }
        new GameObject("Oceanus Stage").AddComponent<OceanusStage>();
    }

    void Awake()
    {
        Time.timeScale = 1f;
        cam = Camera.main != null ? Camera.main : new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = ViewSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.position = new Vector3(0f, 0f, -10f);

        for (int i = 0; i < frames.Length; i++) frames[i] = Resources.Load<Sprite>("Oceanus/oceanus_" + i);
        if (frames[0] == null) Debug.LogError("OceanusStage: Resources/Oceanus/oceanus_0.png is missing.");
        goddess = LitSprites.Apply(new GameObject("Oceanus").AddComponent<SpriteRenderer>());
        goddess.sprite = frames[0];
        goddess.color = Color.black;
        goddess.sortingOrder = 0;

        BuildLights();
        BuildMotes();
        new GameObject("Pause Menu").AddComponent<PauseMenu>();

        if (IsEndless || !(!revealed && fight && descent)) AudioManager.PlayAmbience();   // the dive brings its own music
        if (BubbleWipe.Exists) StartCoroutine(BubbleWipe.Get().Reveal(0.9f));
        StartCoroutine(Run());
    }

    // The puppet is built here, not in Awake: Unity only lets a sprite's mesh be changed from inside
    // the game loop, and Awake runs before it when this scene is the first one played.
    void Start()
    {
        if (!liveRig) return;
        rig = new GameObject("Oceanus Rig").AddComponent<OceanusRig>();
        if (rig.Build()) goddess.enabled = false;
        else { Destroy(rig.gameObject); rig = null; }       // shows the flat drawing instead
    }

    void BuildLights()
    {
        foreach (Light2D l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global) { global = l; break; }
        if (global == null)
        {
            global = new GameObject("Global Light 2D").AddComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
        }
        global.color = ambientColor;
        global.intensity = 0f;
        key = PointLight("Key Light", keyColor, 19f * WorldScale, 5f * WorldScale);
        under = PointLight("Under Light", underColor, 12f * WorldScale, 4f * WorldScale);
    }

    Light2D PointLight(string name, Color color, float radius, float height)
    {
        Light2D l = new GameObject(name).AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = 0f;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = WorldScale;
        l.falloffIntensity = 0.55f;
        int[] layers = new int[SortingLayer.layers.Length];
        for (int i = 0; i < layers.Length; i++) layers[i] = SortingLayer.layers[i].id;
        l.targetSortingLayers = layers;
        // Normal-mapped lighting isn't exposed to scripts, so set it directly (as DepthFX does).
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        typeof(Light2D).GetField("m_NormalMapQuality", hidden)?.SetValue(l, Light2D.NormalMapQuality.Accurate);
        typeof(Light2D).GetField("m_NormalMapDistance", hidden)?.SetValue(l, height);   // lower = light rakes across the forms
        return l;
    }

    void BuildMotes()
    {
        Sprite dot = Spirit.DotSprite();
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        for (int i = 0; i < 45; i++)
        {
            SpriteRenderer r = new GameObject("Mote").AddComponent<SpriteRenderer>();
            r.sprite = dot;
            // Depth: far specks drift between the hair layers, a few big faint ones pass in front.
            bool far = i % 3 == 0, near = i % 9 == 1;
            r.sortingOrder = far ? 5 : near ? 60 : 30;
            float size = near ? Random.Range(0.12f, 0.22f) : far ? 0.03f : 0.06f;
            r.transform.localScale = new Vector3(size, size, 1f);
            r.transform.position = new Vector3(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH), 0f);
            motes.Add(new Mote { r = r, speed = Random.Range(0.12f, 0.5f) * (near ? 1.8f : far ? 0.5f : 1f) * WorldScale,
                                 phase = Random.value * 6.28f, alpha = near ? Random.Range(0.08f, 0.2f) : Random.Range(0.15f, 0.55f) });
        }
    }

    void Update()
    {
        float t = Time.time;
        if (goddess != null && frames[1] != null)
            goddess.sprite = frames[(int)(t / Mathf.Max(0.1f, frameSeconds)) % 2];

        // The art covers the screen whatever its shape.
        float halfH = ViewSize, halfW = halfH * cam.aspect;
        if (goddess != null && goddess.sprite != null)
        {
            Vector2 size = goddess.sprite.bounds.size;
            float s = Mathf.Max(halfW * 2f / size.x, halfH * 2f / size.y);
            goddess.transform.localScale = new Vector3(s, s, 1f);
        }
        if (rig != null)
        {
            float s = Mathf.Max(halfW * 2f / (1280f / 72f), halfH * 2f / (720f / 72f)) * overscan;
            rig.transform.localScale = new Vector3(s, s, 1f);
        }

        // Out of the dark: the moving light finds her first, then the water around her brightens.
        float first = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(reveal / 0.7f));
        float rest = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((reveal - 0.3f) / 0.7f));
        if (goddess != null) goddess.color = Color.Lerp(Color.black, Color.white, first);
        if (rig != null) rig.SetReveal(first);
        if (global != null) global.intensity = Mathf.Max(ambient * rest, floorLight);
        // She watches the turtle (the fight does this itself).
        if (rig != null && dive != null && dive.Turtle != null && rig.isActiveAndEnabled)
            rig.lookAt = new Vector2(dive.Turtle.Position.x / halfW, dive.Turtle.Position.y / halfH);
        if (key != null)
        {
            // Starts high above and comes down, then drifts slowly from side to side.
            key.intensity = keyLight * first * (0.95f + 0.05f * Mathf.Sin(t * 1.7f));
            key.transform.position = new Vector3(Mathf.Sin(t * 0.27f) * halfW * 0.7f, Mathf.Lerp(halfH + 5f * WorldScale, halfH * 0.55f, first), 0f);
        }
        if (under != null)
        {
            under.intensity = underLight * rest * (0.85f + 0.15f * Mathf.Sin(t * 0.9f));
            under.transform.position = new Vector3(Mathf.Sin(t * 0.19f + 2f) * halfW * 0.4f, -halfH * 0.85f, 0f);
        }
        motesAlpha = rest;
        foreach (Mote m in motes)
        {
            Vector3 p = m.r.transform.position;
            p.y += m.speed * Time.deltaTime;
            p.x += Mathf.Sin(t * 0.8f + m.phase) * 0.12f * WorldScale * Time.deltaTime;
            if (p.y > halfH + 0.2f) p = new Vector3(Random.Range(-halfW, halfW), -halfH - 0.2f, 0f);
            m.r.transform.position = p;
            m.r.color = new Color(0.82f, 0.94f, 1f, m.alpha * motesAlpha);
        }
    }

    static bool IsEndless => SceneFlow.Endless && SceneFlow.EndlessRegion == SceneFlow.Oceanus;

    OceanusPhase1 Knotted()
    {
        phase = new GameObject("Phase 1").AddComponent<OceanusPhase1>();
        phase.endless = IsEndless;
        phase.Prepare(rig);
        return phase;
    }

    IEnumerator Fight(TurtleController swimmer)
    {
        if (dive != null)
        {
            // The turtle goes on into the fight; the rest of the dive is cleared away.
            if (swimmer != null) swimmer.transform.SetParent(phase.transform, true);
            Destroy(dive.gameObject);
            dive = null;
        }
        Catalog.Discover("mcturtle", null, true);            // fallback (quiet): the achievement itself pops at the end of the whale talk
        yield return phase.Run(rig, swimmer);
        rig.lookAt = null;
        yield return Finale(swimmer != null ? swimmer : phase.Turtle, false);
    }

    // Called by the finale once the screen is black: she and the fight are put away (the turtle goes on).
    public void ClearFight(TurtleController keep)
    {
        if (goddess != null) goddess.enabled = false;
        if (rig != null) rig.gameObject.SetActive(false);
        if (phase != null)
        {
            if (keep != null) keep.transform.SetParent(transform, true);
            Destroy(phase.gameObject);
            phase = null;
        }
    }

    // The culmination (see OceanusFinale), then the ending.
    IEnumerator Finale(TurtleController turtle, bool retry)
    {
        yield return OceanusFinale.Play(this, turtle, retry);
        finaleRetry = false;
        yield return StoryEndings.Play(transform);
    }

    // Down to her, then she emerges out of the dark and they speak; then the fight.
    IEnumerator Arrive()
    {
        floorLight = ambient;
        rig.dim = dive != null ? dive.deepWater : Color.black;
        rig.gameObject.SetActive(false);                          // not there yet
        dive.Build();
        Catalog.Discover("deepsea", null, true);             // quietly: the Deep-Sea Pollution page
        yield return dive.Dive();

        rig.gameObject.SetActive(true);
        rig.SetReveal(0f);
        Knotted();
        AudioClip rumble = Resources.Load<AudioClip>("Ambient/deep_rumble");
        if (rumble != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(rumble, 0.9f);
        for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
        {
            reveal = t / fadeSeconds;
            dive.Lift(reveal);
            yield return null;
        }
        reveal = 1f;
        dive.Lift(1f);
        yield return new WaitForSeconds(0.5f);
        yield return dive.Title("OCEANUS");                  // the centred name card, like a new region's
        yield return new WaitForSeconds(0.3f);
        yield return dive.Talk(rig);
        yield return dive.MoveOff(OceanusPhase1.StartSpot);
        if (dive.cutscene != null) dive.cutscene.End();
        CanisterGoal.Hidden = false;
    }

    IEnumerator Run()
    {
        float dark = revealed ? 0.2f : darkSeconds, fade = revealed ? 1.5f : fadeSeconds;
        bool first = !revealed;
        revealed = true;
        yield return null;                                         // the puppet is built in Start
        if (IsEndless && rig != null)                              // no dive, talk or finale: she appears and it begins
        {
            Knotted();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { reveal = t / 1.5f; yield return null; }
            reveal = 1f;
            yield return phase.Run(rig);                           // lasts until the turtle dies
            yield break;
        }
        if (finaleRetry || SceneFlow.TakeDevFinale())              // TRY AGAIN at the canister, or the dev menu: straight to the finale
        {
            revealed = true;
            yield return Finale(null, finaleRetry);
            yield break;
        }
        if (fight && rig != null && SceneFlow.TakeDevLastKnot())   // dev menu: only the last ATONE is left
        {
            Knotted().lastPieceOnly = true;
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { reveal = t / 1.5f; yield return null; }
            reveal = 1f;
            yield return Fight(null);
            yield break;
        }
        if (first && fight && descent && rig != null)
        {
            Karma.BeginAttempt(SceneFlow.Oceanus);                  // the words with her count only if she is survived
            dive = new GameObject("Descent").AddComponent<OceanusDescent>();
            yield return Arrive();
            yield return Fight(dive.Turtle);
            yield break;
        }
        if (fight && rig != null) Knotted();
        yield return new WaitForSeconds(dark);
        AudioClip rumble = Resources.Load<AudioClip>("Ambient/deep_rumble");
        if (rumble != null && AudioManager.Instance != null) AudioManager.Instance.PlaySfx(rumble, 0.9f);
        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            reveal = t / fade;
            yield return null;
        }
        reveal = 1f;
        yield return new WaitForSeconds(0.8f);

        // Phase 1: untangle her hair (needs the puppet, whose hair the knots ride on).
        if (rig != null && fight)
        {
            yield return Fight(null);
            yield break;
        }
        yield return new WaitForSeconds(1.2f);

        // Waits for the player, with a small pixel arrow in the corner.
        Canvas hint = UIKit.NewCanvas("Continue", 300, transform);
        RawImage arrow = UIKit.Rect("Arrow", hint.transform).gameObject.AddComponent<RawImage>();
        Texture2D art = Resources.Load<Texture2D>("Dialogue/arrow");
        if (art != null) { art.filterMode = FilterMode.Point; arrow.texture = art; }
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(1f, 0f);
        arrow.rectTransform.sizeDelta = new Vector2(45f, 35f);
        float shown = Time.unscaledTime;
        while (true)
        {
            arrow.rectTransform.anchoredPosition = new Vector2(-70f, 60f + Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f)) * 5f);
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool pressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                           (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (pressed && Time.timeScale > 0f && Time.unscaledTime - shown > 0.3f) break;
            yield return null;
        }
        Destroy(hint.gameObject);
        yield return StoryEndings.Play(transform);
    }
}
