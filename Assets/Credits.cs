using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The credits, in the manner of the end cards of a film based on a true story: a black screen, plain white words,
// and photographs of the real thing the game is about. Each topic gets a card with the photographs slowly drifting on
// one side and a few plain lines on the other; the photographs swap sides from card to card. No rules, no big titles.
// Words and pictures come from the team's research sheet ("Oceanus: Credits"). The pictures are in
// Resources/Credits as .bytes files (plain JPEGs; read at run time so Unity's texture import cannot squash them).
// The first time they are seen they cannot be skipped: there is no SKIP button, and a click goes on to the next part
// only once the part on screen has stayed 2.5 seconds. After that, a click goes on at once and the SKIP >> button (as on
// the cutscenes) jumps to the thank you page, and pressed again there, ends the credits. They end under a bubble wipe.
public static class Credits
{
    class Card
    {
        public string kind, title, body, source;
        public string[] pictures;
    }

    static readonly Card[] Cards =
    {
        new Card { kind = "CORAL", title = "Destroyed habitat",
            body = "Pollution kills coral by blocking sunlight, disrupting algae partnerships, and triggers fatal diseases. " +
                   "Local pollution weakens corals and makes them far less likely to survive or recover.",
            pictures = new[] { "coral_dead_1", "coral_dead_2" } },
        new Card { kind = "CORAL", title = "Overfishing",
            body = "Overfishing disrupts the entire coral reef ecosystem primarily by removing herbivorous fish that eat algae, " +
                   "making the reef's ecosystem unbalanced. It also causes the fish population to collapse through " +
                   "indiscriminatory fishing. This includes young fish, breeding fish, and predators.",
            source = "oceanservice.noaa.gov/facts/coral-overfishing.html",
            pictures = new[] { "coral_fishing_1", "coral_fishing_2", "coral_fishing_3", "coral_fishing_4" } },
        new Card { kind = "BIRD", title = "Oil spillage",
            body = "Oil spills from rigs and ships severely harm diving birds by matting their feathers and poisoning them " +
                   "internally, often causing death from hypothermia, drowning, or starvation.",
            pictures = new[] { "bird_oil_2", "bird_oil_3", "bird_oil_4" } },
        new Card { kind = "BIRD", title = "Overfishing",
            body = "Overfishing depletes the marine prey that diving birds depend on, leading to lowered energy, lower birth " +
                   "rates, chick starvation, and overall population declines. Diving birds chase prey underwater where nets " +
                   "and other fishing gear increases the risk of drowning or fatal injury.",
            pictures = new[] { "bird_fishing_1", "bird_fishing_2" } },
        new Card { kind = "WHALE", title = "Industrial whaling",
            body = "Although commercial whaling was banned in 1986, there are severe after effects which, combined with modern " +
                   "human threats, continue to leave several whale species endangered and disrupt the ocean ecosystems.",
            pictures = new[] { "whale_whaling_1", "whale_whaling_2", "whale_whaling_3" } },
        new Card { kind = "WHALE", title = "Noise pollution",
            body = "Noise pollution disrupts how whales communicate, find food, navigate during migration, and stay safe. " +
                   "Chronic noise from ships, sonar, and seismic airguns can cause stress, alter behaviour, and lead to " +
                   "physical injury or death.",
            pictures = new[] { "whale_noise_1", "whale_noise_2" } },
        new Card { kind = "OCEANUS", title = "Deep water pollution",
            body = "Deep water pollution harms slow-growing marine habitats, like deep water coral, and poisons wildlife through " +
                   "harmful chemical and oil spillage. These issues persist for decades or longer because cold, dark, deep-sea " +
                   "conditions slow down natural breakdown and habitat recovery.",
            pictures = new[] { "deep_1", "deep_2", "deep_3" } },
    };

