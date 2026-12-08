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
        filePictures.Clear();
    }

    public static IReadOnlyList<CatalogEntry> Entries => Database().entries;

    // The pages that sit inside the page `id` (in list order).
    public static List<CatalogEntry> ChildrenOf(string id)
    {
        var list = new List<CatalogEntry>();
        foreach (CatalogEntry e in Entries) if (!string.IsNullOrEmpty(e.parent) && e.parent == id) list.Add(e);
        return list;
    }

    // The pictures of a page's gallery: the ones written on it and its real photographs, then one for every page that
    // names it as its parent, each with its own photographs. (A page with no pictures written on it starts with its
    // own drawing and words.)
    public static List<CatalogItem> GalleryOf(CatalogEntry e)
    {
        var list = new List<CatalogItem>();
        if (e == null) return list;
        if (e.gallery != null) list.AddRange(e.gallery);
        List<CatalogEntry> kids = ChildrenOf(e.id);
        int photos = e.photos != null ? e.photos.Count : 0;
        if (kids.Count == 0 && photos == 0) return list;
        int next = 0;
        if (list.Count == 0)
        {
            Sprite drawing = IconFor(e);
            if (drawing != null) list.Add(new CatalogItem { name = e.title, subtitle = "", icon = drawing, from = e, text = PageText(e) });
            else if (photos > 0)
            {   // no drawing of it: the page's words go with its first photograph
                CatalogItem first = e.photos[next++];
                list.Add(new CatalogItem { name = first.name, subtitle = first.subtitle, pictureFile = first.pictureFile,
                    credit = first.credit, text = PageText(e) + "\n\n" + first.text });
            }
        }
        for (; next < photos; next++) list.Add(e.photos[next]);
        foreach (CatalogEntry k in kids)
        {
            list.Add(new CatalogItem
            {
                name = k.title, subtitle = k.category, icon = IconFor(k), from = k, unlock = "entry:" + k.id, text = PageText(k),
            });
            if (k.photos != null && IsDiscovered(k.id)) list.AddRange(k.photos);
        }
        return list;
    }

    static string PageText(CatalogEntry e) => string.IsNullOrEmpty(e.longText) ? e.shortText : e.shortText + "\n\n" + e.longText;

    // Gallery pictures: shown unless tied to a story ending that has not been reached.
    public static bool ItemUnlocked(CatalogItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.unlock)) return true;
        if (item.unlock.StartsWith("entry:")) return IsDiscovered(item.unlock.Substring(6));
        if (item.unlock.StartsWith("coral:")) return Progress.DevUnlockAll || ReefCoralGuide.IsKindRead(item.unlock.Substring(6));
        if (item.unlock.StartsWith("ending:") && int.TryParse(item.unlock.Substring(7), out int n)) return StoryEndings.IsReached(n);
        return true;
    }

    // A gallery picture: the sprite set on it, or the PNG / JPG kept as Resources/<pictureFile>.bytes
    // (pixel art is not smoothed; a photograph, one with a credit, is).
    static readonly Dictionary<string, Sprite> filePictures = new Dictionary<string, Sprite>();
    public static Sprite ItemIcon(CatalogItem item)
    {
        if (item == null) return null;
        if (item.icon != null) return item.icon;
        if (string.IsNullOrEmpty(item.pictureFile)) return null;
        if (filePictures.TryGetValue(item.pictureFile, out Sprite cached) && cached != null) return cached;
        TextAsset data = Resources.Load<TextAsset>(item.pictureFile);
        if (data == null) return null;
        bool photo = !string.IsNullOrEmpty(item.credit);
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, photo) { filterMode = photo ? FilterMode.Trilinear : FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        if (!tex.LoadImage(data.bytes)) { UnityEngine.Object.Destroy(tex); return null; }
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        filePictures[item.pictureFile] = s;
        return s;
    }

    // A gallery picture's words (an ending's are the ending text itself).
    public static string ItemText(CatalogItem item)
    {
        if (item == null) return "";
        if (!ItemUnlocked(item))
            return item.unlock.StartsWith("coral:") ? "Not found yet. Swim up to this coral in the Reef and press F to read it."
                 : item.unlock.StartsWith("entry:") ? "Not discovered yet. Keep exploring the ocean."
                 : "???";
        if (!string.IsNullOrEmpty(item.unlock) && item.unlock.StartsWith("ending:") && int.TryParse(item.unlock.Substring(7), out int n))
        {
            string text = StoryEndings.EndingText(n);
            return StoryEndings.IsReachedSaved(n) ? text + "\n\n" + StoryEndings.karmaName + "  " + StoryEndings.KarmaAt(n) : text;
        }
        if (string.IsNullOrEmpty(item.credit)) return item.text;
        // who, then the licence on its own line, so neither breaks in the middle
        int comma = item.credit.LastIndexOf(", ", StringComparison.Ordinal);
        string by = comma > 0 ? item.credit.Substring(0, comma) + "\n" + item.credit.Substring(comma + 2) : item.credit;
        return item.text + "\n\n<color=#7fa8c8><size=11>Photo: " + by + "</size></color>";
    }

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
        if (GalleryOf(e).Count > 0) return true;     // gallery pages use the tall card, with the arrows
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
        { "fishing", "https://oceanservice.noaa.gov/facts/coral-overfishing.html" },
        { "net", "https://marinedebris.noaa.gov/" },
        { "oil", "https://response.restoration.noaa.gov/oil-and-chemical-spills/oil-spills" },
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
    // silent = remember it without the "ADDED TO CATALOG" toast (story scenes and cutscenes).
    public static bool Discover(string id, Sprite seen = null, bool silent = false)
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
        if (!silent)
        {
            CatalogUI.Ensure();
            Discovered?.Invoke(entry);
        }
        return true;
    }

    // An achievement that belongs to no page (the endings): its toast, once ever. 'id' is only what is saved under.
    public static bool Achieve(string id, string words)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(words) || PlayerPrefs.GetInt(Prefix + "achievement." + id, 0) == 1) return false;
        PlayerPrefs.SetInt(Prefix + "achievement." + id, 1);
        PlayerPrefs.Save();
        CatalogUI.Ensure();
        Discovered?.Invoke(new CatalogEntry { id = "achievement." + id, title = words, achievement = words });
        return true;
    }
    static readonly string[] LooseAchievements = { "endingA", "endingB" };

    public static void ResetAll()
    {
        foreach (string id in LooseAchievements) PlayerPrefs.DeleteKey(Prefix + "achievement." + id);
        foreach (CatalogEntry e in Entries) PlayerPrefs.DeleteKey(Prefix + e.id);
        PlayerPrefs.Save();
    }
}
