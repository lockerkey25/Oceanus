using UnityEngine;
using UnityEngine.UI;

// A quick red flash over the whole screen when the fish takes a big hit (a predator bite).
// HurtFlash.Play();  It builds its own overlay the first time and is safe to call anywhere.
public class HurtFlash : MonoBehaviour
{
    private static HurtFlash instance;
    public static float peak = 0.5f;       // strongest the red gets, 0..1
    public static float seconds = 0.5f;    // how long it takes to fade out

    private Image image;
    private float t = 1f;

    // Domain reload is off in this project, so forget the old object each Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => instance = null;

    public static void Play()
    {
        if (instance == null)
        {
            GameObject go = new GameObject("Hurt Flash");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HurtFlash>();
            Canvas canvas = UIKit.NewCanvas("Canvas", 700, go.transform);
            canvas.pixelPerfect = false;
            instance.image = UIKit.Image("Red", canvas.transform, new Color(0.95f, 0.05f, 0.05f, 0f));
            UIKit.Stretch(instance.image.rectTransform);
        }
        instance.t = 0f;
    }

    void Update()
    {
        if (image == null || t >= 1f) return;
        t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.05f, seconds));
        float k = 1f - t;
        image.color = new Color(0.95f, 0.05f, 0.05f, k * k * peak);   // quick drop-off
    }
}
