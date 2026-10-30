using System.Collections.Generic;
using UnityEngine;

// Endless background strip (e.g. the sky): copies of one sprite laid edge to edge
// across the screen, moving at a fraction of the camera's speed so it feels far away.
//   Factor 0 = stuck to the screen (infinitely far), 1 = moves with the world.
// Every other copy is mirrored so neighbours always join without a seam.
public class ParallaxLoop : MonoBehaviour
{
    public Sprite sprite;
    [Range(0f, 1f)] public float factor = 0.06f;
    [Tooltip("World Y of the sprite's center.")]
    public float y;
    public bool mirror = true;
    [Tooltip("Pixels trimmed off each edge of the art before tiling. The sky's outer pixels " +
             "are see-through, which shows up as a dark line where copies meet.")]
    public float edgeTrimPixels = 3f;
    public Color color = Color.white;
    public Material material;
    public string sortingLayer = "bg";
    public int sortingOrder = -50;
    [Tooltip("Camera to follow. Empty = the main camera.")]
    public Camera targetCamera;

    private readonly List<SpriteRenderer> copies = new List<SpriteRenderer>();
    private Sprite tile;

    void LateUpdate()
    {
        if (sprite == null) return;
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;
        if (tile == null) tile = Trimmed(sprite, edgeTrimPixels);

        float camX = targetCamera.transform.position.x;
        float halfW = targetCamera.orthographicSize * targetCamera.aspect;
        float w = tile.bounds.size.x - 0.005f;  // a hair of overlap so no gap can open up
        float offset = camX * (1f - factor);

        int first = Mathf.FloorToInt((camX - halfW - offset) / w);
        int last = Mathf.FloorToInt((camX + halfW - offset) / w);
        int needed = last - first + 1;
        while (copies.Count < needed) copies.Add(NewCopy());

        for (int i = 0; i < copies.Count; i++)
        {
            SpriteRenderer sr = copies[i];
            bool used = i < needed;
            if (sr.gameObject.activeSelf != used) sr.gameObject.SetActive(used);
            if (!used) continue;

            int k = first + i;
            float sx = mirror && (k & 1) == 1 ? -1f : 1f;
            float centerX = offset + (k + 0.5f) * w;
            // Place it so the sprite's visual center sits on the tile center, mirrored or not.
            sr.transform.position = new Vector3(centerX - tile.bounds.center.x * sx, y - tile.bounds.center.y, 0f);
            sr.transform.localScale = new Vector3(sx, 1f, 1f);
        }
    }

    // Same art with a few pixels cut off every side, keeping the original size and center.
    static Sprite Trimmed(Sprite source, float trim)
    {
        if (trim <= 0f || source.packed && source.packingMode == SpritePackingMode.Tight) return source;
        Rect r = source.rect;
        Rect inner = new Rect(r.x + trim, r.y + trim, r.width - trim * 2f, r.height - trim * 2f);
        if (inner.width <= 1f || inner.height <= 1f) return source;
        Vector2 pivot = new Vector2((source.pivot.x - trim) / inner.width, (source.pivot.y - trim) / inner.height);
        Sprite s = Sprite.Create(source.texture, inner, pivot, source.pixelsPerUnit);
        s.name = source.name + " (trimmed)";
        return s;
    }

    SpriteRenderer NewCopy()
    {
        GameObject go = new GameObject(sprite.name + " (loop)");
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = tile;
        sr.color = color;
        if (material != null) sr.sharedMaterial = material;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }
}
