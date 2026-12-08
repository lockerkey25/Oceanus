using System.Collections.Generic;
using UnityEngine;

// A dialogue read from a plain text file (Resources/Dialogue/<name>.txt), so lines can be rewritten
// without touching code. The format is described at the top of Resources/Dialogue/whale.txt.
public class DialogueScript
{
    public enum Kind { Line, Choices, Jump, Command }

    public class Option
    {
        public string text, target;
        public bool karma;
        public int mood;                    // +1 a green answer, -1 a red one, 0 neither
    }

    public class Step
    {
        public Kind kind;
        public string speaker, text;        // Line: who and what. Command: name and argument. Jump: text = label.
        public List<Option> options;
    }

    public readonly List<Step> steps = new List<Step>();
    private readonly Dictionary<string, int> labels = new Dictionary<string, int>();
    private const int MaxBox = 165;         // longer lines are split at sentence ends

    public int IndexOf(string label)
    {
        if (labels.TryGetValue(label, out int i)) return i;
        Debug.LogWarning("Dialogue: no label '" + label + "'.");
        return steps.Count;
    }

    public static DialogueScript Load(string name)
    {
        TextAsset file = Resources.Load<TextAsset>("Dialogue/" + name);
        if (file == null) { Debug.LogError("Dialogue: Resources/Dialogue/" + name + ".txt is missing."); return null; }
        return Parse(file.text);
    }

    public static DialogueScript Parse(string source)
    {
        DialogueScript script = new DialogueScript();
        Step choices = null;
        foreach (string raw in source.Split('\n'))
        {
            string line = Clean(raw);
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '*' && line.Length > 1 && line[1] == ' ')
            {
                if (choices == null) { choices = new Step { kind = Kind.Choices, options = new List<Option>() }; script.steps.Add(choices); }
                choices.options.Add(ParseOption(line.Substring(2)));
                continue;
            }
            choices = null;
            if (line[0] == '=') script.labels[line.Substring(1).Trim()] = script.steps.Count;
            else if (line.StartsWith("->")) script.steps.Add(new Step { kind = Kind.Jump, text = line.Substring(2).Trim() });
            else if (line[0] == '@')
            {
                int space = line.IndexOf(' ');
                script.steps.Add(new Step
                {
                    kind = Kind.Command,
                    speaker = (space < 0 ? line.Substring(1) : line.Substring(1, space - 1)).Trim(),
                    text = space < 0 ? "" : line.Substring(space + 1).Trim()
                });
            }
            else
            {
                int colon = line.IndexOf(':');
                string who = colon > 0 && colon <= 20 ? line.Substring(0, colon).Trim() : "Narrator";
                string said = colon > 0 && colon <= 20 ? line.Substring(colon + 1).Trim() : line;
                // A line with marked words isn't cut here (a cut could fall inside a mark): the box cuts it to fit.
                foreach (string part in said.IndexOf('<') >= 0 ? new[] { said } : Split(said))
                    script.steps.Add(new Step { kind = Kind.Line, speaker = who, text = part });
            }
        }
        return script;
    }

    // The pixel font has no curly quotes or ellipsis character, so use the plain ones.
    static string Clean(string s) => s.Trim().Replace('’', '\'').Replace('‘', '\'')
        .Replace('“', '"').Replace('”', '"').Replace("…", "...");

    static Option ParseOption(string s)
    {
        Option o = new Option();
        int arrow = s.LastIndexOf("->", System.StringComparison.Ordinal);
        if (arrow >= 0) { o.target = s.Substring(arrow + 2).Trim(); s = s.Substring(0, arrow).Trim(); }
        if (s.EndsWith("++")) { o.karma = true; o.mood = 1; s = s.Substring(0, s.Length - 2).Trim(); }
        else if (s.EndsWith(" +")) { o.mood = 1; s = s.Substring(0, s.Length - 2).Trim(); }
        else if (s.EndsWith(" --")) { o.mood = -1; s = s.Substring(0, s.Length - 3).Trim(); }
        o.text = s;
        return o;
    }

    static IEnumerable<string> Split(string text)
    {
        while (text.Length > MaxBox)
        {
            int cut = -1;
            for (int i = MaxBox; i > MaxBox / 3; i--)
                if ((text[i - 1] == '.' || text[i - 1] == '!' || text[i - 1] == '?') && text[i] == ' ') { cut = i; break; }
            if (cut < 0) cut = text.LastIndexOf(' ', MaxBox);
            if (cut <= 0) break;
            yield return text.Substring(0, cut).Trim();
            text = text.Substring(cut).Trim();
        }
        yield return text;
    }
}
