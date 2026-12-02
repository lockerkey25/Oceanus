using System;
using System.Collections.Generic;
using UnityEngine;

// The Catalog: an in-game encyclopedia that fills up as the player meets things.
//   Catalog.Discover("seaweed");        // first time = a toast "NEW CATALOG ENTRY" appears
//   Catalog.IsDiscovered("seaweed");
// The toast says [F] READ MORE; pressing F pauses the game and shows the full page.
// All pages (text and pictures) live in Assets/Resources/CatalogDatabase.asset.
// Discoveries are saved in PlayerPrefs. See also CatalogWatcher (finds things on screen).
public static class Catalog
{
    const string Prefix = "Oceanus.Catalog.";

    // Fired the first time an entry is discovered (CatalogUI shows the toast).
    public static event Action<CatalogEntry> Discovered;

    private static CatalogDatabase db;
    // Pictures of things the player actually met, used when a page has no icon set.
    private static readonly Dictionary<string, Sprite> seenIcons = new Dictionary<string, Sprite>();

    // Domain reload is off in this project, so statics survive pressing Stop.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        db = null;
        Discovered = null;
        seenIcons.Clear();
    }

    public static IReadOnlyList<CatalogEntry> Entries => Database().entries;

    static CatalogDatabase Database()
    {
        if (db != null) return db;
        db = Resources.Load<CatalogDatabase>("CatalogDatabase");
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<CatalogDatabase>();
            db.entries = CatalogDatabase.Defaults();
        }
        return db;
    }

    // The page's picture: the one set in the asset, or the sprite of the thing the player met.
    public static Sprite IconFor(CatalogEntry entry)
    {
        if (entry == null) return null;
        if (entry.icon != null) return entry.icon;
        return seenIcons.TryGetValue(entry.id, out Sprite s) ? s : null;
    }

    // Tint for an entry's picture. Microplastics are see-through white dots that vanished on the light
    // catalog rows (playtest: "the text blurs in"), so they're shown in a solid plastic pink.
    public static Color IconTint(CatalogEntry e) => e != null && e.id == "microplastics" ? new Color(0.86f, 0.36f, 0.66f, 1f) : Color.white;

    // Living things get the tall character card; everything else the picture-and-text page.
    public static bool IsLiving(CatalogEntry e)
    {
        if (e == null) return false;
        string c = (e.category ?? "").ToLowerInvariant();
        return c.Contains("plant") || c.Contains("animal") || c.Contains("habitat") || e.id == "seaweed" || e.id == "predator" || e.id == "coral";
    }

    // Reputable sources for "Learn more" (government science agencies and museums, not Wikipedia).
    static readonly Dictionary<string, string> sources = new Dictionary<string, string>
    {
        { "seaweed", "https://oceanservice.noaa.gov/facts/kelp.html" },
        { "trash", "https://marinedebris.noaa.gov/" },
        { "microplastics", "https://oceanservice.noaa.gov/facts/microplastics.html" },
        { "predator", "https://oceanservice.noaa.gov/facts/ocean-food-web.html" },
        { "coral", "https://oceanservice.noaa.gov/education/tutorial_corals/welcome.html" },
    };

    public static string UrlFor(CatalogEntry e)
    {
        if (e == null) return null;
        if (!string.IsNullOrEmpty(e.url)) return e.url;
        return sources.TryGetValue(e.id, out string u) ? u : null;
    }

    public static CatalogEntry Get(string id)
    {
        foreach (CatalogEntry e in Entries)
            if (e.id == id) return e;
        return null;
    }

    // Saved as discovered (ignores the editor "unlock all" switch).
    public static bool IsSaved(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    // Discovered, or unlocked by Oceanus > Test Shortcuts > Unlock Everything.
    public static bool IsDiscovered(string id) => Progress.DevUnlockAll || IsSaved(id);

    public static int DiscoveredCount
    {
        get
        {
            int n = 0;
            foreach (CatalogEntry e in Entries) if (IsDiscovered(e.id)) n++;
            return n;
        }
    }

    public static bool AllSaved
    {
        get
        {
            foreach (CatalogEntry e in Entries) if (!IsSaved(e.id)) return false;
            return true;
        }
    }

    // Marks an entry as discovered. Returns true if it was new (and the toast will show).
    // 'seen' is the sprite of the thing that was met; it becomes the page's picture if the
    // asset has none.
    public static bool Discover(string id, Sprite seen = null)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (seen != null && !seenIcons.ContainsKey(id)) seenIcons[id] = seen;
        if (IsSaved(id)) return false;
        CatalogEntry entry = Get(id);
        if (entry == null)
        {
            Debug.LogWarning($"Catalog: no entry with id '{id}'.");
            return false;
        }

        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        CatalogUI.Ensure();
        Discovered?.Invoke(entry);
        return true;
    }

    public static void ResetAll()
    {
        foreach (CatalogEntry e in Entries) PlayerPrefs.DeleteKey(Prefix + e.id);
        PlayerPrefs.Save();
    }
}
