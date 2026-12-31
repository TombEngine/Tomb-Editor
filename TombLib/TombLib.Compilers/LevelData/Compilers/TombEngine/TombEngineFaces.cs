#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>Makes the faces of the TombEngine level files that show a texture info.</summary>
internal static class TombEngineFaces
{
    /// <summary>Makes a triangle.</summary>
    /// <param name="texture">The texture info of the face.</param>
    /// <param name="indices">The three vertices, in the order of the corners of its texture area.</param>
    /// <param name="blendMode">The blend mode.</param>
    /// <param name="materialIndex">The number of the material.</param>
    /// <param name="vertices">The vertices of the room or mesh, for the normal of the face.</param>
    public static TombEnginePolygon CreateTombEnginePolygon3(this FaceTexture texture, int[] indices, BlendMode blendMode, int materialIndex, List<TombEngineVertex> vertices)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(indices.Length, 3);

        return Create(texture, TombEnginePolygonShape.Triangle, indices, blendMode, materialIndex, vertices);
    }

    /// <summary>Makes a quad.</summary>
    /// <param name="texture">The texture info of the face.</param>
    /// <param name="indices">The four vertices, in the order of the corners of its texture area.</param>
    /// <param name="blendMode">The blend mode.</param>
    /// <param name="materialIndex">The number of the material.</param>
    /// <param name="vertices">The vertices of the room or mesh, for the normal of the face.</param>
    public static TombEnginePolygon CreateTombEnginePolygon4(this FaceTexture texture, int[] indices, BlendMode blendMode, int materialIndex, List<TombEngineVertex> vertices)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(indices.Length, 4);

        return Create(texture, TombEnginePolygonShape.Quad, indices, blendMode, materialIndex, vertices);
    }

    private static TombEnginePolygon Create(FaceTexture texture, TombEnginePolygonShape shape, int[] indices, BlendMode blendMode, int materialIndex, List<TombEngineVertex> vertices)
    {
        int[] turned = FaceCorners.Turn(indices, texture.Rotation);
        Vector3 origin = vertices[turned[0]].Position;

        var polygon = new TombEnginePolygon
        {
            Shape = shape,
            TextureId = texture.TexInfoIndex,
            MaterialIndex = materialIndex,
            BlendMode = (byte)blendMode,
            Animated = texture.Animated,
            Normal = Vector3.Normalize(Vector3.Cross(vertices[turned[1]].Position - origin, vertices[turned[2]].Position - origin))
        };

        polygon.Indices.AddRange(turned);

        return polygon;
    }
}
