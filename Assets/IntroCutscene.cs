using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Placeholder intro: a black screen that types out a few lines, one at a time.
// Space, Enter, Esc or a click skips it. When it ends or is skipped, it's marked as
// seen (so it only plays on the first play) and the game loads.
// Swap this for a real cutscene (Timeline, video) later; just call Finish() at the end.
public class IntroCutscene : MonoBehaviour
{
    public Text line;
    public Text skipHint;

    [TextArea]
    public string[] lines =
    {
        "[ CUTSCENE PLACEHOLDER ]",
        "The reef was quiet, once.",
        "Then the trash started falling.",
        "Eat. Hide. Survive.",
    };

    public float charactersPerSecond = 28f;
    public float holdTime = 1.4f;
    public float fadeOutTime = 0.4f;
    [Tooltip("Seconds before skipping works, so the click that started the game doesn't skip it.")]
    public float skipDelay = 0.4f;

    private bool finished;
    private float startedAt;

    IEnumerator Start()
    {
        startedAt = Time.unscaledTime;
        AudioManager.PlayAmbience();  // the menu theme is for the main menu only
        if (line == null) { Finish(); yield break; }

        foreach (string text in lines)
        {
            SetAlpha(1f);
            line.text = "";

            // Type it out.
            for (float shown = 0f; shown < text.Length; shown += charactersPerSecond * Time.unscaledDeltaTime)
            {
                line.text = text.Substring(0, Mathf.Min(text.Length, Mathf.FloorToInt(shown) + 1));
                yield return null;
            }
            line.text = text;

            yield return new WaitForSecondsRealtime(holdTime);

            for (float t = 0f; t < fadeOutTime; t += Time.unscaledDeltaTime)
            {
                SetAlpha(1f - t / fadeOutTime);
                yield return null;
            }
            SetAlpha(0f);
            yield return new WaitForSecondsRealtime(0.25f);
        }

        Finish();
    }

    void Update()
    {
        if (finished || Time.unscaledTime - startedAt < skipDelay) return;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool skip = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                                    kb.escapeKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) ||
                    (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (skip) Finish();
    }

    public void Finish()
    {
        if (finished) return;
        finished = true;
        StopAllCoroutines();
        SceneFlow.MarkIntroSeen();
        SceneFlow.LoadFirstLevel();
    }

    void SetAlpha(float a)
    {
        Color c = line.color;
        c.a = a;
        line.color = c;
    }
}
