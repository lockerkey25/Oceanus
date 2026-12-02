using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// One Catalog page, drawn two ways (the same picture is used by the menu and by the in-game reader):
//   Living things (plants, animals, habitats): a tall card with a title tab, the picture, and the name below it,
//     with the words beside it.
//   Everything else (pollution...): a tilted picture on the left, the title, a divider and the words on the
//     right.
// Both end with an underlined "Learn more" at the right, which opens a reputable source (never Wikipedia).
public class CatalogPage
{
    readonly RectTransform root;
    readonly Image frame, picture, tab, rule, linkLine;
    readonly Text tabText, name, category, title, body, link;
    readonly RectTransform diamond, linkRect;
    readonly float w, h;
    string url;
    bool hovered;

    static readonly Color Ink = Color.white, Soft = new Color(0.5f, 0.8f, 1f, 1f);

    // `area` is the space the page may use (centered on `parent`'s origin, in canvas units).
    public CatalogPage(Transform parent, Vector2 size, Vector2 position)
    {
        w = size.x; h = size.y;
        root = UIKit.Rect("Page", parent);
        UIKit.Center(root, size, position);

        frame = UIKit.Image("Frame", root, new Color(0.1f, 0.2f, 0.35f, 1f));
        picture = UIKit.Image("Picture", frame.rectTransform, Color.white);
        picture.preserveAspect = true;
        tab = UIKit.Image("Tab", frame.rectTransform, new Color(0.12f, 0.2f, 0.52f, 1f));
        tabText = UIKit.Text("Tab Text", tab.rectTransform, "", 20, Color.white);
        tabText.color = Color.white;

        name = UIKit.Text("Name", frame.rectTransform, "", 20, Ink);
        category = UIKit.Text("Category", frame.rectTransform, "", 14, Soft);
        title = UIKit.Text("Title", root, "", 34, Ink);
        rule = UIKit.Image("Rule", root, new Color(Soft.r, Soft.g, Soft.b, 0.55f));
        diamond = UIKit.Image("Diamond", root, Soft).rectTransform;
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        body = UIKit.Text("Body", root, "", 18, UIKit.LightBlue, TextAnchor.UpperCenter, true);
        body.lineSpacing = 1.6f;
        link = UIKit.Text("Link", root, "Learn more", 18, Soft, TextAnchor.MiddleRight);
        linkRect = link.rectTransform;
        linkLine = UIKit.Image("Underline", root, Soft);
    }

    public void SetActive(bool on) => root.gameObject.SetActive(on);

    static void Place(RectTransform rt, Vector2 size, Vector2 pos)
    {
        UIKit.Center(rt, size, pos);
    }

    // known = false shows the locked state ("???").
    public void Show(CatalogEntry e, bool known, Sprite pic, Color tint)
    {
        root.gameObject.SetActive(true);
        bool living = Catalog.IsLiving(e);
        url = known ? Catalog.UrlFor(e) : null;
        string shown = known ? e.title : "???";
        string text = !known ? "Not discovered yet. Keep exploring the ocean."
                    : string.IsNullOrEmpty(e.longText) ? e.shortText : e.shortText + "\n\n" + e.longText;
        picture.sprite = pic; picture.color = tint; picture.enabled = pic != null;

        if (living)
        {
            // card on the left
            float cw = Mathf.Min(w * 0.36f, h * 0.7f), ch = h;
            Place(frame.rectTransform, new Vector2(cw, ch), new Vector2(-w * 0.5f + cw * 0.5f, 0f));
            frame.rectTransform.localRotation = Quaternion.identity;
            frame.color = new Color(0.1f, 0.2f, 0.35f, 1f);
            tab.gameObject.SetActive(true);
            Place(tab.rectTransform, new Vector2(cw - 28f, 46f), new Vector2(0f, ch * 0.5f - 46f));
            UIKit.Stretch(tabText.rectTransform);
            string kind = known ? e.category : "UNDISCOVERED";
            tabText.text = kind.ToUpperInvariant();
            tabText.fontSize = kind.Length > 11 ? 14 : 20;
            Place(picture.rectTransform, new Vector2(cw - 60f, ch - 220f), new Vector2(0f, 6f));
            Place(name.rectTransform, new Vector2(cw - 24f, 30f), new Vector2(0f, -ch * 0.5f + 76f));
            name.text = shown;
            name.fontSize = 20; name.color = Ink;
            category.text = "";
            Place(category.rectTransform, new Vector2(cw - 24f, 24f), new Vector2(0f, -ch * 0.5f + 44f));

            float tx = cw * 0.5f + 20f, tw = w - cw - 40f;
            title.alignment = TextAnchor.MiddleLeft;
            title.text = shown.ToUpperInvariant();
            Place(title.rectTransform, new Vector2(tw, 56f), new Vector2(tx, h * 0.5f - 44f));
            LayoutText(tx, tw, h * 0.5f - 96f, text, TextAnchor.UpperLeft);
        }
        else
        {
            float pw = Mathf.Min(w * 0.4f, h * 0.84f), ph = pw;
            Place(frame.rectTransform, new Vector2(pw, ph), new Vector2(-w * 0.5f + pw * 0.5f + 8f, 6f));
            frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f);
            frame.color = new Color(0.1f, 0.2f, 0.35f, 1f);
            tab.gameObject.SetActive(false);
            Place(picture.rectTransform, new Vector2(pw - 70f, ph - 70f), Vector2.zero);
            name.text = ""; category.text = "";

            float tx = pw * 0.5f + 40f, tw = w - pw - 80f;
            title.alignment = TextAnchor.MiddleCenter;
            title.text = shown.ToUpperInvariant();
            Place(title.rectTransform, new Vector2(tw, 60f), new Vector2(tx, h * 0.5f - 50f));
            LayoutText(tx, tw, h * 0.5f - 130f, text, TextAnchor.UpperCenter);
        }

