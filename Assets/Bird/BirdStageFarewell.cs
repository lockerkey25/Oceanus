using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The end of the bird's part, all in the bird stage's own scene (no scene change until the very end):
//   1. The bird is gone. The camera looks down, the main character's spirit leaves the body and sinks a little,
//      and a whale rises from below, nose up (WhaleRises).
//   2. The whale levels out under the spirit and swims on over the oiled sea: the sea and sky slide by, the distance
//      to the canister counts down. The bird stays where it fell: only the spirit goes with the whale.
//   3. Days pass: slow clock swipes, each followed by a different scene (golden evening, night).
//   4. The spirit leads the dive. The camera sinks, the old whale scene's water and drifting specks fade in over
//      the bird scene, and the whale settles into the pose it talks in (WhaleStage), so that scene can take over.
public partial class BirdStage
{
    bool farewell;
    float farewellSpeed;
    SpriteRenderer whaleR, fwTint, fwDeep;
    Vector2 whaleSize;
    Spirit fwSpirit;
    Vector2 poseOff, poseOffGoal;
    float poseTilt, poseTiltGoal, poseScale = 3f, poseScaleGoal = 3f;
    Color tintNow = Color.clear, tintGoal = Color.clear;
    float fwClock, fwDeepAlpha, spiritLead, whaleBlend = 1f;
    Vector2 riseRel; float riseRot, riseScale;
    const float FarewellSeconds = 64f;
    readonly List<SpriteRenderer> fwDrift = new List<SpriteRenderer>();
    readonly List<Vector2> fwDriftRel = new List<Vector2>();
    readonly List<float> fwDriftSpeed = new List<float>();

    float ViewHalfH => cam.orthographicSize;
    float ViewHalfW => cam.orthographicSize * cam.aspect;
    Vector2 CamXY => new Vector2(camX, camY);

    // Puts the whale so that the middle of its picture is at `centre`, turned `rot` degrees (its pivot is the top left).
    void PlaceWhale(Vector2 centre, float rot, float scale)
    {
        if (whaleR == null) return;
        Vector2 off = (Vector2)(Quaternion.Euler(0f, 0f, rot) * new Vector3(whaleSize.x * 0.5f * scale, -whaleSize.y * 0.5f * scale, 0f));
        whaleR.transform.position = new Vector3(centre.x - off.x, centre.y - off.y, 0f);
        whaleR.transform.rotation = Quaternion.Euler(0f, 0f, rot);
        whaleR.transform.localScale = Vector3.one * scale;
    }

    // The middle of the whale, relative to the camera, in the pose it travels in (and talks in, when off is zero).
    Vector2 PoseCentreRel(Vector2 off, float scale) =>
        new Vector2(-ViewHalfW - 0.35f + off.x + whaleSize.x * 0.5f * scale, ViewHalfH - 0.25f + off.y - whaleSize.y * 0.5f * scale);

    // How far the whale's own back is below the top of the screen when it rides at the surface.
    // The whale rides low: its back on the lower third line of the screen (rule of thirds), big, with water above it.
    float SurfacePoseOffY => -(ViewHalfH - 0.25f + 1.5f);
    const float JourneyScale = 4.1f;

    Vector3 WhaleBackWorld()
    {
        if (whaleR == null) return Vector3.zero;
        return whaleR.transform.TransformPoint(new Vector3(2.45f, -0.05f, 0f));    // the top of its back
    }

