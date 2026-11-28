using UnityEngine;

// Something breaking apart: its picture is cut into pieces that fly away from the blow, tumble, sink a
// little and fade. Used when the shark ploughs through seaweed, trash and the rest (ChaseLevel.Smash).
public class ShatterFX : MonoBehaviour
{
    Vector2 velocity;
    float spin, age, life;
    SpriteRenderer view;
    Color colour;

    // Breaks the picture `from` is showing. `blow`: where it was hit from. Doesn't remove the original.
    public static void Burst(SpriteRenderer from, Vector2 blow)
    {
        if (from == null || !from.enabled || from.sprite == null) return;
        Sprite whole = from.sprite;
        Rect art = whole.textureRect;
        float ppu = whole.pixelsPerUnit;
        // More pieces the bigger it is, none thinner than a few pixels.
        int columns = Mathf.Clamp(Mathf.RoundToInt(from.bounds.size.x * 4f), 2, 5);
        int rows = Mathf.Clamp(Mathf.RoundToInt(from.bounds.size.y * 4f), 2, 5);
        Vector2 middle = from.bounds.center;
        Vector2 push = (middle - blow).sqrMagnitude > 0.001f ? (middle - blow).normalized : Vector2.right;
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                var cut = new Rect(art.x + art.width * x / columns, art.y + art.height * y / rows, art.width / columns, art.height / rows);
                Sprite part = Sprite.Create(whole.texture, cut, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
                // Where that piece sits in the object.
                Vector2 local = (cut.center - art.position + whole.textureRectOffset - whole.pivot) / ppu;
                if (from.flipX) local.x = -local.x;
                if (from.flipY) local.y = -local.y;
                ShatterFX piece = new GameObject("Debris").AddComponent<ShatterFX>();
                piece.transform.SetPositionAndRotation(from.transform.TransformPoint(local), from.transform.rotation);
                piece.transform.localScale = from.transform.lossyScale;
                SpriteRenderer r = piece.view = piece.gameObject.AddComponent<SpriteRenderer>();
                r.sprite = part;
                r.flipX = from.flipX; r.flipY = from.flipY;
                r.sharedMaterial = from.sharedMaterial;
                r.sortingLayerID = from.sortingLayerID;
                r.sortingOrder = from.sortingOrder + 1;
                piece.colour = r.color = from.color;
                Vector2 apart = (Vector2)piece.transform.position - middle;
                piece.velocity = apart.normalized * Random.Range(0.8f, 2.6f) + push * Random.Range(1.2f, 3.8f) + Random.insideUnitCircle * 0.8f;
                piece.spin = Random.Range(-420f, 420f);
                piece.life = Random.Range(0.55f, 1f);
            }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life || view == null) { Destroy(gameObject); return; }
        velocity *= Mathf.Exp(-2.4f * dt);          // the water slows it
        velocity.y -= 1.1f * dt;
        spin *= Mathf.Exp(-1.5f * dt);
        transform.position += (Vector3)(velocity * dt);
        transform.Rotate(0f, 0f, spin * dt);
        Color c = colour;
        c.a *= Mathf.Clamp01((life - age) / (life * 0.45f));
        view.color = c;
    }

    void OnDestroy()
    {
        if (view != null && view.sprite != null) Destroy(view.sprite);
    }
}
