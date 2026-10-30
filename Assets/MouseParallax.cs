using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Adds a subtle sense of depth by nudging background layers toward/away from the
// mouse. As the pointer drifts around the screen, near layers shift more than far
// layers, so the scene feels like it has parallax volume. Works with a completely
// static camera, so nothing else needs to move for this to look good.
//
// HOW TO USE:
//   1. Put this on an empty GameObject (name it "MouseParallax").
//   2. Fill the Layers list, far to near.
//   3. Drag each layer's Transform into a slot and set its Strength.
//      Small values look best: try 0.05 for far water, 0.4 for foreground.
public class MouseParallax : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        [Tooltip("The layer to nudge. Usually a parent object holding sprites.")]
        public Transform target;

        [Tooltip("World units this layer shifts at the screen edge. Keep it small " +
                 "(0.05 far, up to ~0.5 near) for a subtle effect.")]
        public float strength = 0.2f;

        [Tooltip("Move the layer toward the mouse instead of away from it. Flip this " +
                 "per layer to taste; opposite directions read as more depth.")]
        public bool invert = false;

        // The layer's resting position, captured at start; all nudges are relative to it.
        [NonSerialized] public Vector3 homePosition;
    }

    [Tooltip("How quickly layers ease toward the new offset. Higher = snappier, lower = floatier.")]
    public float smoothness = 4f;

    [Tooltip("Also react to vertical mouse movement, not just horizontal.")]
    public bool useVertical = true;

    [Tooltip("Layers ordered far (top) to near (bottom).")]
    public Layer[] layers;

    void Start()
    {
        if (layers == null) return;
        foreach (Layer layer in layers)
        {
            if (layer != null && layer.target != null)
                layer.homePosition = layer.target.position;
        }
    }

    void Update()
    {
        if (layers == null) return;

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        // Mouse position in pixels, converted to a -1..+1 range from the screen center.
        Vector2 mousePixels = mouse.position.ReadValue();
        float nx = Mathf.Clamp((mousePixels.x / Screen.width) * 2f - 1f, -1f, 1f);
        float ny = Mathf.Clamp((mousePixels.y / Screen.height) * 2f - 1f, -1f, 1f);
        if (!useVertical) ny = 0f;

        float t = 1f - Mathf.Exp(-smoothness * Time.deltaTime); // framerate-independent easing

        foreach (Layer layer in layers)
        {
            if (layer == null || layer.target == null) continue;

            float sign = layer.invert ? -1f : 1f;

            // Offset from the layer's home position, scaled by its strength.
            Vector3 target = layer.homePosition + new Vector3(
                nx * layer.strength * sign,
                ny * layer.strength * sign,
                0f);

            // Keep whatever Z the layer already has; depth here is faked, not real Z.
            target.z = layer.target.position.z;

            layer.target.position = Vector3.Lerp(layer.target.position, target, t);
        }
    }
}
