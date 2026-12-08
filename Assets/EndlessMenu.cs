using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The ENDLESS screen on the main menu: a map of the stages, left to right. A stage's
// Endless mode opens once its story stage has been completed once (see Progress).
// With Story Mode on, the same map is the normal-mode STAGE SELECT: stage 1 is always open,
// and each later stage opens once the stage before it has been completed (MainMenu makes one).
//   A / D or Left / Right : choose a stage      S / W : move to BACK and up again
//   Enter / Space or click : play               Esc / Backspace : back
// Each box shows its stage's animal (StageBadge); the line under the description says whether it is cleared. Builds its own UI.
public class EndlessMenu : MonoBehaviour
{
    public event Action Closed;
    public event Action<string> RegionChosen;  // the scene name of the stage to play
    [Tooltip("On: normal-mode stage select (a stage opens when the one before it is completed). Off: Endless mode.")]
    public bool storyMode;

    class Region
    {
        public string id, name, description, lockedHint, storyDescription;
    }

    class Box
    {
        public Region region;
        public RectTransform rect;
        public Image face;
        public Text stage, name;
        public StageBadge badge;
        public Vector2 home;
        public bool unlocked, built;
    }

    // Stage order follows the design doc. id = scene name; stages without a scene yet are
    // shown as COMING SOON.
    private static readonly Region[] Regions =
    {
        new Region { id = SceneFlow.Chase, name = "SHARK CHASE",
            description = "Outrun the shark for as long as you can. Your score is the distance you swim.",
            storyDescription = "Escape the shark.",
            lockedHint = "Escape the shark in the story to unlock this stage." },
        new Region { id = SceneFlow.Game, name = "CORAL REEF",
            description = "Survive the reef while predators hunt and the coral fades.",
            storyDescription = "Find the canister in the reef.",
            lockedHint = "Finish the Coral Reef in the story to unlock this stage." },
        new Region { id = "Overfishing", name = "OIL SPILL",
            description = "Dive for fish as long as you can. Your score is the distance you fly.",
            storyDescription = "Fly over the sea as the oil spreads.",
            lockedHint = "Finish the Oil Spill story to unlock this stage." },
        new Region { id = "Oceanus", name = "OCEANUS",
            description = "Type the trash out of her hair for as long as the turtle lasts.",
            storyDescription = "Meet the goddess of the sea.",
            lockedHint = "See an ending of the story to unlock this stage." },
    };

    // "STAGE 2 - CORAL REEF" for a stage's scene name (the main menu's CONTINUE caption).
    public static string StageCaption(string id)
    {
        if (id == SceneFlow.Whale) return "THE WHALE";   // a story scene, not a box on the stage map
        for (int i = 0; i < Regions.Length; i++)
            if (Regions[i].id == id) return "STAGE " + (i + 1) + " - " + Regions[i].name;
        return id != null ? id.ToUpperInvariant() : "";
    }

    private GameObject root;
    private Text description, header;
    private RectTransform backRect;
    private Image backFace;
    private Text backLabel, backArrow;
    private readonly List<Box> boxes = new List<Box>();
    private readonly List<Image> paths = new List<Image>();

    private int selected;       // 0..boxes-1 = a stage, boxes = BACK
    private int lastBox;
    private float shownAt;
    private bool chosen;
    private Vector2 lastMouse;
    private int shakeIndex = -1;
    private float shakeUntil;

    private static readonly Color Locked = new Color(0.3f, 0.34f, 0.42f, 1f);
    private static readonly Color LockedSelected = new Color(0.45f, 0.52f, 0.66f, 1f);

    public bool IsOpen => root != null && root.activeSelf;

