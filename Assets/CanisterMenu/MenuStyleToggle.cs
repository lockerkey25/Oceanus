using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A small "beta" link in the bottom-right corner of both main menus to switch between the new canister
// menu and the classic one. The choice is saved (PlayerPrefs), so it also works in builds. Builds itself
// whenever a main menu scene loads; only shown if the canister menu scene is in the build.
public class MenuStyleToggle : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        return;     // removed: no "BETA: NEW/CLASSIC MENU" link any more
#pragma warning disable CS0162
        if (!SceneFlow.IsMainMenu(scene.name) || !SceneFlow.CanLoad(SceneFlow.CanisterMenu)) return;
        new GameObject("Menu Style Toggle (beta)").AddComponent<MenuStyleToggle>();
#pragma warning restore CS0162
    }

    Text label;
    bool onCanister;

    void Start()
    {
        onCanister = SceneManager.GetActiveScene().name == SceneFlow.CanisterMenu;
        Canvas canvas = UIKit.NewCanvas("Beta Toggle", 700, transform);
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();

        Image bg = UIKit.Image("Button", canvas.transform, new Color(0.02f, 0.07f, 0.16f, 0.55f));
        RectTransform rt = bg.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-24f, 20f);
        rt.sizeDelta = new Vector2(330f, 40f);
        bg.raycastTarget = true;
        label = UIKit.Text("Label", rt, onCanister ? "BETA: CLASSIC MENU" : "BETA: NEW MENU", 16, new Color(0.8f, 0.92f, 1f, 0.85f));
        UIKit.Stretch(label.rectTransform);
        Button b = bg.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        ColorBlock cb = b.colors; cb.highlightedColor = new Color(1.6f, 1.6f, 1.6f, 1f); b.colors = cb;
        b.onClick.AddListener(Switch);
    }

    void Switch()
    {
        AudioManager.PlaySelect();
        VisualSettings.SetMenuChoice(!onCanister);
        SceneManager.LoadScene(SceneFlow.MenuScene);
    }
}
