using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using LegacyInput = UnityEngine.Input;

// The panel the player types their name into: before a first story, and from OPTIONS > NAME.
//   type      : A-Z, 0-9, space, - and '       Backspace : delete
//   Enter     : done (empty = stay "YOU")      Esc or X  : leave without changing
// Clicking the box (or typing) puts a blinking caret in it; keys are heard either way.
// While it is up nothing else in the game hears the keyboard or mouse (W, S, F, Space and the rest are only
// letters here, and typing the dev code does not open the dev menu). So it reads the old Input class itself,
// which also gives the typed text as the keyboard layout means it, in the web build too.
// Enter, Esc and the buttons act when let go, so no key or button is still down when the game listens again.
public class NameEntry : MonoBehaviour
{
    static NameEntry current;
    public static bool IsOpen => current != null;

    const float FieldY = 20f;
    const float Settle = 0.15f;         // seconds before it listens, so the press that opened it types nothing

    Action<bool> finished;              // true: a name (or none) was saved. false: left as it was.
    string typed = "";
    float openedAt, wrongAt = -10f;
    bool enterDown, escDown, donePressed;
    RectTransform panel, field, done;
    Image doneFace, caret;
    Text entry, placeholder, count;
    bool focused;                       // the box was clicked: the caret shows even while it is empty
    float blinkAt;
    bool overDone;

