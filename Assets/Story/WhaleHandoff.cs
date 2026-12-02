using UnityEngine;

// The bird stage's ending runs on into the whale's scene without a break (the whale and the spirit are already
// in place when it loads); this tells WhaleStage to start from that picture instead of from black.
public static class WhaleHandoff
{
    public static bool Active;
    public const float PoseOffX = -1.0f;       // and a little to the left, so its nose clears the spirit's place on the right
    public const float PoseOffY = -1.3f;       // the whale sits low in the talk: room above its back for the spirit, the box below

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; }

    // The water of the dialogue scene, top and bottom: the old scene's gradient in the dark of the turtle's dive.
    public static readonly Color Top = new Color(0.27f, 0.47f, 0.77f, 1f);       // the colour the turtle's dive starts in (OceanusDescent.surfaceWater),
    public static readonly Color Bottom = new Color(0.18f, 0.34f, 0.63f, 1f);   // a little darker below: the dive carries on from here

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

// The whale's scene runs on into the dive without a break: the spirit flows out of the whale to the top of the screen
// (where the turtle starts), and the dive begins with it still a spirit; it turns into the turtle as it sinks.
public static class SpiritHandoff
{
    public static bool Active;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; }
}
