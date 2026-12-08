using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// The good ending's film (Assets/StreamingAssets/Video/good_ending.mp4, H.264, with its own sound). From second 16,
// where the main character starts hauling the barrel across the beach, the OCEANUS title is dragged in from the
// left with it, and comes to rest in the middle at 18:24 (18.8 s); END. then fades in under it, and after that a
// small > in the bottom right corner (the gallery's arrow). From the title coming to rest a click fades picture and sound to black; with no click the film plays to its end and then fades. The credits come next (see StoryEndings).
public static class GoodEnding
{
    const string VideoPath = "Video/good_ending.mp4";
    const float DragStarts = 16f, Centred = 18.8f, FadeSeconds = 1.8f;
    const float Height = 290f;          // the title's height above the middle: in the sky, clear of the character
    const float EndBelow = 140f, EndFade = 1.2f;
    static readonly Color ArrowColor = new Color(0.5f, 0.8f, 1f, 1f), ArrowOver = new Color(1f, 0.86f, 0.32f, 1f);

    // The barrel's moves, read off the film: (film seconds, how far the title has come, 0 = off the left edge,
    // 1 = in the middle). It moves in the film's own steps, and rocks once as the barrel is set down.
    static readonly Vector2[] Drag =
    {
        new Vector2(16.00f, 0f), new Vector2(16.24f, 0.05f), new Vector2(16.41f, 0.18f), new Vector2(16.57f, 0.27f),
        new Vector2(16.91f, 0.33f), new Vector2(17.07f, 0.45f), new Vector2(17.24f, 0.55f), new Vector2(17.57f, 0.62f),
        new Vector2(17.74f, 0.76f), new Vector2(17.91f, 0.85f), new Vector2(18.24f, 0.92f), new Vector2(18.41f, 1.04f),
        new Vector2(18.57f, 0.99f), new Vector2(18.74f, 1f),
    };

    static float Pulled(float time)
    {
        float from = 0f, to = 0f, since = 0f;
        foreach (Vector2 step in Drag)
        {
            if (time < step.x) break;
            from = to; to = step.y; since = time - step.x;
        }
        return Mathf.LerpUnclamped(from, to, Mathf.SmoothStep(0f, 1f, since / 0.08f));
    }

    // Plays the film over a black screen and leaves it black. `shown(false)`: the film could not be played.
    public static IEnumerator Play(Transform owner, System.Action<bool> shown)
    {
        bool web = Application.platform == RuntimePlatform.WebGLPlayer;   // there StreamingAssets is a URL
        string path = web ? Application.streamingAssetsPath + "/" + VideoPath
                          : Path.Combine(Application.streamingAssetsPath, VideoPath);
        if (!web && !File.Exists(path)) { shown(false); yield break; }

        Canvas canvas = UIKit.NewCanvas("Good Ending", 565, owner);       // over the ending's black, under the credits
        canvas.pixelPerfect = false;                                      // the title glides
        Image back = UIKit.Image("Back", canvas.transform, Color.black);
        UIKit.Stretch(back.rectTransform);

        RectTransform frame = UIKit.Rect("Film", canvas.transform);
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
        RawImage picture = frame.gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        picture.enabled = false;
        AspectRatioFitter fit = frame.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16f / 9f;
        frame.gameObject.AddComponent<RectMask2D>();                      // the title comes in from the film's edge

        // laid out on a 1920 x 1080 sheet that is scaled to whatever size the film is on screen
        RectTransform sheet = UIKit.Rect("Sheet", frame);
        sheet.anchorMin = sheet.anchorMax = new Vector2(0.5f, 0.5f);
        sheet.sizeDelta = new Vector2(1920f, 1080f);
        Text title = Credits.Logo(sheet, new Vector2(0f, Height));
        title.gameObject.SetActive(false);
        Text end = Credits.Logo(sheet, new Vector2(0f, Height - EndBelow));     // the logo's look, smaller
        end.text = "END.";
        end.fontSize = 110;
        CanvasGroup endShows = end.gameObject.AddComponent<CanvasGroup>();
        endShows.alpha = 0f;

        // the gallery's next arrow (CatalogPage), with an ink line so it shows on the sand
        Text next = UIKit.Text("Next", sheet, ">", 48, ArrowColor);
        Vector2 arrowRest = new Vector2(960f - 84f, -540f + 76f);
        UIKit.Center(next.rectTransform, new Vector2(80f, 80f), arrowRest);
        Outline line = next.gameObject.AddComponent<Outline>();
        line.effectColor = UIKit.Ink; line.effectDistance = new Vector2(4f, -4f);
        CanvasGroup nextShows = next.gameObject.AddComponent<CanvasGroup>();
        nextShows.alpha = 0f;

        Image fade = UIKit.Image("Fade", canvas.transform, Color.clear);
        UIKit.Stretch(fade.rectTransform);

        VideoPlayer film = canvas.gameObject.AddComponent<VideoPlayer>();
        film.playOnAwake = false;
        film.source = VideoSource.Url;
        film.url = web ? path : "file://" + path.Replace('\\', '/');
        film.isLooping = false;
        film.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        AudioSource sound = null;
        if (web)
        {
            film.audioOutputMode = VideoAudioOutputMode.Direct;
            film.controlledAudioTrackCount = 1;
            film.EnableAudioTrack(0, true);
        }
        else
        {
            sound = canvas.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            film.audioOutputMode = VideoAudioOutputMode.AudioSource;
            film.controlledAudioTrackCount = 1;
            film.SetTargetAudioSource(0, sound);
        }
        film.renderMode = VideoRenderMode.RenderTexture;
        bool done = false, failed = false;
        film.errorReceived += (v, message) => { Debug.LogWarning("GoodEnding video: " + message); failed = true; };
        film.loopPointReached += v => done = true;
        film.Prepare();

        float waited = 0f, timeout = web ? 20f : 6f;                      // the web build downloads it first
        while (!film.isPrepared && !failed && waited < timeout)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!film.isPrepared || failed) { Object.Destroy(canvas.gameObject); shown(false); yield break; }

