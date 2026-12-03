using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The one SKIP >> button, the same on every cutscene and the credits: bottom right, on its own canvas (so it is the
// same size and place whatever it sits over). Only a click on it skips, never a stray key. It shows after a moment,
// so the click that led here cannot hit it.
public class SkipButton : MonoBehaviour
{
    static readonly Color Rest = new Color(0.03f, 0.09f, 0.19f, 0.85f);

    RectTransform rect;
    Image face;
    Text label;
    Action pressed;
    float showAt;

    public static SkipButton Create(Transform owner, Action pressed, float delay = 0.6f, int order = 580)
    {
        // Under another canvas (the intro's script sits on one) it would become a nested canvas: a small box in the
        // middle of that one, and the button would sit mid-screen. There it stays a root of its own.
        bool nested = owner != null && owner.GetComponentInParent<Canvas>(true) != null;
        Canvas canvas = UIKit.NewCanvas("Skip", order, nested ? null : owner);
        SkipButton b = canvas.gameObject.AddComponent<SkipButton>();
        Image border = UIKit.Image("Skip Button", canvas.transform, UIKit.Ink);
        b.rect = border.rectTransform;
        b.rect.anchorMin = b.rect.anchorMax = b.rect.pivot = new Vector2(1f, 0f);
        b.rect.sizeDelta = new Vector2(220f, 64f);
        b.rect.anchoredPosition = new Vector2(-48f, 40f);
        b.face = UIKit.Image("Face", b.rect, Rest);
        UIKit.Stretch(b.face.rectTransform, 4f);
        b.label = UIKit.Text("Label", b.face.rectTransform, "SKIP >>", 20, UIKit.LightBlue);
        UIKit.Stretch(b.label.rectTransform);
        b.rect.gameObject.SetActive(false);
        b.pressed = pressed;
        b.showAt = Time.unscaledTime + delay;
        return b;
    }

    // The pointer is on the button (so that click is the button's, not the screen's).
    public bool Hovered => this != null && rect != null && rect.gameObject.activeSelf && Mouse.current != null &&
                           RectTransformUtility.RectangleContainsScreenPoint(rect, Mouse.current.position.ReadValue(), null);

    public void Remove()
    {
        if (this != null) Destroy(gameObject);
    }

    void Update()
    {
        if (rect == null) return;
        if (!rect.gameObject.activeSelf)
        {
            if (Time.unscaledTime >= showAt) rect.gameObject.SetActive(true);
            return;
        }
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        bool over = RectTransformUtility.RectangleContainsScreenPoint(rect, mouse.position.ReadValue(), null);
        face.color = over ? UIKit.Blue : Rest;
        label.color = over ? Color.white : UIKit.LightBlue;
        if (over && mouse.leftButton.wasPressedThisFrame)
        {
            AudioManager.PlaySelect();
            pressed?.Invoke();
        }
    }
}
