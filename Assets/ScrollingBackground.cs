using UnityEngine;

// Put this on an EMPTY parent object that holds your background image copies as children.
// Tiles scroll sideways and wrap around the CAMERA, so the background always fills
// the view, even when the camera follows the player.
public class ScrollingBackground : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("How fast the background scrolls (units per second).")]
    public float speed = 1f;

    [Tooltip("Tick to scroll left instead of right.")]
    public bool moveLeftInstead = false;

    [Header("Camera")]
    [Tooltip("Camera the background should always cover. Leave empty to use the Main Camera.")]
    public Camera targetCamera;

    [Tooltip("Tick to keep the background at the camera's height, so it never runs out above or below.")]
    public bool followCameraY = false;

    [Header("Seams")]
    [Tooltip("How much neighbouring tiles overlap, to hide thin lines between them.")]
    public float tileOverlap = 0.01f;

    [Header("Rendering (keeps the background behind everything)")]
    public string sortingLayer = "Default";
    public int sortingOrder = -100;

    private Transform[] tiles;
    private float spacing;       // distance between tile centres (width minus overlap)
    private float totalWidth;    // length of the whole looping strip
    private float centerOffset;  // gap between a tile's pivot and its visual centre

    void Start()
    {
        if (targetCamera == null) targetCamera = Camera.main;

        if (transform.childCount == 0)
        {
            Debug.LogWarning("ScrollingBackground: add your background image as a child of this object.");
            enabled = false;
            return;
        }

        SpriteRenderer firstRenderer = transform.GetChild(0).GetComponent<SpriteRenderer>();
        if (firstRenderer == null)
        {
            Debug.LogWarning("ScrollingBackground: the tiles need a SpriteRenderer.");
            enabled = false;
            return;
        }

        float tileWidth = firstRenderer.bounds.size.x;
        spacing = tileWidth - tileOverlap;
        centerOffset = firstRenderer.bounds.center.x - firstRenderer.transform.position.x;

        // Make sure there are enough tiles to cover the camera view plus spare ones
        // on each side, adding copies of the first tile if needed.
        float viewWidth = 20f; // fallback if there is no camera
        if (targetCamera != null && targetCamera.orthographic)
        {
            viewWidth = targetCamera.orthographicSize * 2f * targetCamera.aspect;
        }

        int needed = Mathf.CeilToInt(viewWidth / spacing) + 2;
        while (transform.childCount < needed)
        {
            Instantiate(firstRenderer.gameObject, transform);
        }

        // Collect the tiles and push them behind everything else
        int count = transform.childCount;
        tiles = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            tiles[i] = transform.GetChild(i);

            SpriteRenderer sr = tiles[i].GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = sortingOrder;
            }
        }

        totalWidth = spacing * count;

        // Line all tiles up edge to edge, centred on the camera
        float camX = targetCamera != null ? targetCamera.transform.position.x : transform.position.x;
        float startX = camX - totalWidth / 2f + spacing / 2f;
        Vector3 first = tiles[0].position;

        for (int i = 0; i < count; i++)
        {
            tiles[i].position = new Vector3(startX + i * spacing - centerOffset, first.y, first.z);
        }
    }

    // LateUpdate runs after the camera has moved this frame, so the tiles wrap
    // around where the camera actually is.
    void LateUpdate()
    {
        if (tiles == null) return;

        float direction = moveLeftInstead ? -1f : 1f;
        float delta = direction * speed * Time.deltaTime;
        float camX = targetCamera != null ? targetCamera.transform.position.x : transform.position.x;

        if (followCameraY && targetCamera != null)
        {
            Vector3 parentPos = transform.position;
            parentPos.y = targetCamera.transform.position.y;
            transform.position = parentPos;
        }

        foreach (Transform tile in tiles)
        {
            Vector3 p = tile.position;
            p.x += delta;

            // Keep every tile within half a strip of the camera. A tile that falls
            // too far behind jumps to the front. 'while' handles big camera jumps too.
            float offset = (p.x + centerOffset) - camX;
            while (offset < -totalWidth / 2f) { p.x += totalWidth; offset += totalWidth; }
            while (offset >= totalWidth / 2f) { p.x -= totalWidth; offset -= totalWidth; }

            tile.position = p;
        }
    }
}