#nullable enable

using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Reads the floor or the ceiling of a sector the way the room geometry builds it: the two triangles of a sloped surface, and the two parts of a
/// diagonal split, whose triangle at the named corner keeps its own corners while the other triangle is flat at the height of the opposite corner.
/// </summary>
/// <remarks>
/// A point of a sector is given as <c>u</c> and <c>v</c> from 0 to 1: <c>u</c> runs from the edge of the lower X to the edge of the higher X, and
/// <c>v</c> from the edge of the lower Z to the edge of the higher Z.
/// </remarks>
internal static class SurfaceShape
{
    /// <summary>Gets the height of a surface at a point of its sector.</summary>
    /// <param name="surface">The surface.</param>
    /// <param name="u">The point on X, from 0 to 1.</param>
    /// <param name="v">The point on Z, from 0 to 1.</param>
    /// <returns>The height in world units.</returns>
    public static float HeightAt(SectorSurface surface, float u, float v)
    {
        return surface.DiagonalSplit switch
        {
            DiagonalSplit.XnZp => v >= u ? UpperLeft(surface, u, v) : surface.XpZn,
            DiagonalSplit.XpZn => v <= u ? LowerRight(surface, u, v) : surface.XnZp,
            DiagonalSplit.XpZp => u + v >= 1.0f ? UpperRight(surface, u, v) : surface.XnZn,
            DiagonalSplit.XnZn => u + v <= 1.0f ? LowerLeft(surface, u, v) : surface.XpZp,
            _ when surface.SplitDirectionIsXEqualsZ => v >= u ? UpperLeft(surface, u, v) : LowerRight(surface, u, v),
            _ => u + v <= 1.0f ? LowerLeft(surface, u, v) : UpperRight(surface, u, v)
        };
    }

    /// <summary>
    /// Gets the height of the flat triangle of a diagonal split: the height of the corner opposite the named one. On a diagonal wall this triangle is
    /// the floor or the ceiling that is left beside the wall.
    /// </summary>
    /// <param name="surface">The surface, which has a diagonal split.</param>
    /// <returns>The height in world units.</returns>
    public static int FlatPartHeight(SectorSurface surface)
    {
        return surface.DiagonalSplit switch
        {
            DiagonalSplit.XnZp => surface.XpZn,
            DiagonalSplit.XpZn => surface.XnZp,
            DiagonalSplit.XpZp => surface.XnZn,
            DiagonalSplit.XnZn => surface.XpZp,
            _ => surface.XnZn
        };
    }

    /// <summary>
    /// Writes the shape of a surface as a height cell of a map: <c>h</c> for a flat surface, <c>a&gt;b</c>, <c>a&lt;b</c>, <c>a^b</c> or
    /// <c>avb</c> for a plane that rises from <c>a</c> to <c>b</c> toward east, west, north or south, and <c>a~b</c> for any other uneven surface.
    /// </summary>
    /// <param name="surface">The surface.</param>
    /// <returns>The cell, with the heights in clicks.</returns>
    public static string Cell(SectorSurface surface)
    {
        int min = surface.Min;
        int max = surface.Max;

        if (min == max)
            return ClickText.Format(min);

        string low = ClickText.Format(min);
        string high = ClickText.Format(max);

        if (surface.DiagonalSplit == DiagonalSplit.None)
        {
            if (surface.XnZn == surface.XnZp && surface.XpZn == surface.XpZp)
                return low + (surface.XpZn > surface.XnZn ? ">" : "<") + high;

            if (surface.XnZn == surface.XpZn && surface.XnZp == surface.XpZp)
                return low + (surface.XnZp > surface.XnZn ? "^" : "v") + high;
        }

        return low + "~" + high;
    }

    // The triangle of the corners XnZn, XnZp and XpZp.
    private static float UpperLeft(SectorSurface surface, float u, float v)
        => surface.XnZn + ((surface.XpZp - surface.XnZp) * u) + ((surface.XnZp - surface.XnZn) * v);

    // The triangle of the corners XnZn, XpZn and XpZp.
    private static float LowerRight(SectorSurface surface, float u, float v)
        => surface.XnZn + ((surface.XpZn - surface.XnZn) * u) + ((surface.XpZp - surface.XpZn) * v);

    // The triangle of the corners XnZn, XpZn and XnZp.
    private static float LowerLeft(SectorSurface surface, float u, float v)
        => surface.XnZn + ((surface.XpZn - surface.XnZn) * u) + ((surface.XnZp - surface.XnZn) * v);

    // The triangle of the corners XpZp, XpZn and XnZp.
    private static float UpperRight(SectorSurface surface, float u, float v)
        => surface.XpZp + ((surface.XpZp - surface.XnZp) * (u - 1.0f)) + ((surface.XpZp - surface.XpZn) * (v - 1.0f));
}
