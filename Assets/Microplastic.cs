using UnityEngine;

// The tiny plastic specks. The original pink art and size, only less see-through than they are placed (14%), so
// they can be seen. Only the picture changes: the hitbox is as before.
// ItemOutlines dresses them as it finds them. Everything that asks "is this a microplastic?" asks Is().
public class Microplastic : MonoBehaviour
{
    const string ArtPrefix = "1c69c72b";          // the placed sprite (Assets/1c69c72b-...png)
    const float Opacity = 0.8f;

    public static bool Is(GameObject go)
    {
        if (go == null) return false;
        if (go.GetComponent<Microplastic>() != null) return true;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        return sr != null && sr.sprite != null && sr.sprite.name.StartsWith(ArtPrefix);
    }

    public static void Dress(SpriteRenderer sr)
    {
        if (sr == null || sr.GetComponent<Microplastic>() != null) return;
        sr.gameObject.AddComponent<Microplastic>();
        Color c = sr.color;
        c.a = Mathf.Max(c.a, Opacity);
        sr.color = c;
    }
}
