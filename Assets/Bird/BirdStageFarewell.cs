using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The end of the bird's part, all in the bird stage's own scene (no scene change until the very end):
//   1. The bird is gone. The camera looks down, the main character's spirit leaves the body and sinks a little,
//      and a whale rises from below, nose up (WhaleRises).
//   2. The whale levels out under the spirit and swims on over the oiled sea: the sea and sky slide by, the distance
//      to the canister counts down. The bird stays where it fell: only the spirit goes with the whale.
//   3. Days pass: slow clock swipes, each followed by a different scene (morning, golden evening, grey dusk, dawn).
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
    float SurfacePoseOffY => -(ViewHalfH - 0.25f - 1.2f);

    Vector3 WhaleBackWorld()
    {
        if (whaleR == null) return Vector3.zero;
        return whaleR.transform.TransformPoint(new Vector3(1.55f, 0f, 0f));
    }

    void EnsureWhale(float scale)
    {
        if (whaleR != null) return;
        Texture2D art = Resources.Load<Texture2D>("Whale/whale");
        if (art == null) return;
        art.filterMode = FilterMode.Point;
        whaleR = new GameObject("Whale").AddComponent<SpriteRenderer>();
        whaleR.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);
        whaleR.sortingLayerName = "Default"; whaleR.sortingOrder = 12;
        whaleSize = new Vector2(art.width * 0.01f, art.height * 0.01f);
        whaleR.color = new Color(0.5f, 0.6f, 0.8f, 0f);
        PlaceWhale(Vector2.zero, 0f, scale);
    }

    // ------------------------------------------------------------------ 1. the spirit leaves, the whale rises
    IEnumerator WhaleRises()
    {
        const float Scale = 2.6f;
        EnsureWhale(Scale);
        Vector3 birdPos = bird.transform.position;
        fwSpirit = Spirit.Create(birdPos + new Vector3(0f, 0.3f, 0f), "Default", 40, false);
        fwSpirit.glow = 0f;
        const float Total = 11f;
        float halfLen = whaleSize.x * 0.5f * Scale;
        bool called = false;
        for (float t = 0f; t < Total; t += Time.deltaTime)
        {
            endDip = Mathf.Lerp(0f, 3.4f, Mathf.SmoothStep(0f, 1f, t / 3f));
            float camBottom = camY - 5f;
            float appear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.8f, t));
            fwSpirit.glow = appear * 1.1f;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 3.4f, t)) * 0.9f;
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.2f, 10.2f, t)) * 3.1f;
            fwSpirit.transform.position = birdPos + new Vector3(0f, 0.3f + rise - sink, 0f);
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
    }

    // ------------------------------------------------------------------ 2-4. over the sea, days pass, the dive
    IEnumerator Farewell()
    {
        farewell = true;
        farewellSpeed = 0f;
        if (bird != null) bird.enabled = false;                     // the bird stays where it fell
        float halfH = ViewHalfH;
        // the tint over the scene (the light of the hour) and the old whale scene's water, to fade in later
        fwTint = new GameObject("Farewell Tint").AddComponent<SpriteRenderer>();
        fwTint.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        fwTint.sortingLayerName = "Default"; fwTint.sortingOrder = 30;
        fwTint.transform.localScale = new Vector3(ViewHalfW * 2.6f, halfH * 2.6f, 1f);
        fwTint.color = Color.clear;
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

        // 2. the whale levels out under the spirit and swims on
        poseOff = poseOffGoal = new Vector2(0f, SurfacePoseOffY);
        poseScale = poseScaleGoal = 3.0f;
        whaleBlend = 0f;
        for (float t = 0f; t < 4.5f; t += Time.deltaTime)
        {
            whaleBlend = Mathf.SmoothStep(0f, 1f, t / 4.5f);
            farewellSpeed = Mathf.Lerp(0f, 6f, Mathf.SmoothStep(0f, 1f, t / 3f));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        whaleBlend = 1f;
        yield return Spend(7f);

        // 3. days pass: a swipe each, then a different scene
        string[] looks = { "golden", "dusk", "dawn" };
        for (int i = 0; i < looks.Length; i++)
        {
            yield return FarewellSwipe(4.4f, looks[i]);
            yield return Spend(i == 2 ? 3.5f : 5.5f);
        }

        // 4. the spirit leads the dive
        WhaleCry.Play("whale_high", 0.8f, 0f);
        float restY = poseOffGoal.y;
        const float Dive = 16f;
        CanvasGroup hudFade = hudCanvas != null ? (hudCanvas.GetComponent<CanvasGroup>() ?? hudCanvas.gameObject.AddComponent<CanvasGroup>()) : null;
        for (float t = 0f; t < Dive; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / Dive);
            endDip = Mathf.Lerp(3.4f, 11f, u);
            farewellSpeed = Mathf.Lerp(6f, 3f, u);
            fwDeepAlpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, u));
            poseOffGoal = new Vector2(0f, Mathf.Lerp(restY, 0f, u));
            poseScaleGoal = Mathf.Lerp(3.0f, 3.47f, u);
            poseTiltGoal = Mathf.Lerp(-7f, 0f, u) - Mathf.Sin(u * Mathf.PI) * 4f;
            tintGoal = Color.Lerp(tintGoal, Color.clear, 0.03f);
            spiritLead = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.75f, u));
            if (fwSpirit != null) fwSpirit.glow = Mathf.Lerp(1.1f, 1.4f, u);
            if (hudFade != null) hudFade.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.9f, u));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        // settle where the next scene starts
        poseOff = poseOffGoal = Vector2.zero; poseScale = poseScaleGoal = 3.47f; poseTilt = poseTiltGoal = 0f; spiritLead = 1f;
        fwDeepAlpha = 1f;
        for (float t = 0f; t < 0.7f; t += Time.deltaTime) { FarewellFrame(Time.deltaTime); yield return null; }
        WhaleHandoff.Active = true;
    }

    IEnumerator Spend(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) { FarewellFrame(Time.deltaTime); yield return null; }
    }

    // Each frame of all of it: the whale, the spirit over it, the light, the specks, the distance.
    void FarewellFrame(float dt)
    {
        fwClock += dt;
        float halfH = ViewHalfH, halfW = ViewHalfW;
        poseOff = Vector2.Lerp(poseOff, poseOffGoal, 1f - Mathf.Exp(-1.6f * dt));
        poseTilt = Mathf.Lerp(poseTilt, poseTiltGoal, 1f - Mathf.Exp(-1.4f * dt));
        poseScale = Mathf.Lerp(poseScale, poseScaleGoal, 1f - Mathf.Exp(-1.2f * dt));
        tintNow = Color.Lerp(tintNow, tintGoal, 1f - Exp2(2f * dt));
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
            // the pose, blended from where the rise left it
            Vector2 poseCentre = PoseCentreRel(poseOff, poseScale);
            float swayY = Mathf.Sin(Time.time * 0.55f) * 0.18f, swayX = Mathf.Sin(Time.time * 0.31f) * 0.22f;
            Vector2 rel = Vector2.Lerp(riseRel, poseCentre + new Vector2(swayX, swayY), whaleBlend);
            float rot = Mathf.Lerp(riseRot, poseTilt + Mathf.Sin(Time.time * 0.42f) * 0.5f, whaleBlend);
            float sc = Mathf.Lerp(riseScale, poseScale, whaleBlend);
            PlaceWhale(CamXY + rel, rot, sc);
            whaleR.color = new Color(Mathf.Lerp(0.5f, 1f, whaleBlend), Mathf.Lerp(0.6f, 1f, whaleBlend), Mathf.Lerp(0.8f, 1f, whaleBlend), 1f);
        }
        if (fwSpirit != null && whaleR != null)
        {
            // over the whale's back; on the dive, ahead of it
            Vector3 rest = WhaleBackWorld() + new Vector3(0.1f, 0.9f, 0f);
            Vector3 lead = new Vector3(camX + halfW * 0.6f, camY + 0.2f, 0f);
            Vector3 want = Vector3.Lerp(rest, lead, spiritLead);
            float follow = whaleBlend < 1f ? 1.4f : (2.2f + spiritLead * 2f);
            fwSpirit.transform.position = Vector3.Lerp(fwSpirit.transform.position, want, 1f - Mathf.Exp(-follow * dt));
        }
        // the distance to the canister counts down the whole way
        skippedMetres = skipMetres * Mathf.Clamp01(fwClock / FarewellSeconds);
    }

    static float Exp2(float x) => 1f - Mathf.Exp(-x);

    // Night comes over (the clock turns), the scene changes under cover of it, and morning takes the night off.
    IEnumerator FarewellSwipe(float length, string look)
    {
        Canvas bars = UIKit.NewCanvas("Journey Bars", 250, transform);
        var edges = new RectTransform[2];
        for (int i = 0; i < 2; i++)
        {
            edges[i] = UIKit.Image("Bar", bars.transform, Color.black).rectTransform;
            edges[i].anchorMin = new Vector2(0f, i); edges[i].anchorMax = new Vector2(1f, i);
            edges[i].pivot = new Vector2(0.5f, i);
            edges[i].sizeDelta = Vector2.zero;
        }
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            foreach (RectTransform r in edges) r.sizeDelta = new Vector2(0f, 90f * Mathf.SmoothStep(0f, 1f, t / 0.7f));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        TimeSkipView view = TimeSkipView.Create(transform);
        view.showPlate = false;
        AudioManager.Sfx("card_show", 0.5f, 0.05f);
        bool turned = false;
        for (float t = 0f; t < length; t += Time.deltaTime)
        {
            float k = t / length;
            float day = k < 0.42f ? k / 0.42f * 0.5f : k < 0.58f ? 0.5f : 0.5f + (k - 0.58f) / 0.42f * 0.5f;
            if (!turned && k >= 0.5f) { turned = true; SetFarewellLook(look); }
            float fade = Mathf.Clamp01(Mathf.Min(t / 0.4f, (length - t) / 0.4f));
            view.Show(day, fade, "", 0f);
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        Destroy(view.gameObject);
        for (float t = 0f; t < 0.7f; t += Time.deltaTime)
        {
            foreach (RectTransform r in edges) r.sizeDelta = new Vector2(0f, 90f * Mathf.SmoothStep(0f, 1f, 1f - t / 0.7f));
            FarewellFrame(Time.deltaTime);
            yield return null;
        }
        Destroy(bars.gameObject);
    }

    // Each scene differs a little: the light, and how the whale carries itself.
    void SetFarewellLook(string look)
    {
        float rest = SurfacePoseOffY;
        switch (look)
        {
            case "golden":
                tintGoal = new Color(1f, 0.68f, 0.3f, 0.2f);
                poseOffGoal = new Vector2(0.5f, rest + 0.4f); poseTiltGoal = 2.5f; break;
            case "dusk":
                tintGoal = new Color(0.3f, 0.38f, 0.58f, 0.3f);
                poseOffGoal = new Vector2(-0.4f, rest - 0.45f); poseTiltGoal = -1.5f; break;
            default:
                tintGoal = new Color(1f, 0.86f, 0.9f, 0.1f);
                poseOffGoal = new Vector2(0f, rest + 0.1f); poseTiltGoal = -6f; break;
        }
    }
}
