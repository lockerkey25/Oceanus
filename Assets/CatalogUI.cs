using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The in-game side of the Catalog. Builds its own UI at runtime and lives across scenes.
//   Toast  : a small banner slides in at the top, "ADDED TO CATALOG", with [F] READ MORE.
//   Reader : F while the toast is up pauses the game and shows the full page.
//            F, Enter or Esc closes it and the game carries on.
// Created automatically the first time something is discovered (see Catalog.Discover).
public class CatalogUI : MonoBehaviour
{
    static CatalogUI instance;
    static int closedFrame = -10;

    public static bool IsReading => instance != null && instance.reading;

    // True while the reader is open and for the frame it closes, so the key that closes it
    // doesn't also dismiss a tutorial card (see ContinueIndicator.Pressed).
    public static bool SwallowsKeys => IsReading || Time.frameCount - closedFrame <= 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        instance = null;
        closedFrame = -10;
        cardsOpen = 0;
        cardClosedAt = -10f;
        covered.Clear();
    }

    // Entries a lesson card introduces (same name and picture, with [F] LEARN MORE): no "added" banner for those
    // as well, or the player sees the same card twice.
    static readonly HashSet<string> covered = new HashSet<string>();
    public static void Covered(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        covered.Add(id);
        if (instance == null) return;
        instance.queue.RemoveAll(p => p.entry.id == id);
        if (instance.toastEntry != null && instance.toastEntry.id == id) instance.EndToast();
    }

    // ---- Tutorial cards ----
    // While a tutorial/intro card is on screen the toast waits, so the two never compete. It
    // slides in right after the card closes.
    static int cardsOpen;
    static float cardClosedAt = -10f;

    public static void CardOpened()
    {
        cardsOpen++;
        if (instance != null) instance.ReturnToastToQueue();  // a toast on screen steps aside
    }

    public static void CardClosed()
    {
        cardsOpen = Mathf.Max(0, cardsOpen - 1);
        cardClosedAt = Time.unscaledTime;
    }

    public static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("Catalog UI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CatalogUI>();
    }

    // ------------------------------------------------------------------ toast settings

    const float ToastWidth = 660f, ToastHeight = 124f;
    const float ToastShownY = -24f, ToastHiddenY = 130f;
    const float SlideIn = 0.28f, Hold = 4.8f, SlideOut = 0.3f;

    private struct Pending { public CatalogEntry entry; public float readyAt; }
    private readonly List<Pending> queue = new List<Pending>();
    const float Grace = 0.7f;       // wait this long after a discovery, in case a card is about to appear
    const float AfterCard = 0.45f;  // and this long after a card closes
    private CatalogEntry toastEntry;
    private float toastTime;
    private RectTransform toast;
    private Image toastIcon;
    private Text toastTitle, toastHeader, toastHint;
    private RectTransform toastFrame;                       // the picture box (pages)
    private Image toastStar;                                // the starfish (achievements)

    private bool reading;
    private int openedFrame = -1;
    private float prevTimeScale = 1f;
    private GameObject readerRoot;
    private CatalogPage readerPage;

    void Awake()
    {
        Canvas canvas = UIKit.NewCanvas("Catalog Canvas", 180, transform);
        Canvas toastCanvas = UIKit.NewCanvas("Catalog Toast Canvas", 620, transform);     // over the endings' black and the pause menu
        BuildToast(toastCanvas.transform);
        BuildReader(canvas.transform);
        toast.gameObject.SetActive(false);
        readerRoot.SetActive(false);
        Catalog.Discovered += OnDiscovered;
    }

    void OnDestroy()
    {
        Catalog.Discovered -= OnDiscovered;
        if (reading) Time.timeScale = prevTimeScale;
    }

    void OnDiscovered(CatalogEntry entry)
    {
        if (covered.Contains(entry.id)) return;
        if (toastEntry == entry) return;                           // an entry is announced once: never again while it is up or waiting
        foreach (Pending waiting in queue) if (waiting.entry == entry) return;
        queue.Add(new Pending { entry = entry, readyAt = Time.unscaledTime + Grace });
    }

    // A card opened while the toast was showing. One that had hardly begun to slide in shows later; one the player
    // has already seen does not come back (it read as the same card popping up twice).
    void ReturnToastToQueue()
    {
        if (toastEntry == null) return;
        if (toastTime < SlideIn * 0.5f) queue.Insert(0, new Pending { entry = toastEntry, readyAt = Time.unscaledTime });
        EndToast();
    }

    // ------------------------------------------------------------------ update
    // A stage that is using F itself says so each frame; the note's "F to read" waits meanwhile.
    static int claimedF = -10;
    public static void ClaimF() => claimedF = Time.frameCount;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetClaim() => claimedF = -10;

    void Update()
    {
        Keyboard kb = Keyboard.current;

        if (reading)
        {
            Time.timeScale = 0f;  // stay paused even if a slow-motion effect is still easing
            readerPage.Tick();
            if (Time.frameCount == openedFrame) return;  // opened this frame by the F that is still down
            if (kb != null && (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame ||
                               kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                               kb.backspaceKey.wasPressedThisFrame))
                CloseReader();
            return;
        }

        if (toastEntry == null && queue.Count > 0 && cardsOpen == 0 &&
            Time.unscaledTime - cardClosedAt > AfterCard && Time.unscaledTime >= queue[0].readyAt)
        {
            CatalogEntry next = queue[0].entry;
            queue.RemoveAt(0);
            StartToast(next);
        }
        if (toastEntry == null) return;

        toastTime += Time.unscaledDeltaTime;
        AnimateToast();

        if (kb != null && kb.fKey.wasPressedThisFrame && toastTime > 0.1f && cardsOpen == 0 && Time.frameCount - claimedF > 2 &&
            string.IsNullOrEmpty(toastEntry.achievement))
            OpenReader(toastEntry);
    }

    // ------------------------------------------------------------------ toast

    void StartToast(CatalogEntry entry)
    {
        toastEntry = entry;
        toastTime = 0f;
        bool achievement = !string.IsNullOrEmpty(entry.achievement);
        toastHeader.text = achievement ? "ACHIEVEMENT" : "ADDED TO CATALOG";
        toastTitle.text = achievement ? entry.achievement.Replace("{name}", PlayerName.Plate) : entry.title.ToUpperInvariant();   // "{name}" is the name the player gave
        Sprite pic = Catalog.IconFor(entry);
        toastIcon.sprite = pic;
        toastIcon.color = Catalog.IconTint(entry);
        toastIcon.enabled = pic != null;
        // An achievement: the starfish instead of the picture box, and nothing to read (it is only a pat on the back).
        toastFrame.gameObject.SetActive(!achievement);
        toastStar.gameObject.SetActive(achievement);
        toastHint.gameObject.SetActive(!achievement);
        // The box grows with its words, so a long line (an achievement) never runs past the edge (user). The picture or
        // starfish keeps its place at the left; the words start 140 in and keep a margin at the right.
        float words = Mathf.Max(toastTitle.preferredWidth, toastHeader.preferredWidth);
        float width = Mathf.Max(ToastWidth, 140f + words + 36f);
        float left = -width * 0.5f, textW = width - 160f, textX = left + 140f + textW * 0.5f;
        toast.sizeDelta = new Vector2(width, ToastHeight);
        toastFrame.anchoredPosition = new Vector2(left + 80f, 0f);
        toastStar.rectTransform.anchoredPosition = new Vector2(left + 80f, 0f);
        toastHeader.rectTransform.sizeDelta = new Vector2(textW, toastHeader.rectTransform.sizeDelta.y);
        toastTitle.rectTransform.sizeDelta = new Vector2(textW, toastTitle.rectTransform.sizeDelta.y);
        toastHint.rectTransform.sizeDelta = new Vector2(textW, toastHint.rectTransform.sizeDelta.y);
        toastHint.rectTransform.anchoredPosition = new Vector2(textX, -32f);
        toastHeader.rectTransform.anchoredPosition = new Vector2(textX, achievement ? 18f : 32f);
        toastTitle.rectTransform.anchoredPosition = new Vector2(textX, achievement ? -10f : 0f);
        toast.gameObject.SetActive(true);
        AudioManager.Sfx("achievement", 0.8f, 0.03f, 0.2f);
    }

    void AnimateToast()
    {
        float y;
        if (toastTime < SlideIn)
        {
            float t = toastTime / SlideIn;
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);
            y = Mathf.Lerp(ToastHiddenY, ToastShownY, ease);
        }
        else if (toastTime < SlideIn + Hold)
        {
            y = ToastShownY;
        }
        else if (toastTime < SlideIn + Hold + SlideOut)
        {
            float t = (toastTime - SlideIn - Hold) / SlideOut;
            y = Mathf.Lerp(ToastShownY, ToastHiddenY, t * t);
        }
        else
        {
            EndToast();
            return;
        }
        toast.anchoredPosition = new Vector2(0f, y);
    }

    void EndToast()
    {
        toastEntry = null;
        toast.gameObject.SetActive(false);
    }

    // The starfish at the end of the HP bar (TideGauge), as a picture: blue-ink outline, orange body.
    static Sprite star;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStar() => star = null;
    static Sprite StarSprite()
    {
        if (star != null) return star;
        string[] rows =
        {
            "....##....",
            "....#o#...",
            "...#oo#...",
            "####oo####",
            "#ooooooyo#",
            ".#ooyyoo#.",
            "..#oooo#..",
            ".#oo##oo#.",
            ".#o#..#o#.",
            ".##....##.",
        };
        Texture2D t = new Texture2D(10, 10, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 10; x++)
            {
                char c = rows[y][x];
                Color32 px = c == '#' ? (Color32)UIKit.Ink : c == 'o' ? new Color32(255, 158, 92, 255) : c == 'y' ? new Color32(255, 214, 140, 255) : new Color32(0, 0, 0, 0);
                t.SetPixel(x, 9 - y, px);
            }
        t.Apply();
        return star = Sprite.Create(t, new Rect(0, 0, 10, 10), new Vector2(0.5f, 0.5f), 100f);
    }

    void BuildToast(Transform parent)
    {
        Image face = UIKit.Box("Toast", parent, new Vector2(ToastWidth, ToastHeight), Vector2.zero, UIKit.Navy, 6f, out Image border);
        toast = border.rectTransform;
        toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 1f);
        toast.pivot = new Vector2(0.5f, 1f);
        toast.anchoredPosition = new Vector2(0f, ToastHiddenY);

        // Picture slot on the left.
        Image iconFrame = UIKit.Image("Icon Frame", face.rectTransform, new Color(0.1f, 0.2f, 0.35f, 1f));
        UIKit.Center(iconFrame.rectTransform, new Vector2(96f, 96f), new Vector2(-250f, 0f));
        toastFrame = iconFrame.rectTransform;
        toastStar = UIKit.Image("Star", face.rectTransform, Color.white);         // an achievement wears the HP bar's starfish, not a picture box
        toastStar.sprite = StarSprite();
        toastStar.preserveAspect = true;
        toastStar.raycastTarget = false;
        UIKit.Center(toastStar.rectTransform, new Vector2(80f, 80f), new Vector2(-250f, 0f));
        toastStar.gameObject.SetActive(false);
        toastIcon = UIKit.Image("Icon", iconFrame.rectTransform, Color.white);
        UIKit.Stretch(toastIcon.rectTransform, 8f);
        toastIcon.preserveAspect = true;

        Text header = UIKit.Text("Header", face.rectTransform, "ADDED TO CATALOG", 13, UIKit.LightBlue, TextAnchor.MiddleLeft);
        toastHeader = header;
        UIKit.Center(header.rectTransform, new Vector2(500f, 20f), new Vector2(60f, 32f));
        toastTitle = UIKit.Text("Title", face.rectTransform, "", 22, Color.white, TextAnchor.MiddleLeft);
        UIKit.Center(toastTitle.rectTransform, new Vector2(500f, 30f), new Vector2(60f, 0f));
        Text hint = UIKit.Text("Hint", face.rectTransform, "[F] READ MORE", 13, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(hint.rectTransform, new Vector2(500f, 20f), new Vector2(60f, -32f));
        toastHint = hint;
    }

    // ------------------------------------------------------------------ reader

    // Shows a page full-screen and pauses the game until it's closed.
    public static void Open(CatalogEntry entry)
    {
        Ensure();
        instance.OpenReader(entry);
    }

    void OpenReader(CatalogEntry entry)
    {
        if (entry == null || reading) return;
        reading = true;
        openedFrame = Time.frameCount;
        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        readerRoot.SetActive(true);
        readerPage.Show(entry, true, Catalog.IconFor(entry), Catalog.IconTint(entry));
        EndToast();  // the page has been read, so the toast is done
        AudioManager.Sfx("card_show", 0.7f, 0.02f);
    }

    void CloseReader()
    {
        reading = false;
        closedFrame = Time.frameCount;
        // Hand back exactly the speed it found: normal, slow motion, or paused by a tutorial card
        // that is still open underneath. (The freeze came from two popups taking the same F press,
        // which CardOpened / cardsOpen now prevents, not from restoring this value.)
        Time.timeScale = prevTimeScale;
        readerRoot.SetActive(false);
        AudioManager.Sfx("ui_select", 0.7f, 0.03f);
    }

    void BuildReader(Transform parent)
    {
        readerRoot = UIKit.Rect("Reader", parent).gameObject;
        RectTransform root = (RectTransform)readerRoot.transform;
        UIKit.Stretch(root);

        UIKit.Stretch(UIKit.Image("Dim", root, new Color(0f, 0f, 0f, 0.65f)).rectTransform);

        Image face = UIKit.Box("Panel", root, new Vector2(1100f, 640f), Vector2.zero, UIKit.Navy, 8f, out Image border);

        readerPage = new CatalogPage(face.rectTransform, new Vector2(1000f, 520f), new Vector2(0f, -30f));

        CloseButton.Add(border.rectTransform, () => { if (reading) CloseReader(); });
    }
}
