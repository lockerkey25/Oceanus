using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Press ESC in any stage to pause (in the shark chase only after its tutorial).
// Minimal on purpose:
//   RESUME      carries on
//   OPTIONS     music and sound effects on/off and volume (the same panel and rules as the main menu's)
//   RESTART     starts this stage again
//   MAIN MENU   back to the main menu
// W / S or up / down choose, Enter or Space confirm, Esc resumes. Same pixel look as the main menu.
// Not in any scene: it builds itself when the chase or the Reef loads.
public class PauseMenu : MonoBehaviour
{
    private enum Kind { Resume, Music, Sound, Restart, Menu, Options }
    private class Row
    {
        public Kind kind;
        public RectTransform rect;
        public Image face;
        public Text label, arrow;
        public Image[] blocks;
    }

    private const int Steps = 10;
    private static readonly Color Selected = new Color(0.2f, 0.5f, 0.82f, 1f);

    private GameObject root;
    private GameObject panel;                      // the PAUSED panel, hidden while OPTIONS is up
    private OptionsMenu options;
    private readonly Row[] rows = new Row[4];
    private static readonly Kind[] Order = { Kind.Resume, Kind.Options, Kind.Restart, Kind.Menu };

    // Cutscenes (e.g. the Reef's net ending) switch pausing off while they run.
    static bool blocked;
    public static void Block(bool on) => blocked = on;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetBlock() => blocked = false;
    private int selected;
    private bool open, leaving;
    private float openedAt, savedScale = 1f;
    private int lastBlockedFrame = -10;
    private bool savedReefInput, savedChaseInput;
    private PlayerMovement reefPlayer;
    private PlayerMovement_chase chasePlayer;
    private FishHealth bird;
    private Vector2 lastMouse;