    static readonly Color CountColor = new Color(0.6f, 0.82f, 1f, 0.9f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => current = null;     // domain reload is off

    public static void Show(string title, Action<bool> finished)
    {
        if (current != null) return;
        NameEntry e = new GameObject("Name Entry").AddComponent<NameEntry>();
        current = e;
        e.finished = finished;
        e.Build(title);
    }

    // Takes it down without saving or telling anyone (the screen under it is being put away).
    public static void Dismiss()
    {
        if (current == null) return;
        NameEntry e = current;
        e.finished = null;
        e.Close(false);
    }

    void Build(string title)
    {
        Canvas canvas = UIKit.NewCanvas("Name Entry Canvas", 650, transform);     // over the pause menu (600)
        Image dim = UIKit.Image("Dim", canvas.transform, new Color(0f, 0.02f, 0.06f, 0.72f));
        UIKit.Stretch(dim.rectTransform);

        Image face = UIKit.Box("Name Panel", canvas.transform, new Vector2(880f, 380f), Vector2.zero, UIKit.Navy, 8f, out Image border);
        panel = border.rectTransform;
        CloseButton x = CloseButton.Add(panel, () => Close(false), 56f, 18f);
        x.ownInput = true;

        // A long title is set smaller, so it stays clear of the X in the corner.
        Text head = UIKit.Text("Title", face.rectTransform, title, Mathf.Min(30, 720 / Mathf.Max(1, title.Length)), Color.white);
        UIKit.Center(head.rectTransform, new Vector2(820f, 50f), new Vector2(0f, 120f));

        Image box = UIKit.Box("Field", face.rectTransform, new Vector2(520f, 96f), new Vector2(0f, FieldY), Color.white, 5f, out Image edge);
        field = edge.rectTransform;
        placeholder = UIKit.Text("Placeholder", box.rectTransform, PlayerName.Unnamed, 36, new Color(0f, 0f, 0f, 0.22f));
        UIKit.Stretch(placeholder.rectTransform);
        entry = UIKit.Text("Entry", box.rectTransform, "", 36, Color.black);
        UIKit.Stretch(entry.rectTransform);
        caret = UIKit.Image("Caret", box.rectTransform, Color.black);
        UIKit.Center(caret.rectTransform, new Vector2(6f, 44f), Vector2.zero);

        count = UIKit.Text("Count", face.rectTransform, "", 16, CountColor, TextAnchor.MiddleRight);
        UIKit.Center(count.rectTransform, new Vector2(520f, 24f), new Vector2(0f, -48f));

        doneFace = UIKit.Box("Done", face.rectTransform, new Vector2(300f, 80f), new Vector2(0f, -118f), Color.white, 5f, out Image doneEdge);
        done = doneEdge.rectTransform;
        Text word = UIKit.Text("Label", doneFace.rectTransform, "DONE", 28, Color.black);
        UIKit.Stretch(word.rectTransform);

        typed = PlayerName.Saved;
        openedAt = Time.unscaledTime;
        Refresh();
        ReleaseDevices();
        InputSystem.onEvent += Swallow;
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
    }

    static void Swallow(InputEventPtr e, InputDevice device)
    {
        if (current != null && (device is Keyboard || device is Pointer)) e.handled = true;
    }

    // So nothing stays "held" because its release was swallowed.
    static void ReleaseDevices()
    {
        if (Keyboard.current != null) InputSystem.ResetDevice(Keyboard.current);
        if (Mouse.current != null) InputSystem.ResetDevice(Mouse.current);
    }

    void Update()
    {
        bool ready = Time.unscaledTime - openedAt >= Settle;
        if (ready) ReadText();

        if (ready && (LegacyInput.GetKeyDown(KeyCode.Return) || LegacyInput.GetKeyDown(KeyCode.KeypadEnter))) enterDown = true;
        if (ready && LegacyInput.GetKeyDown(KeyCode.Escape)) escDown = true;

        Vector2 mouse = LegacyInput.mousePosition;
        bool over = RectTransformUtility.RectangleContainsScreenPoint(done, mouse, null);
        if (over && !overDone) AudioManager.PlayHover();
        overDone = over;
        doneFace.color = over ? UIKit.Blue : Color.white;
        if (ready && over && LegacyInput.GetMouseButtonDown(0)) donePressed = true;
        if (ready && LegacyInput.GetMouseButtonDown(0) && RectTransformUtility.RectangleContainsScreenPoint(field, mouse, null)) Focus();

        if (enterDown && !LegacyInput.GetKey(KeyCode.Return) && !LegacyInput.GetKey(KeyCode.KeypadEnter)) { Close(true); return; }
        if (escDown && !LegacyInput.GetKey(KeyCode.Escape)) { Close(false); return; }
        if (donePressed && LegacyInput.GetMouseButtonUp(0))
        {
            donePressed = false;
            if (over) { Close(true); return; }
        }
        Animate();
    }

    void ReadText()
    {
        string input = LegacyInput.inputString;
        if (string.IsNullOrEmpty(input)) return;
        bool changed = false;
        foreach (char c in input)
        {
            if (c == '\b' || c == (char)127)
            {
                if (typed.Length > 0) { typed = typed.Substring(0, typed.Length - 1); changed = true; }
                continue;
            }
            if (char.IsControl(c) || (c >= '\uF700' && c <= '\uF8FF')) continue;   // Enter, Tab, arrow keys...
            char letter = c == '’' ? '\'' : char.ToUpperInvariant(c);
            if (!PlayerName.Allowed(letter)) { Wrong(); continue; }
            if (letter == ' ' && (typed.Length == 0 || typed[typed.Length - 1] == ' ')) continue;
            if (typed.Length >= PlayerName.MaxLength) { Wrong(); continue; }
            typed += letter;
            changed = true;
        }
        if (!changed) return;
        AudioManager.Sfx("ui_hover", 0.7f, 0.05f, 0.02f);          // the keys sound as they do against Oceanus
        Focus();
    }

    // The caret appears (and starts its blink lit, so it is seen at once and stays lit while typing).
    void Focus()
    {
        focused = true;
        blinkAt = Time.unscaledTime;
        Refresh();
    }

    // A key that can't go in: the field shakes and the count turns red (and it sounds like a wrong key in the fight).
    void Wrong()
    {
        wrongAt = Time.unscaledTime;
        AudioManager.Sfx("eat_trash", 0.6f, 0.05f, 0.1f);
    }

    void Refresh()
    {
        count.text = typed.Length + "/" + PlayerName.MaxLength;
        placeholder.enabled = typed.Length == 0 && !focused;
        entry.text = typed;
        // just after the last letter; the pixel font is monospaced (one letter = the font size) and centred
        caret.rectTransform.anchoredPosition = new Vector2(typed.Length == 0 ? 0f : typed.Length * entry.fontSize * 0.5f + 3f, 0f);
    }

    void Animate()
    {
        float now = Time.unscaledTime;
        caret.enabled = (focused || typed.Length > 0) && Mathf.Repeat(now - blinkAt, 1f) < 0.55f;

        float since = now - wrongAt;
        float shake = since < 0.3f ? Mathf.Sin(since * 70f) * 12f * (1f - since / 0.3f) : 0f;
        field.anchoredPosition = new Vector2(Mathf.Round(shake), FieldY);
        count.color = since < 0.6f ? UIKit.Danger : CountColor;

        float pop = Mathf.Clamp01((now - openedAt) / 0.16f);
        panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - (1f - pop) * (1f - pop));
    }

    void Close(bool save)
    {
        if (current != this) return;
        if (save) { PlayerName.Save(typed); AudioManager.PlaySelect(); }
        Action<bool> then = finished;
        finished = null;
        Release();
        Destroy(gameObject);
        then?.Invoke(save);
    }

    void Release()
    {
        if (current != this) return;
        InputSystem.onEvent -= Swallow;
        current = null;
        ReleaseDevices();
    }

    void OnDestroy() => Release();      // a new screen loaded under it
}
