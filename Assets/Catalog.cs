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

    // Domain reload is off in this project, so statics survive pressing Stop.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        db = null;
        Discovered = null;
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

    public static CatalogEntry Get(string id)
    {
        foreach (CatalogEntry e in Entries)
            if (e.id == id) return e;
        return null;
    }

    // Saved as discovered (ignores the editor "unlock all" switch).
    public static bool IsSaved(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    // Discovered, or unlocked by Oceanus > Dev > Unlock All.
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
    public static bool Discover(string id)
    {
        if (string.IsNullOrEmpty(id) || IsSaved(id)) return false;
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