    // ------------------------------------------------------------------ hook
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;   // the bird and whale stages create this themselves
        new GameObject("Pause Menu").AddComponent<PauseMenu>();
    }

    void Awake()
    {
        reefPlayer = FindAnyObjectByType<PlayerMovement>();
        chasePlayer = FindAnyObjectByType<PlayerMovement_chase>();
        if (reefPlayer == null && chasePlayer == null) bird = FindAnyObjectByType<FishHealth>();   // the bird stage
        Build();
    }

    // ------------------------------------------------------------------ UI
    void Build()
    {
        Canvas canvas = UIKit.NewCanvas("Pause", 600, transform);
        root = UIKit.Rect("Root", canvas.transform).gameObject;
        RectTransform rt = (RectTransform)root.transform;
        UIKit.Stretch(rt);
        UIKit.Stretch(UIKit.Image("Dim", rt, new Color(0f, 0.03f, 0.08f, 0.7f)).rectTransform);
        Image face = UIKit.Box("Panel", rt, new Vector2(520f, 530f), Vector2.zero, UIKit.Navy, 8f, out Image border);
        panel = border.gameObject;
        CloseButton.Add(border.rectTransform, Close, 56f, 18f);   // the X resumes
        Text title = UIKit.Text("Title", face.rectTransform, "PAUSED", 44, Color.white);
        UIKit.Center(title.rectTransform, new Vector2(460f, 60f), new Vector2(0f, 190f));

        string[] names = { "RESUME", "OPTIONS", "RESTART", "MAIN MENU" };
        for (int i = 0; i < rows.Length; i++)
        {
            Row r = new Row { kind = Order[i] };
            Image rowFace = UIKit.Box("Row", face.rectTransform, new Vector2(400f, 70f), new Vector2(0f, 90f - i * 92f), Color.white, 5f, out Image rowBorder);
            r.rect = rowBorder.rectTransform;
            r.face = rowFace;
            r.arrow = UIKit.Text("Arrow", rowFace.rectTransform, ">", 26, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(r.arrow.rectTransform);
            r.arrow.rectTransform.offsetMin = new Vector2(18f, 0f);
            r.label = UIKit.Text("Label", rowFace.rectTransform, names[i], 28, Color.black, TextAnchor.MiddleCenter);
            UIKit.Stretch(r.label.rectTransform);   // centred in the bar; the > arrow stays at the left
            if (r.kind == Kind.Music || r.kind == Kind.Sound)
            {
                r.blocks = new Image[Steps];
                for (int b = 0; b < Steps; b++)
                {
                    Image block = UIKit.Image("Block", rowFace.rectTransform, Color.black);
                    UIKit.Center(block.rectTransform, new Vector2(18f, 32f), new Vector2(10f + b * 24f, 0f));
                    r.blocks[b] = block;
                }
            }
            rows[i] = r;
        }
        BuildOptions(rt);
        root.SetActive(false);
    }

    // The options panel, built here with the same rows as the main menu's, and run by the same script.
    void BuildOptions(RectTransform parent)
    {
        // Inactive while it is put together: OptionsMenu reads its rows as soon as it wakes.
        GameObject host = UIKit.Rect("Options Menu", parent).gameObject;
        host.SetActive(false);
        UIKit.Stretch((RectTransform)host.transform);
        Image face = UIKit.Box("Panel", host.transform, new Vector2(880f, 610f), Vector2.zero, UIKit.Navy, 8f, out Image border);
        Text title = UIKit.Text("Title", face.rectTransform, "OPTIONS", 44, Color.white);
        UIKit.Center(title.rectTransform, new Vector2(780f, 60f), new Vector2(0f, 230f));

        var kinds = new[] { OptionsMenu.RowKind.MusicToggle, OptionsMenu.RowKind.SfxToggle, OptionsMenu.RowKind.MusicVolume,
                            OptionsMenu.RowKind.SfxVolume, OptionsMenu.RowKind.Back };
        string[] names = { "MUSIC", "SOUND EFFECTS", "MUSIC VOLUME", "SOUND VOLUME", "BACK" };
        var list = new OptionsMenu.Row[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            bool back = kinds[i] == OptionsMenu.RowKind.Back;
            bool slider = kinds[i] == OptionsMenu.RowKind.MusicVolume || kinds[i] == OptionsMenu.RowKind.SfxVolume;
            Image fill = UIKit.Box(names[i], face.rectTransform, new Vector2(back ? 400f : 780f, 70f),
                                   new Vector2(0f, back ? -220f : 130f - i * 84f), Color.white, 5f, out Image edge);
            var row = new OptionsMenu.Row { kind = kinds[i], root = edge.rectTransform, fill = fill };
            Text arrow = UIKit.Text("Arrow", fill.rectTransform, ">", 26, Color.black, TextAnchor.MiddleLeft);
            UIKit.Stretch(arrow.rectTransform);
            arrow.rectTransform.offsetMin = new Vector2(18f, 0f);
            row.arrow = arrow;
            row.label = UIKit.Text("Label", fill.rectTransform, names[i], 22, Color.black, back ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            UIKit.Stretch(row.label.rectTransform);
            if (!back)
            {
                row.label.rectTransform.offsetMin = new Vector2(52f, 0f);
                row.valueText = UIKit.Text("Value", fill.rectTransform, "", 24, Color.black, TextAnchor.MiddleRight);
                UIKit.Stretch(row.valueText.rectTransform);
                row.valueText.rectTransform.offsetMax = new Vector2(-32f, 0f);
            }
            if (slider)
            {
                Image track = UIKit.Image("Track", fill.rectTransform, new Color(0f, 0f, 0f, 0.28f));
                UIKit.Center(track.rectTransform, new Vector2(280f, 16f), Vector2.zero);
                Image level = UIKit.Image("Level", track.rectTransform, UIKit.Navy);
                UIKit.Stretch(level.rectTransform);
                Image handle = UIKit.Image("Handle", track.rectTransform, UIKit.Ink);
                UIKit.Center(handle.rectTransform, new Vector2(16f, 40f), Vector2.zero);
                row.sliderTrack = track.rectTransform;
                row.sliderFill = level.rectTransform;
                row.sliderHandle = handle.rectTransform;
            }
            list[i] = row;
        }

        options = host.AddComponent<OptionsMenu>();
        options.rows = list;
        options.panelRoot = border.gameObject;
        options.selectedFill = Selected;
        options.Closed += () =>
        {
            panel.SetActive(true);
            openedAt = Time.unscaledTime;          // the press that closed it doesn't act here too
            Refresh();
        };
        border.gameObject.SetActive(false);
        host.SetActive(true);
    }

    void Refresh()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            Row r = rows[i];
            bool on = i == selected;
            r.face.color = on ? Selected : Color.white;
            r.arrow.enabled = on;
            if (r.blocks != null)
            {
                int level = Level(r.kind);
                for (int b = 0; b < Steps; b++)
                    r.blocks[b].color = b < level ? (on ? Color.white : new Color(0.03f, 0.09f, 0.19f, 1f))
                                                  : new Color(0f, 0f, 0f, on ? 0.35f : 0.18f);
            }
        }
    }

    // ------------------------------------------------------------------ volume helpers
    static int Level(Kind kind)
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return Steps;
        float v = kind == Kind.Music ? am.MusicVolume : am.SfxVolume;
        return Mathf.Clamp(Mathf.RoundToInt(v * Steps), 1, Steps);
    }

    static void SetLevel(Kind kind, int level)
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return;
        float v = Mathf.Clamp(level, 1, Steps) / (float)Steps;
        if (kind == Kind.Music) am.MusicVolume = v; else am.SfxVolume = v;
    }

    // ------------------------------------------------------------------ allowed?
    bool HasControl()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == SceneFlow.Whale || scene == SceneFlow.Oceanus) return true;   // story scenes: always pausable
        if (reefPlayer != null) return reefPlayer.inputEnabled && !reefPlayer.IsDead;
        if (chasePlayer != null) return chasePlayer.inputEnabled && !chasePlayer.IsDead;
        return bird != null && !bird.IsDead && bird.HasControl();
    }

    bool CanPause()
    {
        if (blocked || leaving || Time.timeScale < 0.99f || !HasControl() || CatalogUI.SwallowsKeys) return false;
        if (SceneManager.GetActiveScene().name == SceneFlow.Chase && !ChaseDirector.PauseAllowed) return false;   // after the dash lesson
        return true;
    }

    // ------------------------------------------------------------------ every frame
    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (!open)
        {
            // Another screen (a card, the catalog) was just closed with Esc: don't open on the same press.
            if (Time.timeScale < 0.99f) lastBlockedFrame = Time.frameCount;
            if (kb.escapeKey.wasPressedThisFrame && Time.frameCount - lastBlockedFrame > 2 && CanPause()) Open();
            return;
        }
        if (leaving || options.IsOpen) return;     // the options panel reads the keys itself

        bool ready = Time.unscaledTime - openedAt > 0.15f;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) Select(selected - 1);
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) Select(selected + 1);
        Row row = rows[selected];
        if (row.blocks != null)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Nudge(row, -1);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Nudge(row, 1);
        }
        if (ready && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (ready && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            Activate(row);

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 pos = mouse.position.ReadValue();
            int hovered = RowAt(pos);
            if (hovered >= 0 && (pos - lastMouse).sqrMagnitude > 0.01f) Select(hovered);
            lastMouse = pos;
            if (ready && hovered >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                Select(hovered);
                Row clicked = rows[hovered];
                if (clicked.blocks != null)
                {
                    int block = BlockAt(clicked, pos);
                    if (block >= 0) { SetLevel(clicked.kind, block + 1); AudioManager.PlayHover(); Refresh(); }
                }
                else Activate(clicked);
            }
        }
    }

    int RowAt(Vector2 screenPos)
    {
        for (int i = 0; i < rows.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(rows[i].rect, screenPos, null)) return i;
        return -1;
    }

    int BlockAt(Row r, Vector2 screenPos)
    {
        for (int b = 0; b < r.blocks.Length; b++)
        {
            RectTransform br = r.blocks[b].rectTransform;
            // A little slack either side so the gaps between blocks still count.
            Vector3[] c = new Vector3[4];
            br.GetWorldCorners(c);
            float pad = (c[2].x - c[0].x) * 0.15f;
            if (screenPos.x >= c[0].x - pad && screenPos.x <= c[2].x + pad) return b;
        }
        return -1;
    }

    void Select(int index)
    {
        int next = (index % rows.Length + rows.Length) % rows.Length;
        if (next == selected) return;
        selected = next;
        AudioManager.PlayHover();
        Refresh();
    }

    void Nudge(Row r, int dir)
    {
        SetLevel(r.kind, Level(r.kind) + dir);
        AudioManager.PlayHover();
        Refresh();
    }

    void Activate(Row r)
    {
        switch (r.kind)
        {
            case Kind.Resume: Close(); break;
            case Kind.Options:
                AudioManager.PlaySelect();
                panel.SetActive(false);
                options.Open();
                break;
            case Kind.Restart: StartCoroutine(Leave(false)); break;
            case Kind.Menu: StartCoroutine(Leave(true)); break;
        }
    }

    // ------------------------------------------------------------------ open / close
    void Open()
    {
        open = true;
        openedAt = Time.unscaledTime;
        savedScale = Time.timeScale;
        Time.timeScale = 0f;
        // The world is frozen; also stop the fish from reading keys (Space would still start a dash).
        if (reefPlayer != null) { savedReefInput = reefPlayer.inputEnabled; reefPlayer.inputEnabled = false; }
        if (chasePlayer != null) { savedChaseInput = chasePlayer.inputEnabled; chasePlayer.inputEnabled = false; }
        selected = 0;
        if (Mouse.current != null) lastMouse = Mouse.current.position.ReadValue();
        root.SetActive(true);
        options.Close();
        panel.SetActive(true);
        Refresh();
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
    }

    void Close()
    {
        open = false;
        root.SetActive(false);
        Time.timeScale = savedScale > 0f ? savedScale : 1f;
        if (reefPlayer != null) reefPlayer.inputEnabled = savedReefInput;
        if (chasePlayer != null) chasePlayer.inputEnabled = savedChaseInput;
        lastBlockedFrame = Time.frameCount;
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
    }

    IEnumerator Leave(bool toMenu)
    {
        leaving = true;
        AudioManager.PlaySelect();
        BubbleWipe wipe = BubbleWipe.Get();
        wipe.SetBars(0f);
        yield return wipe.Cover(0.8f);
        Time.timeScale = 1f;
        AudioManager.MusicLocked = false;
        if (toMenu) SceneFlow.LoadMainMenu();
        else SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        // Never leave the game paused if this goes away with the menu open.
        if (open) Time.timeScale = savedScale > 0f ? savedScale : 1f;
    }
}
