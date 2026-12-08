using UnityEngine;

// Loops sprite frames on this object's SpriteRenderer (the small fish's tail wag).
public class SpriteFlipbook : MonoBehaviour
{
    public Sprite[] frames;
    [Tooltip("Frames per second.")]
    public float fps = 2.5f;
    private SpriteRenderer sr;
    private float t;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        t = Random.value * 4f;   // fish don't all wag in step
    }

    void Update()
    {
        if (sr == null || frames == null || frames.Length == 0) return;
        t += Time.deltaTime * fps;
        if (t > 1000f) t -= 1000f;
        Sprite s = frames[(int)t % frames.Length];
        if (s != null && sr.sprite != s) sr.sprite = s;
    }
}
