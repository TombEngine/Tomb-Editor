#nullable enable

using System;
using System.Numerics;
using TombLib.IO;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>A texture info of a classic level file: the page, the corners on it and how the engine draws it.</summary>
internal sealed class ClassicTexInfo
{
    /// <summary>Makes the texture info of an area that lies on its page.</summary>
    /// <param name="parent">The parent area.</param>
    /// <param name="child">The area.</param>
    /// <param name="bumpLevel">The strength of the bump map of the parent area.</param>
    /// <param name="format">The file format of the engine.</param>
    /// <param name="maxCoordinate">The largest coordinate on a page, in pixels.</param>
    public ClassicTexInfo(ParentTextureArea parent, ChildTextureArea child, BumpMappingLevel bumpLevel, ClassicFileFormat format, float maxCoordinate)
    {
        Page = parent.Page;
        BlendMode = child.BlendMode;
        BumpLevel = bumpLevel;
        IsForRoom = parent.Destination == TextureDestination.RoomOrAggressive;
        IsForTriangle = child.IsForTriangle;
        MappingType = (ushort)TextureExtensions.GetTextureShapeType(child.RelCoord, IsForTriangle);

        var corners = new Vector2[4];

        for (int i = 0; i < child.RelCoord.Length; i++)
        {
            corners[i] = child.RelCoord[i] + parent.PicturePosition;

            // The engines of TR4 and TR5 move the corners by half a pixel, depending on the mapping type. This moves them back.
            if (format.CompensatesTextureAdjustment)
                corners[i] -= IsForTriangle ? TextureExtensions.CompensationTris[MappingType, i] : TextureExtensions.CompensationQuads[MappingType, i];
        }

        if (format.HasHalfPixelTextureCorners)
        {
            // TR3 needs its corners at the middle of a pixel. Without a border this breaks the textures of neighboring faces less than cutting off half a pixel on each side does.
            for (int i = 0; i < child.RelCoord.Length; i++)
                corners[i] -= new Vector2(0.5f);
        }
        else if (parent.Padding.IsNone)
        {
            // Without a border, half a pixel is cut off on each side, so that the neighbor on the page does not show.
            corners = MathC.CorrectTexCoords(corners, IsForTriangle, 0.5f);
        }

        for (int i = 0; i < child.RelCoord.Length; i++)
            Corners[i] = new VectorInt2(ToFixedPoint(corners[i].X, maxCoordinate), ToFixedPoint(corners[i].Y, maxCoordinate));

        if (IsForTriangle)
            Corners[3] = Corners[2];
    }

    /// <summary>Gets or sets the number of the page.</summary>
    public int Page { get; set; }

    /// <summary>Gets the corners on the page, with the whole pixels in the upper byte.</summary>
    public VectorInt2[] Corners { get; } = new VectorInt2[4];

    /// <summary>Gets a value that says whether the texture info is for triangles.</summary>
    public bool IsForTriangle { get; }

    /// <summary>Gets a value that says whether the texture info is on the pages of the rooms.</summary>
    public bool IsForRoom { get; }

    /// <summary>Gets the blend mode.</summary>
    public BlendMode BlendMode { get; }

    /// <summary>Gets the strength of the bump map.</summary>
    public BumpMappingLevel BumpLevel { get; }

    // Which way the corners go around, by which the engines of TR4 and TR5 choose how to move them.
    private ushort MappingType { get; }

    /// <summary>Writes the texture info to a level file.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="format">The file format of the engine.</param>
    /// <param name="highestBlendMode">The highest blend mode that the engine has.</param>
    public void Write(BinaryWriterEx writer, ClassicFileFormat format, ushort highestBlendMode)
    {
        bool hasDetails = format.HasDetailedTextureInfos;

        writer.Write(Math.Min((ushort)BlendMode, highestBlendMode));
        writer.Write((ushort)(IsForTriangle && hasDetails ? (ushort)Page | 0x8000 : Page));

        if (hasDetails)
            writer.Write((ushort)(MappingType | (int)BumpLevel << 9 | (IsForRoom ? 0x8000 : 0)));

        for (int i = 0; i < 4; i++)
        {
            VectorInt2 corner = IsForTriangle && i == 3 ? VectorInt2.Zero : Corners[i];

            writer.Write((ushort)corner.X);
            writer.Write((ushort)corner.Y);
        }

        if (hasDetails)
        {
            Rectangle2 bounds = IsForTriangle
                ? Rectangle2.FromCoordinates(Corners[0], Corners[1], Corners[2])
                : Rectangle2.FromCoordinates(Corners[0], Corners[1], Corners[2], Corners[3]);

            writer.Write(0);
            writer.Write(0);
            writer.Write(bounds.Width - 1);
            writer.Write(bounds.Height - 1);
        }

        if (format.HasWordAfterTextureInfos)
            writer.Write((ushort)0);
    }

    private static int ToFixedPoint(float coordinate, float maxCoordinate)
    {
        float clamped = (float)MathC.Clamp(coordinate, 0, maxCoordinate);

        return ((int)Math.Truncate(clamped) << 8) + (int)Math.Floor(clamped % 1.0f * 255.0f);
    }
}
