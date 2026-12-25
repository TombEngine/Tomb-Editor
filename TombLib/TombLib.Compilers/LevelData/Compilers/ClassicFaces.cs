#nullable enable

using System;
using System.Collections.Generic;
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

    /// <summary>Adds a triangle to the faces of a mesh. One with a texture that scrolls becomes a quad whose last two corners are the same (see <see cref="FaceTexture.ConvertToQuad"/>).</summary>
    /// <param name="texture">The texture info of the face.</param>
    /// <param name="indices">The three vertices, in the order of the corners of its texture area.</param>
    /// <param name="doubleSided">Whether both sides show the texture.</param>
    /// <param name="lightingEffect">The bits for the shine and the blending of the face.</param>
    /// <param name="quads">The quads of the mesh.</param>
    /// <param name="triangles">The triangles of the mesh.</param>
    public static void AddTriangle(this FaceTexture texture, ushort[] indices, bool doubleSided, ushort lightingEffect, List<tr_face4> quads, List<tr_face3> triangles)
    {
        if (texture.ConvertToQuad)
        {
            int first = texture.FirstQuadCorner;
            ushort last = indices[(first + 2) % 3];

            quads.Add(texture.CreateFace4([indices[first], indices[(first + 1) % 3], last, last], doubleSided, lightingEffect));
        }
        else
        {
            triangles.Add(texture.CreateFace3(indices, doubleSided, lightingEffect));
        }
    }

    private static ushort GetTexture(FaceTexture texture, bool doubleSided)
        => (ushort)(texture.TexInfoIndex | (doubleSided ? DoubleSidedBit : 0));
}
