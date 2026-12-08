using UnityEngine;
using UnityEngine.Rendering.Universal;

// Gives one character a shape under light: its own material (Shaders/CharacterShade), which lights it from the
// sprite's normal map. Brighter from the surface, darker and bluer underneath, a blue rim from below and behind.
// This only keeps the shader told which way the sprite is turned and how bright the sea is where it swims.
public class CharacterLight : MonoBehaviour
{
    SpriteRenderer body;
    Material skin;
    Light2D scene;

    // key, shadow, rim: strengths. bump: how much the normal map's slopes are exaggerated (for gentle ones).
    public static CharacterLight Add(SpriteRenderer body, float key, float shadow, float rim, float bump)
    {
        Shader shader = Resources.Load<Shader>("Shaders/CharacterShade");
        if (body == null || shader == null || !shader.isSupported) return null;     // it stays as it was
        CharacterLight c = new GameObject(body.name + " Light").AddComponent<CharacterLight>();
        c.body = body;
        // Its own material, so every other sprite is left alone.
        c.skin = new Material(shader) { name = "Character shade" };
        c.skin.SetFloat("_Light", key);
        c.skin.SetFloat("_Shade", shadow);
        c.skin.SetFloat("_RimStrength", rim);
        c.skin.SetFloat("_Bump", bump);
        body.sharedMaterial = c.skin;
        return c;
    }

    void Start()
    {
        foreach (Light2D l in FindObjectsByType<Light2D>())
            if (l.lightType == Light2D.LightType.Global) { scene = l; break; }
    }

    void LateUpdate()
    {
        if (body == null) { Destroy(gameObject); return; }
        // The sprite's own right and up, as they lie in the world (it mirrors by a negative scale, and it tilts).
        Vector2 right = body.transform.TransformVector(Vector3.right).normalized;
        Vector2 up = body.transform.TransformVector(Vector3.up).normalized;
        skin.SetVector("_Axes", new Vector4(right.x, right.y, up.x, up.y));
        // It darkens with the sea round it, but only half as much: it must stay easy to see.
        Color sea = scene != null ? scene.color * scene.intensity : Color.white;
        skin.SetColor("_Ambient", Color.Lerp(Color.white, sea, 0.5f));
    }

    void OnDestroy()
    {
        if (skin != null) Destroy(skin);
    }
}
