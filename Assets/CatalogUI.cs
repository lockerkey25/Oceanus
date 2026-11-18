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
    private Text toastTitle;

    private bool reading;
    private int openedFrame = -1;
    private float prevTimeScale = 1f;
    private GameObject readerRoot;
    private Image readerIcon, readerIconFrame;
    private Text readerTitle, readerCategory, readerBody;

    void Awake()
    {
        Canvas canvas = UIKit.NewCanvas("Catalog Canvas", 180, transform);
        BuildToast(canvas.transform);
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
        queue.Add(new Pending { entry = entry, readyAt = Time.unscaledTime + Grace });
    }

    // A card opened while the toast was showing: put it back at the front to show later.
    void ReturnToastToQueue()
    {
        if (toastEntry == null) return;
        queue.Insert(0, new Pending { entry = toastEntry, readyAt = Time.unscaledTime });
        EndToast();
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        Keyboard kb = Keyboard.current;

        if (reading)
        {
            Time.timeScale = 0f;  // stay paused even if a slow-motion effect is still easing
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

        if (kb != null && kb.fKey.wasPressedThisFrame && toastTime > 0.1f && cardsOpen == 0)
            OpenReader(toastEntry);
    }

    // ------------------------------------------------------------------ toast

    void StartToast(CatalogEntry entry)
    {
        toastEntry = entry;
        toastTime = 0f;
        toastTitle.text = entry.title.ToUpperInvariant();
        Sprite pic = Catalog.IconFor(entry);
        toastIcon.sprite = pic;
        toastIcon.color = Catalog.IconTint(entry);
        toastIcon.enabled = pic != null;
        toast.gameObject.SetActive(true);
        AudioManager.Sfx("catalog_add", 0.8f, 0.03f, 0.2f);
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
        toastIcon = UIKit.Image("Icon", iconFrame.rectTransform, Color.white);
        UIKit.Stretch(toastIcon.rectTransform, 8f);
        toastIcon.preserveAspect = true;

        Text header = UIKit.Text("Header", face.rectTransform, "ADDED TO CATALOG", 13, UIKit.LightBlue, TextAnchor.MiddleLeft);
        UIKit.Center(header.rectTransform, new Vector2(500f, 20f), new Vector2(60f, 32f));
        toastTitle = UIKit.Text("Title", face.rectTransform, "", 22, Color.white, TextAnchor.MiddleLeft);
        UIKit.Center(toastTitle.rectTransform, new Vector2(500f, 30f), new Vector2(60f, 0f));
        Text hint = UIKit.Text("Hint", face.rectTransform, "[F] READ MORE", 13, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(hint.rectTransform, new Vector2(500f, 20f), new Vector2(60f, -32f));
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

        readerTitle.text = entry.title.ToUpperInvariant();
        readerCategory.text = entry.category;
        Sprite pic = Catalog.IconFor(entry);
        readerIcon.sprite = pic;
        readerIcon.color = Catalog.IconTint(entry);
        readerIcon.enabled = pic != null;
        readerIconFrame.gameObject.SetActive(true);
        readerBody.text = string.IsNullOrEmpty(entry.longText)
            ? entry.shortText
            : entry.shortText + "\n\n" + entry.longText;

        readerRoot.SetActive(true);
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

        readerIconFrame = UIKit.Image("Icon Frame", face.rectTransform, new Color(0.1f, 0.2f, 0.35f, 1f));
        UIKit.Center(readerIconFrame.rectTransform, new Vector2(240f, 240f), new Vector2(-370f, 90f));
        readerIcon = UIKit.Image("Icon", readerIconFrame.rectTransform, Color.white);
        UIKit.Stretch(readerIcon.rectTransform, 14f);
        readerIcon.preserveAspect = true;

        readerTitle = UIKit.Text("Title", face.rectTransform, "", 34, Color.white, TextAnchor.MiddleLeft);
        UIKit.Center(readerTitle.rectTransform, new Vector2(760f, 56f), new Vector2(150f, 230f));
        readerCategory = UIKit.Text("Category", face.rectTransform, "", 16, new Color(0.5f, 0.8f, 1f, 1f), TextAnchor.MiddleLeft);
        UIKit.Center(readerCategory.rectTransform, new Vector2(760f, 28f), new Vector2(150f, 182f));

        readerBody = UIKit.Text("Body", face.rectTransform, "", 18, UIKit.LightBlue, TextAnchor.UpperLeft, wrap: true);
        readerBody.lineSpacing = 1.6f;
        UIKit.Center(readerBody.rectTransform, new Vector2(760f, 320f), new Vector2(150f, 10f));

        Text footer = UIKit.Text("Footer", face.rectTransform, "[F]  CLOSE", 14, new Color(0.5f, 0.8f, 1f, 1f));
        UIKit.Center(footer.rectTransform, new Vector2(600f, 24f), new Vector2(0f, -285f));
    }
}
