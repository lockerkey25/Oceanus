using System.Collections.Generic;
using UnityEngine;

// Keeps the main menu aquarium alive: predators eat prey, and this brings new prey
// in now and then so the population never runs out. New prey appear at one of the
// spots prey started from, away from predators and preferably off screen.
public class EcosystemKeeper : MonoBehaviour
{
    [Tooltip("Prey to keep around. 0 = however many the scene starts with.")]
    public int preyCount = 0;
    [Tooltip("Seconds between new prey while below the count.")]
    public float respawnDelay = 5f;
    [Tooltip("New prey never appear closer than this to a predator.")]
    public float minDistanceFromPredator = 3f;
    public bool preferOffscreen = true;

    private readonly List<GameObject> templates = new List<GameObject>();
    private readonly List<Vector2> spawnPoints = new List<Vector2>();
    private int target;
    private float timer;
    private Camera cam;

    void Awake()
    {
        cam = Camera.main;
        Prey[] prey = FindObjectsByType<Prey>();
        target = preyCount > 0 ? preyCount : prey.Length;

        // One hidden copy of each kind of prey to clone from later.
        var kinds = new HashSet<Sprite>();
        foreach (Prey p in prey)
        {
            spawnPoints.Add(p.transform.position);
            SpriteRenderer sr = p.GetComponent<SpriteRenderer>();
            if (sr == null || !kinds.Add(sr.sprite)) continue;

            GameObject copy = Instantiate(p.gameObject, transform);
            copy.SetActive(false);
            copy.name = p.name + " (template)";
            templates.Add(copy);
        }
        timer = respawnDelay;
    }

    void Update()
    {
        if (templates.Count == 0 || spawnPoints.Count == 0) return;
        if (FindObjectsByType<Prey>().Length >= target) { timer = respawnDelay; return; }

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = respawnDelay;

        if (TryPickSpot(out Vector2 spot))
        {
            GameObject template = templates[Random.Range(0, templates.Count)];
            GameObject fish = Instantiate(template, spot, template.transform.rotation);
            fish.name = template.name.Replace(" (template)", "");
            fish.SetActive(true);
        }
    }

    bool TryPickSpot(out Vector2 spot)
    {
        Pred[] predators = FindObjectsByType<Pred>();

        // First pass: off screen and away from predators. Second pass: just away from predators.
        for (int pass = 0; pass < 2; pass++)
        {
            int start = Random.Range(0, spawnPoints.Count);
            for (int i = 0; i < spawnPoints.Count; i++)
            {
                Vector2 p = spawnPoints[(start + i) % spawnPoints.Count];
                if (pass == 0 && preferOffscreen && OnScreen(p)) continue;

                bool safe = true;
                foreach (Pred pred in predators)
                    if (Vector2.Distance(p, pred.transform.position) < minDistanceFromPredator) { safe = false; break; }

                if (safe) { spot = p; return true; }
            }
        }
        spot = default;
        return false;
    }

    bool OnScreen(Vector2 p)
    {
        if (cam == null || !cam.orthographic) return false;
        Vector2 c = cam.transform.position;
        return Mathf.Abs(p.x - c.x) < cam.orthographicSize * cam.aspect + 0.5f &&
               Mathf.Abs(p.y - c.y) < cam.orthographicSize + 0.5f;
    }
}
