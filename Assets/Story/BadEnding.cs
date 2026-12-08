using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ENDING B, for too little karma. The screen is already black (the finale cuts to it as the canister is hit):
// the water spirit gathers there, says what is in Resources/Dialogue/bad_ending.txt (with a vague word on doing
// better), and raises the wand, with no spell about it. Bubbles sweep to the ENDING B card, and sweep again to
// the main menu (which opens them). SKIP goes straight to the card.
public static class BadEnding
{
    const float CardSeconds = 4f;
    static readonly Color Deep = new Color(0.02f, 0.06f, 0.15f, 1f);

    // Played over StoryEndings' black. Returns with the bubbles covering the screen.
    public static IEnumerator Play(Transform owner)
    {
        DialogueScript script = DialogueScript.Load("bad_ending");
        DialogueUI box = DialogueUI.Create(owner);
        box.SetOrder(575);                                   // over the ending's black
        WaterSpirit spirit = WaterSpirit.At(owner, new Vector2(0f, 90f), false);
        if (spirit != null) spirit.GetComponent<Canvas>().sortingOrder = 570;
        bool done = false, skipped = false;
        SkipButton skip = SkipButton.Create(owner, () => skipped = true, 1f);

        IEnumerator Talk()
        {
            AudioClip song = AudioManager.Track("ending_b_talk");           // Nawa (Omori), for the spirit's words
            if (song != null) AudioManager.FadeMusicTo(song, 0.05f, 2.5f);
            if (spirit != null) yield return spirit.Appear();
            if (script != null)
                foreach (DialogueScript.Step step in script.steps)
                    if (step.kind == DialogueScript.Kind.Line)
                        yield return box.Say(step.speaker, step.text, step.speaker.ToLowerInvariant());
            box.Hide();
            Catalog.Achieve("endingB", "Did you really learn your lesson?");     // right after the spirit has spoken
            yield return new WaitForSecondsRealtime(0.4f);
            if (spirit != null) yield return spirit.RaiseWand();
            yield return new WaitForSecondsRealtime(0.9f);
            done = true;
        }

        box.StartCoroutine(Talk());                          // on the box, so skipping drops it all with the box
        while (!done && !skipped) yield return null;
        skip.Remove();

        AudioManager.FadeOutMusic(1.2f, false);                // out under the bubbles
        BubbleWipe wipe = BubbleWipe.Get();
        wipe.SetBars(0f);
        yield return wipe.Cover(1f);
        Object.Destroy(box.gameObject);
        if (spirit != null) Object.Destroy(spirit.gameObject);

        Canvas card = UIKit.NewCanvas("Ending B", 578, owner);
        Texture2D water = Water();
        RawImage back = UIKit.Rect("Water", card.transform).gameObject.AddComponent<RawImage>();
        back.texture = water;
        UIKit.Stretch(back.rectTransform);

        var motes = new List<RectTransform>();
        var random = new System.Random(5);
        for (int i = 0; i < 60; i++)
        {
            float size = random.Next(1, 3) * 4f;
            Image mote = UIKit.Image("Mote", card.transform, new Color(0.7f, 0.85f, 1f, 0.08f + 0.22f * (float)random.NextDouble()));
            UIKit.Center(mote.rectTransform, new Vector2(size, size),
                         new Vector2((float)random.NextDouble() * 2000f - 1000f, (float)random.NextDouble() * 1100f - 550f));
            motes.Add(mote.rectTransform);
        }
        Text title = UIKit.Text("Title", card.transform, "ENDING B", 72, new Color(0.7f, 0.85f, 1f));
        UIKit.Center(title.rectTransform, new Vector2(1500f, 120f), Vector2.zero);

        // The specks sink slowly for as long as the card is up.
        IEnumerator Sink()
        {
            while (card != null)
            {
                for (int i = 0; i < motes.Count; i++)
                {
                    Vector2 at = motes[i].anchoredPosition;
                    at.y -= (14f + i % 7 * 5f) * Time.unscaledDeltaTime;
                    if (at.y < -560f) at.y = 560f;
                    motes[i].anchoredPosition = at;
                }
                yield return null;
            }
        }
        back.StartCoroutine(Sink());

        yield return wipe.Reveal(0.9f);
        yield return new WaitForSecondsRealtime(CardSeconds);
        wipe = BubbleWipe.Get();
        wipe.SetBars(0f);
        yield return wipe.Cover(1f);                         // left up: the main menu opens it
        Object.Destroy(water);
    }

    // Deep water, a little lighter towards the top.
    static Texture2D Water()
    {
        const int h = 64;
        Texture2D t = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color top = new Color(0.05f, 0.17f, 0.34f, 1f);
        for (int y = 0; y < h; y++) t.SetPixel(0, y, Color.Lerp(Deep, top, Mathf.Pow(y / (h - 1f), 1.6f)));
        t.Apply();
        return t;
    }
}
