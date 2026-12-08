using System.Collections.Generic;
using System.Text;

// Marked words in a dialogue line or choice:
//   <red>..</red>  <green>..</green>  <b>..</b>  <i>..</i>  <big>..</big>      (they can be nested)
//   <tip=words shown on hover>word</tip>      an underlined word that explains itself when the mouse rests on it
// The box types a line out and cuts long ones to fit, so it works on the plain letters (plain) and asks for the
// rich text of whatever stretch of them it needs.
public class StyledText
{
    const int Red = 1, Green = 2, Bold = 4, Italic = 8, Big = 16;
    // Chosen by the user to go with the pale blue boxes: <red> shows as a rust coral, <green> (the hopeful words) as
    // the UI's ink blue. The tags keep their names from the writer's script.
    const string RedInk = "#9C2D28", GreenInk = "#2022BD";

    public readonly string plain;                                   // the letters without the marks
    readonly int[] style;
    readonly int[] tipOf;                                           // per letter: 0, or 1 + the index of its tip
    readonly List<string> tips;

    StyledText(string letters, int[] marks, int[] tipMarks, List<string> tipWords) { plain = letters; style = marks; tipOf = tipMarks; tips = tipWords; }

    // Is this letter in an <i> word? (The box types those more slowly, with a beat before them: the stress of speech.)
    public bool IsItalic(int index) => index >= 0 && index < style.Length && (style[index] & Italic) != 0;

    // The explanation riding on this letter, or null.
    public string TipAt(int index) => index >= 0 && index < tipOf.Length && tipOf[index] > 0 ? tips[tipOf[index] - 1] : null;
    public bool HasTips => tips.Count > 0;

    public static StyledText Parse(string source)
    {
        var letters = new StringBuilder();
        var marks = new List<int>();
        var tipMarks = new List<int>();
        var tipWords = new List<string>();
        int on = 0, tip = 0;
        source = source ?? "";
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] == '<')
            {
                int close = source.IndexOf('>', i + 1);
                if (close > i)
                {
                    string tag = source.Substring(i + 1, close - i - 1);
                    if (tag.StartsWith("tip="))
                    {
                        tipWords.Add(tag.Substring(4));
                        tip = tipWords.Count;
                        i = close;
                        continue;
                    }
                    if (tag == "/tip") { tip = 0; i = close; continue; }
                    bool end = tag.StartsWith("/");
                    int bit = Bit(end ? tag.Substring(1) : tag);
                    if (bit != 0) { on = end ? on & ~bit : on | bit; i = close; continue; }
                }
            }
            letters.Append(source[i]);
            marks.Add(on);
            tipMarks.Add(tip);
        }
        return new StyledText(letters.ToString(), marks.ToArray(), tipMarks.ToArray(), tipWords);
    }

    static int Bit(string tag)
    {
        switch (tag)
        {
            case "red": return Red;
            case "green": return Green;
            case "b": return Bold;
            case "i": return Italic;
            case "big": return Big;
            default: return 0;
        }
    }

    // Unity rich text for the letters from..to. Those at "shown" and after are laid out but invisible, so a line
    // being typed doesn't jump about. bigSize: the font size of <big> words.
    public string Rich(int from, int to, int shown, int bigSize)
    {
        var rich = new StringBuilder();
        to = System.Math.Min(to, plain.Length);
        for (int i = from; i < to;)
        {
            bool hidden = i >= shown;
            int j = i + 1;
            while (j < to && style[j] == style[i] && (j >= shown) == hidden) j++;
            int s = style[i];
            string ink = hidden ? "#00000000" : (s & Red) != 0 ? RedInk : (s & Green) != 0 ? GreenInk : null;
            if ((s & Big) != 0) rich.Append("<size=").Append(bigSize).Append('>');
            if (ink != null) rich.Append("<color=").Append(ink).Append('>');
            if ((s & Bold) != 0) rich.Append("<b>");
            if ((s & Italic) != 0) rich.Append("<i>");
            rich.Append(plain, i, j - i);
            if ((s & Italic) != 0) rich.Append("</i>");
            if ((s & Bold) != 0) rich.Append("</b>");
            if (ink != null) rich.Append("</color>");
            if ((s & Big) != 0) rich.Append("</size>");
            i = j;
        }
        return rich.ToString();
    }
}
