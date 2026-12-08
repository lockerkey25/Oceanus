using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Story shark chase: a small coral marker so the player knows the chase ends. Until the shelter coral shows
// up it sits on the right edge ("CORAL IN 120 m", counting down); once the coral is out it floats over it.
// Built by itself when the chase loads (not in Endless, which has no shelter).
public class ChaseShelterMarker : MonoBehaviour
{
    static readonly Color Mint = new Color(0.55f, 0.97f, 0.86f, 1f);
    ChaseDirector director;
    Camera cam;
    RectTransform canvas, marker, diamond, pointer;
    CanvasGroup group;
    Text words;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Chase || SceneFlow.Endless) return;
        new GameObject("Chase Shelter Marker").AddComponent<ChaseShelterMarker>();
    }

    void Start()
    {
        director = FindAnyObjectByType<ChaseDirector>();
        cam = Camera.main;
        if (director == null || cam == null) { Destroy(gameObject); return; }
        Canvas c = UIKit.NewCanvas("Shelter Marker", 121, transform);
        c.pixelPerfect = false;
        canvas = (RectTransform)c.transform;
        marker = UIKit.Rect("Marker", canvas);
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = Vector2.zero;
        group = marker.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        Image edge = UIKit.Image("Diamond", marker, UIKit.Ink);
        diamond = edge.rectTransform;
        diamond.sizeDelta = new Vector2(34f, 34f);
        diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image face = UIKit.Image("Face", diamond, Mint);
        UIKit.Stretch(face.rectTransform, 5f);
        Image glyph = UIKit.Image("Coral", face.rectTransform, Color.white);
        glyph.sprite = ReefQuests.CoralIconSprite();
        glyph.preserveAspect = true;
        UIKit.Center(glyph.rectTransform, new Vector2(17f, 17f), Vector2.zero);
        glyph.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image arrow = UIKit.Image("Pointer", marker, Mint);
        arrow.sprite = FishPointer.Arrow(Mint);
        pointer = arrow.rectTransform;
        pointer.sizeDelta = new Vector2(22f, 22f);
        words = UIKit.Text("Words", marker, "", 16, Color.white);
        UIKit.Center(words.rectTransform, new Vector2(300f, 26f), new Vector2(0f, -42f));
        Outline o = words.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(2f, -2f);
    }

    void Update()
    {
        if (group == null) return;
        if (director == null) { group.alpha = 0f; return; }
        bool show = director.HasShelter && Time.timeScale > 0f && (director.ShelterCountdown >= 0f || director.ShelterCoral != null);
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, 4f * Time.unscaledDeltaTime);
        if (!show) return;

        float k = Screen.height / 1080f;
        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 4f;
        Transform coral = director.ShelterCoral;
        SpriteRenderer art = coral != null ? coral.GetComponentInChildren<SpriteRenderer>() : null;
        Vector2 aim;
        if (art != null && cam.WorldToScreenPoint(art.bounds.center).x < Screen.width)
        {
            Bounds b = art.bounds;                 // above the coral, the triangle at its middle
            aim = ReefQuests.Point(cam, canvas, marker, pointer, new Vector2(b.center.x, b.max.y + 0.9f), b.center, bob, 200f, 150f, 300f);
            words.text = "REACH THE CORAL";
        }
        else
        {
            // Not in sight yet: it waits on the right edge, counting down.
            Vector2 screen = new Vector2(Screen.width - 200f * k, Screen.height * 0.62f);
            aim = Vector2.right;
            float left = director.ShelterMetres;
            words.text = coral != null ? "REACH THE CORAL" : left >= 0f ? "CORAL IN " + Mathf.CeilToInt(left) + " m" : "CORAL AHEAD";
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 local);
            marker.anchoredPosition = Vector2.Lerp(marker.anchoredPosition, local, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            pointer.anchoredPosition = aim * (44f + bob);
            pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f);
        }
        words.rectTransform.anchoredPosition = new Vector2(0f, aim.y < -0.3f ? 42f : -42f);     // clear of the triangle
    }
}
