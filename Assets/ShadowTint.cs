using UnityEngine;
using UnityEngine.UI;

// One colour rule for the whole game: shadows are never grey or black, they carry the blue of the
// fish's outline leaning a touch towards purple. A full-screen layer on top of every scene and menu:
//   - darks are lifted towards Shadow Colour (pure black becomes a deep blue-violet);
//   - everything else leans very slightly cool, so greys keep some colour;
//   - whites and bright highlights stay as they are.
// It builds itself when the game starts. Turn it off with ShadowTint.Enabled.
public class ShadowTint : MonoBehaviour
{
    public static bool Enabled = true;
    public static Color ShadowColor = new Color(0.078f, 0.056f, 0.22f, 1f);   // between #2022BD and violet, kept deep
    public static Color Lean = new Color(0.975f, 0.962f, 1f, 1f);

    static ShadowTint instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (!Enabled || instance != null) return;
        Shader shader = Resources.Load<Shader>("Shaders/OceanusShadowTint");
        if (shader == null || !shader.isSupported) { Debug.LogWarning("ShadowTint: shader missing, shadows stay as drawn."); return; }
        GameObject go = new GameObject("Shadow Tint");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ShadowTint>();
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;      // above every other screen layer
        // Lean first (multiply), then lift the shadows (screen).
        Layer(go.transform, "Lean", shader, Lean, UnityEngine.Rendering.BlendMode.DstColor, UnityEngine.Rendering.BlendMode.Zero);
        Layer(go.transform, "Shadows", shader, ShadowColor, UnityEngine.Rendering.BlendMode.One, UnityEngine.Rendering.BlendMode.OneMinusSrcColor);
    }

    static void Layer(Transform parent, string name, Shader shader, Color color,
                      UnityEngine.Rendering.BlendMode source, UnityEngine.Rendering.BlendMode destination)
    {
        Material m = new Material(shader) { name = "Shadow Tint " + name };
        m.SetColor("_Color", color);
        m.SetFloat("_SrcBlend", (float)source);
        m.SetFloat("_DstBlend", (float)destination);
        Image image = UIKit.Image(name, parent, Color.white);
        image.material = m;
        UIKit.Stretch(image.rectTransform);
    }
}
