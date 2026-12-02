using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A one-time lesson card for the story stages that have no tutorial of their own: the same water-bubble card
// as the others. Shows once, ever (Tutorials), waits for any key (not F), then carries on.
//   yield return StoryCard.Show(this, "whale.talk", "TALKING TO THE WHALE", "...");
public static class StoryCard
{
    public static IEnumerator Show(MonoBehaviour host, string id, string title, string body)
    {
        if (Tutorials.Seen(id)) yield break;
        Tutorials.Mark(id);
        Canvas canvas = UIKit.NewCanvas("Story Card", 320, host.transform);
        Image dim = UIKit.Image("Dim", canvas.transform, new Color(0.02f, 0.05f, 0.14f, 0.6f));
        UIKit.Stretch(dim.rectTransform);
        Image face = UIKit.Box("Card", dim.rectTransform, new Vector2(1180f, 500f), Vector2.zero, UIKit.Navy, 6f, out Image border);
        Text t = UIKit.Text("Title", face.rectTransform, title, 38, new Color(0.8f, 0.75f, 1f));
        UIKit.Center(t.rectTransform, new Vector2(1100f, 60f), new Vector2(0f, 180f));
        Text b = UIKit.Text("Body", face.rectTransform, body, 20, Color.white, TextAnchor.MiddleCenter, true);
        b.lineSpacing = 1.35f;
        UIKit.Center(b.rectTransform, new Vector2(1100f, 300f), new Vector2(0f, -30f));
        ContinueIndicator.AddTo(face.rectTransform, UIKit.PixelFont());
        CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
        float shown = Time.unscaledTime;
        while (Time.unscaledTime - shown < 0.25f) { group.alpha = (Time.unscaledTime - shown) / 0.25f; yield return null; }
        group.alpha = 1f;
        while (!(Time.unscaledTime - shown > 0.8f && Time.timeScale > 0f && ContinueIndicator.Pressed())) yield return null;
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
        Object.Destroy(canvas.gameObject);
        yield return null;   // let that key press go by
    }
}
