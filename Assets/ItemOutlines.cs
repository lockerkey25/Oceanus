using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// A soft coloured outline round every pickup so food and hazards read at a glance:
//   green = food (safe to eat),  red = trash (it hurts).
// Microplastics are left alone. The outline is four faint copies of the sprite behind it, so
// it follows the item, works for anything spawned later, and needs no art. Not in any scene:
// it builds itself when the chase or the Reef loads.
public class ItemOutlines : MonoBehaviour
{
    [Header("Look")]
    public Color foodColor = new Color(0.35f, 1f, 0.45f, 1f);
    public Color trashColor = new Color(1f, 0.25f, 0.2f, 1f);
    [Tooltip("Opacity of the outline (lower = fainter).")]
    [Range(0f, 1f)] public float opacity = 0.38f;
    [Tooltip("How much the opacity breathes (0 = steady).")]
    [Range(0f, 0.5f)] public float pulse = 0.12f;
    [Tooltip("Outline thickness in world units.")]
    public float thickness = 0.035f;
    [Tooltip("How often new items are looked for, in seconds.")]
    public float scanInterval = 0.4f;

    private class Outlined
    {
        public Transform owner;
        public SpriteRenderer[] copies;
        public Color color;
    }

    private readonly List<Outlined> items = new List<Outlined>();
    private readonly HashSet<int> done = new HashSet<int>();
    private string foodTag = "Food", trashTag = "Trash";
    private Sprite microplastic;
    private float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneFlow.Game && scene.name != SceneFlow.Chase) return;
        new GameObject("Item Outlines").AddComponent<ItemOutlines>();
    }

    void Awake()
    {
        PlayerMovement reef = FindAnyObjectByType<PlayerMovement>();
        PlayerMovement_chase chase = FindAnyObjectByType<PlayerMovement_chase>();
        if (reef != null) { foodTag = reef.foodTag; trashTag = reef.trashTag; }
        else if (chase != null) { foodTag = chase.foodTag; trashTag = chase.trashTag; }
        ReefTutorial tutorial = FindAnyObjectByType<ReefTutorial>();
        if (tutorial != null) microplastic = tutorial.microplasticSprite;
    }

    void Update()
    {
        float now = Time.unscaledTime;
        if (now >= nextScan)
        {
            nextScan = now + scanInterval;
            Scan(foodTag, foodColor);
            Scan(trashTag, trashColor);
        }

        float a = opacity * (1f + pulse * Mathf.Sin(now * 3f));
        for (int i = items.Count - 1; i >= 0; i--)
        {
            Outlined o = items[i];
            if (o.owner == null) { RemoveCopies(o); items.RemoveAt(i); continue; }
            foreach (SpriteRenderer c in o.copies)
                if (c != null) c.color = new Color(o.color.r, o.color.g, o.color.b, a);
        }
    }

    void Scan(string tag, Color color)
    {
        GameObject[] found;
        try { found = GameObject.FindGameObjectsWithTag(tag); }
        catch (UnityException) { return; }   // the tag does not exist in this project
        foreach (GameObject go in found)
        {
            int id = go.GetInstanceID();
            if (done.Contains(id)) continue;
            SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) continue;
            done.Add(id);
            if (microplastic != null && sr.sprite == microplastic) continue;   // leave microplastics as they are
            items.Add(Make(go.transform, sr, color));
        }
    }

    Outlined Make(Transform owner, SpriteRenderer sr, Color color)
    {
        Vector3 s = owner.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(s.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(s.y));
        Vector2[] dirs = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
        Outlined o = new Outlined { owner = owner, color = color, copies = new SpriteRenderer[dirs.Length] };
        for (int i = 0; i < dirs.Length; i++)
        {
            GameObject g = new GameObject("Outline");
            g.transform.SetParent(owner, false);
            // Offsets are in the item's own units, so divide the world thickness by its scale.
            g.transform.localPosition = new Vector3(dirs[i].x * thickness / sx, dirs[i].y * thickness / sy, 0f);
            SpriteRenderer c = g.AddComponent<SpriteRenderer>();
            c.sprite = sr.sprite;
            c.flipX = sr.flipX;
            c.flipY = sr.flipY;
            c.sortingLayerID = sr.sortingLayerID;
            c.sortingOrder = sr.sortingOrder - 1;
            c.sharedMaterial = sr.sharedMaterial;
            c.color = new Color(color.r, color.g, color.b, 0f);
            o.copies[i] = c;
        }
        return o;
    }

    static void RemoveCopies(Outlined o)
    {
        if (o.copies == null) return;
        foreach (SpriteRenderer c in o.copies) if (c != null) Destroy(c.gameObject);
    }
}
