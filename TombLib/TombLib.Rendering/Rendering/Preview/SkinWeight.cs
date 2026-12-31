#nullable enable

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Wad;

namespace TombLib.Rendering.Preview;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly record struct SkinWeight(uint Indices, Vector4 Weights)
{
    public static SkinWeight Root => new(0, Vector4.UnitX);

    public static SkinWeight FromVertex(VertexWeight vertex, int boneCount)
    {
        if (vertex.Index is not { Length: >= 4 } indices || vertex.Weight is not { Length: >= 4 } values)
            return Root;

        int limit = Math.Min(boneCount, WadMoveablePose.MaxBones);
        uint packed = 0;
        var weights = Vector4.Zero;

        for (int i = 0; i < 4; i++)
        {
            if ((uint)indices[i] >= (uint)limit || !float.IsFinite(values[i]) || values[i] <= 0.0f)
                continue;

            packed |= (uint)indices[i] << (8 * i);
            weights[i] = values[i];
        }

        float sum = Vector4.Dot(weights, Vector4.One);
        return sum > 0.0f && float.IsFinite(sum) ? new SkinWeight(packed, weights / sum) : Root;
    }
}
