using System.Text;
using UnityEngine;

// The name the player gave themselves. It shows on their name plate in dialogue (where it used to say YOU) and
// wherever a dialogue file writes {name}. Nobody has to give one: without it the plate still says YOU.
// Only what the pixel font can draw and the plate can hold is kept: A-Z, 0-9, space, hyphen, apostrophe,
// in capitals like the rest of the game's labels. That also keeps out < > (rich text) and * (stage directions).
public static class PlayerName
{
    public const int MaxLength = 10;                // the name plate holds this many at its full size
    public const string Unnamed = "YOU";
    const string UnnamedInLines = "friend";         // what {name} reads as when none was given
    const string Key = "Oceanus.Player.Name";
    const string AskedKey = "Oceanus.Player.NameAsked";

    // "" if none. Cleaned on the way out too, in case the saved value was edited.
    public static string Saved => Clean(PlayerPrefs.GetString(Key, ""));

    public static string Plate
    {
        get { string name = Saved; return name.Length > 0 ? name : Unnamed; }
    }

    // True once the player has answered the question (even with an empty name): it is only asked once.
    public static bool Asked => PlayerPrefs.GetInt(AskedKey, 0) == 1;

    public static void Save(string raw)
    {
        string name = Clean(raw);
        if (name.Length > 0) PlayerPrefs.SetString(Key, name);
        else PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.SetInt(AskedKey, 1);
        PlayerPrefs.Save();                         // the web build keeps nothing that isn't saved at once
    }

    // May this character be typed? (Small letters count: they are turned into capitals.)
    public static bool Allowed(char c)
    {
        c = char.ToUpperInvariant(c);
        return (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == ' ' || c == '-' || c == '\'';
    }

    // What would be saved: allowed characters only, in capitals, no doubled or outer spaces, at most MaxLength.
    // A name with no letter or digit in it ("--") counts as no name.
    public static string Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var clean = new StringBuilder(MaxLength);
        bool real = false;
        foreach (char typed in raw)
        {
            if (clean.Length >= MaxLength) break;
            char c = typed == '’' ? '\'' : char.ToUpperInvariant(typed);
            if (!Allowed(c)) continue;
            if (c == ' ' && (clean.Length == 0 || clean[clean.Length - 1] == ' ')) continue;
            real |= char.IsLetterOrDigit(c);
            clean.Append(c);
        }
        return real ? clean.ToString().TrimEnd() : "";
    }

    // Puts the name into a line of dialogue wherever it says {name}.
    public static string Fill(string line)
    {
        if (string.IsNullOrEmpty(line) || line.IndexOf("{name}", System.StringComparison.Ordinal) < 0) return line;
        string name = Saved;
        return line.Replace("{name}", name.Length > 0 ? name : UnnamedInLines);
    }
}
