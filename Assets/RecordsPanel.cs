using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The left half of the Game Over menu after an Endless run, where GAME OVER would be: RECORDS, the stage's animal, and
// what this run did beside the best ever. It slides in, the rows follow one at a time with their numbers
// counting up, and a beaten record turns gold with a NEW! tag, a splash from the stage's animal and a chime.
// Everything runs in unscaled time (the game is stopped under the menu).
public class RecordsPanel : MonoBehaviour
{
    const float X = -430f, Y = 0f, Wide = 780f, Tall = 660f;
    const float FirstRow = 0.5f, Between = 0.24f, Count = 0.4f;    // seconds

    static readonly Color Gold = new Color(1f, 0.8f, 0.24f, 1f);
    static readonly Color RowColour = new Color(0.06f, 0.15f, 0.31f, 1f);

    class Line
    {
        public EndlessRun.Row row;
        public RectTransform root, tag;
        public CanvasGroup group;
        public Image face;
        public Text value, best;
        public float y, newAt = -1f;
        public bool shown, done;
    }

    readonly List<Line> lines = new List<Line>();
    RectTransform panel;
    StageBadge badge;
    float openedAt;
    bool chimed;

    public static void Show(Transform menu, string stage)
    {
        RectTransform root = UIKit.Rect("Records", menu);
        root.gameObject.AddComponent<RecordsPanel>().Build(root, stage);
    }

    void Build(RectTransform root, string stage)
    {
        panel = root;
        UIKit.Center(panel, new Vector2(Wide, Tall), new Vector2(X, Y));
        Image face = UIKit.Box("Panel", panel, new Vector2(Wide, Tall), Vector2.zero, UIKit.Navy, 8f, out Image _);

        Text title = UIKit.Text("Title", face.rectTransform, "RECORDS", 112, Color.white);
        title.font = UIKit.TitleFont();
        UIKit.Center(title.rectTransform, new Vector2(600f, 130f), new Vector2(0f, 228f));     // centred on the panel
        Edge(title, 5f);
        badge = StageBadge.Create(face.rectTransform, stage, new Vector2(-280f, 228f));
        badge.noGlow = true;
        badge.transform.localScale = Vector3.one * 0.72f;
        badge.Show(true, false);
        badge.Select(true, false);

        Heading(face.rectTransform, "THIS RUN", 55f);
        Heading(face.rectTransform, "BEST", 265f);

        List<EndlessRun.Row> rows = EndlessRun.Finish(stage);
        float spacing = rows.Count > 4 ? 78f : 88f;
        for (int i = 0; i < rows.Count; i++)
        {
            Line l = new Line { row = rows[i], y = 60f - spacing * i };
            l.face = UIKit.Box("Row", face.rectTransform, new Vector2(720f, 66f), new Vector2(0f, l.y), RowColour, 4f, out Image border);
            l.root = border.rectTransform;
            l.group = l.root.gameObject.AddComponent<CanvasGroup>();
            l.group.alpha = 0f;
            Text name = UIKit.Text("Name", l.face.rectTransform, l.row.label, 18, Color.white, TextAnchor.MiddleLeft);
            UIKit.Center(name.rectTransform, new Vector2(300f, 40f), new Vector2(-190f, 0f));
            l.value = UIKit.Text("Value", l.face.rectTransform, l.row.Format(0), 28, Color.white);
            UIKit.Center(l.value.rectTransform, new Vector2(220f, 40f), new Vector2(55f, 0f));
            l.best = UIKit.Text("Best", l.face.rectTransform, "", 20, UIKit.LightBlue);
            UIKit.Center(l.best.rectTransform, new Vector2(180f, 40f), new Vector2(265f, 0f));

            if (l.row.IsNew)
            {
                Image tag = UIKit.Box("New", l.root, new Vector2(92f, 34f), new Vector2(338f, 28f), Gold, 4f, out Image tagBorder);
                Text word = UIKit.Text("Label", tag.rectTransform, "NEW!", 16, Color.black);
                UIKit.Stretch(word.rectTransform);
                l.tag = tagBorder.rectTransform;
                l.tag.localRotation = Quaternion.Euler(0f, 0f, 8f);
                l.tag.gameObject.SetActive(false);
            }
            lines.Add(l);
        }
        openedAt = Time.unscaledTime;
        Update();
    }

    static void Heading(Transform parent, string words, float x)
    {
        Text t = UIKit.Text(words, parent, words, 14, UIKit.LightBlue);
        UIKit.Center(t.rectTransform, new Vector2(220f, 24f), new Vector2(x, 122f));
    }

    static void Edge(Text t, float width)
    {
        Outline o = t.gameObject.AddComponent<Outline>();
        o.effectColor = UIKit.Ink;
        o.effectDistance = new Vector2(width, -width);
    }

    // 0..1 with a little overshoot.
    static float Spring(float k)
    {
        k = Mathf.Clamp01(k) - 1f;
        return 1f + k * k * (2.7f * k + 1.7f);
    }

    void Update()
    {
        float since = Time.unscaledTime - openedAt;
        panel.anchoredPosition = new Vector2(Mathf.LerpUnclamped(X - 900f, X, Spring(since / 0.45f)), Y);

        for (int i = 0; i < lines.Count; i++)
        {
            Line l = lines[i];
            float t = since - FirstRow - Between * i;
            if (t < 0f) continue;
            if (!l.shown)
            {
                l.shown = true;
                AudioManager.Sfx("ui_hover", 0.6f, 0.02f);
            }
            l.group.alpha = Mathf.Clamp01(t / 0.15f);
            l.root.anchoredPosition = new Vector2(Mathf.Round(60f * (1f - Spring(t / 0.25f))), l.y);

            float k = Mathf.Clamp01(t / Count);
            int shown = Mathf.RoundToInt(l.row.value * (1f - (1f - k) * (1f - k)));
            l.value.text = l.row.Format(shown);
            if (k >= 1f && !l.done) Finished(l);
            if (!l.done) continue;

            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f + i);
            if (l.newAt < 0f) continue;
            float age = Time.unscaledTime - l.newAt;
            l.tag.localScale = Vector3.one * (age < 0.25f ? Mathf.LerpUnclamped(2.4f, 1f, Spring(age / 0.25f)) : pulse);
            l.face.color = Color.Lerp(Gold, new Color(0.22f, 0.2f, 0.24f, 1f), Mathf.Clamp01(age / 0.45f));
            l.value.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Clamp01(1f - age / 0.3f));
        }
    }

    // A number has finished counting: the best appears beside it, and a beaten one celebrates.
    void Finished(Line l)
    {
        l.done = true;
        l.best.text = l.row.Format(l.row.Best);
        if (!l.row.IsNew) return;
        l.newAt = Time.unscaledTime;
        l.value.color = l.best.color = Gold;
        l.tag.gameObject.SetActive(true);
        badge.Burst(12);
        if (!chimed) AudioManager.Sfx("achievement", 0.7f, 0f);
        else AudioManager.Sfx("card_show", 0.7f, 0.02f);
        chimed = true;
    }
}
