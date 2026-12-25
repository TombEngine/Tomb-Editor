#nullable enable

using System;
using TombLib.LevelData.Compilers.TexturePacking;

namespace TombLib.LevelData.Compilers;

/// <summary>Makes the faces of the classic level files that show a texture info.</summary>
internal static class ClassicFaces
{
    private const int DoubleSidedBit = 0x8000;

    /// <summary>Makes a triangle.</summary>
    /// <param name="texture">The texture info of the face.</param>
    /// <param name="indices">The three vertices, in the order of the corners of its texture area.</param>
    /// <param name="doubleSided">Whether both sides show the texture.</param>
    /// <param name="lightingEffect">The bits for the shine and the blending of the face.</param>
    public static tr_face3 CreateFace3(this FaceTexture texture, ushort[] indices, bool doubleSided, ushort lightingEffect)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(indices.Length, 3);

        return new tr_face3 { Vertices = FaceCorners.Turn(indices, texture.Rotation), Texture = GetTexture(texture, doubleSided), LightingEffect = lightingEffect };
    }

    /// <summary>Makes a quad.</summary>
    /// <param name="texture">The texture info of the face.</param>
    /// <param name="indices">The four vertices, in the order of the corners of its texture area.</param>
    /// <param name="doubleSided">Whether both sides show the texture.</param>
    /// <param name="lightingEffect">The bits for the shine and the blending of the face.</param>
    public static tr_face4 CreateFace4(this FaceTexture texture, ushort[] indices, bool doubleSided, ushort lightingEffect)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(indices.Length, 4);

        return new tr_face4 { Vertices = FaceCorners.Turn(indices, texture.Rotation), Texture = GetTexture(texture, doubleSided), LightingEffect = lightingEffect };
    }

    private static ushort GetTexture(FaceTexture texture, bool doubleSided)
        => (ushort)(texture.TexInfoIndex | (doubleSided ? DoubleSidedBit : 0));
}
