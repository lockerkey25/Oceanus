using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The CATALOG screen on the main menu: a list of the pages on the left (undiscovered ones show ???) and the
// selected page on the right. Pages with a gallery are flipped with A / D or the < and > on the card.
// The list scrolls (mouse wheel, or just keep choosing with W / S) when there are more pages than fit.
//   W / S or Up / Down : choose      Esc / the X : close      Mouse : hover and wheel
// Builds its own UI at runtime. Opened by MainMenu.
public class CatalogMenu : MonoBehaviour
{
    public event Action Closed;

    class Row
    {
        public RectTransform rect;
        public Image face;
        public Text label, arrow;
        public CatalogEntry entry;
    }

    private GameObject root;
    private RectTransform list, content, thumb;
    private Image track;
    private float scroll, scrollShown;       // how far the list is scrolled, in pixels (and the eased value on screen)
    const float RowStep = 66f, ListHeight = 600f;
    private Text countText;
    private CatalogPage page;
    private readonly List<Row> rows = new List<Row>();
    private int selected;
    private float shownAt;
    private Vector2 lastMouse;

    private static readonly Color RowLocked = new Color(0.45f, 0.5f, 0.6f, 1f);

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Canvas canvas = UIKit.NewCanvas("Catalog Menu Canvas", 150, transform);
        root = UIKit.Rect("Root", canvas.transform).gameObject;
        RectTransform rt = (RectTransform)root.transform;
        UIKit.Stretch(rt);

        UIKit.Stretch(UIKit.Image("Dim", rt, new Color(0f, 0f, 0f, 0.6f)).rectTransform);
        Image face = UIKit.Box("Panel", rt, new Vector2(1560f, 840f), Vector2.zero, UIKit.Navy, 8f, out Image border);
        CloseButton.Add(border.rectTransform, Close);

        Text header = UIKit.Text("Header", face.rectTransform, "CATALOG", 44, Color.white);
        UIKit.Center(header.rectTransform, new Vector2(900f, 60f), new Vector2(0f, 350f));
        countText = UIKit.Text("Count", face.rectTransform, "", 16, new Color(0.5f, 0.8f, 1f, 1f));
        UIKit.Center(countText.rectTransform, new Vector2(900f, 26f), new Vector2(0f, 302f));

        list = UIKit.Rect("List", face.rectTransform);
        UIKit.Center(list, new Vector2(400f, ListHeight), new Vector2(-540f, -20f));
        list.gameObject.AddComponent<RectMask2D>();     // rows scrolled out of view are cut off
        track = UIKit.Image("Scroll Track", face.rectTransform, new Color(1f, 1f, 1f, 0.12f));
        UIKit.Center(track.rectTransform, new Vector2(6f, ListHeight), new Vector2(-540f + 204f, -20f));
        thumb = UIKit.Image("Scroll Thumb", track.rectTransform, new Color(0.5f, 0.8f, 1f, 0.9f)).rectTransform;
        thumb.anchorMin = thumb.anchorMax = new Vector2(0.5f, 1f);
        thumb.pivot = new Vector2(0.5f, 1f);
        track.gameObject.SetActive(false);

        // Detail side: the page (living things as a card, the rest as picture + text, with Learn more).
        page = new CatalogPage(face.rectTransform, new Vector2(1020f, 620f), new Vector2(230f, -40f));

