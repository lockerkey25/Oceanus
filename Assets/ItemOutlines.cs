using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A thin coloured outline round every pickup so food and hazards read at a glance:
//   faint green = something to eat,  red = trash (it hurts), the turtle's plastic bags included.
// Microplastics get no outline: they are repainted as bright rimmed dots instead (Microplastic). The outline is eight faint copies of the sprite just behind it,
// pushed out by a fixed number of SCREEN pixels, so it stays a crisp 2 px line whatever the
// item's size or the camera zoom. The copies mirror the item every frame (sprite, flip), hide
// while a tutorial FlashHighlight is blinking the item, and work for anything spawned later.
// ItemOutlines.Track(obj, colour) outlines any other object, e.g. the spiky floor corals.
// Not in any scene: it builds itself when a stage loads.
[DefaultExecutionOrder(500)]   // copies each item after anything that reshapes it this frame (SeaweedSway)
public class ItemOutlines : MonoBehaviour
{
    [Header("Look")]
    public Color foodColor = new Color(0.35f, 1f, 0.45f, 1f);
    public Color trashColor = UIKit.Danger;
    [Tooltip("Opacity of the red (harmful) outline (lower = fainter).")]
    [Range(0f, 1f)] public float opacity = 0.7f;
    [Tooltip("Opacity of the green (edible) outline: a soft hint, fainter than the warnings.")]
    [Range(0f, 1f)] public float foodOpacity = 0.4f;
    [Tooltip("How much the opacity breathes (0 = steady).")]
    [Range(0f, 0.5f)] public float pulse = 0.1f;
    [Tooltip("Outline thickness in screen pixels.")]
    public float outlinePixels = 2f;
    [Tooltip("How often new items are looked for, in seconds.")]
    public float scanInterval = 0.4f;

    private class Outlined
    {
        public Transform owner;
        public SpriteRenderer ownerRenderer;
        public SpriteRenderer[] copies;
        public Color color;
        public float fade = 1f;      // this item's own share of the opacity (the bird stage's are fainter)
    }

    // Eight directions: the four sides and the four corners (corners are shorter so the ring is round).
    private static readonly Vector2[] Dirs =
    {
        new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(-0.7071f, 0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f), new Vector2(0.7071f, -0.7071f),
    };

