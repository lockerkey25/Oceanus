using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The one X button every card and menu panel uses to close, in its top-right corner:
//   CloseButton.Add(panelRect, () => Close());
// A square key in the game's style (ink border, navy face) with a pixel X. Hovering lights it up and
// plays the hover tick; clicking plays the select sound and calls back. It reads the mouse itself
// (unscaled time, so it works on paused cards) and needs no EventSystem.
public class CloseButton : MonoBehaviour
{
    public static readonly Color Face = new Color(0.1f, 0.13f, 0.36f, 1f);
    public static readonly Color FaceHover = new Color(0.86f, 0.24f, 0.24f, 1f);

    // For a card that keeps all input away from the rest of the game (NameEntry): read the old Input class,
    // and act when the button is let go.
    public bool ownInput;

    System.Action onClick;
    bool pressedHere;
    RectTransform rect;
    Image face;
    bool hovered;
    float pop;
    int builtFrame;
    static Sprite xSprite;

    // size: the key's side in the panel's units; inset: how far in from the panel's top-right corner.
    public static CloseButton Add(RectTransform panel, System.Action onClick, float size = 64f, float inset = 22f)
    {
        Image border = UIKit.Image("Close Button", panel, UIKit.Ink);
        RectTransform rt = border.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(-inset, -inset);
        Image face = UIKit.Image("Face", rt, Face);
        UIKit.Stretch(face.rectTransform, Mathf.Max(3f, size * 0.07f));
        UIKit.Round(border); UIKit.Round(face);
        Image x = UIKit.Image("X", face.rectTransform, Color.white);
        x.sprite = XSprite();
        UIKit.Stretch(x.rectTransform, size * 0.2f);

        CloseButton b = border.gameObject.AddComponent<CloseButton>();
        b.onClick = onClick;
        b.rect = rt;
        b.face = face;
        b.builtFrame = Time.frameCount;
        return b;
    }

    void Update()
    {
        Mouse mouse = Mouse.current;
        if (rect == null || (mouse == null && !ownInput)) return;
        Vector2 pos = ownInput ? (Vector2)UnityEngine.Input.mousePosition : mouse.position.ReadValue();
        Canvas canvas = GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        bool over = RectTransformUtility.RectangleContainsScreenPoint(rect, pos, cam);
        if (over && !hovered) AudioManager.Sfx("ui_hover", 0.5f, 0.03f);
        hovered = over;
        pop = Mathf.MoveTowards(pop, 0f, 6f * Time.unscaledDeltaTime);
        face.color = Color.Lerp(Face, FaceHover, hovered ? 1f : 0f);
        rect.localScale = Vector3.one * (1f + (hovered ? 0.08f : 0f) + 0.15f * pop);
        bool clicked;
        if (ownInput)
        {
            if (UnityEngine.Input.GetMouseButtonDown(0)) pressedHere = over && Time.frameCount != builtFrame;
            clicked = over && pressedHere && UnityEngine.Input.GetMouseButtonUp(0);
        }
        else clicked = mouse.leftButton.wasPressedThisFrame;
        if (over && clicked && Time.frameCount != builtFrame)
        {
            pop = 1f;
            AudioManager.Sfx("ui_select", 0.7f, 0.03f);
            onClick?.Invoke();
        }
    }

    // 9 x 9 pixel X, two pixels thick.
    static Sprite XSprite()
    {
        if (xSprite != null) return xSprite;
        const int n = 9;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Close X (generated)" };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int d = x - y, u = x + y - (n - 1);
                bool on = d == 0 || d == 1 || u == 0 || u == 1;
                t.SetPixel(x, y, on ? Color.white : new Color(0f, 0f, 0f, 0f));
            }
        t.Apply();
        xSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return xSprite;
    }
}
