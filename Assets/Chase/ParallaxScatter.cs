using System.Collections.Generic;
using UnityEngine;

// Scatters sprites (coral, seaweed silhouettes) along a baseline at random spacing,
// at their own parallax depth, endlessly. Used for depth in the chase:
//   Factor below 1 = farther than the play area (moves slower), above 1 = nearer (faster).
public class ParallaxScatter : MonoBehaviour
{
    public Sprite[] sprites;
    [Tooltip("0 = stuck to the screen, 1 = moves with the world, above 1 = in front of it.")]
    public float factor = 0.5f;
    [Tooltip("World Y the bottoms of the sprites stand on.")]
    public float baselineY = -1f;
    [Tooltip("Gap between pieces (min, max), in layer units.")]
    public Vector2 spacing = new Vector2(2.5f, 6f);
    [Tooltip("Height of each piece in world units (min, max).")]
    public Vector2 height = new Vector2(1f, 2f);
    public Color color = new Color(0.1f, 0.25f, 0.4f, 0.85f);
    public Material material;
    public string sortingLayer = "bg";
    public int sortingOrder = -30;
    public Camera targetCamera;

    class Piece
    {
        public SpriteRenderer renderer;
        public float layerX;
        public float halfWidth;
    }

    private readonly List<Piece> active = new List<Piece>();
    private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    private float nextX = float.NaN;

    void LateUpdate()
    {
        if (sprites == null || sprites.Length == 0) return;
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;

        float camX = targetCamera.transform.position.x;
        float halfW = targetCamera.orthographicSize * targetCamera.aspect;
        float offset = camX * (1f - factor);

        if (float.IsNaN(nextX)) nextX = camX - halfW - offset + Random.Range(0f, spacing.y);

        // Fill to just past the right edge of the screen.
        while (nextX + offset < camX + halfW + 3f)
        {
            Spawn(nextX);
            nextX += Random.Range(spacing.x, spacing.y);
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Piece p = active[i];
            float worldX = p.layerX + offset;
            if (worldX + p.halfWidth < camX - halfW - 2f)
            {
                p.renderer.gameObject.SetActive(false);
                pool.Push(p.renderer);
                active.RemoveAt(i);
                continue;
            }
            Vector3 pos = p.renderer.transform.position;
            p.renderer.transform.position = new Vector3(worldX, pos.y, pos.z);
        }
    }

    void Spawn(float layerX)
    {
        Sprite sprite = sprites[Random.Range(0, sprites.Length)];
        if (sprite == null) return;

        SpriteRenderer sr = pool.Count > 0 ? pool.Pop() : NewRenderer();
        sr.gameObject.SetActive(true);
        sr.sprite = sprite;

        float h = Random.Range(height.x, height.y);
        float scale = h / Mathf.Max(0.01f, sprite.bounds.size.y);
        float flip = Random.value < 0.5f ? -1f : 1f;
        sr.transform.localScale = new Vector3(scale * flip, scale, 1f);
        float bottom = -sprite.bounds.min.y * scale;
        sr.transform.position = new Vector3(0f, baselineY + bottom, 0f);

        active.Add(new Piece { renderer = sr, layerX = layerX, halfWidth = sprite.bounds.extents.x * scale });
    }

    SpriteRenderer NewRenderer()
    {
        GameObject go = new GameObject("Parallax Piece");
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.color = color;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }
}
