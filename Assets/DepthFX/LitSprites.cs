using UnityEngine;

// Sprites made in code must be given the LIT sprite material explicitly; otherwise they can end up with
// the plain unlit one, which ignores 2D lights and normal maps (everything looks flat).
public static class LitSprites
{
    static Material lit;

    public static Material Material
    {
        get
        {
            if (lit != null) return lit;
            Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (s != null) lit = new Material(s) { name = "Sprite-Lit (runtime)" };
            return lit;
        }
    }

    static Material unlit;
    // For things that must stay plainly visible whatever the lights are doing (the whale).
    public static SpriteRenderer Unlit(SpriteRenderer r)
    {
        if (unlit == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (s == null) s = Shader.Find("Sprites/Default");
            if (s != null) unlit = new Material(s) { name = "Sprite-Unlit (runtime)" };
        }
        if (r != null && unlit != null) r.sharedMaterial = unlit;
        return r;
    }
    public static SpriteRenderer Apply(SpriteRenderer r)
    {
        Material m = Material;
        if (r != null && m != null) r.sharedMaterial = m;
        return r;
    }
}
