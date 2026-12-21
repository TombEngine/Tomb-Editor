#nullable enable

using System;
using System.Globalization;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>Writes heights of world units as clicks of 256 units, the unit of the text views.</summary>
internal static class ClickText
{
    /// <summary>Writes a height as clicks: a whole number when the height is a multiple of a click, otherwise rounded to two decimals.</summary>
    /// <param name="units">The height in world units.</param>
    /// <returns>The clicks, for example <c>4</c>, <c>-2</c> or <c>1.5</c>.</returns>
    public static string Format(int units)
    {
        if (units % Level.FullClickHeight == 0)
            return (units / Level.FullClickHeight).ToString(CultureInfo.InvariantCulture);

        return Math.Round(units / (double)Level.FullClickHeight, 2).ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Writes the shape of a surface as a height cell of a map: <c>h</c> for a flat surface, <c>a&gt;b</c>, <c>a&lt;b</c>, <c>a^b</c> or
    /// <c>avb</c> for a plane that rises from <c>a</c> to <c>b</c> toward east, west, north or south, and <c>a~b</c> for any other uneven surface.
    /// </summary>
    /// <param name="surface">The surface.</param>
    /// <returns>The cell, with the heights in clicks.</returns>
    public static string HeightCell(SurfaceShape surface)
    {
        int min = surface.Min;
        int max = surface.Max;

        if (min == max)
            return Format(min);

        string low = Format(min);
        string high = Format(max);

        if (surface.DiagonalSplit == DiagonalSplit.None)
        {
            if (surface.XnZn == surface.XnZp && surface.XpZn == surface.XpZp)
                return low + (surface.XpZn > surface.XnZn ? ">" : "<") + high;

            if (surface.XnZn == surface.XpZn && surface.XnZp == surface.XpZp)
                return low + (surface.XnZp > surface.XnZn ? "^" : "v") + high;
        }

        return low + "~" + high;
    }
}
