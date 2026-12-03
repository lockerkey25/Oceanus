using UnityEngine;

// Which tutorials the player has already seen, kept in PlayerPrefs like the intro flag and the progress.
// A tutorial shows once, ever: going back to a stage (stage select, CONTINUE, TRY AGAIN, a new Play in the
// editor) never teaches it again. "Reset To First Run" (Oceanus > Save Data) wipes them with the rest.
//
//   if (!Tutorials.Seen("hunger")) { ...show the card...; Tutorials.Mark("hunger"); }
public static class Tutorials
{
    const string Prefix = "Oceanus.Tutorial.";

    public static bool Seen(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static void Mark(string id)
    {
        if (Seen(id)) return;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
    }

    public static void Forget(params string[] ids)
    {
        foreach (string id in ids) PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
    }

    // Every tutorial there is, so they can all be taught again.
    public static readonly string[] All =
    {
        "chase", "chase.net", "chase.food", "chase.trash", "reef.predator", "reef.microplastic", "reef.net", "hunger", "bird.dive", "bird.trash", "oceanus.howto", "whale.talk",
    };

    public static void ForgetAll() => Forget(All);
}