    void Awake()
    {
        Canvas canvas = UIKit.NewCanvas("Endless Menu Canvas", 150, transform);
        root = UIKit.Rect("Root", canvas.transform).gameObject;
        RectTransform rt = (RectTransform)root.transform;
        UIKit.Stretch(rt);

        UIKit.Stretch(UIKit.Image("Dim", rt, new Color(0f, 0f, 0f, 0.6f)).rectTransform);
        Image face = UIKit.Box("Panel", rt, new Vector2(1400f, 500f), Vector2.zero, UIKit.Navy, 8f, out Image border);
        CloseButton.Add(border.rectTransform, Back);

        header = UIKit.Text("Header", face.rectTransform, "ENDLESS MODE", 44, Color.white);
        UIKit.Center(header.rectTransform, new Vector2(1000f, 60f), new Vector2(0f, 195f));

        // The map: boxes joined by little paths.
        const float boxW = 270f, boxH = 150f, spacing = 310f, boxY = 50f;
        float startX = -spacing * (Regions.Length - 1) * 0.5f;
        // The paths go first and run centre to centre, so every box is drawn on top of them: the line
        // always meets the middle of each box, however much a box grows when selected.
        for (int i = 1; i < Regions.Length; i++)
        {
            Image path = UIKit.Image("Path", face.rectTransform, Locked);
            UIKit.Center(path.rectTransform, new Vector2(spacing, 8f), new Vector2(startX + (i - 0.5f) * spacing, boxY));
            paths.Add(path);
        }
        for (int i = 0; i < Regions.Length; i++)
        {
            Vector2 pos = new Vector2(startX + i * spacing, boxY);
            boxes.Add(BuildBox(face.rectTransform, Regions[i], i, new Vector2(boxW, boxH), pos));
        }

        // Description of the selected stage.
        Image descFace = UIKit.Box("Description", face.rectTransform, new Vector2(1180f, 84f), new Vector2(0f, -90f),
                                   new Color(0.05f, 0.12f, 0.25f, 1f), 4f, out Image descBorder);
        description = UIKit.Text("Text", descFace.rectTransform, "", 18, UIKit.LightBlue, TextAnchor.MiddleCenter, wrap: true);
        description.lineSpacing = 1.5f;
        UIKit.Stretch(description.rectTransform, 24f);

        BuildTagline(face.rectTransform);

        // BACK button, same style as the main menu.
        backFace = UIKit.Box("Back", face.rectTransform, new Vector2(440f, 76f), new Vector2(0f, -215f), Color.white, 6f, out Image backBorder);
        backRect = backBorder.rectTransform;
        backArrow = UIKit.Text("Arrow", backFace.rectTransform, ">", 28, Color.black, TextAnchor.MiddleLeft);
        UIKit.Stretch(backArrow.rectTransform);
        backArrow.rectTransform.offsetMin = new Vector2(30f, 0f);
        backLabel = UIKit.Text("Label", backFace.rectTransform, "BACK", 28, Color.black);
        UIKit.Stretch(backLabel.rectTransform);
        backRect.gameObject.SetActive(false);   // no BACK button: the X in the corner (and Esc) closes it

        root.SetActive(false);
    }

    Box BuildBox(Transform parent, Region region, int index, Vector2 size, Vector2 pos)
    {
        Image face = UIKit.Box("Stage " + (index + 1), parent, size, pos, Color.white, 6f, out Image border);
        Box b = new Box { region = region, rect = border.rectTransform, face = face, home = pos };
        b.stage = UIKit.Text("Stage", face.rectTransform, "STAGE " + (index + 1), 14, Color.black);
        b.stage.gameObject.SetActive(false);   // no stage numbers: the name says enough
        b.name = UIKit.Text("Name", face.rectTransform, region.name, 22, Color.black);
        UIKit.Center(b.name.rectTransform, new Vector2(256f, 34f), new Vector2(0f, -42f));
        b.badge = StageBadge.Create(face.rectTransform, region.id, new Vector2(0f, 21f));
        return b;
    }

    // ------------------------------------------------------------------ open / close

    public void Open()
    {
        chosen = false;
        header.text = storyMode ? "SELECT STAGE" : "ENDLESS MODE";
        selected = storyMode ? LastUnlocked() : FirstUnlocked();
        lastBox = selected;
        shownAt = Time.unscaledTime;
        shakeIndex = -1;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();

        // Work out what is unlocked right now.
        for (int i = 0; i < boxes.Count; i++)
        {
            Box b = boxes[i];
            b.built = SceneFlow.CanLoad(b.region.id);
            b.unlocked = b.built && IsOpenStage(i);
        }
        for (int i = 0; i < paths.Count; i++)
            paths[i].color = boxes[i + 1].unlocked ? UIKit.Blue : Locked;

        foreach (Box b in boxes) b.badge.Show(b.unlocked, b.unlocked && Progress.IsCompleted(b.region.id));

        tagFor = -2;
        root.SetActive(true);
        Refresh(false);
    }

    public void Close()
    {
        root.SetActive(false);
        Closed?.Invoke();
    }

    // Hides the screen without telling anyone it closed (used when a stage was picked).
    public void Hide() => root.SetActive(false);

