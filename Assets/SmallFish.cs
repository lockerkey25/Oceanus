using System.Collections.Generic;
using UnityEngine;

// The four small reef fish (yellow, striped, red, orange), each a 2-frame swim drawn facing right.
// Art: Resources/Prey/prey_<kind>_0 / _1 (PPU 60, the same pixel size as the player fish).
// Reef: EcosystemKeeper calls AddReefTemplates so they join the normal prey (spawn, flee, hide, respawn).
// Bird stage: BirdStage.DefaultSpecies lists them as catchable fish ("Prey/prey_<kind>").
public static class SmallFish
{
    public static readonly string[] Kinds = { "yellow", "striped", "red", "orange" };

    // Size multiplier on top of the art's pixel size: the three smaller fish are drawn 50% larger (user).
    public static float Scale(string kind) => kind == "yellow" ? 1f : 1.5f;

    // All frames prey_<kind>_0, _1, ... found in Resources/Prey.
    public static Sprite[] Frames(string kind)
    {
        var list = new List<Sprite>();
        for (int i = 0; i < 8; i++)
        {
            Sprite s = Resources.Load<Sprite>("Prey/prey_" + kind + "_" + i);
            if (s == null) break;
            list.Add(s);
        }
        return list.ToArray();
    }

    // One hidden template per small fish, copied from an existing prey template so it keeps the same
    // Prey settings, tag and layer; only the art, facing and collider change.
    public static void AddReefTemplates(List<GameObject> templates, Transform parent)
    {
        if (templates == null || templates.Count == 0) return;
        GameObject source = templates[0];
        foreach (string kind in Kinds)
        {
            Sprite[] frames = Frames(kind);
            if (frames.Length == 0) continue;
            GameObject copy = Object.Instantiate(source, parent);
            copy.SetActive(false);
            copy.name = "smallfish_" + kind + " (template)";
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = Vector3.one * Scale(kind);
            SpriteRenderer sr = copy.GetComponent<SpriteRenderer>();
            if (sr != null) { sr.sprite = frames[0]; sr.flipX = false; }
            Prey prey = copy.GetComponent<Prey>();
            if (prey != null) prey.spriteFacesRight = true;
            foreach (Collider2D c in copy.GetComponents<Collider2D>()) Object.DestroyImmediate(c);
            CapsuleCollider2D cap = copy.AddComponent<CapsuleCollider2D>();
            cap.direction = CapsuleDirection2D.Horizontal;
            Bounds b = frames[0].bounds;
            cap.size = new Vector2(b.size.x * 0.85f, b.size.y * 0.7f);
            cap.offset = b.center;
            SpriteFlipbook fb = copy.GetComponent<SpriteFlipbook>();
            if (fb == null) fb = copy.AddComponent<SpriteFlipbook>();
            fb.frames = frames;
            templates.Add(copy);
        }
    }
}
