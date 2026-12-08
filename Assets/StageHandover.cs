using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Walks one stage into the next without a cut: takes a picture of the last moment of the old scene, keeps
// it on screen while the new one loads, then lets it melt away. For it to read as one place, the new
// scene should open framed the same way (NetFinale leaves the camera and bird where the bird stage starts
// them). A line of story can ride along across the change.
public class StageHandover : MonoBehaviour
{
    // True while one is happening: the arriving scene skips its own opening wipe.
    public static bool Arriving { get; private set; }
    // ...and this while the old picture is still showing over the new scene.
    public static bool Melting { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Arriving = Melting = false;

    RenderTexture picture;

    public static void Go(string scene, Camera view, string caption, float melt = 1.6f)
    {
        StageHandover h = new GameObject("Stage Handover").AddComponent<StageHandover>();
        DontDestroyOnLoad(h.gameObject);
        Arriving = Melting = true;
        h.StartCoroutine(h.Run(scene, view, caption, melt));
    }

    // A line of story, low on the screen.
    public static Text Caption(Transform canvas, string words)
    {
        Text t = UIKit.Text("Caption", canvas, words, 30, Color.white, TextAnchor.MiddleCenter, true);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        r.sizeDelta = new Vector2(1500f, 100f);
        r.anchoredPosition = new Vector2(0f, 150f);
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(3f, -3f);
        return t;
    }

    IEnumerator Run(string scene, Camera view, string caption, float melt)
    {
        Canvas canvas = UIKit.NewCanvas("Handover", 900, transform);
        canvas.pixelPerfect = false;
        RawImage still = null;
        if (view != null)
        {
            picture = new RenderTexture(Mathf.Max(16, view.pixelWidth), Mathf.Max(16, view.pixelHeight), 24);
            var request = new RenderPipeline.StandardRequest { destination = picture };
            if (RenderPipeline.SupportsRenderRequest(view, request))
            {
                RenderPipeline.SubmitRenderRequest(view, request);
                still = UIKit.Rect("Picture", canvas.transform).gameObject.AddComponent<RawImage>();
                still.raycastTarget = false;
                still.texture = picture;
                UIKit.Stretch(still.rectTransform);
            }
        }
        Text words = string.IsNullOrEmpty(caption) ? null : Caption(canvas.transform, caption);

        AsyncOperation load = SceneManager.LoadSceneAsync(scene);
        while (load != null && !load.isDone) yield return null;
        yield return null; yield return null;                    // the new scene builds itself and draws

        for (float t = 0f; t < melt; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            if (still != null) still.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, t / melt));
            yield return null;
        }
        if (still != null) still.enabled = false;
        Melting = false;
        if (words != null)
        {
            yield return new WaitForSecondsRealtime(1.2f);
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                words.color = new Color(1f, 1f, 1f, 1f - t / 0.8f);
                yield return null;
            }
        }
        Arriving = false;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (picture != null) { picture.Release(); Destroy(picture); }
    }
}
