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

    public int Pick(WadMesh skin, Matrix4x4[] palette, WadObjectPreviewRenderer renderer, Ray ray, ref float nearest)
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

            TestTriangle(face, false, renderer, ray, palette.Length, ref nearest, ref selected);

            if (!face.IsTriangle)
                TestTriangle(face, true, renderer, ray, palette.Length, ref nearest, ref selected);
        }

        return selected;
    }

    private void TestTriangle(in WadPolygon face, bool second, WadObjectPreviewRenderer renderer, Ray ray,
        int boneCount, ref float nearest, ref int selected)
    {
        int a = second ? face.Index3 : face.Index0;
        int b = face.Index1;
        int c = face.IsTriangle || second ? face.Index2 : face.Index3;

        if (!Collision.RayIntersectsTriangle(ray, _positions[a], _positions[b], _positions[c], face.Texture.DoubleSided,
            out float distance, out var barycentric) || distance >= nearest)
        {
            return;
        }

        if (renderer.AlphaTest && !WadMeshPicker.PassesAlphaTest(face, second, barycentric, renderer.Bilinear, renderer.TextureInset))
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