    // Endless: a stage opens once its own story stage is completed.
    // Story: stage 1 is always open; every other stage once the stage before it is completed.
    bool IsOpenStage(int i) => storyMode ? (i == 0 || Progress.IsCompleted(Regions[i - 1].id))
                                         : Progress.EndlessUnlocked(Regions[i].id);

    int FirstUnlocked()
    {
        for (int i = 0; i < boxes.Count; i++)
            if (SceneFlow.CanLoad(Regions[i].id) && IsOpenStage(i)) return i;
        return 0;
    }

    // Story: start on the furthest stage the player can play.
    int LastUnlocked()
    {
        for (int i = boxes.Count - 1; i >= 0; i--)
            if (SceneFlow.CanLoad(Regions[i].id) && IsOpenStage(i)) return i;
        return 0;
    }

    // ------------------------------------------------------------------ input

    void Update()
    {
        if (!IsOpen) return;
        AnimateBoxes();
        AnimateTagline();
        if (chosen) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool ready = Time.unscaledTime - shownAt > 0.2f;
        int back = boxes.Count;

        if (kb != null)
        {
            bool left = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
            bool right = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
            bool down = kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            bool up = kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;

            if (selected < back)
            {
                if (left) Select(Mathf.Max(0, selected - 1));
                if (right) Select(Mathf.Min(back - 1, selected + 1));
            }

            if (ready && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) { Back(); return; }
            if (ready && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                Activate(selected);
                return;
            }
        }

        if (mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            int hovered = ItemAt(pos);
            if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
            lastMouse = pos;
            if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                Select(hovered);
                Activate(hovered);
            }
        }
    }

    int ItemAt(Vector2 screenPos)
    {
        for (int i = 0; i < boxes.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(boxes[i].rect, screenPos, null)) return i;
        return -1;
    }

    void Select(int index)
    {
        if (index == selected) return;
        selected = index;
        if (index < boxes.Count) lastBox = index;
        Refresh(true);
    }

    void Activate(int index)
    {
        if (index == boxes.Count) { Back(); return; }

        Box b = boxes[index];
        if (!b.unlocked)
        {
            // Locked: a little shake and an error blip.
            shakeIndex = index;
            shakeUntil = Time.unscaledTime + 0.3f;
            AudioManager.Sfx("hunger", 0.5f, 0.03f);
            return;
        }

        chosen = true;
        b.badge.Burst(15);
        AudioManager.PlaySelect();
        StartCoroutine(Choose(b.region.id));
    }

    // A moment for the heart to burst before the screen goes.
    IEnumerator Choose(string id)
    {
        yield return new WaitForSecondsRealtime(0.3f);
        RegionChosen?.Invoke(id);
    }

    void Back()
    {
        if (chosen) return;      // a stage is already starting
        AudioManager.PlaySelect();
        Close();
    }

    // ------------------------------------------------------------------ drawing

    void Refresh(bool playSound)
    {
        if (playSound) AudioManager.PlayHover();

        for (int i = 0; i < boxes.Count; i++)
        {
            Box b = boxes[i];
            bool on = i == selected;
            Color text = b.unlocked ? Color.black : new Color(0.85f, 0.9f, 1f, 1f);

            b.face.color = on ? (b.unlocked ? UIKit.Blue : LockedSelected) : (b.unlocked ? Color.white : Locked);
            b.stage.color = b.name.color = text;
            b.badge.Select(on, playSound);     // no splash as the screen opens, only when you move
        }

        backFace.color = selected == boxes.Count ? UIKit.Blue : Color.white;
        backArrow.enabled = selected == boxes.Count;

        if (selected == boxes.Count) { description.text = ""; return; }
        Box s = boxes[selected];
        if (storyMode)
            description.text = !s.built ? "Coming soon." : (s.unlocked ? s.region.storyDescription
                                                                         : "Finish " + Regions[selected - 1].name + " to unlock.");
        else
            description.text = !s.built ? "Coming soon." : (s.unlocked ? s.region.description : s.region.lockedHint);
    }


    // The status line: a big subtitle under the description (inside the panel) saying UNLOCKED or LOCKED (stage select: CLEARED or NOT CLEARED), flanked by diamonds and rules; it pops in
    // each time the selection changes and rocks gently while it stays.
    RectTransform tagRoot;
    Text tagline;
    Image tagDiamondL, tagDiamondR, tagRuleL, tagRuleR;
    int tagFor = -2;
    const float TagY = -190f;       // from the panel's middle: between the description and the bottom edge
    float tagAt;

    void BuildTagline(RectTransform parent)
    {
        Color soft = new Color(0.62f, 0.8f, 1f, 1f);
        tagRoot = UIKit.Rect("Tagline", parent);
        tagRoot.anchorMin = tagRoot.anchorMax = new Vector2(0.5f, 0.5f);
        tagRoot.anchoredPosition = new Vector2(0f, TagY);
        tagRoot.sizeDelta = Vector2.zero;
        tagline = UIKit.Text("Words", tagRoot, "", 44, Color.white);
        UIKit.Center(tagline.rectTransform, new Vector2(1100f, 70f), Vector2.zero);
        var shadow = tagline.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 1f);
        shadow.effectDistance = new Vector2(4f, -4f);
        tagDiamondL = MakeDiamond(tagRoot, soft); tagDiamondR = MakeDiamond(tagRoot, soft);
        tagRuleL = UIKit.Image("Rule L", tagRoot, soft); tagRuleR = UIKit.Image("Rule R", tagRoot, soft);
    }

    static Image MakeDiamond(Transform parent, Color c)
    {
        Image d = UIKit.Image("Diamond", parent, c);
        d.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return d;
    }

    void AnimateTagline()
    {
        if (tagRoot == null) return;
        if (tagFor != selected)
        {
            tagFor = selected;
            tagAt = Time.unscaledTime;
            string words = "";
            if (selected >= 0 && selected < boxes.Count)
            {
                Box b = boxes[selected];
                words = !b.built ? "COMING SOON" : !b.unlocked ? "LOCKED" : !storyMode ? "UNLOCKED" : Progress.IsCompleted(b.region.id) ? "CLEARED" : "NOT CLEARED";
            }
            tagline.text = words;
        }
        float t = Time.unscaledTime - tagAt;
        float pop = Mathf.Clamp01(t / 0.18f);
        float overshoot = 1f + 0.22f * (1f - pop) * (1f - pop) + 0.04f * Mathf.Exp(-t * 6f) * Mathf.Sin(t * 22f);
        tagRoot.localScale = Vector3.one * overshoot;
        tagRoot.anchoredPosition = new Vector2(0f, TagY + Mathf.Sin(Time.unscaledTime * 2f) * 3f);
        float a = Mathf.SmoothStep(0f, 1f, pop);
        bool on = !string.IsNullOrEmpty(tagline.text);
        float half = tagline.preferredWidth * 0.5f + 34f;
        Color c = tagline.color; c.a = on ? a : 0f; tagline.color = c;
        Place(tagDiamondL, -half, 14f, a, on); Place(tagDiamondR, half, 14f, a, on);
        float ruleLen = Mathf.Lerp(0f, 170f, pop);
        PlaceRule(tagRuleL, -half - 22f - ruleLen * 0.5f, ruleLen, a, on);
        PlaceRule(tagRuleR, half + 22f + ruleLen * 0.5f, ruleLen, a, on);
    }

    static void Place(Image d, float x, float size, float a, bool on)
    {
        d.rectTransform.anchorMin = d.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        d.rectTransform.sizeDelta = new Vector2(size, size);
        d.rectTransform.anchoredPosition = new Vector2(x, 0f);
        Color c = d.color; c.a = on ? a : 0f; d.color = c;
    }

    static void PlaceRule(Image r, float x, float len, float a, bool on)
    {
        r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        r.rectTransform.sizeDelta = new Vector2(len, 4f);
        r.rectTransform.anchoredPosition = new Vector2(x, 0f);
        Color c = r.color; c.a = on ? a * 0.8f : 0f; r.color = c;
    }

    // The selected box grows a little (it no longer bobs, so it stays level with its path); a locked box shakes when you try to play it.
    void AnimateBoxes()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < boxes.Count; i++)
        {
            Box b = boxes[i];
            bool on = i == selected;
            float target = on ? 1.06f : 1f;
            float s = Mathf.Lerp(b.rect.localScale.x, target, 1f - Mathf.Exp(-14f * dt));
            b.rect.localScale = new Vector3(s, s, 1f);

            Vector2 pos = b.home;
            if (i == shakeIndex && t < shakeUntil)
                pos.x += Mathf.Sin(t * 70f) * 8f * ((shakeUntil - t) / 0.3f);
            b.rect.anchoredPosition = pos;
        }
    }
}
