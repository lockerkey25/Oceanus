using UnityEngine;

// The white rubble heap a dead coral leaves on the reef. The pictures are baked from each coral's own
// art by Tools/make_coral_rubble.py (Resources/CoralRubble/*.bytes). It fades in as the coral collapses.
public class CoralRubble : MonoBehaviour
{
    SpriteRenderer sr;
    float age, fade;

    // The baked picture called `name`, or null. `width` is how wide it is to be in its own units.
    public static Sprite Picture(string name, float width)
    {
        TextAsset data = Resources.Load<TextAsset>("CoralRubble/" + name);
        if (data == null || width <= 0f) return null;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.LoadImage(data.bytes);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width / width);
    }

    public static CoralRubble Place(Sprite picture, Vector3 position, Vector3 scale, int sortingLayer, int order, float fade = 0.35f)
    {
        GameObject go = new GameObject("Coral Rubble");
        go.transform.position = position;
        go.transform.localScale = scale;
        CoralRubble rubble = go.AddComponent<CoralRubble>();
        rubble.sr = go.AddComponent<SpriteRenderer>();
        rubble.sr.sprite = picture;
        rubble.sr.sortingLayerID = sortingLayer;
        rubble.sr.sortingOrder = order;
        rubble.sr.color = new Color(1f, 1f, 1f, 0f);
        rubble.fade = Mathf.Max(0.01f, fade);
        return rubble;
    }

    void Update()
    {
        age += Time.deltaTime;
        sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(age / fade));
        if (age >= fade) enabled = false;
    }
}
