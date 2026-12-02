using UnityEngine;

// The bird stage's ending runs on into the whale's scene without a break (the whale and the spirit are already
// in place when it loads); this tells WhaleStage to start from that picture instead of from black.
public static class WhaleHandoff
{
    public static bool Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; }

    // The water of the dialogue scene, top and bottom: the old scene's colours, darker (the talk is in the deep).
    public static readonly Color Top = new Color(0.075f, 0.165f, 0.29f, 1f);
    public static readonly Color Bottom = new Color(0.02f, 0.045f, 0.1f, 1f);

    public static Texture2D MakeGradient()
    {
        const int h = 64;
        Texture2D t = new Texture2D(2, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        {
            Color c = Color.Lerp(Bottom, Top, y / (float)(h - 1));
            t.SetPixel(0, y, c); t.SetPixel(1, y, c);
        }
        t.Apply();
        return t;
    }
}
