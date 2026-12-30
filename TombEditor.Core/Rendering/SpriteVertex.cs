using System.Numerics;
using System.Runtime.InteropServices;

namespace TombEditor.Rendering;

/// <summary>A corner of a flat picture that lies on the screen (<see cref="SpriteQuadBuffer"/>).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct SpriteVertex
{
    /// <summary>The pixel and the projected depth.</summary>
    public Vector3 Position;

    public Vector2 Uv;

    /// <summary>The color that the picture is multiplied with, in RGBA.</summary>
    public uint Color;

    /// <summary>The layer of the level atlas.</summary>
    public uint Layer;

    /// <summary>The color that is added to the picture, in RGBA.</summary>
    public uint Fog;

    /// <summary>The number of bytes of a corner.</summary>
    public const int Size = 32;

    /// <summary>Packs a color into the form of <see cref="Color"/> and <see cref="Fog"/>.</summary>
    /// <param name="color">The color, where 1 is the brightest.</param>
    public static uint Pack(Vector4 color)
    {
        color = Vector4.Clamp(color, Vector4.Zero, Vector4.One) * 255.0f;
        return (uint)(color.X + 0.5f) | ((uint)(color.Y + 0.5f) << 8) | ((uint)(color.Z + 0.5f) << 16) | ((uint)(color.W + 0.5f) << 24);
    }
}
