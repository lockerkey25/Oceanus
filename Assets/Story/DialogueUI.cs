using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The visual-novel dialogue box: a pixel water bubble along the bottom with a name plate, text that
// types out, a bobbing arrow when it's waiting, and choice bubbles above it.
//   Space / Enter / click : finish the line, then go on
//   W S / arrows / mouse  : pick a choice; Space / Enter / click (or 1, 2, 3) to take it
// A speaker with a voice (DialogueVoice) sounds out the text as it types.
// Art: Resources/Dialogue/box, namebox, choice, choice_selected, arrow (drawn at 1/5 size).
public class DialogueUI : MonoBehaviour
{
    public float charsPerSecond = 45f;
    // The main character's plate (and soul) on the left and everyone else's on the right, the other way round from
    // usual: for a scene that has them standing that way.
    [System.NonSerialized] public bool mainOnLeft;
    // Above 0: no input. Each box types out, stays this many seconds and goes on by itself (a cutscene's line).
    [System.NonSerialized] public float autoAdvance;
    [System.NonSerialized] public System.Action Typed;     // once, the moment the next line has been said in full (before the player presses on)
    [System.NonSerialized] public bool Doubled;            // the next line only: a second blip is laid under each (a yell over noise)
    bool doubling;
    public Color textColor = new Color(0.05f, 0.08f, 0.32f, 1f);

    const float Px = 5f;                       // screen pixels (at 1920x1080) per art pixel
    const float BoxPx = 4f;                    // the box and its name plate are drawn smaller than the rest
    Canvas canvas;
    RectTransform root, namePlate, arrow, choiceRoot;
    RawImage namePlateImage;
    RectTransform mcBall;                   // the main character's little soul under their name, so it is plain who that is
    Text nameText, body, popup;
    Vector2 popupAt;
    AudioSource mouth;
    readonly Dictionary<string, DialogueVoice> voices = new Dictionary<string, DialogueVoice>();
    float pausedAt = -10f;

    class Choice { public RectTransform rt; public Image face; public Text label; }
    readonly List<Choice> choices = new List<Choice>();
    Texture2D choiceTex, choiceSelectedTex;
    Sprite choiceSprite, choiceSelectedSprite;
    Texture2D nameTex, nameOrangeTex;                   // the name plate, and the same plate in the main character's orange     // the same art, sliced so the choices can be short

    bool flat;                                  // the shorter box (Dialogue/box_flat)
    float arrowY = 55f;

    public static DialogueUI Create(Transform parent, bool flat = false)
    {
        DialogueUI ui = new GameObject("Dialogue").AddComponent<DialogueUI>();
        ui.transform.SetParent(parent, false);
        ui.flat = flat && Resources.Load<Texture2D>("Dialogue/box_flat") != null;
        ui.Build();
        return ui;
    }

    // A copy of a picture in the main character's colours. outlineOnly: only the dark blue outline changes (to the soul's
    // yellowish orange); otherwise the whole picture goes orange (light fill, dark orange outline).
    static Texture2D Recolor(Texture2D src, bool outlineOnly)
    {
        if (src == null) return null;
        Texture2D t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[src.width * src.height];
        Color32[] from;
        try { from = src.GetPixels32(); }
        catch { return src; }                                        // not readable: keep the original
        for (int i = 0; i < px.Length; i++)
        {
            Color c = from[i];
            float lum = (c.r + c.g + c.b) / 3f;
            bool outline = c.r < 0.34f && c.b > 0.45f && lum < 0.5f;
            if (outlineOnly) px[i] = outline ? new Color(1f, 0.72f, 0.2f, c.a) : c;
            else px[i] = Color.Lerp(new Color(0.78f, 0.38f, 0.08f, c.a), new Color(1f, 0.88f, 0.55f, c.a), Mathf.Clamp01((lum - 0.2f) / 0.7f));
        }
        t.SetPixels32(px); t.Apply();
        return t;
    }

