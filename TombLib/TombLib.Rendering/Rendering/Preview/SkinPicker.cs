#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Rendering.Preview;

/// <summary>Deforms the skin on demand using the palette submitted to the viewport.</summary>
internal sealed class SkinPicker
{
    private Vector3[] _positions = [];
    private SkinWeight[] _weights = [];

    public int Pick(WadMesh skin, Matrix4x4[] palette, Ray ray, ref float nearest)
    {
        int count = skin.VertexPositions.Count;

        if (_positions.Length < count)
        {
            _positions = new Vector3[count];
            _weights = new SkinWeight[count];
        }

        for (int i = 0; i < count; i++)
        {
            var blend = skin.HasWeights ? SkinWeight.FromVertex(skin.VertexWeights[i], palette.Length) : SkinWeight.Root;
            _weights[i] = blend;
            var position = Vector3.Zero;

            for (int j = 0; j < 4; j++)
            {
                if (blend.Weights[j] == 0.0f)
                    continue;

                int bone = (int)(blend.Indices >> (8 * j)) & 255;
                var matrix = bone < palette.Length ? palette[bone] : Matrix4x4.Identity;
                position += Vector3.Transform(skin.VertexPositions[i], matrix) * blend.Weights[j];
            }

            _positions[i] = position;
        }

        int selected = -1;

        foreach (var face in skin.Polys)
        {
            if (!face.HasValidIndices(count))
                continue;

            int end = face.IsTriangle ? face.Index2 : face.Index3;
            TestTriangle(face.Index0, face.Index1, end, face.Texture.DoubleSided, ray, palette.Length, ref nearest, ref selected);

            if (!face.IsTriangle)
                TestTriangle(face.Index3, face.Index1, face.Index2, face.Texture.DoubleSided, ray, palette.Length, ref nearest, ref selected);
        }

        return selected;
    }

    private void TestTriangle(int a, int b, int c, bool bothSides, Ray ray, int boneCount, ref float nearest, ref int selected)
    {
        if (!Collision.RayIntersectsTriangle(ray, _positions[a], _positions[b], _positions[c], bothSides,
            out float distance, out var barycentric) || distance >= nearest)
            return;

        Span<float> influences = stackalloc float[WadMoveablePose.MaxBones];
        influences.Clear();
        Accumulate(influences, _weights[a], barycentric.X);
        Accumulate(influences, _weights[b], barycentric.Y);
        Accumulate(influences, _weights[c], barycentric.Z);
        float strongest = 0.0f;

        for (int i = 0; i < Math.Min(boneCount, influences.Length); i++)
        {
            if (influences[i] > strongest)
            {
                strongest = influences[i];
                selected = i;
                nearest = distance;
            }
        }
    }

    private static void Accumulate(Span<float> influences, SkinWeight vertex, float factor)
    {
        for (int i = 0; i < 4; i++)
            influences[(int)(vertex.Indices >> (8 * i)) & 255] += factor * vertex.Weights[i];
    }
}