        RenderTexture target = new RenderTexture((int)film.width, (int)film.height, 0);
        film.targetTexture = target;
        picture.texture = target;
        fit.aspectRatio = (float)film.width / film.height;
        film.Play();
        yield return null;
        picture.enabled = true;

        float offLeft = 960f + title.preferredWidth * 0.5f + 40f;
        double last = -1.0;
        float stuck = 0f;
        bool clicked = false, wasOver = false;
        float lift = 0f, swing = 0f;
        // Seen right through before: SKIP >> goes to the fade at any time (a film cannot be fast-forwarded like the rest).
        bool skipPressed = false;
        SkipButton skip = Cutscenes.Seen("ending.good") ? SkipButton.Create(owner, () => skipPressed = true, 1f, 570) : null;
        while (!done && !failed && !clicked && stuck < 5f)
        {
            float time = (float)film.time;
            sheet.localScale = Vector3.one * (frame.rect.width / 1920f);
            if (time >= DragStarts)
            {
                title.gameObject.SetActive(true);
                title.rectTransform.anchoredPosition = new Vector2(-offLeft * (1f - Pulled(time)), Height);
            }
            endShows.alpha = Mathf.SmoothStep(0f, 1f, (time - Centred) / EndFade);
            nextShows.alpha = Mathf.SmoothStep(0f, 1f, (time - Centred - EndFade) / EndFade);   // once END. is in
            Mouse mouse = Mouse.current;

            // the arrow rocks on its way out; under the pointer it grows, turns gold and tugs harder
            bool over = mouse != null && nextShows.alpha > 0.3f &&
                        RectTransformUtility.RectangleContainsScreenPoint(next.rectTransform, mouse.position.ReadValue(), null);
            if (over && !wasOver) AudioManager.PlayHover();
            wasOver = over;
            lift = Mathf.MoveTowards(lift, over ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            swing += Time.unscaledDeltaTime * Mathf.Lerp(3.2f, 8f, lift);
            next.rectTransform.anchoredPosition = arrowRest + new Vector2(Mathf.Sin(swing) * Mathf.Lerp(7f, 12f, lift), 0f);
            next.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.45f, lift);
            next.color = Color.Lerp(ArrowColor, ArrowOver, lift);
            clicked = skipPressed || (time >= Centred && mouse != null && mouse.leftButton.wasPressedThisFrame);
            // never wait for ever on a film that has stopped moving
            stuck = film.time == last ? stuck + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            last = film.time;
            yield return null;
        }

        if (skip != null) skip.Remove();
        // to black: after a click the film runs on under it and its music goes down with it; at the end it is the
        // last picture that fades (the film has faded its own music)
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = t / FadeSeconds;
            fade.color = new Color(0f, 0f, 0f, k);
            if (clicked)
            {
                if (sound != null) sound.volume = 1f - k;
                else film.SetDirectAudioVolume(0, 1f - k);
            }
            if (title.gameObject.activeSelf && !done)
                title.rectTransform.anchoredPosition = new Vector2(-offLeft * (1f - Pulled((float)film.time)), Height);
            yield return null;
        }
        fade.color = Color.black;
        film.Stop();
        Object.Destroy(canvas.gameObject);
        target.Release();
        Object.Destroy(target);
        Cutscenes.Mark("ending.good");                    // watched to its end (or to the click that closes it): SKIP is offered next time
        shown(true);
    }
}
