using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The "press to continue" mark in the bottom-right corner of a tutorial card:
// a small ENTER label with a bobbing triangle, like a dialogue box.
//   ContinueIndicator.AddTo(cardRect, font);
// ContinueIndicator.Pressed() is true on the frame any key (Enter included) is pressed.
public class ContinueIndicator : MonoBehaviour
{
    public float bobHeight = 6f;
    public float bobSpeed = 4f;

    private RectTransform arrow;
    private Vector2 arrowHome;
    private bool button;

    // The loud version (the picture cards): a gold button with big dark words that gently swells.
    public void MakeButton()
    {
        button = true;
        Color ink = new Color(0.06f, 0.09f, 0.3f, 1f);
        RectTransform rt = (RectTransform)transform;
        rt.sizeDelta = new Vector2(296f, 44f);
        rt.anchoredPosition = new Vector2(-16f, 10f);

        Image back = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
        back.transform.SetParent(rt, false);
        back.transform.SetAsFirstSibling();
        back.color = new Color(1f, 0.84f, 0.18f, 1f);
        back.raycastTarget = false;
        back.rectTransform.anchorMin = Vector2.zero;
        back.rectTransform.anchorMax = Vector2.one;
        back.rectTransform.offsetMin = back.rectTransform.offsetMax = Vector2.zero;

        Text label = GetComponentInChildren<Text>();
        label.fontSize = 20;
        label.color = ink;
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.offsetMin = new Vector2(8f, 0f);
        label.rectTransform.offsetMax = new Vector2(-34f, 0f);

        arrow.GetComponent<Image>().color = ink;
        arrow.sizeDelta = new Vector2(20f, 15f);
        arrow.anchoredPosition = arrowHome = new Vector2(-14f, 0f);
    }

    // F opens the Catalog page, so it never counts as "continue", and neither does the key
    // that closes the Catalog page.
    public static bool Pressed()
    {
        if (CatalogUI.SwallowsKeys) return false;
        Keyboard kb = Keyboard.current;
        if (kb == null || !kb.anyKey.wasPressedThisFrame) return false;
        foreach (var key in kb.allKeys)
            if (key.wasPressedThisFrame && key.keyCode != Key.F) return true;
        return false;
    }

    public static ContinueIndicator AddTo(RectTransform card, Font font)
    {
        if (card == null) return null;
        Transform old = card.Find("Continue");
        if (old != null) Destroy(old.gameObject);

        GameObject go = new GameObject("Continue", typeof(RectTransform));
        go.transform.SetParent(card, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);  // bottom-right corner
        rt.sizeDelta = new Vector2(150f, 30f);
        rt.anchoredPosition = new Vector2(-18f, 16f);

        Text label = new GameObject("Label", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(rt, false);
        label.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = "ENTER";
        label.fontSize = 14;
        label.color = new Color(0.8f, 0.92f, 1f, 0.9f);
        label.alignment = TextAnchor.MiddleRight;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.raycastTarget = false;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = new Vector2(-26f, 0f);  // room for the triangle

        Image tri = new GameObject("Arrow", typeof(RectTransform)).AddComponent<Image>();
        tri.transform.SetParent(rt, false);
        tri.sprite = MakeTriangle();
        tri.color = Color.white;
        tri.raycastTarget = false;
        RectTransform trt = tri.rectTransform;
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(16f, 12f);
        trt.anchoredPosition = Vector2.zero;

        ContinueIndicator ci = go.AddComponent<ContinueIndicator>();
        ci.arrow = trt;
        ci.arrowHome = trt.anchoredPosition;
        return ci;
    }

    // Real time, so it keeps bobbing while the game is paused for the card.
    void Update()
    {
        if (arrow == null) return;
        float b = Mathf.Abs(Mathf.Sin(Time.unscaledTime * bobSpeed));  // bounces down and up
        arrow.anchoredPosition = arrowHome + new Vector2(0f, -b * bobHeight + bobHeight * 0.5f);
        if (button) transform.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * bobSpeed));
    }

    // Pixel triangle pointing down.
    static Sprite MakeTriangle()
    {
        const int w = 8, h = 6;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Continue Arrow (generated)",
        };
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            int inset = h - 1 - y;  // row 0 = bottom tip, widest at the top
            for (int x = 0; x < w; x++)
            {
                bool on = x >= inset - 1 && x <= w - inset && y > 0 || (y == 0 && (x == 3 || x == 4));
                px[y * w + x] = new Color(1f, 1f, 1f, on ? 1f : 0f);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
