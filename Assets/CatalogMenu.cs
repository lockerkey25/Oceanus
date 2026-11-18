using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The CATALOG screen on the main menu: a list of every page on the left (undiscovered ones
// show ???) and the selected page on the right.
//   W / S or Up / Down : choose      Esc / Backspace : back      Mouse : hover and click
// Builds its own UI at runtime. Opened by MainMenu.
public class CatalogMenu : MonoBehaviour
{
    public event Action Closed;

    class Row
    {
        public RectTransform rect;
        public Image face;
        public Text label, arrow;
        public CatalogEntry entry;  // null for the BACK row
    }

    private GameObject root;
    private RectTransform list;
    private Text countText, title, category, body;
    private Image iconFrame, icon;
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

        Text header = UIKit.Text("Header", face.rectTransform, "CATALOG", 44, Color.white);
        UIKit.Center(header.rectTransform, new Vector2(900f, 60f), new Vector2(0f, 350f));
        countText = UIKit.Text("Count", face.rectTransform, "", 16, new Color(0.5f, 0.8f, 1f, 1f));
        UIKit.Center(countText.rectTransform, new Vector2(900f, 26f), new Vector2(0f, 302f));

        list = UIKit.Rect("List", face.rectTransform);
        UIKit.Center(list, new Vector2(400f, 600f), new Vector2(-540f, -20f));

        // Detail side.
        iconFrame = UIKit.Image("Icon Frame", face.rectTransform, new Color(0.1f, 0.2f, 0.35f, 1f));
        UIKit.Center(iconFrame.rectTransform, new Vector2(200f, 200f), new Vector2(-130f, 190f));
        icon = UIKit.Image("Icon", iconFrame.rectTransform, Color.white);
        UIKit.Stretch(icon.rectTransform, 12f);
        icon.preserveAspect = true;

        title = UIKit.Text("Title", face.rectTransform, "", 30, Color.white, TextAnchor.MiddleLeft);
        UIKit.Center(title.rectTransform, new Vector2(640f, 50f), new Vector2(345f, 235f));
        category = UIKit.Text("Category", face.rectTransform, "", 15, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(category.rectTransform, new Vector2(640f, 26f), new Vector2(345f, 185f));
        body = UIKit.Text("Body", face.rectTransform, "", 17, UIKit.LightBlue, TextAnchor.UpperLeft, wrap: true);
        body.lineSpacing = 1.6f;
        UIKit.Center(body.rectTransform, new Vector2(900f, 440f), new Vector2(225f, -160f));   // top at y 60, under the picture (picture bottom is y 90)

        root.SetActive(false);
    }

    public void Open()
    {
        selected = 0;
        shownAt = Time.unscaledTime;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        BuildRows();
        root.SetActive(true);
        Refresh(false);
    }

    public void Close()
    {
        root.SetActive(false);
        Closed?.Invoke();
    }

    void BuildRows()
    {
        foreach (Transform child in list) Destroy(child.gameObject);
        rows.Clear();

        IReadOnlyList<CatalogEntry> entries = Catalog.Entries;
        int count = entries.Count + 1;  // + BACK
        float step = Mathf.Min(76f, 580f / count);
        float height = step - 12f;
        float y = list.rect.height * 0.5f - height * 0.5f - 6f;

        for (int i = 0; i < count; i++)
        {
            bool isBack = i == entries.Count;
            CatalogEntry e = isBack ? null : entries[i];

            Image face = UIKit.Box("Row", list, new Vector2(380f, height), new Vector2(0f, y - i * step), Color.white, 5f, out Image border);
            Text arrow = UIKit.Text("Arrow", face.rectTransform, ">", 18, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(16f, 0f);
            Text label = UIKit.Text("Label", face.rectTransform, "", 17, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(48f, 0f);

            if (isBack) label.text = "BACK";
            else label.text = Catalog.IsDiscovered(e.id) ? e.title.ToUpperInvariant() : "???";

            rows.Add(new Row { rect = border.rectTransform, face = face, label = label, arrow = arrow, entry = e });
        }

        int found = Catalog.DiscoveredCount;
        countText.text = $"{found} / {entries.Count} DISCOVERED";
    }

    void Update()
    {
        if (!IsOpen) return;
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool ready = Time.unscaledTime - shownAt > 0.2f;

        if (kb != null)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);
            if (ready && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) { Back(); return; }
            if (ready && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) &&
                selected == rows.Count - 1) { Back(); return; }
        }

        if (mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            int hovered = RowAt(pos);
            if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
            lastMouse = pos;
            if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                Select(hovered);
                if (hovered == rows.Count - 1) Back();
            }
        }
    }

    void Back()
    {
        AudioManager.PlaySelect();
        Close();
    }

    int RowAt(Vector2 screenPos)
    {
        for (int i = 0; i < rows.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, screenPos, null)) return i;
        return -1;
    }

    void Select(int index)
    {
        int n = rows.Count;
        int next = (index % n + n) % n;
        if (next == selected) return;
        selected = next;
        Refresh(true);
    }

    void Refresh(bool playSound)
    {
        if (playSound) AudioManager.PlayHover();

        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            bool on = i == selected;
            bool locked = r.entry != null && !Catalog.IsDiscovered(r.entry.id);
            r.face.color = on ? UIKit.Blue : (locked ? RowLocked : Color.white);
            r.label.color = locked && !on ? new Color(0.85f, 0.9f, 1f, 1f) : Color.black;
            r.arrow.enabled = on;
        }

        CatalogEntry e = rows[selected].entry;
        if (e == null)
        {
            iconFrame.gameObject.SetActive(false);
            title.text = "";
            category.text = "";
            body.text = "Entries unlock as you meet things in the ocean.";
            return;
        }

        bool known = Catalog.IsDiscovered(e.id);
        iconFrame.gameObject.SetActive(true);
        Sprite pic = known ? Catalog.IconFor(e) : null;
        icon.sprite = pic;
        icon.color = Catalog.IconTint(e);
        icon.enabled = pic != null;
        title.text = known ? e.title.ToUpperInvariant() : "???";
        category.text = known ? e.category : "UNDISCOVERED";
        body.text = known
            ? (string.IsNullOrEmpty(e.longText) ? e.shortText : e.shortText + "\n\n" + e.longText)
            : "Not discovered yet. Keep exploring the ocean.";
    }
}
