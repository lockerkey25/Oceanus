using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// A visual lesson card: a title, one or two looping clips of the move, a line under each, and the keys, which go
// down when they do in the clip. Looks like the other tutorial cards (CardStyle). Several cards given together make
// a gallery: D / right / SPACE / click goes on, A / left goes back, both loop; ENTER goes on until every page has
// been seen, then it starts.
//
// The cards (titles, lines, which clips) are in Resources/Tutorials/cards.json: edit the words there (TutorialBook).
// The clips are sheets of frames, baked by Tools/make_tutorial_clips.py.
//   ClipCard card = ClipCard.Create(transform, 150, "nets");          // null if the card or a clip is missing
//   if (card != null) yield return card.Run();                        // pausing the game is the caller's job
// Runs on real time, so it plays while the game is paused for it.
//
// Review (OPTIONS > TUTORIALS) shows cards met before, word cards too, with an X; ESC or ENTER closes it any time.
public class ClipCard : MonoBehaviour
{
    [Serializable] class Info { public int cols, rows, frames; public float fps; public KeyTrack[] keys; }
    [Serializable] class KeyTrack { public string label; public int[] down; }     // down: from, to, from, to...

    class Cap { public KeyTrack track; public RectTransform rect; public Image rim, face; public float y; }
    class View { public Info info; public Texture2D sheet; public RawImage picture; public readonly List<Cap> caps = new List<Cap>(); }
    class Page { public RectTransform root; public readonly List<View> views = new List<View>(); }

    const int FrameW = 288, FrameH = 162;
    const float Top = 104f;                         // from the card's top edge to the clip

    readonly List<Page> pages = new List<Page>();
    readonly List<Image> dots = new List<Image>();
    readonly HashSet<int> seen = new HashSet<int>();
    CanvasGroup group;
    Text continueLabel;
    bool review, closeAsked;
    int page;
    float pageStarted;

    // order: the canvas's sorting order.
    public static ClipCard Create(Transform host, int order, params string[] ids) => Make(host, order, false, ids);

    // Cards met before, to read again (word cards too). Null if there are none to show.
    public static ClipCard Review(int order, params string[] ids) => Make(null, order, true, ids);

    static ClipCard Make(Transform host, int order, bool review, string[] ids)
    {
        if (ids == null || ids.Length == 0) return null;

        var specs = new List<TutorialBook.Card>();
        var infos = new List<Info[]>();
        var sheets = new List<Texture2D[]>();
        foreach (string id in ids)
        {
            TutorialBook.Card spec = TutorialBook.Get(id);
            if (spec == null || (!spec.HasClips && !review)) continue;
            int n = spec.HasClips ? spec.clips.Length : 0;
            var info = new Info[n];
            var sheet = new Texture2D[n];
            bool whole = true;
            for (int i = 0; i < n && whole; i++) whole = Load(spec.clips[i].sheet, out info[i], out sheet[i]);
            if (!whole) { foreach (Texture2D t in sheet) if (t != null) Destroy(t); continue; }
            specs.Add(spec);
            infos.Add(info);
            sheets.Add(sheet);
        }
        if (specs.Count == 0) return null;

        Canvas canvas = UIKit.NewCanvas("Clip Card " + specs[0].id, order, host);
        canvas.pixelPerfect = false;
        ClipCard card = canvas.gameObject.AddComponent<ClipCard>();
        card.group = canvas.gameObject.AddComponent<CanvasGroup>();
        card.group.alpha = 0f;
        card.group.blocksRaycasts = false;
        card.review = review;
        card.Build(canvas.transform, specs, infos, sheets);
        return card;
    }

    static bool Load(string name, out Info info, out Texture2D sheet)
    {
        info = null;
        sheet = null;
        TextAsset picture = Resources.Load<TextAsset>("Tutorials/" + name);
        TextAsset shape = Resources.Load<TextAsset>("Tutorials/" + name + "_info");
        if (picture == null || shape == null) { Debug.LogWarning("ClipCard: no clip '" + name + "' in Resources/Tutorials."); return false; }
        info = JsonUtility.FromJson<Info>(shape.text);
        if (info == null || info.cols < 1 || info.rows < 1 || info.frames < 1) return false;
        sheet = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (!sheet.LoadImage(picture.bytes, true)) { Destroy(sheet); sheet = null; return false; }
        sheet.filterMode = FilterMode.Point;
        sheet.wrapMode = TextureWrapMode.Clamp;
        return true;
    }

