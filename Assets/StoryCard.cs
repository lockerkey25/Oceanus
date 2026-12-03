using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A one-time lesson card for the story stages, in the same format as the shark chase's and the reef's lesson
// cards: the screen dims, a small see-through navy card with a title and a few short lines, ENTER in the corner.
// Shows once, ever (Tutorials), waits for any key (not F), then carries on.
//   yield return StoryCard.Show(this, "whale.talk", "TALKING TO THE WHALE", "...");
public static class StoryCard
{
    public static IEnumerator Show(MonoBehaviour host, string id, string title, string body)
    {
        if (Tutorials.Seen(id)) yield break;
        Tutorials.Mark(id);
        Canvas canvas = UIKit.NewCanvas("Story Card", 320, host.transform);
        Build(canvas.transform, title, body);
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

    const float Width = 760f, Opacity = 0.55f, Dim = 0.7f, Line = 30f;

    // The card on its dim (the values are the reef lesson card's). Keep the body to short lines, about 36 letters,
    // split with \n. Returns the dim: destroy it to take the card away.
    public static GameObject Build(Transform parent, string title, string body)
    {
        Image dim = UIKit.Image("Dim", parent, new Color(0f, 0f, 0f, Dim));
        UIKit.Stretch(dim.rectTransform);
        float height = 140f + body.Split('\n').Length * Line;
        Image border = UIKit.Image("Card", dim.rectTransform, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, Opacity));
        UIKit.Center(border.rectTransform, new Vector2(Width, height), Vector2.zero);
        Image face = UIKit.Image("Face", border.rectTransform, new Color(0.03f, 0.09f, 0.19f, Opacity));
        UIKit.Stretch(face.rectTransform, 8f);
        Text t = UIKit.Text("Title", border.rectTransform, title, 40, Color.white);
        UIKit.Center(t.rectTransform, new Vector2(Width - 40f, 60f), new Vector2(0f, height * 0.5f - 55f));
        Text b = UIKit.Text("Body", border.rectTransform, body, 18, new Color(0.8f, 0.92f, 1f, 1f));
        b.lineSpacing = 1.5f;
        UIKit.Center(b.rectTransform, new Vector2(Width - 40f, height - 130f), new Vector2(0f, -20f));
        ContinueIndicator.AddTo(border.rectTransform, UIKit.PixelFont());
        return dim.gameObject;
    }
}