    static Texture2D Art(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("Dialogue/" + name);
        if (t != null) t.filterMode = FilterMode.Point;
        return t;
    }

    RawImage Picture(string name, Transform parent, Texture2D tex, float px = Px)
    {
        RawImage image = UIKit.Rect(name, parent).gameObject.AddComponent<RawImage>();
        image.texture = tex;
        image.raycastTarget = false;
        if (tex != null) image.rectTransform.sizeDelta = new Vector2(tex.width * px, tex.height * px);
        return image;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 position)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
    }

    void Build()
    {
        mouth = gameObject.AddComponent<AudioSource>();
        mouth.playOnAwake = false;
        canvas = UIKit.NewCanvas("Dialogue Canvas", 300, transform);
        RawImage box = Picture("Box", canvas.transform, Art(flat ? "box_flat" : "box"), BoxPx);
        if (flat) arrowY = 40f; else arrowY = 44f;
        root = box.rectTransform;
        Place(root, new Vector2(0.5f, 0f), new Vector2(0f, 30f + root.sizeDelta.y * 0.5f));

        body = UIKit.Text("Body", root, "", 26, textColor, TextAnchor.UpperLeft, true);
        body.supportRichText = true;
        body.lineSpacing = 1.35f;
        RectTransform b = body.rectTransform;
        b.anchorMin = Vector2.zero; b.anchorMax = Vector2.one;
        b.offsetMin = new Vector2(72f, flat ? 22f : 30f); b.offsetMax = new Vector2(-72f, flat ? -48f : -68f);

        nameTex = Art("namebox");
        nameOrangeTex = Recolor(nameTex, false);
        RawImage plate = Picture("Name Plate", root, nameTex, BoxPx);
        namePlate = plate.rectTransform;
        namePlateImage = plate;
        Place(namePlate, new Vector2(0f, 1f), new Vector2(60f + namePlate.sizeDelta.x * 0.5f, -6f));
        nameText = UIKit.Text("Name", namePlate, "", 26, textColor);
        UIKit.Stretch(nameText.rectTransform);

        Image ball = UIKit.Image("Spirit Under Name", namePlate, Color.white);
        ball.sprite = Spirit.PortraitSprite();                                       // solid, with the blue ring
        mcBall = ball.rectTransform;
        UIKit.Center(mcBall, new Vector2(52f, 52f), new Vector2(98f, -50f));         // the box art's own pixel size
        mcBall.gameObject.SetActive(false);

        arrow = Picture("Arrow", root, Art("arrow")).rectTransform;
        Place(arrow, new Vector2(1f, 0f), new Vector2(-64f, arrowY));
        arrow.gameObject.SetActive(false);

        choiceRoot = UIKit.Rect("Choices", canvas.transform);
        UIKit.Stretch(choiceRoot);
        choiceTex = Art("choice");
        choiceSelectedTex = Art("choice_selected");
        if (choiceSelectedTex != null) choiceSelectedTex = Recolor(choiceSelectedTex, true);       // hovered: the outline turns the soul's yellowish orange
        if (choiceTex != null)
        {
            // 1 art pixel = Px canvas units; the 15 pixel caps at either end keep their shape however wide it is drawn
            choiceSprite = Sprite.Create(choiceTex, new Rect(0, 0, choiceTex.width, choiceTex.height), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect, new Vector4(15, 5, 15, 5));
            choiceSelectedSprite = Sprite.Create(choiceSelectedTex, new Rect(0, 0, choiceSelectedTex.width, choiceSelectedTex.height), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect, new Vector4(15, 5, 15, 5));
        }

        popup = UIKit.Text("Karma Popup", canvas.transform, "", 22, new Color(1f, 0.86f, 0.32f, 0f), TextAnchor.MiddleRight);
        Outline o = popup.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink; o.effectDistance = new Vector2(2f, -2f);
        popup.rectTransform.anchorMin = popup.rectTransform.anchorMax = new Vector2(1f, 0.5f);      // like the choices
        popup.rectTransform.pivot = new Vector2(1f, 0.5f);
        popup.rectTransform.sizeDelta = new Vector2(400f, 40f);
        popupAt = new Vector2(-52f, 30f + root.sizeDelta.y + 46f - 540f);

        root.gameObject.SetActive(false);
    }

    public void Hide() { ClearTips(); root.gameObject.SetActive(false); }

    // ------------------------------------------------------------------ <tip=...> words: underlined, explained on hover
    class TipSpan { public int from, to; public string words; public RectTransform line, box; }
    readonly List<TipSpan> tipSpans = new List<TipSpan>();

    void ClearTips()
    {
        foreach (TipSpan t in tipSpans)
        {
            if (t.line != null) Destroy(t.line.gameObject);
            if (t.box != null) Destroy(t.box.gameObject);
        }
        tipSpans.Clear();
    }

    // The tips in the letters at..at+length of the line (an underline for each, and its box waiting hidden).
    void BuildTips(StyledText line, int at, int length)
    {
        ClearTips();
        if (at < 0 || !line.HasTips) return;
        for (int i = at; i < at + length;)
        {
            string words = line.TipAt(i);
            if (words == null) { i++; continue; }
            int j = i + 1;
            while (j < at + length && line.TipAt(j) == words) j++;
            var span = new TipSpan { from = i - at, to = j - at - 1, words = words };

            Image under = UIKit.Image("Underline", body.rectTransform, textColor);
            under.raycastTarget = false;
            span.line = under.rectTransform;
            span.line.anchorMin = span.line.anchorMax = body.rectTransform.pivot;      // verts are measured from the pivot
            span.line.pivot = new Vector2(0f, 0.5f);
            under.gameObject.SetActive(false);

            Vector2 size = new Vector2(words.Length * 17f + 56f, 58f);                 // the pixel font is about 17 px a letter at size 18
            Image face = UIKit.Box("Tip", canvas.transform, size, Vector2.zero, new Color(0.86f, 0.95f, 1f, 1f), 4f, out Image border);
            border.raycastTarget = false; face.raycastTarget = false;
            Text label = UIKit.Text("Words", face.rectTransform, words, 18, textColor, TextAnchor.MiddleCenter);
            label.raycastTarget = false;
            UIKit.Stretch(label.rectTransform);
            span.box = border.rectTransform;
            span.box.gameObject.SetActive(false);
            tipSpans.Add(span);
            i = j;
        }
    }

    // Each frame: the underlines under the letters shown so far, and the box over the word the mouse is on. The letters'
    // places come from the text generator (one frame behind at worst).
    void TickTips(string chunk, int shown)
    {
        if (tipSpans.Count == 0) return;
        IList<UIVertex> verts = body.cachedTextGenerator.verts;
        float scale = Mathf.Max(0.01f, body.pixelsPerUnit);
        Vector2 mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
        foreach (TipSpan t in tipSpans)
        {
            // The generator makes a quad for every letter but none for spaces and line breaks: count only the letters before.
            int first = 0, last = -1;
            for (int k = 0; k < chunk.Length && k <= t.to; k++)
            {
                if (char.IsWhiteSpace(chunk[k])) continue;
                if (k < t.from) first++;
                last++;
            }
            bool ok = shown > t.to && last >= first && verts.Count >= (last + 1) * 4;
            t.line.gameObject.SetActive(ok);
            if (!ok) { t.box.gameObject.SetActive(false); continue; }
            float x0 = verts[first * 4].position.x / scale, x1 = verts[last * 4 + 2].position.x / scale;
            float top = verts[first * 4].position.y / scale, bottom = verts[first * 4 + 2].position.y / scale;
            t.line.anchoredPosition = new Vector2(x0, bottom - 3f);
            t.line.sizeDelta = new Vector2(Mathf.Max(2f, x1 - x0), 3f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(body.rectTransform, mouse, null, out Vector2 at);
            bool over = at.x >= x0 - 6f && at.x <= x1 + 6f && at.y >= bottom - 10f && at.y <= top + 8f;
            t.box.gameObject.SetActive(over);
            if (over) t.box.position = body.rectTransform.TransformPoint(new Vector3((x0 + x1) * 0.5f, top + 54f, 0f));
        }
    }

    // The canvas's sorting order (300 unless changed), for a talk over something drawn higher.
    public void SetOrder(int order) => canvas.sortingOrder = order;

    // How far the box sits above the bottom of the screen (30 unless moved).
    public void SetBottom(float y) => root.anchoredPosition = new Vector2(0f, y + root.sizeDelta.y * 0.5f);


    // True while the game is paused, and for a moment after, so the key that closed the pause menu
    // doesn't also advance the dialogue.
    bool Paused
    {
        get
        {
            if (Time.timeScale <= 0f) pausedAt = Time.unscaledTime;
            return Time.unscaledTime - pausedAt < 0.2f;
        }
    }

    static bool Confirm()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
               (mouse != null && mouse.leftButton.wasPressedThisFrame);
    }

    DialogueVoice VoiceOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!voices.TryGetValue(id, out DialogueVoice v)) voices[id] = v = DialogueVoice.For(id);
        return v;
    }

    // Shows one box of text and waits for the player. speaker null or empty = no name plate.
    // voiceId: whose voice sounds it out (the speaker's name in the script), or null for none.
    public IEnumerator Say(string speaker, string text, string voiceId = null)
    {
        root.gameObject.SetActive(true);
        doubling = Doubled;
        Doubled = false;
        bool mine = voiceId == "mc" || voiceId == "MC";
        body.rectTransform.offsetMax = new Vector2(mine && !mainOnLeft ? -170f : -72f, body.rectTransform.offsetMax.y);    // his words stop short of the ball
        body.rectTransform.offsetMin = new Vector2(mine && mainOnLeft ? 170f : 72f, body.rectTransform.offsetMin.y);
        StyledText line = StyledText.Parse(PlayerName.Fill(text));     // {name}, and any marked words
        if (CutsceneRun.Fast)
        {   // the cutscene is being skipped: no box waits for a click. The last words stay up, so a choice that follows has its question.
            bool named = !string.IsNullOrEmpty(speaker);
            namePlate.gameObject.SetActive(named);
            nameText.text = named ? speaker : "";
            body.fontStyle = named ? FontStyle.Normal : FontStyle.Italic;
            arrow.gameObject.SetActive(false);
            List<string> parts = Chunks(line);
            body.text = parts.Count > 0 ? parts[parts.Count - 1] : "";
            yield break;
        }
        int cursor = 0;
        foreach (string chunk in Chunks(line))
        {
            if (CutsceneRun.Fast) yield break;
            int at = line.plain.IndexOf(chunk, cursor, System.StringComparison.Ordinal);
            if (at >= 0) cursor = at + chunk.Length;
            yield return SayOne(speaker, chunk, voiceId, line, at);
        }
    }

    const int BigSize = 34, BigChoiceSize = 24;      // <big> words, in the box and in a choice

    // A long speech is cut into boxes that each fit: at sentence ends where it can, between words where it must.
    List<string> Chunks(StyledText line)
    {
        string text = line.plain;
        int cursor = 0;
        var result = new List<string>();
        Canvas.ForceUpdateCanvases();
        Vector2 size = body.rectTransform.rect.size;
        if (size.x < 50f || size.y < 20f || string.IsNullOrEmpty(text)) { result.Add(text); return result; }
        TextGenerationSettings settings = body.GetGenerationSettings(new Vector2(size.x, 0f));
        float scale = body.pixelsPerUnit;
        bool Fits(string t)
        {   // measured with its marks: bold and big words take more room
            int at = text.IndexOf(t, cursor, System.StringComparison.Ordinal);
            string rich = at >= 0 ? line.Rich(at, at + t.Length, int.MaxValue, BigSize) : t;
            return body.cachedTextGeneratorForLayout.GetPreferredHeight(rich, settings) / scale <= size.y;
        }
        if (Fits(text)) { result.Add(text); return result; }
        var pieces = new List<string>();               // sentences, then words for any sentence too long for a box alone
        foreach (string sentence in SplitSentences(text))
        {
            if (Fits(sentence)) { pieces.Add(sentence); continue; }
            foreach (string word in sentence.Split(' ')) if (word.Length > 0) pieces.Add(word + " ");
        }
        string current = "";
        foreach (string piece in pieces)
        {
            string trial = current + piece;
            if (current.Length > 0 && !Fits(trial.TrimEnd())) { result.Add(current.TrimEnd()); cursor += current.Length; current = piece; }
            else current = trial;
        }
        if (current.Trim().Length > 0) result.Add(current.TrimEnd());
        return result;
    }

    static IEnumerable<string> SplitSentences(string text)
    {
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            bool end = (text[i] == '.' || text[i] == '!' || text[i] == '?') && (i + 1 >= text.Length || text[i + 1] == ' ' || text[i + 1] == '\n');
            if (!end) continue;
            while (i + 1 < text.Length && (text[i + 1] == '.' || text[i + 1] == ' ' || text[i + 1] == '\n')) i++;
            yield return text.Substring(start, i + 1 - start);
            start = i + 1;
        }
        if (start < text.Length) yield return text.Substring(start);
    }

    // text: the plain letters of this box; at: where they start in the whole line (-1: show them unmarked).
    IEnumerator SayOne(string speaker, string text, string voiceId, StyledText line, int at)
    {
        string Rich(int typed) => at >= 0 ? line.Rich(at, at + text.Length, at + typed, BigSize)
                                          : text.Substring(0, typed) + "<color=#00000000>" + text.Substring(typed) + "</color>";
        bool named = !string.IsNullOrEmpty(speaker);
        namePlate.gameObject.SetActive(named);
        nameText.text = named ? speaker : "";
        bool mc = voiceId == "mc" || voiceId == "MC";
        if (namePlate != null)
        {   // the main character's plate sits on the right of the box, everyone else's on the left (mainOnLeft swaps)
            float half = namePlate.sizeDelta.x * 0.5f;
            bool onRight = mc != mainOnLeft;
            Place(namePlate, new Vector2(onRight ? 1f : 0f, 1f), new Vector2(onRight ? -(60f + half) : 60f + half, -6f));
        }
        if (namePlateImage != null) namePlateImage.texture = (voiceId == "mc" || voiceId == "MC") && nameOrangeTex != null ? nameOrangeTex : nameTex;   // his name plate is orange
        mcBall.gameObject.SetActive(named && mc);
        body.fontStyle = named ? FontStyle.Normal : FontStyle.Italic;
        arrow.gameObject.SetActive(false);

        BuildTips(line, at, text.Length);

        // Type it out. The rest is already laid out but invisible, so words don't jump between lines.
        DialogueVoice voice = VoiceOf(voiceId);
        float speed = voice != null ? voice.style.charsPerSecond : charsPerSecond;
        bool acting = false;                    // inside *asterisks*: not spoken
        bool shouted = IsShout(text);           // ALL CAPS: said loudly
        float shown = 0f, rest = 0f;
        int stressed = -1;                      // the italic word whose beat has been given
        yield return null;   // let the press that ended the last box go by
        while (shown < text.Length)
        {
            if (CutsceneRun.Fast) { mouth.Stop(); yield break; }       // skipped while this box was being typed
            if (!Paused)
            {
                if (autoAdvance <= 0f && Confirm()) { mouth.Stop(); break; }
                if (rest > 0f) rest -= Time.deltaTime;
                else
                {
                    int from = (int)shown;
                    // <i> words are said with weight: a beat before them, and slower through them.
                    float weight = at >= 0 && from < text.Length && line.IsItalic(at + from) ? 0.5f : 1f;
                    shown = Mathf.Min(text.Length, shown + speed * weight * Time.deltaTime);
                    if (at >= 0)
                        for (int i = from; i < (int)shown && i < text.Length; i++)
                            if (i != stressed && line.IsItalic(at + i) && (i == 0 || !line.IsItalic(at + i - 1)))
                            {
                                stressed = i;
                                shown = i;
                                rest = 0.14f;
                                break;
                            }
                    for (int i = from; voice != null && i < (int)shown; i++)
                    {
                        if (text[i] == '*') acting = !acting;
                        else if (!acting && char.IsLetterOrDigit(text[i])) voice.Speak(mouth, shouted, doubling);
                        float pause = voice.RestAfter(text, i);
                        if (pause > 0f) { shown = i + 1; rest = pause; }
                    }
                }
            }
            int n = Mathf.Min(text.Length, (int)shown);
            body.text = Rich(n);
            TickTips(text, n);
            BobBall();
            yield return null;
        }
        body.text = Rich(text.Length);
        if (Typed != null) { System.Action fire = Typed; Typed = null; fire(); }
        yield return null;

        if (autoAdvance > 0f)
        {
            for (float t = 0f; t < autoAdvance && !CutsceneRun.Fast; t += Time.deltaTime) { BobBall(); yield return null; }
            yield break;                        // no arrow and no click sound: nothing was asked of the player
        }

        arrow.gameObject.SetActive(true);
        while (!CutsceneRun.Fast && (Paused || !Confirm()))
        {
            arrow.anchoredPosition = new Vector2(-64f, arrowY + Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f)) * Px);
            TickTips(text, text.Length);
            BobBall();
            yield return null;
        }
        ClearTips();
        AudioManager.Sfx("ui_select", 0.35f, 0.08f);
        arrow.gameObject.SetActive(false);
    }

    // Four or more letters and not one of them lower case.
    static bool IsShout(string text)
    {
        int letters = 0;
        foreach (char c in text)
        {
            if (char.IsLower(c)) return false;
            if (char.IsUpper(c)) letters++;
        }
        return letters >= 4;
    }

    void BobBall() => mcBall.anchoredPosition = new Vector2(mainOnLeft ? -98f : 98f, -50f + Mathf.Sin(Time.unscaledTime * 2.4f) * 3f);

    // Shows the choices over the box (which keeps the last line) and returns the one picked.
    public IEnumerator Choose(IList<string> given, System.Action<int> picked)
    {
        CutsceneRun.Hold(true);                          // a skipped cutscene stops here, at normal speed: the answer is the player's

        // The answers sit in the order the script gives them (first at the top, last nearest the box); the scripts put the
        // longest last, and "I'm sorry." second where it is offered.
        var order = new List<int>();
        for (int i = 0; i < given.Count; i++) order.Add(i);
        var options = new List<string>();
        var marked = new List<string>();                                  // the same with their marked words as rich text
        foreach (int i in order)
        {
            StyledText answer = StyledText.Parse(PlayerName.Fill(given[i]));
            options.Add(answer.plain);
            marked.Add(answer.Rich(0, answer.plain.Length, int.MaxValue, BigChoiceSize));
        }
        foreach (Choice c in choices) Destroy(c.rt.gameObject);
        choices.Clear();
        // Like Genshin's: a short stack at the right of the screen, nothing it answers covered. Each box is as wide as its words
        // need (so none overflow), the longest ones taking two lines; the stack sits right on top of the dialogue box.
        const float Height = 74f, TallHeight = 108f, Gap = 14f, MaxWidth = 760f, Right = -40f;
        float bottomFromScreenBottom = 30f + root.sizeDelta.y + 26f;              // just above the box
        float y = bottomFromScreenBottom - 540f;                                  // anchored to the screen's middle
        var heights = new float[options.Count]; var widths = new float[options.Count];
        for (int i = 0; i < options.Count; i++)
        {
            float oneLine = options[i].Length * 18f * 0.95f + 130f;               // the pixel font is about 17 px a letter at size 18
            bool two = oneLine > MaxWidth;
            widths[i] = two ? MaxWidth : Mathf.Max(300f, oneLine);
            heights[i] = two ? TallHeight : Height;
        }
        for (int i = options.Count - 1; i >= 0; i--)                              // last option lowest, the rest piled above it
        {
            Image face = UIKit.Image("Choice", choiceRoot, Color.white);
            face.sprite = choiceSprite;
            face.type = Image.Type.Sliced;
            RectTransform fr = face.rectTransform;
            fr.anchorMin = fr.anchorMax = new Vector2(1f, 0.5f);
            fr.pivot = new Vector2(1f, 0f);
            fr.sizeDelta = new Vector2(widths[i], heights[i]);
            fr.anchoredPosition = new Vector2(Right, y);
            y += heights[i] + Gap;
            Text label = UIKit.Text("Label", fr, marked[i], 18, textColor, TextAnchor.MiddleCenter, true);
            label.supportRichText = true;
            label.lineSpacing = 1.15f;
            UIKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(52f, 6f); label.rectTransform.offsetMax = new Vector2(-52f, -6f);
            choices.Insert(0, new Choice { rt = fr, face = face, label = label });
        }
        popupAt = new Vector2(Right - 12f, y + 14f);                   // the karma it earns shows just over this stack

        int selected = 0;
        float opened = Time.unscaledTime;
        Vector2 lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        int result = -1;
        while (result < 0)
        {
            if (!Paused)
            {
                int before = selected;
                bool ready = Time.unscaledTime - opened > 0.35f;   // mashing Space can't pick by accident
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) selected = (selected + options.Count - 1) % options.Count;
                    if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) selected = (selected + 1) % options.Count;
                    if (ready && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) result = selected;
                    if (ready && kb.digit1Key.wasPressedThisFrame) result = 0;
                    if (ready && options.Count > 1 && kb.digit2Key.wasPressedThisFrame) result = 1;
                    if (ready && options.Count > 2 && kb.digit3Key.wasPressedThisFrame) result = 2;
                }
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    Vector2 pos = mouse.position.ReadValue();
                    for (int i = 0; i < choices.Count; i++)
                    {
                        if (!RectTransformUtility.RectangleContainsScreenPoint(choices[i].rt, pos, null)) continue;
                        if ((pos - lastMouse).sqrMagnitude > 0.01f) selected = i;
                        if (ready && mouse.leftButton.wasPressedThisFrame) { selected = i; result = i; }
                    }
                    lastMouse = pos;
                }
                if (selected != before) AudioManager.PlayHover();
            }
            for (int i = 0; i < choices.Count; i++)
            {
                bool on = i == selected;
                choices[i].face.sprite = on ? choiceSelectedSprite : choiceSprite;
                choices[i].rt.localScale = Vector3.one * (on ? 1.04f : 1f);
            }
            yield return null;
        }
        AudioManager.PlaySelect();
        foreach (Choice c in choices) Destroy(c.rt.gameObject);
        choices.Clear();
        CutsceneRun.Hold(false);
        picked(order[result]);
    }

    // "+1 KARMA", small, rising at the right just over where the answers were.
    public void Popup(string text) => StartCoroutine(PopupRoutine(text));

    IEnumerator PopupRoutine(string text)
    {
        popup.text = text;
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            popup.rectTransform.anchoredPosition = popupAt + new Vector2(0f, 36f * Mathf.Sqrt(t / 1.6f));
            Color c = popup.color; c.a = 1f - Mathf.Clamp01((t - 1.0f) / 0.6f); popup.color = c;
            yield return null;
        }
        popup.text = "";
    }
}
