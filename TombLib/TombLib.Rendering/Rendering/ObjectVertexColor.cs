#nullable enable

using System;
using System.Numerics;

namespace TombLib.Rendering;

/// <summary>Packs object lighting for Object.hlsl without increasing the vertex stride.</summary>
public static class ObjectVertexColor
{
    /// <summary>Imported material colors are normalized before applying instance lighting.</summary>
    public static uint PackImported(Vector3 color) => Pack(Vector3.Min(color, Vector3.One));

    /// <summary>Stores RGB in ten bits per channel, a shared range bit and the normal lighting flag.</summary>
    public static uint Pack(Vector3 color, bool normalLit = false)
    {
        // Preserve the exact byte grid for ordinary texture colors and highlights through 4x.
        bool extended = color.X > 4.0f || color.Y > 4.0f || color.Z > 4.0f;
        float scale = extended ? 63.75f : 255.0f;
        uint r = Quantize(color.X, scale);
        uint g = Quantize(color.Y, scale);
        uint b = Quantize(color.Z, scale);
        return r | (g << 10) | (b << 20) | (extended ? 1u << 30 : 0u) | (normalLit ? 1u << 31 : 0u);
    }

    private static uint Quantize(float value, float scale) => (uint)Math.Clamp(value * scale + 0.5f, 0.0f, 1023.0f);
}
