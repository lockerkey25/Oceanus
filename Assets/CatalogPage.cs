using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// One Catalog page, drawn two ways (the same picture is used by the menu and by the in-game reader):
//   Living things (plants, animals, habitats): a tall card with a title tab, the picture, and the name below it,
//     with the words beside it.
//   Everything else (pollution...): a tilted picture on the left, the title, a divider and the words on the
//     right.
// A page with a gallery (predators, corals, endings) is a card too, with < and > to flip through its pictures
// (arrow keys A / D / Left / Right, or click the arrows); the words beside it are the picture's, then the page's.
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

    // gallery
    readonly Text arrowL, arrowR;
    CatalogEntry cur; bool curKnown; Sprite curPic; Color curTint;
    int gi;                       // the gallery picture showing
    int hoverArrow;               // -1 left, 1 right, 0 none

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
        arrowL = UIKit.Text("Arrow Left", frame.rectTransform, "<", 34, Soft);
        arrowR = UIKit.Text("Arrow Right", frame.rectTransform, ">", 34, Soft);
        arrowL.gameObject.SetActive(false); arrowR.gameObject.SetActive(false);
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
        if (e != cur) gi = 0;
        cur = e; curKnown = known; curPic = pic; curTint = tint;
        Layout();
    }

    // Flip the gallery by one picture (dir -1 / +1), wrapping round.
    void Step(int dir)
    {
        int n = cur != null ? Catalog.GalleryOf(cur).Count : 0;
        if (n < 2) return;
        gi = ((gi + dir) % n + n) % n;
        AudioManager.PlayHover();
        Layout();
    }

    void Layout()
    {
        CatalogEntry e = cur; bool known = curKnown; Sprite pic = curPic; Color tint = curTint;
        root.gameObject.SetActive(true);
        bool textOnly = e != null && e.id == "endings";            // the Endings page is words only: no card, no picture
        bool living = !textOnly && Catalog.IsLiving(e);
        url = known ? Catalog.UrlFor(e) : null;
        string shown = known ? e.title : "???";
        string text = !known ? "Not discovered yet. Keep exploring the ocean."
                    : string.IsNullOrEmpty(e.longText) ? e.shortText : e.shortText + "\n\n" + e.longText;

        // A gallery: the picture, name and words are the current item's; the page's own words follow.
        List<CatalogItem> items = known ? Catalog.GalleryOf(e) : null;
        bool gallery = items != null && items.Count > 0;
        string itemName = null;
        // A page with real photographs gets a wider card, so they are big enough to look at.
        bool album = gallery && items.Exists(i => !string.IsNullOrEmpty(i.credit));
        float cardW = album ? w * 0.52f : Mathf.Min(w * 0.36f, h * 0.7f);
        if (gallery)
        {
            gi = Mathf.Clamp(gi, 0, items.Count - 1);
            CatalogItem item = items[gi];
            bool open = Catalog.ItemUnlocked(item);
            pic = open ? Catalog.ItemIcon(item) : null; tint = item.from != null ? Catalog.IconTint(item.from) : Color.white;
            itemName = open || textOnly ? item.name : "???";
            string head = "<color=#9fd8ff>" + itemName.ToUpperInvariant() + "</color>";
            if (open && !textOnly && !string.IsNullOrEmpty(item.subtitle)) head += "\n<color=#7fa8c8>" + item.subtitle + "</color>";     // its own line: side by side they broke mid-phrase
            string general = "";     // a gallery page shows only its current picture's words (the page text would not fit beside them)
            text = head + "\n\n" + Catalog.ItemText(item) + (string.IsNullOrEmpty(general) ? "" : "\n\n<color=#7fa8c8>" + general + "</color>");
        }
        body.fontSize = 18;
        body.lineSpacing = 1.6f;
        picture.sprite = pic; picture.color = tint; picture.enabled = pic != null;

        frame.gameObject.SetActive(true);
        if (living)
        {
            // card on the left
            float cw = cardW, ch = h;
            Place(frame.rectTransform, new Vector2(cw, ch), new Vector2(-w * 0.5f + cw * 0.5f, 0f));
            frame.rectTransform.localRotation = Quaternion.identity;
            frame.color = new Color(0.1f, 0.2f, 0.35f, 1f);
            tab.gameObject.SetActive(true);
            Place(tab.rectTransform, new Vector2(cw - 28f, 46f), new Vector2(0f, ch * 0.5f - 46f));
            UIKit.Stretch(tabText.rectTransform);
            string kind = known ? e.category : "UNDISCOVERED";
            tabText.text = kind.ToUpperInvariant();
            tabText.fontSize = kind.Length > 11 ? 14 : 20;
            Place(picture.rectTransform, album ? new Vector2(cw - 32f, ch - 190f) : new Vector2(cw - 60f, ch - 220f), new Vector2(0f, 6f));
            Place(name.rectTransform, new Vector2(cw - 24f, 30f), new Vector2(0f, -ch * 0.5f + 76f));
            name.text = gallery ? itemName : shown;
            // between the < > when there are two or more pictures
            Fit(name, gallery ? 17 : 20, gallery && items.Count > 1 ? cw - 100f : cw - 24f); name.color = Ink;
            category.text = gallery && items.Count > 1 ? (gi + 1) + " / " + items.Count : "";
            Place(category.rectTransform, new Vector2(cw - 24f, 24f), new Vector2(0f, -ch * 0.5f + 44f));

            float tx = cw * 0.5f + 20f, tw = w - cw - 40f;
            title.alignment = TextAnchor.MiddleCenter;
            title.text = shown.ToUpperInvariant();
            Fit(title, 34, tw);
            Place(title.rectTransform, new Vector2(tw, 56f), new Vector2(tx, h * 0.5f - 44f));
            LayoutText(tx, tw, h * 0.5f - 112f, text, TextAnchor.UpperCenter);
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
            // No picture (yet): hide the frame and give the words the whole page.
            frame.gameObject.SetActive(pic != null || textOnly);
            if (textOnly)
            {
                // a see-through sheet over the page, only to carry the < > and the count, down at the bottom
                Place(frame.rectTransform, new Vector2(w, h), Vector2.zero);
                frame.rectTransform.localRotation = Quaternion.identity;
                frame.color = Color.clear;
                category.text = gallery && items.Count > 1 ? (gi + 1) + " / " + items.Count : "";
                Place(category.rectTransform, new Vector2(300f, 24f), new Vector2(0f, -h * 0.5f + 44f));
            }

            float tx = pic != null ? pw * 0.5f + 40f : 0f, tw = pic != null ? w - pw - 80f : w - 120f;
            title.alignment = TextAnchor.MiddleCenter;
            title.text = shown.ToUpperInvariant();
            Fit(title, 34, tw);
            Place(title.rectTransform, new Vector2(tw, 60f), new Vector2(tx, h * 0.5f - 50f));
            LayoutText(tx, tw, h * 0.5f - 130f, text, TextAnchor.UpperCenter);
        }

        // the < and > of a gallery, either side of the name
        bool arrows = gallery && items.Count > 1;
        arrowL.gameObject.SetActive(arrows); arrowR.gameObject.SetActive(arrows);
        if (arrows)
        {
            float cw2 = cardW;
            if (textOnly)
            {
                Place(arrowL.rectTransform, new Vector2(54f, 54f), new Vector2(-110f, -h * 0.5f + 44f));
                Place(arrowR.rectTransform, new Vector2(54f, 54f), new Vector2(110f, -h * 0.5f + 44f));
            }
            else
            {
                Place(arrowL.rectTransform, new Vector2(54f, 54f), new Vector2(-cw2 * 0.5f + 20f, -h * 0.5f + 76f));
                Place(arrowR.rectTransform, new Vector2(54f, 54f), new Vector2(cw2 * 0.5f - 20f, -h * 0.5f + 76f));
            }
        }
        hoverArrow = 0;

        // divider under the title
        float ry = living ? h * 0.5f - 92f : h * 0.5f - 96f;
        float rx = living ? cardW * 0.5f + 20f : Mathf.Min(w * 0.4f, h * 0.84f) * 0.5f + 40f;
        float rw = living ? w - cardW - 40f : w - Mathf.Min(w * 0.4f, h * 0.84f) - 80f;
        if (!living && pic == null) { rx = 0f; rw = w - 120f; }       // no picture: the rule spans the page
        Place(rule.rectTransform, new Vector2(rw, 3f), new Vector2(rx, ry));
        Place(diamond, new Vector2(12f, 12f), new Vector2(rx, ry));
        diamond.gameObject.SetActive(true);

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

    // One line that must stay inside `width`: the type steps down until it does (the pixel font is one size wide per letter).
    static void Fit(Text t, int size, float width)
    {
        t.fontSize = Mathf.Min(size, Mathf.FloorToInt(width / Mathf.Max(1, t.text.Length)));
    }

    void LayoutText(float x, float width, float topY, string text, TextAnchor anchor)
    {
        body.alignment = anchor;
        body.text = text;
        float bh = topY - (-h * 0.5f + 70f);
        Place(body.rectTransform, new Vector2(width, bh), new Vector2(x, topY - bh * 0.5f));
        // the words always fit the page: a long text steps its size (and line spacing) down until it does
        for (int size = 18; size >= 12; size--)
        {
            body.fontSize = size;
            body.lineSpacing = size >= 17 ? 1.6f : size >= 15 ? 1.45f : 1.3f;
            if (body.preferredHeight <= bh) break;
        }
    }

    void Paint()
    {
        Color c = hovered ? new Color(0.9f, 0.25f, 0.3f, 1f) : Soft;
        link.color = c; linkLine.color = c;
    }

    // Call every frame while the page is showing. Reads the mouse itself, so it works on a paused game.
    public void Tick()
    {
        TickGallery();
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

    // < and >: the arrow keys (A / D too) and a click on the arrows.
    void TickGallery()
    {
        if (!arrowL.gameObject.activeInHierarchy || cur == null) return;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) { Step(-1); return; }
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) { Step(1); return; }
        }
        Mouse m = Mouse.current;
        if (m == null) return;
        Vector2 pos = m.position.ReadValue();
        int over = RectTransformUtility.RectangleContainsScreenPoint(arrowL.rectTransform, pos, null) ? -1
                 : RectTransformUtility.RectangleContainsScreenPoint(arrowR.rectTransform, pos, null) ? 1 : 0;
        if (over != hoverArrow)
        {
            hoverArrow = over;
            arrowL.color = over == -1 ? Color.white : Soft;
            arrowR.color = over == 1 ? Color.white : Soft;
        }
        if (over != 0 && m.leftButton.wasPressedThisFrame) Step(over);
    }
}