    const float PictureSeconds = 5.5f, MinCardSeconds = 12f, Fade = 1f;
    static readonly Vector2 Frame = new Vector2(860f, 680f);
    static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);

    static bool cut;                    // the part on screen is to end now
    static bool toThanks, atThanks;     // SKIP was pressed; the thank you page is up
    static int clickFrame;              // so one click is only counted once
    static bool firstTime;              // never watched to the end before
    static float partAt;                // when the part on screen came up
    const string SeenKey = "Oceanus.CreditsSeen";
    const float FirstTimeStay = 2.5f;   // first viewing: no click is taken sooner than this
    static Texture2D mc;                // the picture on it, kept until the wipe has covered it
    const float ThanksSeconds = 4f;
    static SkipButton button;

    // Also watches for the click that moves on (on the thank you page not in its first moment, so a double click on the
    // last card does not go straight through it; on the first viewing not until the part has stayed a while).
    // No time scale check: the dev menu's credits run with the game frozen (and the pause menu is blocked here).
    static bool Skipped()
    {
        Mouse mouse = Mouse.current;
        float stay = firstTime ? FirstTimeStay : atThanks ? 0.4f : 0f;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - partAt >= stay &&
            Time.frameCount != clickFrame && (button == null || !button.Hovered))
        {
            clickFrame = Time.frameCount;
            cut = true;
        }
        return cut;
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds && !Skipped(); t += Time.unscaledDeltaTime) yield return null;
    }

    // Black in, the credits, bubbles out. Leaves the screen covered by the bubble wipe when it ends.
    public static IEnumerator Play(Transform owner)
    {
        cut = toThanks = atThanks = false;
        firstTime = PlayerPrefs.GetInt(SeenKey, 0) == 0;
        partAt = Time.unscaledTime;
        Canvas canvas = UIKit.NewCanvas("Credits", 570, owner);
        Image black = UIKit.Image("Black", canvas.transform, Color.black);
        UIKit.Stretch(black.rectTransform);
        button = firstTime ? null
            : SkipButton.Create(owner, () => { cut = true; if (!atThanks) toThanks = true; }, 3f);   // not offered at once

        AudioClip music = Resources.Load<AudioClip>("Music/credits");
        if (music == null) music = AudioManager.Track("whale_theme");
        if (music != null) AudioManager.FadeMusicTo(music, 0.4f, 3f);

        yield return Wait(0.8f);
        cut = false;
        partAt = Time.unscaledTime;
        if (!toThanks) yield return Opening(canvas.transform);
        for (int i = 0; i < Cards.Length && !toThanks; i++)
        {
            cut = false;
            partAt = Time.unscaledTime;
            yield return Show(canvas.transform, Cards[i], i % 2 == 0);
        }
        atThanks = true;
        partAt = Time.unscaledTime;
        cut = false;
        yield return Closing(canvas.transform);
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();

        AudioManager.FadeOutMusic(1.2f, false);
        BubbleWipe wipe = BubbleWipe.Get();             // over the thank you page; the main menu pops it open
        wipe.SetBars(0f);
        yield return wipe.Cover(0.8f);
        if (button != null) button.Remove();
        Object.Destroy(canvas.gameObject);
        if (mc != null) Object.Destroy(mc);
    }

    // The logo exactly as on the main menu: Jersey 10, white, the ink outline and a soft shadow.
    internal static Text Logo(Transform parent, Vector2 at)
    {
        Text title = UIKit.Text("Logo", parent, "OCEANUS", 220, Color.white);
        title.font = UIKit.TitleFont();
        UIKit.Center(title.rectTransform, new Vector2(1700f, 230f), at);
        Outline outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = UIKit.Ink; outline.effectDistance = new Vector2(6f, -6f);
        Shadow shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f); shadow.effectDistance = new Vector2(10f, -10f);
        return title;
    }

    // ------------------------------------------------------------------ title and closing cards
    static IEnumerator Opening(Transform parent)
    {
        RectTransform box = UIKit.Rect("Opening", parent);
        UIKit.Stretch(box);
        CanvasGroup group = box.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Text line = UIKit.Text("Line", box, "Everything in this game is happening in the real ocean.", 30, Color.white);
        UIKit.Center(line.rectTransform, new Vector2(1700f, 50f), new Vector2(0f, 0f));
        yield return FadeGroup(group, 0f, 1f, 1.6f);
        yield return Wait(3.4f);
        yield return FadeGroup(group, 1f, 0f, 1.2f);
        Object.Destroy(box.gameObject);
        yield return Wait(0.5f);
    }

    static IEnumerator Closing(Transform parent)
    {
        yield return Wait(0.2f);
        RectTransform box = UIKit.Rect("Closing", parent);
        UIKit.Stretch(box);
        CanvasGroup group = box.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Logo(box, new Vector2(0f, 310f));
        Text thanks = UIKit.Text("Thanks", box, "THANK YOU FOR PLAYING", 34, Color.white);
        UIKit.Center(thanks.rectTransform, new Vector2(1700f, 50f), new Vector2(0f, 440f));
        Text line = UIKit.Text("Line", box, "What will YOU do?", 30, Color.white);
        UIKit.Center(line.rectTransform, new Vector2(1700f, 50f), new Vector2(0f, 170f));
        mc = Picture("mc", true);                       // the main character, framed in the ink outline
        if (mc != null)
        {
            Vector2 size = new Vector2(980f, 980f * mc.height / mc.width), at = new Vector2(0f, -170f);
            Image border = UIKit.Image("Frame", box, UIKit.Ink);
            UIKit.Center(border.rectTransform, size + new Vector2(14f, 14f), at);
            RawImage face = UIKit.Rect("Face", box).gameObject.AddComponent<RawImage>();
            face.texture = mc;
            face.raycastTarget = false;
            UIKit.Center(face.rectTransform, size, at);
        }
        yield return FadeGroup(group, 0f, 1f, 1f);
        yield return Wait(ThanksSeconds);               // and it stays up: the wipe covers it
    }

    static IEnumerator FadeGroup(CanvasGroup group, float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            if (Skipped()) break;
            yield return null;
        }
        group.alpha = to;
    }

    // ------------------------------------------------------------------ one topic
    class Photo { public RawImage image; public Texture2D tex; public float age, drift; }

    static IEnumerator Show(Transform parent, Card card, bool pictureLeft)
    {
        RectTransform root = UIKit.Rect("Card", parent);
        UIKit.Stretch(root);
        CanvasGroup rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;

        float side = pictureLeft ? -1f : 1f;

        // the picture frame
        RectTransform frame = UIKit.Rect("Frame", root);
        UIKit.Center(frame, Frame, new Vector2(side * 480f, 0f));
        frame.gameObject.AddComponent<RectMask2D>();

        // the words, vertically centred in their column
        RectTransform column = UIKit.Rect("Words", root);
        const float ColumnW = 740f;
        UIKit.Center(column, new Vector2(ColumnW, 800f), new Vector2(-side * 490f, 0f));
        CanvasGroup wordsGroup = column.gameObject.AddComponent<CanvasGroup>();
        wordsGroup.alpha = 0f;
        var parts = new List<RectTransform>();
        var gaps = new List<float>();
        Text title = UIKit.Text("Title", column, card.kind + "  /  " + card.title, 30, Color.white, TextAnchor.UpperLeft, true);
        title.lineSpacing = 1.2f;
        Place(title, ColumnW, parts, gaps, 22f);
        Text body = UIKit.Text("Body", column, card.body, 22, new Color(1f, 1f, 1f, 0.82f), TextAnchor.UpperLeft, true);
        body.lineSpacing = 1.5f;
        Place(body, ColumnW, parts, gaps, 24f);
        if (!string.IsNullOrEmpty(card.source))
        {
            Text source = UIKit.Text("Source", column, "Source: " + card.source, 16, Dim, TextAnchor.UpperLeft, true);
            Place(source, ColumnW, parts, gaps, 0f);
        }
        float total = 0f;
        for (int i = 0; i < parts.Count; i++) total += parts[i].sizeDelta.y + gaps[i];
        total -= gaps[gaps.Count - 1];
        float y = total * 0.5f;
        for (int i = 0; i < parts.Count; i++)
        {
            parts[i].anchoredPosition = new Vector2(0f, y - 400f);       // the column's own top is at +400
            y -= parts[i].sizeDelta.y + gaps[i];
        }

        // run the card
        float length = Mathf.Max(MinCardSeconds, card.pictures.Length * PictureSeconds);
        var photos = new List<Photo>();
        float nextPicture = 0f, elapsed = 0f;
        int shown = 0;
        float dir = pictureLeft ? 1f : -1f;
        while (elapsed < length && !Skipped())
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            rootGroup.alpha = Mathf.Clamp01(elapsed / 0.6f) * Mathf.Clamp01((length - elapsed) / Fade);
            float textIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.5f) / 1.4f));
            wordsGroup.alpha = textIn;
            column.anchoredPosition = new Vector2(-side * 490f, (1f - textIn) * -26f);

            if (elapsed >= nextPicture && shown < card.pictures.Length)
            {
                Photo p = Load(frame, card.pictures[shown], shown % 2 == 0 ? dir : -dir);
                if (p != null) photos.Add(p);
                shown++;
                nextPicture += PictureSeconds;
            }
            for (int i = photos.Count - 1; i >= 0; i--)
            {
                Photo p = photos[i];
                p.age += dt;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p.age / Fade));
                p.image.color = new Color(1f, 1f, 1f, a);
                p.image.uvRect = Cover(p.tex, 1f + 0.09f * Mathf.Clamp01(p.age / (PictureSeconds + 3f)), p.drift * (Mathf.Clamp01(p.age / (PictureSeconds + 3f)) - 0.5f) * 2f);
                // once a newer picture has fully faded in over it, the old one goes
                if (i < photos.Count - 1 && photos[i + 1].age > Fade) { Destroy(p); photos.RemoveAt(i); }
            }
            yield return null;
        }
        if (Skipped()) rootGroup.alpha = 0f;
        foreach (Photo p in photos) Destroy(p);
        Object.Destroy(root.gameObject);
    }

    static void Place(Text text, float width, List<RectTransform> parts, List<float> gaps, float gapAfter)
    {
        RectTransform rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(width, 10f);
        float h = text.preferredHeight;
        rt.sizeDelta = new Vector2(width, h);
        parts.Add(rt); gaps.Add(gapAfter);
    }

    // `smooth`: with mipmaps, for a picture shown much smaller than it is (the dotted shading would shimmer).
    static Texture2D Picture(string name, bool smooth = false)
    {
        TextAsset data = Resources.Load<TextAsset>("Credits/" + name);
        if (data == null) { Debug.LogWarning("Credits: missing picture " + name); return null; }
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGB24, smooth)
            { filterMode = smooth ? FilterMode.Trilinear : FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        if (!tex.LoadImage(data.bytes)) { Object.Destroy(tex); return null; }
        Resources.UnloadAsset(data);
        return tex;
    }

    static Photo Load(RectTransform frame, string name, float drift)
    {
        Texture2D tex = Picture(name);
        if (tex == null) return null;
        RawImage image = UIKit.Rect("Photo " + name, frame).gameObject.AddComponent<RawImage>();
        image.texture = tex;
        image.raycastTarget = false;
        UIKit.Stretch(image.rectTransform);
        image.color = new Color(1f, 1f, 1f, 0f);
        return new Photo { image = image, tex = tex, drift = drift };
    }

    static void Destroy(Photo p)
    {
        if (p.image != null) Object.Destroy(p.image.gameObject);
        if (p.tex != null) Object.Destroy(p.tex);
    }

    // The part of the picture that fills the frame (cropped, not squashed), zoomed in a little and drifted sideways.
    static Rect Cover(Texture2D tex, float zoom, float pan)
    {
        float picture = tex.width / (float)tex.height, frame = Frame.x / Frame.y;
        float w = 1f, h = 1f;
        if (picture > frame) w = frame / picture; else h = picture / frame;
        w /= zoom; h /= zoom;
        float x = (1f - w) * 0.5f + pan * (1f - w) * 0.5f;
        float y = (1f - h) * 0.5f - pan * (1f - h) * 0.4f;
        return new Rect(Mathf.Clamp(x, 0f, 1f - w), Mathf.Clamp(y, 0f, 1f - h), w, h);
    }
}
