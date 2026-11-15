using UnityEngine;
using UnityEngine.SceneManagement;

// Notices when the player first sees something worth a Catalog page and discovers it.
// It lives across scenes and checks four times a second what is on screen:
//   Seaweed       : anything tagged Food
//   Ocean Trash   : anything tagged Trash
//   Microplastics : Trash that uses the microplastic dot sprite
//   Predators     : any Pred (Stage 2)
//   Coral Reef    : anything tagged shelter
// (The shark chase's goal coral is discovered by ChaseDirector when the SHELTER card shows.)
// It stays quiet in the main menu aquarium and the intro.
public class CatalogWatcher : MonoBehaviour
{
    // The microplastic dot's sprite file starts with this (Assets/1c69c72b-...png).
    const string MicroplasticSpritePrefix = "1c69c72b";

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
            CheckTag("Trash", cam, o => Catalog.Discover(IsMicroplastic(o) ? "microplastics" : "trash", SpriteOf(o)));
        if (!Catalog.IsSaved("coral")) CheckTag("shelter", cam, o => Catalog.Discover("coral", SpriteOf(o)));

        if (!Catalog.IsSaved("predator"))
            foreach (Pred p in FindObjectsByType<Pred>())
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

    static bool IsMicroplastic(GameObject o)
    {
        SpriteRenderer sr = o.GetComponent<SpriteRenderer>();
        return sr != null && sr.sprite != null && sr.sprite.name.StartsWith(MicroplasticSpritePrefix);
    }

    // Inside the view, a little in from the edges so it's clearly visible.
    static bool OnScreen(Camera cam, Vector2 p)
    {
        Vector2 c = cam.transform.position;
        float h = cam.orthographicSize - 0.3f, w = cam.orthographicSize * cam.aspect - 0.5f;
        return Mathf.Abs(p.x - c.x) < w && Mathf.Abs(p.y - c.y) < h;
    }
}
