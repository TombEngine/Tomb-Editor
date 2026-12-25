#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TombEngine;

/// <summary>A texture info of a TombEngine level: the atlas and the corners on it.</summary>
public sealed class TombEngineTexInfo
{
    /// <summary>Makes the texture info of an area that lies on its atlas.</summary>
    /// <param name="parent">The parent area.</param>
    /// <param name="child">The area.</param>
    /// <param name="atlasIndex">The number of the atlas in its group.</param>
    /// <param name="atlasSize">The size of the atlas, in pixels.</param>
    /// <param name="maxCoordinate">The largest coordinate on an atlas, in pixels.</param>
    internal TombEngineTexInfo(ParentTextureArea parent, ChildTextureArea child, int atlasIndex, VectorInt2 atlasSize, float maxCoordinate)
    {
        AtlasIndex = atlasIndex;
        AtlasDimensions = atlasSize;
        Destination = parent.Destination;
        BlendMode = child.BlendMode;
        BumpLevel = parent.GetBumpLevel();
        IsForTriangle = child.IsForTriangle;

        for (int i = 0; i < child.RelCoord.Length; i++)
        {
            Vector2 corner = child.RelCoord[i] + parent.PicturePosition;

            corner.X = MathC.Clamp(corner.X, 0, maxCoordinate);
            corner.Y = MathC.Clamp(corner.Y, 0, maxCoordinate);

            TexCoordFloat[i] = corner / atlasSize;
            TexCoord[i] = new VectorInt2(ToFixedPoint(corner.X, maxCoordinate), ToFixedPoint(corner.Y, maxCoordinate));
        }

        if (IsForTriangle)
            TexCoord[3] = TexCoord[2];
    }

    /// <summary>Gets the corners on the atlas, with the whole pixels above the lowest byte.</summary>
    public VectorInt2[] TexCoord { get; } = new VectorInt2[4];

    /// <summary>Gets the corners on the atlas, from zero to one. The fourth one of a triangle is zero.</summary>
    public Vector2[] TexCoordFloat { get; } = new Vector2[4];

    /// <summary>Gets a value that says whether the texture info is for triangles.</summary>
    public bool IsForTriangle { get; }

    /// <summary>Gets the group of atlases.</summary>
    public TextureDestination Destination { get; }

    /// <summary>Gets the blend mode.</summary>
    public BlendMode BlendMode { get; }

    /// <summary>Gets the strength of the bump map.</summary>
    public BumpMappingLevel BumpLevel { get; }

    /// <summary>Gets the number of the atlas in its group.</summary>
    public int AtlasIndex { get; }

    /// <summary>Gets the size of the atlas, in pixels.</summary>
    public VectorInt2 AtlasDimensions { get; }

    private static int ToFixedPoint(float coordinate, float maxCoordinate)
        => ((int)Math.Truncate(coordinate) << 8) + (int)Math.Floor(coordinate % 1.0f * (maxCoordinate - 1));
}
