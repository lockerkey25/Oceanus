using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// After the bird dies: the whale. The scene "Whale" is nearly empty (camera + light); this builds it
// when it loads. A huge bowhead fills the screen and talks to the player through the dialogue box
// (Resources/Dialogue/whale.txt). Choices marked ++ add karma. Afterwards the Oceanus phase loads,
// where the total karma picks one of the two endings (StoryEndings).
// Sound: the voices (DialogueVoice), the calls (@sound whale_high / whale_low, WhaleCry) and the music
// (@music whale, @music ending) are all cued from the dialogue file.
public class WhaleStage : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("How much of the screen the whale fills, at most (width, height).")]
    public Vector2 whaleFill = new Vector2(0.84f, 0.92f);
    public Color waterTop = WhaleHandoff.Top;          // the old scene's water, a good deal darker: this talk is held in the deep
    public Color waterBottom = WhaleHandoff.Bottom;

    const string KarmaReason = "Dialogue";

    Camera cam;
    Transform whale, water;
    Spirit spirit;
    Light2D globalLight;
    float zoom = 1.16f;          // starts close and pulls back when Tubby introduces himself
    bool awake, zoomed, spiritFree, spiritSnap = true;
    Material shafts;
    DepthFX water3d;             // for its caustics, which stream back with the rest
    float swim, shift;           // the sense of way: eases in as the scene opens; how far the light has slid past
    float whaleLift, driftBoost;
    Vector3 whaleHome;
    DialogueUI dialogue;
    Image black;
    float shake, shakeLeft;
    int green, red;                          // answers of each kind so far: they pick Tubby's goodbye (@ifgreen)
    bool dropped, swamDown;                  // the spirit has been let down into the water (@drop); it swam there
    Transform blur;                          // "my vision was blurring": a full-screen quad over the sea and the whale
    Material blurMat;
    float blurAmount, blurTarget;
    readonly Dictionary<string, string> names = new Dictionary<string, string>();

    struct Bubble { public Transform t; public float speed, rise, phase, size; }
    readonly List<Bubble> bubbles = new List<Bubble>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Whale) return;
        new GameObject("Whale Stage").AddComponent<WhaleStage>();
    }

    void Awake()
    {
        Time.timeScale = 1f;
        cam = Camera.main != null ? Camera.main : new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = waterBottom;
        cam.transform.position = new Vector3(0f, 0f, -10f);

        BuildWater();
        BuildWhale();
        BuildEffects();
        dialogue = DialogueUI.Create(transform);
        new GameObject("Pause Menu").AddComponent<PauseMenu>();

        Canvas fade = UIKit.NewCanvas("Whale Fade", 550, transform);
        black = UIKit.Image("Black", fade.transform, Color.black);
        UIKit.Stretch(black.rectTransform);

        Music("whale");           // the bird ending's music plays straight on into the talk (the ambience used to cut in)
        // A new play of this stage: its karma counts only if it is survived, and then replaces the last time's.
        Karma.BeginAttempt(SceneFlow.Whale);
        if (BubbleWipe.Exists) StartCoroutine(BubbleWipe.Get().Reveal(0.9f));
        StartCoroutine(Run());
    }

    // ------------------------------------------------------------------ scene
    void BuildWater()
    {
        const int h = 64;
        Texture2D t = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(waterBottom, waterTop, y / (float)(h - 1));
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        SpriteRenderer r = new GameObject("Water").AddComponent<SpriteRenderer>();
        r.sprite = Sprite.Create(t, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 1f);
        r.sortingLayerName = "bg";
        r.sortingOrder = -50;
        water = r.transform;

        Sprite dot = Spirit.DotSprite();
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        for (int i = 0; i < 96; i++)
        {
            SpriteRenderer b = new GameObject("Drift").AddComponent<SpriteRenderer>();
            b.sprite = dot;
            bool front = i % 4 == 0;
            b.sortingLayerName = front ? "Default" : "bg";
            b.sortingOrder = front ? 20 : -40;
            b.color = new Color(0.8f, 0.92f, 1f, Random.Range(0.12f, front ? 0.45f : 0.28f));
            float size = Random.value < 0.85f ? 0.05f : 0.1f;
            b.transform.localScale = new Vector3(size, size, 1f);
            b.transform.position = new Vector3(Random.Range(-halfW, halfW), Random.Range(-halfH, halfH), 0f);
            // near ones (in front of the whale) go by much faster than far ones: that is what says it is under way
            bubbles.Add(new Bubble { t = b.transform, speed = front ? Random.Range(1.1f, 1.9f) : Random.Range(0.25f, 0.65f), rise = Random.Range(0.01f, 0.08f), phase = Random.value * 6.28f, size = size });
        }
    }

    void BuildWhale()
    {
        Texture2D art = Resources.Load<Texture2D>("Whale/whale");
        if (art == null) { Debug.LogError("WhaleStage: Resources/Whale/whale.png is missing."); return; }
        art.filterMode = FilterMode.Point;
        SpriteRenderer r = LitSprites.Unlit(new GameObject("Whale").AddComponent<SpriteRenderer>());
        r.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);   // pivot: top left
        r.sortingLayerName = "Default";
        r.sortingOrder = 5;
        whale = r.transform;
    }

    void BuildEffects()
    {
        if (!VisualSettings.DepthFXOn) return;
        GameObject g = new GameObject("Depth FX (whale)");
        g.SetActive(false);
        DepthFX d = g.AddComponent<DepthFX>();
        d.raysShader = Shader.Find("Oceanus/DepthFX/GodRays");
        d.causticsShader = Shader.Find("Oceanus/DepthFX/Caustics");
        d.surfacePlane = false; d.parallaxRidges = false; d.foregroundKelp = false; d.marineSnow = false; d.layeredTerrain = false;
        d.diverLight = false; d.raysLightFish = false; d.spotLight = false; d.rayShadows = false; d.depthTint = false;
        d.surfaceY = 7f; d.floorY = -12f;
        d.godRays = false;                                              // the streaked shafts below stand in for them
        d.caustics = true; d.causticsIntensity = 0.07f;
        g.SetActive(true);
        water3d = d;
        // the finale's streaks of light, behind the whale (brighter water than hers, so a little stronger)
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        shafts = OceanusFinale.LightShafts(transform, "bg", -45, new Vector2(halfW * 2.4f, halfH * 2.4f), 0.045f, halfH, 0.09f);
        if (shafts != null) shafts.SetFloat("_Vary", 1f);
    }

    // @blur 1 / @blur 0: sight swims out of focus, and back, over a couple of seconds. The spirit stays sharp.
    void Blur(float target)
    {
        blurTarget = Mathf.Clamp01(target);
        if (blur != null || blurTarget <= 0f) return;
        Shader shader = Resources.Load<Shader>("Shaders/ScreenBlur");
        if (shader == null || !shader.isSupported) return;
        blurMat = new Material(shader);
        Mesh quad = new Mesh();
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
        quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        GameObject g = new GameObject("Blurred Sight", typeof(MeshFilter), typeof(MeshRenderer));
        g.GetComponent<MeshFilter>().sharedMesh = quad;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = blurMat;
        r.sortingLayerName = "overlay";
        r.sortingOrder = 60;                 // under the spirit
        blur = g.transform;
        blur.SetParent(cam.transform, false);
        blur.localPosition = new Vector3(0f, 0f, 10f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        if (blur != null)
        {
            blurAmount = Mathf.MoveTowards(blurAmount, blurTarget, dt / 2.2f);
            float breathe = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.6f);          // it swims in and out a little
            blurMat.SetFloat("_Amount", blurAmount * breathe);
            blur.localScale = new Vector3(halfW * 2f + 1f, halfH * 2f + 1f, 1f);
            blur.gameObject.SetActive(blurAmount > 0.001f);
        }
        if (water != null)
        {
            Vector2 size = water.GetComponent<SpriteRenderer>().sprite.bounds.size;
            water.localScale = new Vector3((halfW * 2f + 1f) / size.x, (halfH * 2f + 1f) / size.y, 1f);
        }
        if (whale != null)
        {
            // Anchored past the left edge (the body runs off screen), drifting slowly as it swims.
            Vector2 size = whale.GetComponent<SpriteRenderer>().sprite.bounds.size;
            float s = Mathf.Min(halfW * 2f * whaleFill.x / size.x, halfH * 2f * whaleFill.y / size.y) * zoom;
            whale.localScale = new Vector3(s, s, 1f);
            float t = Time.time;
            Vector3 place = new Vector3(-halfW - 0.35f + WhaleHandoff.PoseOffX, halfH - 0.25f + WhaleHandoff.PoseOffY + Mathf.Sin(t * 0.55f) * 0.08f + whaleLift, 0f);   // same place as the ending left it
            // It is swimming: a slow heave and a slight pitch about its middle with each stroke of the tail.
            swim = Mathf.MoveTowards(swim, 1f, Mathf.Min(dt, 0.05f) / 3f);
            Quaternion pitch = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.15f) * 0.45f * swim);
            Vector3 middle = new Vector3(-1.5f, -1f + whaleLift, 0f);
            whale.position = middle + pitch * (place - middle) + Vector3.up * (Mathf.Sin(t * 1.15f + 1.3f) * 0.07f * swim);
            whale.rotation = pitch;
            if (spirit != null && !spiritFree && spiritSnap)
            {   // the spirit takes its place over the whale's back, where the ending left it, and stays there
                spirit.transform.position = WhaleHandoff.SpiritRest(whale.TransformPoint(new Vector3(2.45f, -0.05f, 0f)), halfH);
                spiritSnap = false;
            }
        }
        // The sea streams back past: faster as the scene gets under way, and in a surge whenever the "ground" shakes.
        float surge = shakeLeft > 0f ? 1f + 1.6f * Mathf.Clamp01(shakeLeft / Mathf.Max(0.1f, shake)) : 1f;
        float way = Mathf.Lerp(1f, 2.6f, swim) * surge;
        shift += 0.5f * swim * surge * dt;
        if (shafts != null) shafts.SetFloat("_Shift", shift * 1.4f);
        if (water3d != null) water3d.causticsDrift = new Vector2(shift * 1.7f, 0f);
        for (int i = 0; i < bubbles.Count; i++)
        {
            Bubble b = bubbles[i];
            Vector3 p = b.t.position;
            p.x -= b.speed * way * dt;
            b.t.localScale = new Vector3(b.size * (1f + b.speed * way * 0.4f), b.size, 1f);      // drawn out by their pace
            p.y += (b.rise + driftBoost * b.speed + Mathf.Sin(Time.time * 1.3f + b.phase) * 0.08f) * dt;
            if (p.x < -halfW - 0.2f || p.y > halfH + 0.2f) p = new Vector3(halfW + 0.2f, Random.Range(-halfH, halfH), 0f);
            b.t.position = p;
        }
        // Screen shake: the whale is the ground.
        Vector2 jolt = Vector2.zero;
        if (shakeLeft > 0f)
        {
            shakeLeft -= dt;
            jolt = Random.insideUnitCircle * 0.16f * Mathf.Clamp01(shakeLeft / Mathf.Max(0.1f, shake));
        }
        if (dt > 0f) cam.transform.position = new Vector3(jolt.x, jolt.y, -10f);
    }

    IEnumerator Hush(float seconds) { yield return new WaitForSeconds(seconds); }

    IEnumerator ZoomOut()
    {
        float from = zoom;
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            zoom = Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, t / 2.2f));
            yield return null;
        }
        zoom = 1f;
    }

    // The main character's spirit, ahead of the whale's nose, where the bird's ending left it; it lights the whale.
    void BuildSpirit()
    {
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.lightType == Light2D.LightType.Global) { globalLight = l; break; }
        if (globalLight == null)
        {   // The scene has no light of its own; the spirit's light would make everything else black without one.
            globalLight = new GameObject("Global Light 2D").AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = Color.white;
            globalLight.intensity = 1f;
        }
        spirit = Spirit.Create(new Vector3(0f, halfH - 1f, 0f), "overlay", 100, true);
        spirit.glow = 1.5f;                                  // as the bird's ending left it
        spirit.size = Spirit.OnWhale;
    }

    // How far through the conversation, 0 to 1 (for the journey card).
    public float StoryProgress { get; private set; }

    // ------------------------------------------------------------------ the conversation
    CutsceneRun cutscene;

    IEnumerator Run()
    {
        bool fromBird = WhaleHandoff.Active;                 // came straight from the bird's ending, which has faded to black
        bool skipped = WhaleHandoff.Skipped;                 // the way here was skipped: on to the words
        WhaleHandoff.Active = WhaleHandoff.Skipped = false;
        CanisterGoal.Hidden = true;                          // no quest marker anywhere in this scene
        BuildSpirit();
        Music("whale");                                      // the relaxing music for the whole stage, from the first moment (no change if the bird's ending already brought it)
        cutscene = Cutscenes.Begin("whale.talk", transform);       // SKIP once seen: the lines flick past, the choices still wait
        if (!fromBird)
        {
            WhaleCry.Play("whale_low", 0.95f, 0f);               // the whale is heard first, in the dark
            yield return new WaitForSecondsRealtime(1.6f);
        }
        else if (!skipped) yield return new WaitForSecondsRealtime(0.4f);   // (the whale was just heard, on the way out of the bird's ending)
        yield return Fade(1f, 0f, skipped ? 0.4f : 2.2f);
        CanisterGoal.Hidden = true;                          // no quest marker while they talk
        if (!skipped)
        {
            yield return Hush(0.6f);
            yield return SpiritSpeech.Speak(this, cam, spirit);
        }
        Catalog.Discover("whale", null, true);               // quietly: the Whales page
        DialogueScript script = DialogueScript.Load("whale");
        if (script == null) yield break;
        int at = 0, guard = 0;
        while (at < script.steps.Count && guard++ < 2000)
        {
            StoryProgress = Mathf.Max(StoryProgress, at / (float)script.steps.Count);
            DialogueScript.Step step = script.steps[at++];
            switch (step.kind)
            {
                case DialogueScript.Kind.Line:
                    if (!awake && step.speaker != null && step.speaker.ToLowerInvariant() == "mc" && spirit != null) { awake = true; spirit.Awaken(); }
                    if (!zoomed && step.text != null && step.text.Contains("Tubby")) { zoomed = true; StartCoroutine(ZoomOut()); }
                    yield return dialogue.Say(NameFor(step.speaker), step.text, step.speaker);
                    break;
                case DialogueScript.Kind.Jump:
                    at = script.IndexOf(step.text);
                    break;
                case DialogueScript.Kind.Choices:
                    var labels = new List<string>();
                    foreach (DialogueScript.Option o in step.options) labels.Add(o.text);
                    int pick = 0;
                    yield return dialogue.Choose(labels, i => pick = i);
                    DialogueScript.Option chosen = step.options[pick];
                    if (chosen.mood > 0) green++;
                    else if (chosen.mood < 0) red++;
                    if (chosen.karma)
                    {
                        Karma.Add(1, KarmaReason);
                        dialogue.Popup("+1 " + StoryEndings.karmaName);
                        AudioManager.Sfx("achievement", 0.45f, 0f);
                    }
                    if (!string.IsNullOrEmpty(chosen.target)) at = script.IndexOf(chosen.target);
                    break;
                default:
                    if (step.speaker == "ending") { at = script.steps.Count; break; }
                    if (step.speaker == "wait") { dialogue.Hide(); yield return new WaitForSeconds(Number(step.text, 1f)); break; }
                    if (step.speaker == "ifgreen") { if (green > red) at = script.IndexOf(step.text.Trim()); break; }
                    if (step.speaker == "drop") { yield return Drop(); break; }
                    if (step.speaker == "achievement") { Catalog.Discover(step.text.Trim()); break; }      // the catalog page + its achievement toast
                    Command(step.speaker, step.text);
                    break;
            }
        }
        yield return Ending();
    }

    string NameFor(string speaker)
    {
        if (speaker == "Narrator") return null;
        if (names.TryGetValue(speaker, out string shown)) return shown;
        return speaker == "MC" ? PlayerName.Plate : speaker;
    }

    void Command(string name, string argument)
    {
        switch (name)
        {
            case "name":
                string[] pair = argument.Split('=');
                if (pair.Length == 2) names[pair[0].Trim()] = pair[1].Trim();
                break;
            case "shake":
                shake = shakeLeft = Number(argument, 1f);
                break;
            case "blur":
                Blur(Number(argument, 1f));
                break;
            case "sound":
                // Calls go through the whale's single voice, so they never pile up.
                if (argument.StartsWith("whale_") && argument != "whale_rumble") WhaleCry.Play(argument, 0.9f);
                else AudioManager.Sfx(argument, 0.9f, 0.02f);
                break;
            case "music":
                Music(argument.Trim().ToLowerInvariant());
                break;
            default:
                Debug.LogWarning("Dialogue: unknown command @" + name);
                break;
        }
    }

    static float Number(string text, float otherwise) =>
        float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) ? n : otherwise;

    // @music whale | ending | good | bad | ambience. "whale" is the journey's quiet track, carried on from the bird's
    // ending (whale_theme sounded like nothing but whale calls). "ending" picks the track for the way the story is
    // heading, by the same rule as the ending itself: enough karma so far, or not.
    void Music(string which)
    {
        if (which == "ambience") { AudioManager.FadeToAmbience(1f, 1.5f); return; }
        if (which == "ending") which = Karma.Value >= StoryEndings.goodEndingKarma ? "good" : "bad";
        string track = which == "whale" ? "whale_journey" : which == "good" ? "whale_ending_good" : which == "bad" ? "whale_ending_bad" : which;
        AudioClip clip = AudioManager.Track(track);
        if (clip != null) AudioManager.EnsureMusic(clip, which == "whale" ? 0.35f : 0.7f, which == "whale" ? 1.5f : 0.2f);     // (nothing happens if it is already playing)
        else Debug.LogWarning("Dialogue: no music '" + which + "' in Resources/Music.");
    }

    // The talk is over and Tubby lets the spirit down into the water (@drop). Lines after it in the file are
    // said once it is there.
    IEnumerator Drop()
    {
        if (dropped) yield break;
        dropped = true;
        blurTarget = 0f;
        dialogue.Hide();
        PauseMenu.Block(true);
        Karma.Commit(SceneFlow.Whale);                        // the talk was lived through: its karma is kept
        Progress.Complete(SceneFlow.Whale);
        StoryProgress = 1f;                                  // it has carried you as far as it goes
        // (the music plays on through the lines said down there; Ending() takes it out as the stage ends)
        if (spirit != null && SceneFlow.CanLoad(SceneFlow.Oceanus))
        {
            // The spirit swims out round the whale's nose to the right, down, and back to the middle of the screen, where
            // the dive begins. As it goes the whale lifts away, the specks stream up, and the water turns to the dive's
            // blue, so the next scene starts on the same picture.
            spiritFree = true;
            SpriteRenderer sheet = new GameObject("Dive Water").AddComponent<SpriteRenderer>();
            sheet.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            sheet.sortingLayerName = "Default"; sheet.sortingOrder = 35;
            sheet.transform.localScale = new Vector3(cam.orthographicSize * cam.aspect * 2.6f, cam.orthographicSize * 2.6f, 1f);
            Color dive = new Color(0.08f, 0.34f, 0.62f, 1f);                 // OceanusDescent.surfaceWater
            sheet.color = new Color(dive.r, dive.g, dive.b, 0f);
            if (shafts != null)                                              // the streaks of light stay, over the new water
                foreach (MeshRenderer m in GetComponentsInChildren<MeshRenderer>())
                    if (m.sharedMaterial == shafts) { m.sortingLayerName = "Default"; m.sortingOrder = 36; }
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector3 nose = whale.TransformPoint(new Vector3(4.12f, -0.94f, 0f));
            Vector3 p0 = spirit.transform.position;
            Vector3 p1 = new Vector3(Mathf.Min(nose.x + 1.4f, halfW - 1f), p0.y - 0.2f, 0f);
            Vector3 p2 = new Vector3(Mathf.Min(nose.x + 2.5f, halfW - 0.6f), nose.y - 0.4f, 0f);
            Vector3 p3 = new Vector3(Mathf.Min(nose.x + 1.1f, halfW - 1.4f), -1.2f, 0f);      // under the nose, then home
            Vector3 q1 = p3 + (p3 - p2), q2 = new Vector3(1.9f, -0.3f, 0f), middle = Vector3.zero;
            Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
            {
                float v = 1f - u;
                return v * v * v * a + 3f * v * v * u * b + 3f * v * u * u * c + u * u * u * d;
            }
            const float Len = 5.6f;
            for (float t = 0f; t < Len; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / (Len * 0.94f)) * 2f;          // two curves, one after the other
                spirit.transform.position = u < 1f ? Curve(p0, p1, p2, p3, u) : Curve(p3, q1, q2, middle, u - 1f);
                float away = Mathf.InverseLerp(0.5f, 1f, t / Len);
                whaleLift = away * away * 12f;
                driftBoost = away * 2.2f;
                sheet.color = new Color(dive.r, dive.g, dive.b, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.97f, t / Len)));
                yield return null;
            }
            spirit.transform.position = middle;
            SpiritHandoff.At = Vector2.zero;
            SpiritHandoff.Active = true;
            swamDown = true;
        }
    }

    // On to Oceanus (the endings play there).
    IEnumerator Ending()
    {
        yield return Drop();                 // (unless the file already did it)
        dialogue.Hide();
        if (!swamDown) yield return Fade(0f, 1f, 1.8f);
        if (cutscene != null) cutscene.End();
        PauseMenu.Block(false);
        if (SceneFlow.CanLoad(SceneFlow.Oceanus)) AudioManager.FadeOutMusic(1.5f, false);      // out as the stage ends (the dive brings its own)
        if (SceneFlow.CanLoad(SceneFlow.Oceanus)) yield return SceneHold.Load(SceneFlow.Oceanus);   // the last picture is held over the load
        else yield return StoryEndings.Play(transform);
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
            black.raycastTarget = false;
            yield return null;
        }
        black.color = new Color(0f, 0f, 0f, to);
    }
}