        // divider under the title
        float ry = living ? h * 0.5f - 92f : h * 0.5f - 96f;
        float rx = living ? Mathf.Min(w * 0.36f, h * 0.7f) * 0.5f + 20f : Mathf.Min(w * 0.4f, h * 0.84f) * 0.5f + 40f;
        float rw = living ? w - Mathf.Min(w * 0.36f, h * 0.7f) - 40f : w - Mathf.Min(w * 0.4f, h * 0.84f) - 80f;
        Place(rule.rectTransform, new Vector2(rw, 3f), new Vector2(rx, ry));
        Place(diamond, new Vector2(12f, 12f), new Vector2(rx, ry));
        diamond.gameObject.SetActive(!living);   // the card's tab already says it, so no centre mark there
        if (living) diamond.gameObject.SetActive(false);

        // "Learn more" at the right end of the text box
        bool hasLink = !string.IsNullOrEmpty(url);
        link.gameObject.SetActive(hasLink);
        linkLine.gameObject.SetActive(hasLink);
        float lw = 190f;
        float lx = w * 0.5f - lw * 0.5f - 6f, ly = -h * 0.5f + 28f;
        Place(linkRect, new Vector2(lw, 36f), new Vector2(lx, ly));
        Place(linkLine.rectTransform, new Vector2(Mathf.Min(lw, link.preferredWidth + 2f), 3f), new Vector2(lx + lw * 0.5f - Mathf.Min(lw, link.preferredWidth + 2f) * 0.5f, ly - 14f));
        hovered = false;
        Paint();
    }

    void LayoutText(float x, float width, float topY, string text, TextAnchor anchor)
    {
        body.alignment = anchor;
        body.text = text;
        float bh = topY - (-h * 0.5f + 70f);
        Place(body.rectTransform, new Vector2(width, bh), new Vector2(x, topY - bh * 0.5f));
    }

    void Paint()
    {
        Color c = hovered ? new Color(0.9f, 0.25f, 0.3f, 1f) : Soft;
        link.color = c; linkLine.color = c;
    }

    // Call every frame while the page is showing. Reads the mouse itself, so it works on a paused game.
    public void Tick()
    {
        if (!linkRect.gameObject.activeInHierarchy || !link.gameObject.activeSelf || string.IsNullOrEmpty(url)) return;
        Mouse m = Mouse.current;
        if (m == null) return;
        bool over = RectTransformUtility.RectangleContainsScreenPoint(linkRect, m.position.ReadValue(), null);
        if (over != hovered)
        {
            hovered = over;
            if (over) AudioManager.PlayHover();
            Paint();
        }
        if (over && m.leftButton.wasPressedThisFrame)
        {
            AudioManager.PlaySelect();
            Application.OpenURL(url);
        }
    }
}
