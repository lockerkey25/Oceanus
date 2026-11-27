using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

// Bends a sprite made with OverrideGeometry. Moving its points alone isn't enough: Unity then moves
// where each point reads the picture along with it, so the drawing stays put and only its outline
// changes. The picture coordinates have to be written back after the positions.
public static class SpriteMesh
{
    public static void Bend(Sprite sprite, NativeArray<Vector3> positions, NativeArray<Vector2> restUv)
    {
        sprite.SetVertexAttribute(VertexAttribute.Position, positions);
        sprite.SetVertexAttribute(VertexAttribute.TexCoord0, restUv);
    }
}
