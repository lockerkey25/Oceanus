using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Put this on each object tagged "shelter". Every shelter runs its own random timers:
// first it fades to grey, then later it shatters into pieces and disappears.
public class ShelterDecay : MonoBehaviour
{
    [Header("Timers (seconds)")]
    [Tooltip("Random wait before the shelter turns grey (min, max).")]
    public Vector2 greyTimeRange = new Vector2(25f, 40f);
    [Tooltip("Random wait after turning grey before it breaks (min, max).")]
    public Vector2 breakTimeRange = new Vector2(15f, 25f);

    [Header("Grey Stage")]
    public Color greyColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [Tooltip("Seconds to fade from the normal colour to grey.")]
    public float greyFadeTime = 1.5f;

    [Header("Break Apart")]
    [Tooltip("Pieces per side. 3 = 3x3 = 9 pieces.")]
    public int piecesPerSide = 15;
    [Tooltip("How fast the pieces burst outward.")]
    public float burstSpeed = 0.0001f;
    [Tooltip("Maximum spin of each piece, in degrees per second.")]
    public float spinSpeed = 0f;
    [Tooltip("How quickly the pieces sink. Low values feel like water.")]
    public float pieceGravity = 5f;
    [Tooltip("Seconds before the pieces fully fade away.")]
    public float pieceLifetime = 0.4f;

    private SpriteRenderer sr;

    private class Piece
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Sprite sprite;
        public Vector2 velocity;
        public float spin;
    }

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        StartCoroutine(DecayRoutine());
    }

    IEnumerator DecayRoutine()
    {
        // Stage 1: wait, then turn grey
        yield return new WaitForSeconds(Random.Range(greyTimeRange.x, greyTimeRange.y));
        yield return FadeToGrey();

        // Stage 2: wait again, then break apart
        yield return new WaitForSeconds(Random.Range(breakTimeRange.x, breakTimeRange.y));
        yield return BreakApart();

        Destroy(gameObject);
    }

    IEnumerator FadeToGrey()
    {
        if (sr == null) yield break;

        Color start = sr.color;
        Color target = new Color(greyColor.r, greyColor.g, greyColor.b, start.a);

        float t = 0f;
        while (t < greyFadeTime)
        {
            t += Time.deltaTime;
            sr.color = Color.Lerp(start, target, t / greyFadeTime);
            yield return null;
        }
        sr.color = target;
    }

    IEnumerator BreakApart()
    {
        // Stop working as a shelter immediately: prey can't pick it, predators can see through it
        gameObject.tag = "Untagged";
        foreach (Collider2D c in GetComponents<Collider2D>())
        {
            c.enabled = false;
        }

        AudioManager.Sfx("coral_break", 0.9f);
        List<Piece> pieces = CreatePieces();

        if (pieces != null)
        {
            sr.enabled = false;  // hide the whole shelter; the pieces take its place
        }

        float elapsed = 0f;
        Color baseColor = sr != null ? sr.color : Color.white;

        while (elapsed < pieceLifetime)
        {
            elapsed += Time.deltaTime;
            float alpha = baseColor.a * (1f - elapsed / pieceLifetime);

            if (pieces != null)
            {
                foreach (Piece p in pieces)
                {
                    p.velocity.y -= pieceGravity * Time.deltaTime;
                    p.transform.position += (Vector3)(p.velocity * Time.deltaTime);
                    p.transform.Rotate(0f, 0f, p.spin * Time.deltaTime);

                    Color c = p.renderer.color;
                    c.a = alpha;
                    p.renderer.color = c;
                }
            }
            else if (sr != null)
            {
                // Couldn't split the sprite: just fade the whole thing out instead
                Color c = sr.color;
                c.a = alpha;
                sr.color = c;
            }

            yield return null;
        }

        // Clean up the pieces and the sprites made for them
        if (pieces != null)
        {
            foreach (Piece p in pieces)
            {
                Destroy(p.transform.gameObject);
                Destroy(p.sprite);
            }
        }
    }

    List<Piece> CreatePieces()
    {
        if (sr == null || sr.sprite == null) return null;

        Sprite sprite = sr.sprite;
        Rect texRect;

        try
        {
            texRect = sprite.textureRect;  // fails for tightly packed atlas sprites
        }
        catch
        {
            return null;
        }

        if (sprite.texture == null) return null;

        int n = Mathf.Max(1, piecesPerSide);
        float pieceW = texRect.width / n;
        float pieceH = texRect.height / n;
        Bounds local = sprite.bounds;          // sprite size in its own local space
        Vector3 worldCenter = sr.bounds.center;

        List<Piece> pieces = new List<Piece>();

        for (int x = 0; x < n; x++)
        {
            for (int y = 0; y < n; y++)
            {
                // Cut this piece's region out of the original image
                Rect r = new Rect(texRect.x + x * pieceW, texRect.y + y * pieceH, pieceW, pieceH);
                Sprite pieceSprite = Sprite.Create(sprite.texture, r, new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit);

                GameObject go = new GameObject(name + " piece");
                SpriteRenderer psr = go.AddComponent<SpriteRenderer>();
                psr.sprite = pieceSprite;
                psr.color = sr.color;
                psr.sharedMaterial = sr.sharedMaterial;
                psr.sortingLayerID = sr.sortingLayerID;
                psr.sortingOrder = sr.sortingOrder;
                psr.flipX = sr.flipX;
                psr.flipY = sr.flipY;

                // Place the piece exactly where that part of the shelter was
                Vector3 localCenter = new Vector3(
                    local.min.x + (x + 0.5f) * local.size.x / n,
                    local.min.y + (y + 0.5f) * local.size.y / n,
                    0f);
                if (sr.flipX) localCenter.x = -localCenter.x;
                if (sr.flipY) localCenter.y = -localCenter.y;

                go.transform.position = transform.TransformPoint(localCenter);
                go.transform.rotation = transform.rotation;
                go.transform.localScale = transform.lossyScale;

                // Burst outward from the middle, with some randomness
                Vector2 outward = go.transform.position - worldCenter;
                outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Random.insideUnitCircle.normalized;

                pieces.Add(new Piece
                {
                    transform = go.transform,
                    renderer = psr,
                    sprite = pieceSprite,
                    velocity = outward * burstSpeed * Random.Range(0.6f, 1.2f) + Random.insideUnitCircle * 0.3f,
                    spin = Random.Range(-spinSpeed, spinSpeed)
                });
            }
        }

        return pieces;
    }
}