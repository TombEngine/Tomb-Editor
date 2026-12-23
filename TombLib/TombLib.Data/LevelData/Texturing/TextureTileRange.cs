#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The tiles of a texture grid that a texture selection covers, for a grid whose tiles are a fixed number of texels wide. The maximum tile is exclusive.
/// </summary>
/// <param name="XMin">The first column.</param>
/// <param name="XMax">The column after the last one.</param>
/// <param name="YMin">The first row.</param>
/// <param name="YMax">The row after the last one.</param>
public readonly record struct TextureTileRange(int XMin, int XMax, int YMin, int YMax)
{
    /// <summary>Gets the tiles that the corners of a texture area reach.</summary>
    /// <param name="area">The texture area, usually the selection of a texture map.</param>
    /// <param name="granularity">The width and height of a tile, in texels.</param>
    public static TextureTileRange Of(TextureArea area, float granularity)
    {
        Vector2 p0 = area.TexCoord0 / granularity;
        Vector2 p1 = area.TexCoord1 / granularity;
        Vector2 p2 = area.TexCoord2 / granularity;
        Vector2 p3 = area.TexCoord3 / granularity;

        return new TextureTileRange(
            (int)Math.Min(Math.Min(Math.Min(p0.X, p1.X), p2.X), p3.X),
            (int)Math.Max(Math.Max(Math.Max(p0.X, p1.X), p2.X), p3.X),
            (int)Math.Min(Math.Min(Math.Min(p0.Y, p1.Y), p2.Y), p3.Y),
            (int)Math.Max(Math.Max(Math.Max(p0.Y, p1.Y), p2.Y), p3.Y));
    }
}
