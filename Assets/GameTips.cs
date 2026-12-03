using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The tip on the Game Over screen. The words and the conditions are in Resources/Tips.txt.
// GameOverMenu tells it what the last hit was, then asks for the tip that fits the death.
public static class GameTips
{
    const float NetMemory = 3f;          // a death this soon after a net still counts as the net's
    const float OiledFrom = 0.4f;        // the bird counts as oiled above this
    const string ShownKey = "Oceanus.Tip.";        // + condition: how often its tips have been shown
    const string WorkedHard = "boss.canister.worked";

    static Dictionary<string, List<string>> tips;
    static float netUntil, touchedUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        tips = null;
        netUntil = touchedUntil = 0f;
        NetTrap.AnyCaught -= Netted; NetTrap.AnyCaught += Netted;
        NetTrap.AnyEscaped -= Netted; NetTrap.AnyEscaped += Netted;
    }

    // NetTrap clears its events at the same moment this subscribes, so listen again as scenes load.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Listen()
    {
        NetTrap.AnyCaught -= Netted; NetTrap.AnyCaught += Netted;
        NetTrap.AnyEscaped -= Netted; NetTrap.AnyEscaped += Netted;
    }

    static void Netted(NetTrap net) => netUntil = Time.time + NetMemory;

    // The shark chase calls this when the fish swims into the shark (not its open jaws).
    public static void TouchedShark() => touchedUntil = Time.time + 0.1f;

    // A new story: its one-time tip can be said again.
    public static void ResetOnce() => PlayerPrefs.DeleteKey(ShownKey + WorkedHard);

    // The condition that fits this death, e.g. "chase.net". Call at the moment of death.
    public static string Condition(FishHealth who, string cause)
    {
        string scene = SceneManager.GetActiveScene().name;
        cause = cause ?? "";
        if (scene == SceneFlow.Chase)
        {
            if (NetTrap.Holding != null || Time.time < netUntil) return "chase.net";
            if (cause == "Shark bite") return Time.time < touchedUntil ? "chase.touch" : "chase.bite";
            if (cause == "Trash" || cause == "Microplastic") return "chase.trash";
            return cause == "Hunger" ? "chase.hunger" : "chase.any";
        }
        if (scene == SceneFlow.Game)
        {
            if (NetTrap.Holding != null || Time.time < netUntil) return "reef.net";
            switch (cause)
            {
                case "Predator bite": return "reef.predator";
                case "Trash": return "reef.trash";
                case "Microplastic": return "reef.micro";
                case "Coral": return "reef.coral";
                case "Hunger": return "reef.hunger";
                default: return "reef.any";
            }
        }
        if (scene == SceneFlow.Bird)
        {
            BirdController bird = who != null ? who.GetComponent<BirdController>() : null;
            if (cause != "Hunger") return "bird.any";
            return bird != null && bird.Oiled01 > OiledFrom ? "bird.oiled" : "bird.hunger";
        }
        if (scene == SceneFlow.Oceanus)
        {
            TurtleController turtle = who != null ? who.GetComponent<TurtleController>() : null;
            if (turtle != null && turtle.trapped) return "boss.bubble";
            if (cause == "Lionfish" || cause == "Tuna") return "boss.lionfish";
            if (cause == "Shark") return "boss.shark";
            // So close to the good ending: said once, then the usual tip.
            if (cause == "Canister") return Karma.Value >= StoryEndings.goodEndingKarma && PlayerPrefs.GetInt(ShownKey + WorkedHard, 0) == 0 ? WorkedHard : "boss.canister";
            return cause == "Hair" ? "boss.hair" : "boss.any";
        }
        return null;
    }

    // The next tip for a condition (repeat deaths walk through them), or null if there is none.
    public static string Next(string condition)
    {
        if (condition == null) return null;
        Load();
        if (!tips.TryGetValue(condition, out List<string> list) || list.Count == 0)
        {
            string any = condition.Substring(0, condition.IndexOf('.') + 1) + "any";
            if (!tips.TryGetValue(any, out list) || list.Count == 0) return null;
            condition = any;
        }
        string key = ShownKey + condition;
        int n = PlayerPrefs.GetInt(key, 0);
        PlayerPrefs.SetInt(key, n + 1);
        return list[n % list.Count];
    }

    static void Load()
    {
        if (tips != null) return;
        tips = new Dictionary<string, List<string>>();
        TextAsset file = Resources.Load<TextAsset>("Tips");
        if (file == null) return;
        List<string> current = null;
        foreach (string raw in file.text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("[") && line.EndsWith("]")) tips[line.Substring(1, line.Length - 2)] = current = new List<string>();
            else if (line.StartsWith("- ") && current != null) current.Add(line.Substring(2).Trim());
        }
    }

    // The tip as a line under the Game Over buttons.
    // `at` = a fixed spot (a column of the Game Over screen): the box is then 780 wide at most and the words wrap.
    public static void Show(Transform menu, string tip, Vector2? at = null)
    {
        if (menu == null || string.IsNullOrEmpty(tip)) return;
        if (at.HasValue)
        {
            Image cardFace = UIKit.Box("Reminder", menu, new Vector2(780f, 90f), at.Value,
                                       new Color(0.06f, 0.07f, 0.3f, 0.94f), 4f, out Image cardBorder);
            cardBorder.color = Color.black;
            Text said = UIKit.Text("Words", cardFace.rectTransform, "<color=#FFE07A>TIP:</color>   " + tip, 22, Color.white, TextAnchor.MiddleCenter, true);
            said.supportRichText = true;
            UIKit.Stretch(said.rectTransform, 18f);
            said.lineSpacing = 1.25f;
            float h = Mathf.Max(74f, said.preferredHeight + 40f);
            cardBorder.rectTransform.sizeDelta = new Vector2(780f, h);
            return;
        }
        Image face = UIKit.Box("Reminder", menu, new Vector2(600f, 74f), new Vector2(0f, -395f),
                               new Color(0.06f, 0.07f, 0.3f, 0.94f), 4f, out Image border);
        border.color = Color.black;
        Text words = UIKit.Text("Words", face.rectTransform, "<color=#FFE07A>TIP:</color>   " + tip, 22, Color.white);
        words.supportRichText = true;
        UIKit.Stretch(words.rectTransform, 10f);
        // The box wraps the words: as wide as they are (plus a margin), never more than the screen allows.
        float wide = Mathf.Min(1700f, words.preferredWidth + 90f);
        border.rectTransform.sizeDelta = new Vector2(wide, 74f);
    }
}
