#nullable enable

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Wad;

namespace TombLib.Rendering.Preview;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly record struct SkinWeight(uint Indices, Vector4 Weights)
{
    internal const int MaxBones = 128;

    public static SkinWeight Root => new(0, Vector4.UnitX);

    public static SkinWeight FromVertex(VertexWeight vertex)
    {
        if (vertex.Index is not { Length: >= 4 } indices || vertex.Weight is not { Length: >= 4 } values)
            return Root;

        uint packed = 0;

        for (int i = 0; i < 4; i++)
            packed |= (uint)Math.Clamp(indices[i], 0, SkinWeight.MaxBones - 1) << (8 * i);

        var weights = new Vector4(values[0], values[1], values[2], values[3]);
        float sum = Vector4.Dot(weights, Vector4.One);
        return new SkinWeight(packed, sum > 0.0f ? weights / sum : Vector4.UnitX);
    }
}
