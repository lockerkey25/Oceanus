using UnityEngine;

// Project-wide switches for the visual prototypes, saved as Assets/Resources/OceanusVisualSettings.asset
// so they also apply in builds. Flip them from Oceanus > Visual Effects (checkmarks), or select the asset.
//   depthFX      : parallax / god rays / caustics / depth tint / marine snow / diver light in every scene
//   canisterMenu : use the submerged canister main menu scene instead of the original main menu
//   waterFX      : foam / light scattering / refraction on the water surface + splash particles
[CreateAssetMenu(menuName = "Oceanus/Visual Settings")]
public class VisualSettings : ScriptableObject
{
    public bool depthFX = true;
    public bool canisterMenu = false;
    public bool waterFX = true;

    const string ResourcePath = "OceanusVisualSettings";
    static VisualSettings cached;

    public static VisualSettings Get()
    {
        if (cached == null) cached = Resources.Load<VisualSettings>(ResourcePath);
        return cached;
    }

    // Missing asset = the safe defaults (effects on, original menu).
    public static bool DepthFXOn => Get() == null || Get().depthFX;
    // The player's own choice (the small "beta" toggle on the main menu) wins over the project setting.
    public const string MenuChoiceKey = "Oceanus.MenuStyle";   // 1 = new canister menu, 0 = classic menu
    public static bool CanisterMenuOn => PlayerPrefs.HasKey(MenuChoiceKey) ? PlayerPrefs.GetInt(MenuChoiceKey) == 1
                                                                            : Get() != null && Get().canisterMenu;
    public static void SetMenuChoice(bool canister) { PlayerPrefs.SetInt(MenuChoiceKey, canister ? 1 : 0); PlayerPrefs.Save(); }
    public static bool WaterFXOn => Get() == null || Get().waterFX;
}
