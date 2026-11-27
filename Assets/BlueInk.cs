using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Black outlines become the main character's blue (UIKit.Ink). The art is recoloured on disk
// (Tools/blue_outlines.py) and the code-built menus use UIKit.Ink; this catches the black frames and
// text outlines saved inside scenes, as each scene loads, without editing the scenes.
// The Game Over screen is left black.
public static class BlueInk
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects()) Paint(root);
    }

    static bool Blackish(Color c) => c.r < 0.1f && c.g < 0.1f && c.b < 0.1f;

    public static void Paint(GameObject root)
    {
        // Text and picture outlines.
        foreach (Shadow s in root.GetComponentsInChildren<Shadow>(true))
            if (s is Outline && Blackish(s.effectColor) && !IsGameOver(s)) s.effectColor = Ink(s.effectColor.a);
        // Frames: a plain black box with its fill drawn on top of it. Fades and bars have no fill.
        foreach (Image image in root.GetComponentsInChildren<Image>(true))
        {
            if (image.sprite != null || !Blackish(image.color) || image.color.a < 0.9f || IsGameOver(image)) continue;
            foreach (Transform child in image.transform)
                if (child.GetComponent<Image>() != null) { image.color = Ink(image.color.a); break; }
        }
    }

    static bool IsGameOver(Component c) => c.GetComponentInParent<GameOverMenu>(true) != null;

    static Color Ink(float alpha)
    {
        Color c = UIKit.Ink;
        c.a = alpha;
        return c;
    }
}
