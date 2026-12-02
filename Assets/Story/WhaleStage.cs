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
    bool awake, zoomed, spiritFree, spiritSnap = true, spiritAway;
    float whaleLift, driftBoost;
    Vector3 whaleHome;
    DialogueUI dialogue;
    Image black;
    float shake, shakeLeft;
    readonly Dictionary<string, string> names = new Dictionary<string, string>();

    struct Bubble { public Transform t; public float speed, rise, phase; }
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
        names["MC"] = "YOU";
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

        AudioManager.PlayAmbience();
        // Replaying this stage doesn't stack the karma earned here last time.
        Karma.Forget(KarmaReason);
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

        Sprite dot = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
        for (int i = 0; i < 70; i++)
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
            bubbles.Add(new Bubble { t = b.transform, speed = Random.Range(0.3f, front ? 1.4f : 0.7f), rise = Random.Range(0.02f, 0.2f), phase = Random.value * 6.28f });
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
        d.godRays = true; d.raysFan = false; d.raysIntensity = 0.07f; d.raysDepthFade = 0f;
        d.caustics = true; d.causticsIntensity = 0.07f;
        g.SetActive(true);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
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
            whale.position = new Vector3(-halfW - 0.35f + WhaleHandoff.PoseOffX, halfH - 0.25f + WhaleHandoff.PoseOffY + Mathf.Sin(t * 0.55f) * 0.08f + whaleLift, 0f);   // same place as the ending left it
            whale.rotation = Quaternion.identity;
            if (spirit != null && !spiritFree)
            {   // the spirit stays on top of the whale's back, talk or no talk
                // It rides on the whale's back (through the shaking and the first words); when Tubby introduces himself it floats off to
                // a fixed place on the screen ahead of the whale's nose (80% across, 26% down).
                Vector3 on = whale.TransformPoint(new Vector3(2.45f, -0.05f, 0f)) + new Vector3(0.1f, 0.75f, 0f);
                on.y = Mathf.Min(on.y, halfH - 0.9f);
                if (spiritAway) on = new Vector3((0.8f - 0.5f) * 2f * halfW, (0.5f - 0.263f) * 2f * halfH, 0f);
                spirit.transform.position = spiritSnap ? on : Vector3.Lerp(spirit.transform.position, on, 1f - Mathf.Exp(-(spiritAway ? 2.2f : 6f) * dt));
                spiritSnap = false;
            }
        }
        for (int i = 0; i < bubbles.Count; i++)
        {
            Bubble b = bubbles[i];
            Vector3 p = b.t.position;
            p.x -= b.speed * dt;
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
    }

    // How far through the conversation, 0 to 1 (for the journey card).
    public float StoryProgress { get; private set; }

    // ------------------------------------------------------------------ the conversation
    IEnumerator Run()
    {
        bool seamless = WhaleHandoff.Active;                 // came straight from the bird's ending: the picture is already here
        WhaleHandoff.Active = false;
        CanisterGoal.Hidden = true;                          // no quest marker anywhere in this scene
        BuildSpirit();
        if (!seamless)
        {
            WhaleCry.Play("whale_low", 0.95f, 0f);               // the whale is heard first, in the dark
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Fade(1f, 0f, 2.2f);
        }
        else black.color = new Color(0f, 0f, 0f, 0f);       // (the held picture of the bird's last frame is melting away over this scene)
        CanisterGoal.Hidden = true;                          // no quest marker while they talk
        yield return Hush(0.6f);
        yield return SpiritSpeech.Speak(this, cam, spirit);
        yield return StoryCard.Show(this, "whale.talk", "THE WHALE",
            "Someone very large wants a word.\n\nSPACE, ENTER or a click finishes a line, then goes on.\n" +
            "When answers appear, choose with W / S or the mouse,\nthen SPACE or a click.\n\n" +
            "Some answers are kinder than others.\nThe ocean remembers what you say.");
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
                    if (!zoomed && step.text != null && step.text.Contains("Tubby")) { zoomed = true; spiritAway = true; StartCoroutine(ZoomOut()); }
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
                    Command(step.speaker, step.text);
                    break;
            }
        }
        yield return Ending();
    }

    string NameFor(string speaker)
    {
        if (speaker == "Narrator") return null;
        return names.TryGetValue(speaker, out string shown) ? shown : speaker;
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
                if (!float.TryParse(argument, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds)) seconds = 1f;
                shake = shakeLeft = seconds;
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

    // @music whale | ending | good | bad | ambience. "ending" picks the track for the way the story is
    // heading, by the same rule as the ending itself: enough karma so far, or not.
    void Music(string which)
    {
        if (which == "ambience") { AudioManager.FadeToAmbience(1f, 1.5f); return; }
        if (which == "ending") which = Karma.Value >= StoryEndings.goodEndingKarma ? "good" : "bad";
        string track = which == "whale" ? "whale_theme" : which == "good" ? "whale_ending_good" : which == "bad" ? "whale_ending_bad" : which;
        AudioClip clip = AudioManager.Track(track);
        if (clip != null) AudioManager.EnsureMusic(clip, which == "whale" ? 0.35f : 0.7f, 0.2f);     // in at once
        else Debug.LogWarning("Dialogue: no music '" + which + "' in Resources/Music.");
    }

    // The conversation is over: on to Oceanus (the endings play there).
    IEnumerator Ending()
    {
        dialogue.Hide();
        PauseMenu.Block(true);
        Progress.Complete(SceneFlow.Whale);
        StoryProgress = 1f;                                  // it has carried you as far as it goes
        AudioManager.FadeOutMusic(2.8f, false);
        if (spirit != null && SceneFlow.CanLoad(SceneFlow.Oceanus))
        {
            // The spirit flows out of the whale and starts down (it will take the turtle's shape on the way): the whale lifts
            // away, the specks stream up, and the water turns to the dive's blue so the next scene starts on the same picture.
            spiritFree = true;
            SpriteRenderer sheet = new GameObject("Dive Water").AddComponent<SpriteRenderer>();
            sheet.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            sheet.sortingLayerName = "Default"; sheet.sortingOrder = 35;
            sheet.transform.localScale = new Vector3(cam.orthographicSize * cam.aspect * 2.6f, cam.orthographicSize * 2.6f, 1f);
            Color dive = new Color(0.08f, 0.34f, 0.62f, 1f);                 // OceanusDescent.surfaceWater
            sheet.color = new Color(dive.r, dive.g, dive.b, 0f);
            Vector3 from = spirit.transform.position;
            Vector3 to = new Vector3(0f, cam.orthographicSize * ((OceanusStage.ViewSize - 1.4f) / OceanusStage.ViewSize), 0f);   // where the turtle starts
            const float Len = 4f;
            for (float t = 0f; t < Len; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / Len);
                spirit.transform.position = Vector3.Lerp(from, to, u) + new Vector3(Mathf.Sin(u * Mathf.PI * 2f) * 1.1f * (1f - u), 0.8f * Mathf.Sin(u * Mathf.PI), 0f);
                whaleLift = u * u * 12f;
                driftBoost = u * 2.2f;
                sheet.color = new Color(dive.r, dive.g, dive.b, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.95f, u)));
                yield return null;
            }
            SpiritHandoff.Active = true;
        }
        else yield return Fade(0f, 1f, 1.8f);
        PauseMenu.Block(false);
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