        root.SetActive(false);
    }

    public void Open()
    {
        selected = 0;
        shownAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        BuildRows(null);
        root.SetActive(true);
        Refresh(false);
    }

    public void Close()
    {
        root.SetActive(false);
        Closed?.Invoke();
    }

    // Every page that stands on its own (pages that are a picture of another page live in that page's gallery).
    void BuildRows(string keepId)
    {
        foreach (Transform child in list) Destroy(child.gameObject);
        rows.Clear();
        content = UIKit.Rect("Content", list);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);

        var shown = new List<CatalogEntry>();
        foreach (CatalogEntry e in Catalog.Entries) if (string.IsNullOrEmpty(e.parent)) shown.Add(e);

        int count = shown.Count;
        float step = RowStep;
        float height = step - 10f;
        float total = count * step + 6f;
        content.sizeDelta = new Vector2(list.rect.width, total);
        float y = total * 0.5f - height * 0.5f - 6f;
        scroll = scrollShown = 0f;

        for (int i = 0; i < count; i++)
        {
            CatalogEntry e = shown[i];
            Image face = UIKit.Box("Row", content, new Vector2(372f, height), new Vector2(-10f, y - i * step), Color.white, 5f, out Image border);
            Text arrow = UIKit.Text("Arrow", face.rectTransform, ">", 18, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(16f, 0f);
            Text label = UIKit.Text("Label", face.rectTransform, Catalog.IsDiscovered(e.id) ? e.title.ToUpperInvariant() : "???", 17, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(48f, 0f);
            label.rectTransform.offsetMax = new Vector2(-10f, 0f);
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 11; label.resizeTextMaxSize = 17;
            rows.Add(new Row { rect = border.rectTransform, face = face, label = label, arrow = arrow, entry = e });
        }

        selected = 0;
        if (keepId != null)
            for (int i = 0; i < rows.Count; i++) if (rows[i].entry.id == keepId) selected = i;

        countText.text = $"{Catalog.DiscoveredCount} / {Catalog.Entries.Count} DISCOVERED";
        track.gameObject.SetActive(total > ListHeight);
        EnsureVisible(true);
    }

    float MaxScroll => Mathf.Max(0f, content.sizeDelta.y - ListHeight);

    // Scrolls just enough to bring the chosen row into view (snap = no easing).
    void EnsureVisible(bool snap)
    {
        if (rows.Count == 0) return;
        float top = selected * RowStep, bottom = top + RowStep + 6f;
        if (top < scroll) scroll = top;
        else if (bottom > scroll + ListHeight) scroll = bottom - ListHeight;
        scroll = Mathf.Clamp(scroll, 0f, MaxScroll);
        if (snap) scrollShown = scroll;
    }

    void TickScroll(Mouse mouse, Vector2 pos)
    {
        if (mouse != null && RectTransformUtility.RectangleContainsScreenPoint(list, pos, null))
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f) scroll = Mathf.Clamp(scroll - Mathf.Sign(wheel) * RowStep, 0f, MaxScroll);
        }
        scrollShown = Mathf.Lerp(scrollShown, scroll, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        if (Mathf.Abs(scrollShown - scroll) < 0.5f) scrollShown = scroll;
        content.anchoredPosition = new Vector2(0f, scrollShown);
        if (track.gameObject.activeSelf)
        {
            float visible = ListHeight / content.sizeDelta.y;
            float thumbH = Mathf.Max(40f, ListHeight * visible);
            float t = MaxScroll > 0f ? scrollShown / MaxScroll : 0f;
            thumb.sizeDelta = new Vector2(6f, thumbH);
            thumb.anchoredPosition = new Vector2(0f, -(ListHeight - thumbH) * t);
        }
    }

    void Update()
    {
        if (!IsOpen) return;
        page.Tick();
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool ready = Time.unscaledTime - shownAt > 0.2f;

        if (kb != null)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);
            if (ready && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) { Close(); return; }
        }

        TickScroll(mouse, mouse != null ? mouse.position.ReadValue() : Vector2.zero);
        if (mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            int hovered = RowAt(pos);
            if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
            lastMouse = pos;
            if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame) Select(hovered);
        }
    }

    int RowAt(Vector2 screenPos)
    {
        if (!RectTransformUtility.RectangleContainsScreenPoint(list, screenPos, null)) return -1;     // scrolled-out rows can't be hit
        for (int i = 0; i < rows.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, screenPos, null)) return i;
        return -1;
    }

    void Select(int index)
    {
        int n = rows.Count;
        if (n == 0) return;
        int next = (index % n + n) % n;
        if (next == selected) return;
        selected = next;
        EnsureVisible(false);
        Refresh(true);
    }

    void Refresh(bool playSound)
    {
        if (playSound) AudioManager.PlayHover();
        if (rows.Count == 0) { page.SetActive(false); return; }

        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            bool on = i == selected;
            bool locked = !Catalog.IsDiscovered(r.entry.id);
            r.face.color = on ? UIKit.Blue : (locked ? RowLocked : Color.white);
            r.label.color = locked && !on ? new Color(0.85f, 0.9f, 1f, 1f) : Color.black;
            r.arrow.enabled = on;
        }

        CatalogEntry e = rows[selected].entry;
        bool known = Catalog.IsDiscovered(e.id);
        page.Show(e, known, known ? Catalog.IconFor(e) : null, Catalog.IconTint(e));
    }
}
