#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Spreads one texture area over a rectangle of floor or ceiling sectors, as the Group texturing tool of the editor does: each sector shows its own part of the texture,
/// so the texture is stretched once across the rectangle instead of repeated on every sector.
/// </summary>
public static class TextureSpan
{
    /// <summary>
    /// Gets the part of a texture area that one sector of a rectangle shows.
    /// </summary>
    /// <param name="texture">The texture area that covers the whole rectangle.</param>
    /// <param name="area">The rectangle of sectors.</param>
    /// <param name="sector">The sector, inside the rectangle.</param>
    /// <returns>The texture area of the sector, rounded to five decimals, with the whole texture area as its parent area.</returns>
    public static TextureArea ForSector(TextureArea texture, RectangleInt2 area, VectorInt2 sector)
    {
        Vector2 verticalStride = (texture.TexCoord3 - texture.TexCoord2) / (area.Y1 - area.Y0 + 1);
        Vector2 horizontalStride = (texture.TexCoord2 - texture.TexCoord1) / (area.X1 - area.X0 + 1);
        Vector2 offsetX = horizontalStride * (sector.X - area.X0);
        Vector2 offsetZ = verticalStride * (sector.Y - area.Y0);

        TextureArea result = texture;

        result.ParentArea = texture.GetRect();
        result.TexCoord0 -= offsetZ - offsetX;
        result.TexCoord1 = result.TexCoord0 - verticalStride;
        result.TexCoord3 = result.TexCoord0 + horizontalStride;
        result.TexCoord2 = result.TexCoord0 + horizontalStride - verticalStride;

        result.TexCoord0 = Round(result.TexCoord0);
        result.TexCoord1 = Round(result.TexCoord1);
        result.TexCoord2 = Round(result.TexCoord2);
        result.TexCoord3 = Round(result.TexCoord3);

        return result;
    }

    private static Vector2 Round(Vector2 value)
        => new((float)Math.Round(value.X, 5), (float)Math.Round(value.Y, 5));
}
