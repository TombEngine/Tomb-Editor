#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Turns and reads the texture coordinates of a face the way the editor does: a turn or a mirror moves the coordinates between the corners as Rotate texture and Mirror texture do.
/// </summary>
internal static class FaceUvs
{
    /// <summary>
    /// Mirrors and turns the texture coordinates of a face.
    /// </summary>
    /// <param name="uvs">The coordinates, three or four.</param>
    /// <param name="change">The change: the mirror first, then the quarter turns.</param>
    /// <returns>The new coordinates.</returns>
    public static Vector2[] Change(IReadOnlyList<Vector2> uvs, TileOrientation change)
    {
        bool triangle = uvs.Count == 3;
        var area = new TextureArea
        {
            TexCoord0 = uvs[0],
            TexCoord1 = uvs[1],
            TexCoord2 = uvs[2],
            TexCoord3 = triangle ? uvs[2] : uvs[3]
        };

        if (change.Mirror)
            area.Mirror(triangle);

        area.Rotate(change.QuarterTurns & 3, triangle);

        return triangle ? [area.TexCoord0, area.TexCoord1, area.TexCoord2] : [area.TexCoord0, area.TexCoord1, area.TexCoord2, area.TexCoord3];
    }

    /// <summary>
    /// Finds the whole rectangle and the orientation that give the texture coordinates of a quad, as <c>textures.apply</c> lays a tile or an area.
    /// </summary>
    /// <param name="uvs">The coordinates.</param>
    /// <param name="texture">The texture.</param>
    /// <returns>The placement, or <see langword="null"/> for a triangle or coordinates that are not the corners of a rectangle.</returns>
    public static TexturePlacement? Identify(IReadOnlyList<Vector2> uvs, Texture texture)
    {
        const float Tolerance = 0.01f;

        if (uvs.Count != 4)
            return null;

        Vector2 min = Vector2.Min(Vector2.Min(uvs[0], uvs[1]), Vector2.Min(uvs[2], uvs[3]));
        Vector2 max = Vector2.Max(Vector2.Max(uvs[0], uvs[1]), Vector2.Max(uvs[2], uvs[3]));
        var bounds = new Rectangle2(min, max);

        if (bounds.Width <= Tolerance || bounds.Height <= Tolerance)
            return null;

        foreach (TileOrientation orientation in TileOrientation.All)
        {
            TextureArea area = TextureAreas.FromRectangle(texture, bounds, orientation.QuarterTurns, orientation.Mirror, BlendMode.Normal, false);

            if (Same(uvs, [area.TexCoord0, area.TexCoord1, area.TexCoord2, area.TexCoord3], Tolerance))
                return new TexturePlacement(bounds, orientation);
        }

        return null;
    }

    /// <summary>
    /// Tells whether two lists of texture coordinates are the same, corner by corner.
    /// </summary>
    /// <param name="first">The first list.</param>
    /// <param name="second">The second list.</param>
    /// <param name="tolerance">The largest distance of two corners that count as the same, in pixels.</param>
    /// <returns><see langword="true"/> when the lists have as many corners and each pair is within the tolerance.</returns>
    public static bool Same(IReadOnlyList<Vector2> first, IReadOnlyList<Vector2> second, float tolerance)
        => first.Count == second.Count && LargestDistance(first, second) <= tolerance;

    /// <summary>
    /// Gets the largest distance between the corners of two lists of texture coordinates of the same length.
    /// </summary>
    /// <param name="first">The first list.</param>
    /// <param name="second">The second list.</param>
    /// <returns>The distance, in pixels.</returns>
    public static float LargestDistance(IReadOnlyList<Vector2> first, IReadOnlyList<Vector2> second)
    {
        float largest = 0.0f;

        for (int i = 0; i < Math.Min(first.Count, second.Count); i++)
            largest = Math.Max(largest, Vector2.Distance(first[i], second[i]));

        return largest;
    }
}
