using UnityEngine;
using UnityEngine.SceneManagement;

// Notices when the player first sees something worth a Catalog page and discovers it.
// It lives across scenes and checks four times a second what is on screen:
//   Seaweed       : anything tagged Food
//   Ocean Trash   : anything tagged Trash
//   Microplastics : Trash that uses the microplastic dot sprite
//   Predators     : any Pred (Stage 2)
//   Coral Reef    : anything tagged shelter
//   Fishing Nets + Industrial Fishing : any fishing net (NetTrap)
// (The shark chase's goal coral is discovered by ChaseDirector when the SHELTER card shows.)
// It stays quiet in the main menu aquarium and the intro.
public class CatalogWatcher : MonoBehaviour
{

    private static CatalogWatcher instance;
    private float timer;
    private float sceneLoadedAt;
    const float GraceAfterLoad = 2.2f;

    void Awake()
    {
        sceneLoadedAt = Time.unscaledTime;  // also covers pressing Play straight into a level
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => sceneLoadedAt = Time.unscaledTime;

    static Sprite SpriteOf(GameObject o)
    {
        SpriteRenderer sr = o != null ? o.GetComponent<SpriteRenderer>() : null;
        return sr != null ? sr.sprite : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        GameObject go = new GameObject("Catalog Watcher");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CatalogWatcher>();
    }

    void Update()
    {
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;
        timer = 0.25f;

        string scene = SceneManager.GetActiveScene().name;
        if (SceneFlow.IsMainMenu(scene) || scene == SceneFlow.Intro) return;
        // Give the tutorial cards (which start about 1.5 s into a level) a chance to introduce
        // things first, so a card and the catalog toast don't appear at the same moment.
        if (Time.unscaledTime - sceneLoadedAt < GraceAfterLoad) return;
        if (Catalog.AllSaved) return;

        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return;

        if (!Catalog.IsSaved("seaweed")) CheckTag("Food", cam, o => Catalog.Discover("seaweed", SpriteOf(o)));
        if (!Catalog.IsSaved("trash") || !Catalog.IsSaved("microplastics"))
            CheckTag("Trash", cam, o => Catalog.Discover(Microplastic.Is(o) ? "microplastics" : "trash", SpriteOf(o)));
        if (!Catalog.IsSaved("coral")) CheckTag("shelter", cam, o => Catalog.Discover("coral", SpriteOf(o)));

        // Fishing nets (and the Industrial Fishing page they sit in): any net on screen. The Reef's net card
        // is skipped once it was seen in the chase (tutorials show once), so the card alone can't be relied on.
        if (!Catalog.IsSaved("net") || !Catalog.IsSaved("fishing"))
            foreach (NetTrap n in NetTrap.All)
                if (n != null && !n.IsTorn && OnScreen(cam, n.transform.position))
                {
                    if (!Catalog.IsSaved("net")) Catalog.Discover("net", SpriteOf(n.gameObject));
                    if (!Catalog.IsSaved("fishing")) Catalog.Discover("fishing");
                    break;
                }

        if (!Catalog.IsSaved("predator"))
            foreach (Pred p in Pred.All)
                if (OnScreen(cam, p.transform.position)) { Catalog.Discover("predator", SpriteOf(p.gameObject)); break; }
    }

    static void CheckTag(string tag, Camera cam, System.Action<GameObject> found)
    {
        GameObject[] objects;
        try { objects = GameObject.FindGameObjectsWithTag(tag); }
        catch (UnityException) { return; }  // the tag doesn't exist in this project

        foreach (GameObject o in objects)
        {
            if (!OnScreen(cam, o.transform.position)) continue;
            found(o);
            // Keep going: trash and microplastics may both be on screen at once.
        }
    }

    // Inside the view, a little in from the edges so it's clearly visible.
    static bool OnScreen(Camera cam, Vector2 p)
    {
        Vector2 c = cam.transform.position;
        float h = cam.orthographicSize - 0.3f, w = cam.orthographicSize * cam.aspect - 0.5f;
        return Mathf.Abs(p.x - c.x) < w && Mathf.Abs(p.y - c.y) < h;
    }
}
