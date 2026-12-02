using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A scene change you cannot see: the last frame of the old scene is photographed, kept on screen across the load
// (so there is no black, no flash of an empty scene, no hitch), and then melts away to reveal the new scene, which
// has been built to start on the same picture. Used where one story scene runs straight on into the next
// (bird -> whale -> Oceanus).
public class SceneHold : MonoBehaviour
{
    RawImage picture;
    Texture2D tex;
    float born;
    const float Wait = 0.3f, Melt = 1.0f;       // the new scene builds itself under the picture, then it melts away

    // Photographs the screen, loads `scene`, and carries the photograph over.
    public static IEnumerator Load(string scene)
    {
        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
        if (shot != null)
        {
            GameObject go = new GameObject("Scene Hold");
            DontDestroyOnLoad(go);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            GameObject img = new GameObject("Picture");
            img.transform.SetParent(go.transform, false);
            RawImage pic = img.AddComponent<RawImage>();
            pic.texture = shot; pic.raycastTarget = false;
            RectTransform rt = pic.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            SceneHold hold = go.AddComponent<SceneHold>();
            hold.picture = pic; hold.tex = shot;
        }
        SceneManager.LoadScene(scene);
    }

    void Start() { born = Time.unscaledTime; }

    void Update()
    {
        float age = Time.unscaledTime - born;
        if (age < Wait) return;
        float k = Mathf.Clamp01((age - Wait) / Melt);
        picture.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, k));
        if (k >= 1f) { if (tex != null) Destroy(tex); Destroy(gameObject); }
    }
}