    private static ItemOutlines instance;
    private readonly List<Outlined> items = new List<Outlined>();
    private readonly HashSet<GameObject> done = new HashSet<GameObject>();
    private string foodTag = "Food", trashTag = "Trash";
    private Camera cam;
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        instance = null;
        unlit = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase && scene.name != SceneFlow.Bird && scene.name != SceneFlow.Oceanus) return;
        new GameObject("Item Outlines").AddComponent<ItemOutlines>();
    }

    // Outline any object that has a SpriteRenderer (used for things that are not tagged pickups).
    public static void Track(GameObject go, Color color, float fade = 1f)
    {
        if (instance == null || go == null) return;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null || instance.done.Contains(go)) return;
        instance.done.Add(go);
        Outlined o = instance.Make(go.transform, sr, color);
        o.fade = fade;
        instance.items.Add(o);
    }

    public static readonly Color FoodGreen = new Color(0.35f, 1f, 0.45f, 1f);

    void Awake()
    {
        instance = this;
        PlayerMovement reef = FindAnyObjectByType<PlayerMovement>();
        PlayerMovement_chase chase = FindAnyObjectByType<PlayerMovement_chase>();
        if (reef != null) { foodTag = reef.foodTag; trashTag = reef.trashTag; }
        else if (chase != null) { foodTag = chase.foodTag; trashTag = chase.trashTag; }
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (now >= nextScan)
        {
            nextScan = now + scanInterval;
            Scan(foodTag, foodColor);
            Scan(trashTag, trashColor);
            ScanHarmful();
        }

        // One screen pixel in world units (changes when the camera zooms in or out).
        float worldPerPixel = cam != null && Screen.height > 0 ? 2f * cam.orthographicSize / Screen.height : 0.01f;
        float reach = worldPerPixel * outlinePixels;
        float breath = 1f + pulse * Mathf.Sin(now * 3f);

        for (int i = items.Count - 1; i >= 0; i--)
        {
            Outlined o = items[i];
            if (o.owner == null) { items.RemoveAt(i); continue; }

            // While the tutorial is blinking this item, it blinks by itself; the outline steps aside.
            bool flashing = FlashHighlight.IsFlashing(o.owner.gameObject);
            bool visible = !flashing && o.ownerRenderer != null && o.ownerRenderer.enabled;

            Vector3 s = o.owner.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(s.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(s.y));
            for (int k = 0; k < o.copies.Length; k++)
            {
                SpriteRenderer c = o.copies[k];
                if (c == null) continue;
                c.enabled = visible;
                if (!visible) continue;
                // Mirror the item every frame: it swaps and flips its sprite as it drifts.
                c.sprite = o.ownerRenderer.sprite;
                c.flipX = o.ownerRenderer.flipX;
                c.flipY = o.ownerRenderer.flipY;
                // Offsets are in the item's own units, so divide the world distance by its scale.
                c.transform.localPosition = new Vector3(Dirs[k].x * reach / sx, Dirs[k].y * reach / sy, 0f);
                bool edible = o.color == foodColor || o.color == FoodGreen;
                c.color = new Color(o.color.r, o.color.g, o.color.b, (edible ? foodOpacity : opacity) * breath * o.fade);
            }
        }
    }

    // Predators and nets can hurt you too, so they wear the same red as trash.
    void ScanHarmful()
    {
        foreach (Pred p in FindObjectsByType<Pred>(FindObjectsSortMode.None)) AddOutline(p.GetComponentInChildren<SpriteRenderer>(), trashColor);
        foreach (ChaseShark s in FindObjectsByType<ChaseShark>(FindObjectsSortMode.None)) AddOutline(s.body, trashColor);
    }

    void AddOutline(SpriteRenderer sr, Color color)
    {
        if (sr == null || sr.sprite == null || done.Contains(sr.gameObject)) return;
        done.Add(sr.gameObject);
        items.Add(Make(sr.transform, sr, color));
    }

    void Scan(string tag, Color color)
    {
        GameObject[] found;
        try { found = GameObject.FindGameObjectsWithTag(tag); }
        catch (UnityException) { return; }   // the tag does not exist in this project
        foreach (GameObject go in found)
        {
            if (done.Contains(go)) continue;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            done.Add(go);
            if (Microplastic.Is(go)) { Microplastic.Dress(sr); continue; }     // its own bright look, no outline
            items.Add(Make(go.transform, sr, color));
        }
    }

    Outlined Make(Transform owner, SpriteRenderer sr, Color color)
    {
        Outlined o = new Outlined { owner = owner, ownerRenderer = sr, color = color, copies = new SpriteRenderer[Dirs.Length] };
        Material flat = UnlitMaterial();   // unlit, so the water's blue light cannot turn red into purple
        for (int i = 0; i < Dirs.Length; i++)
        {
            GameObject g = new GameObject("Outline");   // FlashHighlight skips objects with this name
            g.transform.SetParent(owner, false);
            SpriteRenderer c = g.AddComponent<SpriteRenderer>();
            c.sprite = sr.sprite;
            c.flipX = sr.flipX;
            c.flipY = sr.flipY;
            c.sortingLayerID = sr.sortingLayerID;
            c.sortingOrder = sr.sortingOrder - 1;
            c.sharedMaterial = flat != null ? flat : sr.sharedMaterial;
            c.color = new Color(color.r, color.g, color.b, 0f);
            o.copies[i] = c;
        }
        return o;
    }

    static Material unlit;
    static Material UnlitMaterial()
    {
        if (unlit != null) return unlit;
        // Flat-colour shader (Resources/Shaders): the outline is exactly its colour, whatever the item looks like.
        Shader s = Resources.Load<Shader>("Shaders/OceanusFlatSprite");
        if (s == null) { Debug.LogWarning("ItemOutlines: Resources/Shaders/OceanusFlatSprite is missing, using the plain sprite shader."); s = Shader.Find("Sprites/Default"); }
        if (s != null) unlit = new Material(s);
        return unlit;
    }
}
