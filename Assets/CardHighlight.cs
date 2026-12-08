using UnityEngine;
using UnityEngine.UI;

// The beat of CardStyle.Highlight's gold frame. Runs on real time, so it beats while a card has the game paused.
public class CardHighlight : MonoBehaviour
{
    Image mark;

    void Awake() => mark = GetComponent<Image>();

    void Update()
    {
        if (mark == null) return;
        Color c = mark.color;
        c.a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 6f);
        mark.color = c;
    }
}
