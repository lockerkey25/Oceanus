using System;
using UnityEngine;

// Fakes 3D depth in a 2D orthographic scene by moving background layers at
// different speeds relative to the camera. Far layers barely move; near layers
// move a lot. The eye reads that speed difference as distance.
//
// HOW TO USE:
//   1. Put this on an empty GameObject (or reuse an existing manager object).
//   2. Add one entry to the Layers list per background layer, far to near.
//   3. Drag each layer's Transform (e.g. your ScrollingBackground parent, a
//      seaweed layer, a foreground rocks layer) into the entry.
//   4. Set each layer's Depth: 0 = pinned to the camera (infinitely far, never
//      moves), 1 = moves exactly with the world (foreground). Try 0.1 for a
//      distant water layer and 0.6-0.9 for near foreground clutter.
public class ParallaxDepth : MonoBehaviour
{
    [Serializable]
    public class Layer
    {
        [Tooltip("The background layer to move. Usually a parent object holding sprites.")]
        public Transform target;

        [Range(0f, 1f)]
        [Tooltip("0 = farthest (moves least, feels distant). 1 = moves with the world (foreground).")]
        public float depth = 0.5f;

        [Tooltip("Apply parallax on the X axis (horizontal).")]
        public bool horizontal = true;

        [Tooltip("Apply parallax on the Y axis (vertical). Handy if the camera moves up/down.")]
        public bool vertical = false;

        // Remembered so we shift each layer by how far the camera moved this frame.
        [NonSerialized] public Vector3 startPosition;
    }

    [Tooltip("Camera the parallax is measured against. Leave empty to use the main camera.")]
    public Camera targetCamera;

    [Tooltip("Layers ordered far (top) to near (bottom). Depth controls how much each moves.")]
    public Layer[] layers;

    private Camera cam;
    private Vector3 cameraStart;

    void Start()
    {
        cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null)
        {
            Debug.LogWarning("ParallaxDepth: no camera found. Assign one or tag a Main Camera.");
            enabled = false;
            return;
        }

        cameraStart = cam.transform.position;

        if (layers != null)
        {
            foreach (Layer layer in layers)
            {
                if (layer != null && layer.target != null)
                    layer.startPosition = layer.target.position;
            }
        }
    }

    // LateUpdate runs after the camera has moved for the frame, so layers follow
    // the camera's final position without a one-frame lag.
    void LateUpdate()
    {
        if (layers == null) return;

        // How far the camera has travelled from where it started.
        Vector3 cameraTravel = cam.transform.position - cameraStart;

        foreach (Layer layer in layers)
        {
            if (layer == null || layer.target == null) continue;

            // A layer at depth d shifts by (1 - d) of the camera's travel in the
            // OPPOSITE direction. Depth 0 shifts fully opposite so it appears pinned
            // in view (farthest). Depth 1 shifts nothing, so it stays fixed in the
            // world and moves fully with the camera (foreground).
            float factor = 1f - layer.depth;

            float offsetX = layer.horizontal ? cameraTravel.x * factor : 0f;
            float offsetY = layer.vertical ? cameraTravel.y * factor : 0f;

            Vector3 p = layer.startPosition;
            p.x -= offsetX;
            p.y -= offsetY;
            p.z = layer.target.position.z; // never touch Z; sorting handles draw order
            layer.target.position = p;
        }
    }
}
