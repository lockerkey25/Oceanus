using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The two endings, chosen by the karma earned in the story run (dialogue choices plus fish freed from
// nets). The good one is a film (GoodEnding); the other is still a placeholder. Played at the end of the Oceanus phase.
public static class StoryEndings
{
    public static int goodEndingKarma = 6;
    public static string karmaName = "KARMA";   // what karma is called on screen
    public static string goodEndingText = "[ending placeholder A: enough karma]";
    public static string otherEndingText = "[ending placeholder B: not enough karma]";
    public const string EndingKey = "Oceanus.Ending";   // 1 = good ending, 2 = the other (the last one reached)

    // The endings in the Catalog's "Endings" page (a gallery): 0 = the good ending, 1 = the other. Their words are
    // shown there only once the ending has been reached.
    public const int EndingCount = 2;
    public static string EndingText(int i) => i == 0 ? goodEndingText : otherEndingText;

    const string ReachedPrefix = "Oceanus.EndingReached.", KarmaPrefix = "Oceanus.EndingKarma.";
    public static bool IsReachedSaved(int i) => PlayerPrefs.GetInt(ReachedPrefix + i, 0) == 1;
    public static bool IsReached(int i) => Progress.DevUnlockAll || IsReachedSaved(i);
    public static int KarmaAt(int i) => PlayerPrefs.GetInt(KarmaPrefix + i, 0);   // the karma the last time it was reached
    public static int ReachedCount { get { int n = 0; for (int i = 0; i < EndingCount; i++) if (IsReached(i)) n++; return n; } }
    public static void ResetReached()
    {
        for (int i = 0; i < EndingCount; i++) { PlayerPrefs.DeleteKey(ReachedPrefix + i); PlayerPrefs.DeleteKey(KarmaPrefix + i); }
        PlayerPrefs.Save();
    }

    // Fades to black, shows the ending and the credits, then returns to the main menu.
    public static IEnumerator Play(Transform owner)
    {
        PauseMenu.Block(true);
        bool good = Karma.Value >= goodEndingKarma;
        Karma.Commit(SceneFlow.Oceanus);          // the stage was survived: its karma is kept
        foreach (string stage in SceneFlow.StoryStages) Progress.Complete(stage);              // either ending: all of them are CLEARED
        foreach (string page in new[] { "bird", "oil", "whale", "deepsea" }) Catalog.Discover(page, null, true);   // the story's own pages
        PlayerPrefs.SetInt(EndingKey, good ? 1 : 2);
        PlayerPrefs.SetInt(ReachedPrefix + (good ? 0 : 1), 1);     // remembered for the Catalog's ENDINGS tab
        PlayerPrefs.SetInt(KarmaPrefix + (good ? 0 : 1), Karma.Value);
        PlayerPrefs.Save();
        Catalog.Discover("endings", null, true);                   // the Endings page (silently: this is a cutscene)
        AudioManager.FadeOutMusic(good ? 1.7f : 3f, false);   // gone before the good ending's film begins

        Canvas canvas = UIKit.NewCanvas("Ending", 560, owner);
        Image black = UIKit.Image("Black", canvas.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
        for (float t = 0f; t < 1.8f; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, t / 1.8f);
            yield return null;
        }
        black.color = Color.black;

        bool filmShown = false;
        if (good) yield return GoodEnding.Play(owner, ok => filmShown = ok);
        if (!filmShown) yield return Card(canvas, good);   // the other ending, or the film could not be played

        yield return Credits.Play(owner);         // ends under the bubble wipe, which the main menu opens again
        PauseMenu.Block(false);
        SceneFlow.LoadMainMenu();
    }

    // The placeholder card.
    static IEnumerator Card(Canvas canvas, bool good)
    {
        Text title = UIKit.Text("Title", canvas.transform, good ? "ENDING A" : "ENDING B", 56, new Color(0.7f, 0.85f, 1f));
        UIKit.Center(title.rectTransform, new Vector2(1500f, 90f), new Vector2(0f, 110f));
        Text word = UIKit.Text("Words", canvas.transform, good ? goodEndingText : otherEndingText, 28, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Center(word.rectTransform, new Vector2(1500f, 90f), new Vector2(0f, 0f));
        Text score = UIKit.Text("Score", canvas.transform, karmaName + "  " + Karma.Value, 28, new Color(1f, 0.86f, 0.32f));
        UIKit.Center(score.rectTransform, new Vector2(1500f, 60f), new Vector2(0f, -90f));
        yield return new WaitForSecondsRealtime(5f);
        Object.Destroy(title.gameObject); Object.Destroy(word.gameObject); Object.Destroy(score.gameObject);
    }
}
