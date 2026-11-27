using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The two endings, chosen by the karma earned in the story run (dialogue choices plus fish freed from
// nets). Both are placeholders for now. Played at the end of the Oceanus phase.
public static class StoryEndings
{
    public static int goodEndingKarma = 6;
    public static string karmaName = "KARMA";   // what karma is called on screen
    public static string goodEndingText = "[ending placeholder A: enough karma]";
    public static string otherEndingText = "[ending placeholder B: not enough karma]";
    public const string EndingKey = "Oceanus.Ending";   // 1 = good ending, 2 = the other

    // Fades to black, shows the ending and TO BE CONTINUED, then returns to the main menu.
    public static IEnumerator Play(Transform owner)
    {
        PauseMenu.Block(true);
        bool good = Karma.Value >= goodEndingKarma;
        PlayerPrefs.SetInt(EndingKey, good ? 1 : 2);
        PlayerPrefs.Save();
        AudioManager.FadeOutMusic(3f, false);

        Canvas canvas = UIKit.NewCanvas("Ending", 560, owner);
        Image black = UIKit.Image("Black", canvas.transform, new Color(0f, 0f, 0f, 0f));
        UIKit.Stretch(black.rectTransform);
        for (float t = 0f; t < 1.8f; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, t / 1.8f);
            yield return null;
        }
        black.color = Color.black;

        Text title = UIKit.Text("Title", canvas.transform, good ? "ENDING A" : "ENDING B", 56, new Color(0.7f, 0.85f, 1f));
        UIKit.Center(title.rectTransform, new Vector2(1500f, 90f), new Vector2(0f, 110f));
        Text word = UIKit.Text("Words", canvas.transform, good ? goodEndingText : otherEndingText, 28, Color.white, TextAnchor.MiddleCenter, true);
        UIKit.Center(word.rectTransform, new Vector2(1500f, 90f), new Vector2(0f, 0f));
        Text score = UIKit.Text("Score", canvas.transform, karmaName + "  " + Karma.Value, 28, new Color(1f, 0.86f, 0.32f));
        UIKit.Center(score.rectTransform, new Vector2(1500f, 60f), new Vector2(0f, -90f));
        yield return new WaitForSecondsRealtime(5f);
        Object.Destroy(title.gameObject); Object.Destroy(word.gameObject); Object.Destroy(score.gameObject);

        Text tbc = UIKit.Text("TBC", canvas.transform, "TO BE CONTINUED", 72, Color.white);
        tbc.font = UIKit.TitleFont();
        UIKit.Center(tbc.rectTransform, new Vector2(1600f, 140f), Vector2.zero);
        yield return new WaitForSecondsRealtime(3.5f);
        PauseMenu.Block(false);
        SceneFlow.LoadMainMenu();
    }
}
