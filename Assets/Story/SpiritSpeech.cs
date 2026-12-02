using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The spirit's first words: "..." in a small speech bubble above it, its tail pointing down at the spirit. The
// dots come one by one, then the bubble pops in a little puff of squares.
public static class SpiritSpeech
{
    public static IEnumerator Speak(MonoBehaviour host, Camera cam, Spirit spirit)
    {
        if (spirit == null) yield break;
        Canvas canvas = UIKit.NewCanvas("Spirit Bubble", 320, host.transform);
        canvas.pixelPerfect = false;
        RectTransform root = UIKit.Rect("Bubble", canvas.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        Image img = UIKit.Image("Shape", root, Color.white);
        img.sprite = Spirit.BubbleSprite();
        img.rectTransform.sizeDelta = new Vector2(26f * 4.5f, 19f * 4.5f);
        img.rectTransform.pivot = new Vector2(0.15f, 0.2f);
        Text dots = UIKit.Text("Dots", root, "", 26, new Color(0.05f, 0.08f, 0.32f, 1f));
        UIKit.Center(dots.rectTransform, new Vector2(110f, 40f), new Vector2(52f, 56f));
        Vector2 Place()
        {
            // above and a little to the right of the spirit, so the tail (at the bubble's lower left) points down at it
            Vector3 sp = cam.WorldToScreenPoint(spirit.transform.position + new Vector3(0.12f, 0.5f, 0f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, sp, null, out Vector2 local);
            return local;
        }
        AudioManager.Sfx("ui_hover", 0.7f, 0.04f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = t / 0.3f;
            root.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(k * Mathf.PI)) * Mathf.SmoothStep(0f, 1f, k);
            root.anchoredPosition = Place();
            yield return null;
        }
        for (float t = 0f; t < 2.6f; t += Time.deltaTime)
        {
            dots.text = new string('.', Mathf.Clamp(1 + (int)(t / 0.65f), 1, 3));
            root.localScale = Vector3.one * (1f + 0.02f * Mathf.Sin(t * 5f));
            root.anchoredPosition = Place();
            yield return null;
        }
        AudioManager.Sfx("ui_select", 0.6f, 0.05f);
        var bits = new List<RectTransform>(); var vel = new List<Vector2>();
        Vector2 centre = Place() + new Vector2(60f, 50f);
        for (int i = 0; i < 9; i++)
        {
            Image b = UIKit.Image("Bit", canvas.transform, new Color(1f, 1f, 1f, 0.9f));
            b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            b.rectTransform.sizeDelta = new Vector2(8f, 8f);
            b.rectTransform.anchoredPosition = centre;
            bits.Add(b.rectTransform); vel.Add(Random.insideUnitCircle.normalized * Random.Range(140f, 300f));
        }
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            float k = t / 0.35f;
            root.localScale = Vector3.one * (1f + 0.35f * k);
            img.color = new Color(1f, 1f, 1f, 1f - k); dots.color = new Color(0.05f, 0.08f, 0.32f, 1f - k);
            root.anchoredPosition = Place();
            for (int i = 0; i < bits.Count; i++)
            {
                bits[i].anchoredPosition += vel[i] * Time.deltaTime;
                bits[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.9f * (1f - k));
            }
            yield return null;
        }
        Object.Destroy(canvas.gameObject);
        yield return new WaitForSeconds(0.7f);
    }
}