    void Build(Transform canvas, List<TutorialBook.Card> specs, List<Info[]> infos, List<Texture2D[]> sheets)
    {
        Image dim = UIKit.Image("Dim", canvas, CardStyle.Dim);
        UIKit.Stretch(dim.rectTransform);

        // One size for every page of a gallery, so it doesn't jump as it turns.
        bool two = false, keyed = false, clips = false;
        for (int p = 0; p < specs.Count; p++)
        {
            clips |= specs[p].HasClips;
            two |= specs[p].HasClips && specs[p].clips.Length > 1;
            keyed |= !specs[p].HasClips && specs[p].keys != null && specs[p].keys.Length > 0;
            foreach (Info i in infos[p]) keyed |= i.keys != null && i.keys.Length > 0;
        }
        int scale = two ? 2 : 3;
        float clipW = FrameW * scale, clipH = clips ? FrameH * scale : 320f;
        float width = two ? 1248f : 928f;
        float height = Top + clipH + (keyed ? 178f : 112f);
        Image panel = CardStyle.Panel(dim.rectTransform, new Vector2(width, height), Vector2.zero);

        for (int p = 0; p < specs.Count; p++)
        {
            Page made = new Page { root = UIKit.Rect("Page " + specs[p].id, panel.rectTransform) };
            UIKit.Stretch(made.root);
            float half = height * 0.5f;

            Text title = Words(made.root, "Title", specs[p].title, CardStyle.TitleSize, CardStyle.TitleColor);
            UIKit.Center(title.rectTransform, new Vector2(width - 40f, 60f), new Vector2(0f, half - 54f));

            if (!specs[p].HasClips) WordPage(made.root, specs[p], half - Top - clipH * 0.5f);
            for (int n = 0; n < infos[p].Length; n++)
            {
                float x = specs[p].clips.Length > 1 ? (n == 0 ? -304f : 304f) : 0f;
                float y = half - Top - clipH * 0.5f;
                Image frame = UIKit.Image("Frame", made.root, UIKit.Ink);
                UIKit.Center(frame.rectTransform, new Vector2(clipW + 8f, clipH + 8f), new Vector2(x, y));
                View view = new View { info = infos[p][n], sheet = sheets[p][n] };
                view.picture = UIKit.Rect("Clip", frame.rectTransform).gameObject.AddComponent<RawImage>();
                view.picture.texture = view.sheet;
                view.picture.raycastTarget = false;
                UIKit.Center(view.picture.rectTransform, new Vector2(clipW, clipH), Vector2.zero);

                Text caption = Words(made.root, "Caption", specs[p].clips[n].caption, CardStyle.BodySize, CardStyle.BodyColor);
                caption.lineSpacing = 1.5f;
                UIKit.Center(caption.rectTransform, new Vector2(clipW, 64f), new Vector2(x, half - Top - clipH - 40f));

                Keys(made.root, view, view.info.keys, x, half - Top - clipH - 104f);
                made.views.Add(view);
            }
            made.root.gameObject.SetActive(false);
            pages.Add(made);
        }

        ContinueIndicator indicator = ContinueIndicator.AddTo(panel.rectTransform, UIKit.PixelFont());
        continueLabel = indicator.GetComponentInChildren<Text>();
        if (review) CloseButton.Add(panel.rectTransform, () => closeAsked = true);

        if (pages.Count > 1)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                Image dot = UIKit.Image("Dot", panel.rectTransform, Color.white);
                UIKit.Center(dot.rectTransform, new Vector2(12f, 12f), new Vector2((i - (pages.Count - 1) * 0.5f) * 26f, -height * 0.5f + 31f));
                dots.Add(dot);
            }
            Text browse = Words(panel.rectTransform, "Browse", "A / D  BROWSE", 14, new Color(0.5f, 0.8f, 1f, 1f));
            browse.alignment = TextAnchor.MiddleLeft;
            RectTransform r = browse.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.sizeDelta = new Vector2(280f, 30f);
            r.anchoredPosition = new Vector2(22f, 16f);
        }
        Turn(0);
    }

    static Text Words(Transform parent, string name, string words, int size, Color color)
    {
        Text t = UIKit.Text(name, parent, words, size, color);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    // A card with no clip: its picture (if it has one), its words and its keys, about the middle of the page.
    void WordPage(RectTransform root, TutorialBook.Card spec, float middle)
    {
        bool hunger = spec.art == "hunger";
        CatalogEntry entry = string.IsNullOrEmpty(spec.picture) ? null : Catalog.Get(spec.picture);
        Sprite picture = entry != null ? Catalog.IconFor(entry) : null;
        bool shown = hunger || picture != null;
        bool keys = spec.keys != null && spec.keys.Length > 0;
        float y = middle + (shown ? -70f : keys ? 30f : 0f);

        if (hunger) HungerIndicator.Picture(root, new Vector2(0f, middle + 60f));
        else if (picture != null)
        {
            Image frame = UIKit.Image("Picture Frame", root, new Color(0.1f, 0.2f, 0.35f, 1f));
            UIKit.Center(frame.rectTransform, new Vector2(180f, 180f), new Vector2(0f, middle + 50f));
            Image art = UIKit.Image("Picture", frame.rectTransform, Catalog.IconTint(entry));
            UIKit.Stretch(art.rectTransform, 14f);
            art.sprite = picture;
            art.preserveAspect = true;
        }

        Text words = Words(root, "Words", spec.text ?? "", CardStyle.BodySize, CardStyle.BodyColor);
        words.horizontalOverflow = HorizontalWrapMode.Wrap;
        words.lineSpacing = 1.5f;
        UIKit.Center(words.rectTransform, new Vector2(860f, 130f), new Vector2(0f, string.IsNullOrEmpty(spec.text) ? y : y - (shown ? 20f : 0f)));

        if (!keys) return;
        var caps = new KeyTrack[spec.keys.Length];
        for (int i = 0; i < caps.Length; i++) caps[i] = new KeyTrack { label = spec.keys[i] };
        Keys(root, null, caps, 0f, string.IsNullOrEmpty(spec.text) ? y : y - (shown ? 100f : 80f));
    }

    // A row of keycaps: a cap over its shadow. With a view, they go down when its clip presses them.
    void Keys(RectTransform root, View view, KeyTrack[] keys, float centre, float y)
    {
        if (keys == null || keys.Length == 0) return;
        const float gap = 14f;
        float total = gap * (keys.Length - 1);
        foreach (KeyTrack k in keys) total += KeyWidth(k.label);
        float x = centre - total * 0.5f;
        foreach (KeyTrack k in keys)
        {
            float w = KeyWidth(k.label);
            Image shadow = UIKit.Image("Key Shadow", root, new Color(0.24f, 0.26f, 0.31f, 1f));
            UIKit.Center(shadow.rectTransform, new Vector2(w, 52f), new Vector2(x + w * 0.5f, y - 6f));
            Image rim = UIKit.Image("Key " + k.label, root, CardStyle.KeyOutline);
            UIKit.Center(rim.rectTransform, new Vector2(w, 52f), new Vector2(x + w * 0.5f, y));
            Image face = UIKit.Image("Fill", rim.rectTransform, CardStyle.KeyFace);
            UIKit.Stretch(face.rectTransform, 5f);
            Text label = Words(rim.rectTransform, "Label", k.label, CardStyle.BodySize, CardStyle.KeyLabel);
            UIKit.Stretch(label.rectTransform);
            if (view != null) view.caps.Add(new Cap { track = k, rect = rim.rectTransform, rim = rim, face = face, y = y });
            x += w + gap;
        }
    }

    static float KeyWidth(string label) => label.Length > 1 ? 160f : 56f;

    void Turn(int to)
    {
        page = (to % pages.Count + pages.Count) % pages.Count;
        for (int i = 0; i < pages.Count; i++) pages[i].root.gameObject.SetActive(i == page);
        for (int i = 0; i < dots.Count; i++) dots[i].color = i == page ? Color.white : new Color(0.5f, 0.7f, 0.9f, 0.4f);
        seen.Add(page);
        if (continueLabel != null)
        {
            if (review) continueLabel.text = "ENTER: CLOSE";
            else if (pages.Count > 1) continueLabel.text = seen.Count >= pages.Count ? "ENTER: START" : "ENTER: NEXT";
        }
        pageStarted = Time.unscaledTime;
        Animate();
    }

    void Update() => Animate();

    void Animate()
    {
        if (pages.Count == 0) return;
        float t = Time.unscaledTime - pageStarted;
        foreach (View s in pages[page].views)
        {
            Info info = s.info;
            int frame = (int)(t * info.fps) % info.frames;
            float w = 1f / info.cols, h = 1f / info.rows;
            s.picture.uvRect = new Rect(frame % info.cols * w, 1f - (frame / info.cols + 1) * h, w, h);   // sheet rows run downwards
            foreach (Cap c in s.caps)
            {
                bool down = false;
                int[] spans = c.track.down;
                for (int i = 0; spans != null && i + 1 < spans.Length; i += 2) down |= frame >= spans[i] && frame <= spans[i + 1];
                c.rect.anchoredPosition = new Vector2(c.rect.anchoredPosition.x, c.y - (down ? 6f : 0f));
                c.rim.color = down ? CardStyle.KeyOutlineDown : CardStyle.KeyOutline;
                c.face.color = down ? CardStyle.KeyFaceDown : CardStyle.KeyFace;
            }
        }
    }

    // Shows the card until the player is done with it, then takes it away.
    public IEnumerator Run()
    {
        if (!review) CatalogUI.CardOpened();         // the catalog toast waits until this card is gone
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
        Turn(0);
        yield return Fade(0f, 1f);

        float shown = Time.unscaledTime;
        while (true)
        {
            yield return null;
            if (review)
            {
                Keyboard keyboard = Keyboard.current;
                if (closeAsked) break;                // the X
                if (Time.unscaledTime - shown > 0.2f && keyboard != null &&
                    (keyboard.escapeKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame ||
                     keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) break;
                int turn = Browse(keyboard, Mouse.current);
                if (turn != 0 && pages.Count > 1) { Turn(page + turn); AudioManager.Sfx("ui_hover", 0.7f, 0.03f); }
                continue;
            }
            if (CatalogUI.SwallowsKeys) continue;
            if (pages.Count == 1)
            {
                if (Time.unscaledTime - shown > 0.8f && ContinueIndicator.Pressed()) break;
                continue;
            }
            // A gallery. Not while the pause menu has the game stopped: its keys are not for the card.
            if (Time.timeScale <= 0f) continue;
            Keyboard kb = Keyboard.current;
            int way = Browse(kb, Mouse.current);
            bool back = way < 0, on = way > 0;
            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            if (enter && seen.Count >= pages.Count && Time.unscaledTime - shown > 0.8f) break;
            if (!back && !on && !enter) continue;
            Turn(page + (back ? -1 : 1));
            AudioManager.Sfx("ui_hover", 0.7f, 0.03f);
        }

        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
        if (!review) CatalogUI.CardClosed();
        yield return Fade(1f, 0f);
        Destroy(gameObject);
        yield return null;                           // let that key press go by, so SPACE doesn't also dash
    }

    // -1 back, 1 on, 0 neither.
    static int Browse(Keyboard kb, Mouse mouse)
    {
        if (kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)) return -1;
        bool on = kb != null && (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) ||
                  mouse != null && mouse.leftButton.wasPressedThisFrame;
        return on ? 1 : 0;
    }

    IEnumerator Fade(float from, float to)
    {
        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / 0.2f);
            yield return null;
        }
        group.alpha = to;
    }

    void OnDestroy()
    {
        foreach (Page p in pages)
            foreach (View s in p.views)
                if (s.sheet != null) Destroy(s.sheet);
    }
}
