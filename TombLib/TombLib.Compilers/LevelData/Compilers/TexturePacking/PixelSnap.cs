#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Puts texture corners that miss a whole pixel by a rounding error onto it. The group texturing tools and the parts of animated frames divide an area by the number of faces and add the parts up again, so a
/// corner at the edge of a picture can come out a hair outside of it. The whole pixels around such a corner reach out of the picture, and then nothing of the area can be copied to a page.
/// </summary>
internal static class PixelSnap
{
    // One step of the texture coordinates of the classic level formats, so it is nothing that a corner was meant to show.
    private const float Margin = 1.0f / 256.0f;

    /// <summary>Puts the corners of a texture area and of its parent area onto the whole pixels that they miss by a rounding error.</summary>
    /// <param name="area">The texture area.</param>
    public static TextureArea Snap(TextureArea area)
    {
        area.TexCoord0 = Snap(area.TexCoord0);
        area.TexCoord1 = Snap(area.TexCoord1);
        area.TexCoord2 = Snap(area.TexCoord2);
        area.TexCoord3 = Snap(area.TexCoord3);
        area.ParentArea = new Rectangle2(Snap(area.ParentArea.Start), Snap(area.ParentArea.End));

        return area;
    }

    /// <summary>Puts a corner onto the whole pixels that it misses by a rounding error.</summary>
    /// <param name="corner">The corner in the texture, in pixels.</param>
    public static Vector2 Snap(Vector2 corner)
        => new(Snap(corner.X), Snap(corner.Y));

    private static float Snap(float value)
    {
        float whole = MathF.Round(value);
        return MathF.Abs(value - whole) < Margin ? whole : value;
    }
}