    void EnsureWhale(float scale)
    {
        if (whaleR != null) return;
        Texture2D art = Resources.Load<Texture2D>("Whale/whale");
        if (art == null) return;
        art.filterMode = FilterMode.Point;
        whaleR = new GameObject("Whale").AddComponent<SpriteRenderer>();
        whaleR.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);
        whaleR.sortingLayerName = "Default"; whaleR.sortingOrder = 25;       // above the sea, but under the blue tint (30), so the dusk colours it like the rest; the spirit (overlay 100) stays on top
        LitSprites.Unlit(whaleR);                                                   // unlit: no light can darken it
        whaleSize = new Vector2(art.width * 0.01f, art.height * 0.01f);
        whaleR.color = new Color(0.5f, 0.6f, 0.8f, 0f);
        PlaceWhale(Vector2.zero, 0f, scale);
    }

    // ------------------------------------------------------------------ 1. the spirit leaves, the whale rises
    static void KillRenderers(string objectName)
    {
        GameObject g = GameObject.Find(objectName);
        if (g == null) return;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
    }

    void EnsureTint()
    {
        if (fwTint != null) return;
        fwTint = new GameObject("Farewell Tint").AddComponent<SpriteRenderer>();
        fwTint.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        fwTint.sortingLayerName = "Default"; fwTint.sortingOrder = 30;
        fwTint.transform.localScale = new Vector3(ViewHalfW * 2.6f, ViewHalfH * 2.6f, 1f);
        fwTint.color = Color.clear;
    }

    IEnumerator WhaleRises()
    {
        const float Scale = 2.6f;
        BuildFarewellSkip();
        AudioClip journey = AudioManager.Track("whale_journey");              // the sequence's own music (a snip of a long aquarium track)
        if (journey != null) AudioManager.FadeMusicTo(journey, 1.2f, 3f);
        // overlays that tinted or banded the whale (switched off by their renderers: DepthFX turns the sea plane's object back on every frame)
        foreach (string n in new[] { "Depth Tint", "Water Distortion", "Oil Under Water", "Water Surface FX", "Surface Plane", "Sea Life" }) KillRenderers(n);     // (Sea Life: the boats and litter)
        // The sky is a lit sprite: once the spirit's point light is in the scene it showed black wherever that light did not reach.
        // Drawn unlit it keeps its own colours, and the blue dusk (fwTint) is the only thing that darkens it.
        GameObject skyObject = GameObject.Find("Sky");
        if (skyObject != null) foreach (SpriteRenderer sr in skyObject.GetComponentsInChildren<SpriteRenderer>(true)) { LitSprites.Unlit(sr); if (sky != null) sky.material = sr.sharedMaterial; }
        EnsureWhale(Scale);
        EnsureTint();
        Vector3 birdPos = bird.transform.position;
        Vector3 inside = birdPos + new Vector3(0.05f, 0.05f, 0f);                    // the spirit starts inside the bird's body
        fwSpirit = Spirit.Create(inside, "overlay", 100, true);                        // above the blue multiply layer
        fwSpirit.glow = 0f; fwSpirit.size = 0.35f; fwSpirit.rim = 1f;                 // a dark blue edge: pale gold vanishes in daylight
        // a flash on the bird as it leaves, and a thread of light that joins them for a while
        Material plain = new Material(Shader.Find("Sprites/Default"));
        SpriteRenderer flash = new GameObject("Spirit Flash").AddComponent<SpriteRenderer>();
        flash.sprite = Spirit.HaloSprite(); flash.sharedMaterial = plain;
        flash.sortingLayerName = "overlay"; flash.sortingOrder = 98; flash.color = Color.clear;
        LineRenderer thread = new GameObject("Spirit Thread").AddComponent<LineRenderer>();
        thread.positionCount = 14; thread.useWorldSpace = true; thread.widthMultiplier = 0.07f; thread.sharedMaterial = plain;
        thread.sortingLayerName = "overlay"; thread.sortingOrder = 99; thread.enabled = false;
        const float Total = 11f;
        float halfLen = whaleSize.x * 0.5f * Scale;
        bool called = false;
        for (float t = 0f; t < Total && !fwSkip; t += Time.deltaTime)
        {
            endDip = Mathf.Lerp(0f, 3.4f, Mathf.SmoothStep(0f, 1f, t / 3f));
            oilClear = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 1.2f, t));      // the oil's look clears fast: it is gone before the spirit comes out
            float camBottom = camY - 5f;
            // The daylight dims so the spirit shows: a blue dusk comes over the sea while it leaves.
            fwTint.color = new Color(0.04f, 0.07f, 0.22f, 0.26f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 9f, t)));      // the dusk comes on slowly, and not too dark
            fwTint.transform.position = new Vector3(camX, camY, 0f);
            float lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.5f, t));
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 3.6f, t));
            fwSpirit.glow = lit * (0.7f + 0.45f * grow);
            fwSpirit.size = Mathf.Lerp(0.35f, 1f, grow);
            fwSpirit.rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 9f, t));
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 5.5f, t)) * 1.15f;
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.5f, 10.4f, t)) * 3.1f;
            Vector3 at = inside + new Vector3(Mathf.Sin(t * 1.3f) * 0.08f * lit, 0.25f * lit + rise - sink, 0f);
            fwSpirit.transform.position = at;
            // flash on the bird (a burst of light, so it is plain where the spirit comes from)
            float f = Mathf.Sin(Mathf.InverseLerp(0.7f, 1.8f, t) * Mathf.PI);
            flash.transform.position = new Vector3(birdPos.x, birdPos.y, 0f);
            flash.transform.localScale = Vector3.one * (1.1f + 2.2f * Mathf.InverseLerp(0.7f, 1.8f, t));
            flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(f) * 0.95f);
            // the thread
            float tAlpha = lit * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.5f, 6.5f, t)));
            thread.enabled = tAlpha > 0.01f && Vector3.Distance(at, birdPos) > 0.2f;
            if (thread.enabled)
            {
                for (int i = 0; i < thread.positionCount; i++)
                {
                    float k = i / (thread.positionCount - 1f);
                    Vector3 p = Vector3.Lerp(birdPos + new Vector3(0f, 0.1f, 0f), at, k);
                    p.x += Mathf.Sin(k * Mathf.PI) * 0.18f * Mathf.Sin(t * 2.1f);
                    thread.SetPosition(i, p);
                }
                thread.startColor = new Color(1f, 0.9f, 0.5f, tAlpha); thread.endColor = new Color(1f, 0.9f, 0.5f, 0f);
            }
            if (whaleR != null)
            {
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.6f, 4.2f, t));
                whaleR.color = new Color(0.5f, 0.6f, 0.8f, a);
                float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.6f, 10.4f, t));
                float startY = camBottom - halfLen - 1f;
                float endY = (birdPos.y - 3.4f) - halfLen + 0.2f;
                float rot = 78f - u * 6f + Mathf.Sin(t * 0.8f) * 1.2f;
                PlaceWhale(new Vector2(birdPos.x + 0.9f - u * 0.5f, Mathf.Lerp(startY, endY, u)), rot, Scale);
                riseRot = rot; riseScale = Scale;
                riseRel = (Vector2)whaleR.transform.position + (Vector2)(Quaternion.Euler(0f, 0f, rot) * new Vector3(whaleSize.x * 0.5f * Scale, -whaleSize.y * 0.5f * Scale, 0f)) - CamXY;
                if (!called && t >= 2.6f) { called = true; WhaleCry.Play("whale_low", 0.95f, 0f); }
            }
            yield return null;
        }
        Destroy(flash.gameObject); Destroy(thread.gameObject);
        fwSpirit.size = 1f; fwSpirit.rim = Mathf.Min(fwSpirit.rim, 0.3f);
    }

    // ------------------------------------------------------------------ 2-4. over the sea, days pass, the dive
    bool fwSkip;
    Canvas skipCanvas;

    // The same SKIP >> box the other cutscenes have: one click ends the whole of it.
    void BuildFarewellSkip()
    {
        if (skipCanvas != null) return;
        skipCanvas = UIKit.NewCanvas("Farewell Skip", 520, transform);
        Image border = UIKit.Image("Skip Button", skipCanvas.transform, UIKit.Ink);
        RectTransform rect = border.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(220f, 64f);
        rect.anchoredPosition = new Vector2(-48f, 40f);
        Image face = UIKit.Image("Face", rect, new Color(0.03f, 0.09f, 0.19f, 0.85f));
        UIKit.Stretch(face.rectTransform, 4f);
        Text label = UIKit.Text("Label", face.rectTransform, "SKIP >>", 20, UIKit.LightBlue);
        UIKit.Stretch(label.rectTransform);
        skipCanvas.gameObject.AddComponent<FarewellSkipButton>().Init(rect, face, label, () => fwSkip = true);
    }

    class FarewellSkipButton : MonoBehaviour
    {
        RectTransform rect; Image face; Text label; System.Action go; float born;
        public void Init(RectTransform r, Image f, Text l, System.Action a) { rect = r; face = f; label = l; go = a; born = Time.unscaledTime; }
        void Update()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || rect == null) return;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(rect, mouse.position.ReadValue(), null);
            face.color = over ? UIKit.Blue : new Color(0.03f, 0.09f, 0.19f, 0.85f);
            label.color = over ? Color.white : UIKit.LightBlue;
            if (over && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - born > 0.4f) { AudioManager.PlaySelect(); go(); }
        }
    }

    IEnumerator Farewell()
    {
        farewell = true;
        farewellSpeed = 0f;
        if (bird != null) bird.enabled = false;                     // the bird stays where it fell
        BuildFarewellSkip();
        float halfH = ViewHalfH;
        EnsureTint();
        tintNow = fwTint.color; tintGoal = Color.clear;                  // the dusk of the leaving lifts slowly
        fwDeep = new GameObject("Farewell Deep Water").AddComponent<SpriteRenderer>();
        Texture2D grad = WhaleHandoff.MakeGradient();
        fwDeep.sprite = Sprite.Create(grad, new Rect(0, 0, 2, grad.height), new Vector2(0.5f, 0.5f), 1f);
        fwDeep.sortingLayerName = "Default"; fwDeep.sortingOrder = 8;
        fwDeep.transform.localScale = new Vector3((ViewHalfW * 2.6f) / 2f, (halfH * 2.6f) / grad.height, 1f);
        fwDeep.color = new Color(1f, 1f, 1f, 0f);
        Sprite dot = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        for (int i = 0; i < 46; i++)
        {
            SpriteRenderer d = new GameObject("Drift").AddComponent<SpriteRenderer>();
            d.sprite = dot; d.sortingLayerName = "Default"; d.sortingOrder = 9;
            float size = Random.value < 0.85f ? 0.05f : 0.1f;
            d.transform.localScale = new Vector3(size, size, 1f);
            fwDrift.Add(d);
            fwDriftRel.Add(new Vector2(Random.Range(-ViewHalfW, ViewHalfW), Random.Range(-halfH, halfH)));
            fwDriftSpeed.Add(Random.Range(0.3f, 1.0f));
        }

        // 2. the whale levels out under the spirit and swims on (its place on the screen never changes after this)
        poseOff = poseOffGoal = new Vector2(0f, SurfacePoseOffY);
        poseScale = poseScaleGoal = JourneyScale;
        whaleBlend = 0f;
        for (float t = 0f; t < 4.5f && !fwSkip; t += Time.deltaTime)
        {
            whaleBlend = Mathf.SmoothStep(0f, 1f, t / 4.5f);
            farewellSpeed = Mathf.Lerp(0f, 4.2f, Mathf.SmoothStep(0f, 1f, t / 3f));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        whaleBlend = 1f;
        if (!fwSkip) yield return Spend(6f);

        // 3. days pass: just two, each a fan wipe over a clock; the whale and the spirit stay put, only the sea and the hour change
        string[] looks = { "golden", "night" };
        for (int i = 0; i < looks.Length && !fwSkip; i++)
        {
            yield return FarewellSwipe(looks[i]);
            if (!fwSkip) yield return Spend(i == looks.Length - 1 ? 3.5f : 5f);
        }

        // 4. the dive: the camera sinks, the old whale water and specks fade in, the whale settles into its talking pose
        if (!fwSkip) WhaleCry.Play("whale_high", 0.8f, 0f);
        float restY = poseOffGoal.y, restX = poseOffGoal.x;
        float diveLen = fwSkip ? 0.01f : 14f;
        CanvasGroup hudFade = hudCanvas != null ? (hudCanvas.GetComponent<CanvasGroup>() ?? hudCanvas.gameObject.AddComponent<CanvasGroup>()) : null;
        for (float t = 0f; t < diveLen && !fwSkip; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / diveLen);
            endDip = Mathf.Lerp(3.4f, 11f, u);
            farewellSpeed = Mathf.Lerp(4.2f, 2f, u);
            fwDeepAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.5f, u));
            poseOffGoal = new Vector2(Mathf.Lerp(restX, WhaleHandoff.PoseOffX, u), Mathf.Lerp(restY, WhaleHandoff.PoseOffY, u));
            poseScaleGoal = Mathf.Lerp(JourneyScale, 3.47f * 1.16f, u);
            poseTiltGoal = Mathf.Lerp(-7f, 0f, u);
            tintGoal = Color.Lerp(tintGoal, Color.clear, 0.03f);
            if (u > 0.01f) { KillRenderers("Depth Tint"); KillRenderers("Surface Plane"); KillRenderers("Depth"); KillRenderers("Oil Sheet"); }      // the layered sea's horizon made the dark band across the screen
            if (fwSpirit != null) { fwSpirit.glow = Mathf.Lerp(1.3f, 1.5f, u); fwSpirit.rim = Mathf.Lerp(0.3f, 0f, u); }
            if (hudFade != null) hudFade.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.9f, u));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        // settle where the next scene starts
        KillRenderers("Depth Tint"); KillRenderers("Surface Plane"); KillRenderers("Depth"); KillRenderers("Oil Sheet");
        endDip = 11f;
        if (hudFade != null) hudFade.alpha = 0f;
        poseOff = poseOffGoal = new Vector2(WhaleHandoff.PoseOffX, WhaleHandoff.PoseOffY); poseScale = poseScaleGoal = 3.47f * 1.16f; poseTilt = poseTiltGoal = 0f;
        fwDeepAlpha = 1f; tintGoal = Color.clear; tintNow = Color.clear;
        if (fwSkip) fwClock = FarewellSeconds;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime) { FarewellFrame(Time.deltaTime); yield return null; }
        if (skipCanvas != null) Destroy(skipCanvas.gameObject);
        WhaleHandoff.Active = true;
    }

    IEnumerator Spend(float seconds)
    {
        for (float t = 0f; t < seconds && !fwSkip; t += Time.deltaTime) { FarewellFrame(Time.deltaTime); yield return null; }
    }

    // Each frame of all of it: the whale, the spirit over it, the light, the specks, the distance.
    void FarewellFrame(float dt)
    {
        fwClock += dt;
        float halfH = ViewHalfH, halfW = ViewHalfW;
        poseOff = Vector2.Lerp(poseOff, poseOffGoal, 1f - Mathf.Exp(-1.6f * dt));
        poseTilt = Mathf.Lerp(poseTilt, poseTiltGoal, 1f - Mathf.Exp(-1.4f * dt));
        poseScale = Mathf.Lerp(poseScale, poseScaleGoal, 1f - Mathf.Exp(-1.2f * dt));
        tintNow = Color.Lerp(tintNow, tintGoal, 1f - Exp2(0.8f * dt));
        stageAudio = Mathf.MoveTowards(stageAudio, 0f, dt / 6f);
        if (fwTint != null) { fwTint.color = tintNow; fwTint.transform.position = new Vector3(camX, camY, 0f); }
        if (fwDeep != null)
        {
            fwDeep.color = new Color(1f, 1f, 1f, fwDeepAlpha);
            fwDeep.transform.position = new Vector3(camX, camY, 0f);
        }
        for (int i = 0; i < fwDrift.Count; i++)
        {
            Vector2 p = fwDriftRel[i];
            p.x -= fwDriftSpeed[i] * dt; p.y += (0.05f + Mathf.Sin(Time.time * 1.3f + i) * 0.05f) * dt;
            if (p.x < -halfW - 0.2f || p.y > halfH + 0.2f) p = new Vector2(halfW + 0.2f, Random.Range(-halfH, halfH));
            fwDriftRel[i] = p;
            fwDrift[i].transform.position = new Vector3(camX + p.x, camY + p.y, 0f);
            fwDrift[i].color = new Color(0.8f, 0.92f, 1f, fwDeepAlpha * 0.3f);
        }
        if (whaleR != null)
        {
            Vector2 poseCentre = PoseCentreRel(poseOff, poseScale);
            float swayY = Mathf.Sin(Time.time * 0.55f) * 0.08f;
            Vector2 rel = Vector2.Lerp(riseRel, poseCentre + new Vector2(0f, swayY), whaleBlend);
            float rot = Mathf.Lerp(riseRot, poseTilt, whaleBlend);
            float sc = Mathf.Lerp(riseScale, poseScale, whaleBlend);
            PlaceWhale(CamXY + rel, rot, sc);
            Color whaleCol = new Color(Mathf.Lerp(0.5f, 1f, whaleBlend), Mathf.Lerp(0.6f, 1f, whaleBlend), Mathf.Lerp(0.8f, 1f, whaleBlend), 1f);
            // The whale sits above the scene's tint and takes only part of it, so it stays plainly visible at night.
            Color toned = Color.Lerp(whaleCol, new Color(tintNow.r * 1.6f, tintNow.g * 1.6f, tintNow.b * 1.6f, 1f), tintNow.a * 0.35f);
            toned.a = 1f;
            whaleR.color = toned;
        }
        if (fwSpirit != null && whaleR != null)
        {
            // always on top of the whale's back (and so it stays there while they talk)
            Vector3 want = WhaleBackWorld() + new Vector3(0.1f, 0.75f, 0f);
            want.y = Mathf.Min(want.y, camY + halfH - 0.9f);                           // never out of frame
            float follow = Mathf.Lerp(1.6f, 5f, whaleBlend);          // one steady rate: no jump when the whale settles
            fwSpirit.transform.position = Vector3.Lerp(fwSpirit.transform.position, want, 1f - Mathf.Exp(-follow * dt));
        }
        skippedMetres = skipMetres * Mathf.Clamp01(fwClock / FarewellSeconds);
    }

    static float Exp2(float x) => 1f - Mathf.Exp(-x);

    // A fan wipe covers the screen in black; the clock turns on it; under the black the sea has moved on and the hour has
    // changed (the whale and the spirit have not moved); a second fan takes the black off.
    IEnumerator FarewellSwipe(string look)
    {
        // The clock IS the wipe: its hands whirl round once while the fan sweeps over, and again as the second fan takes the black
        // off (the sweep's edge is the hand). No stretch of black with only a clock on it: the moment the screen is covered the
        // place changes and the black starts to lift. The whale and the spirit are worked out every frame all the way through.
        System.Action frame = () => FarewellFrame(Time.deltaTime);
        FanWipe wipe = FanWipe.Create(transform);
        TimeSkipView view = TimeSkipView.Create(transform);
        view.showPlate = false; view.showNight = false;
        AudioManager.Sfx("card_show", 0.5f, 0.05f);
        const float CoverLen = 0.85f, RevealLen = 0.85f;
        float total = CoverLen + RevealLen, clock = 0f;
        System.Action cover = () => { clock += Time.unscaledDeltaTime; frame(); view.Show(clock / total, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.5f, clock / CoverLen)), "", 0f); };
        yield return wipe.Cover(CoverLen, cover);
        // covered: the sea has slid far past, the hour has changed; the whale and the spirit stay exactly where they are
        camX += 90f;
        if (fwSpirit != null) fwSpirit.transform.position += new Vector3(90f, 0f, 0f);
        SetFarewellLook(look);
        tintNow = tintGoal;
        System.Action uncover = () => { clock += Time.unscaledDeltaTime; frame(); view.Show(clock / total, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, (clock - CoverLen) / RevealLen)), "", 0f); };
        yield return wipe.Reveal(RevealLen, uncover);
        Destroy(view.gameObject);
        Destroy(wipe.gameObject);
    }

    // Only the light changes between scenes: the whale and the spirit keep their places.
    void SetFarewellLook(string look)
    {
        tintGoal = look == "golden" ? new Color(1f, 0.68f, 0.3f, 0.2f) : new Color(0.02f, 0.05f, 0.2f, 0.6f);    // night: the deep blue the leaving dusk uses, darker
    }
}
