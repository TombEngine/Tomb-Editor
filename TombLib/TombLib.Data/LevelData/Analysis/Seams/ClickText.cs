#nullable enable

using System;
using System.Globalization;

namespace TombLib.LevelData.Analysis.Seams;

/// <summary>Writes heights of world units as clicks of 256 units.</summary>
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

    /// <summary>Writes the heights between two values as a height cell of a map: <c>h</c> when they are the same, otherwise <c>a~b</c>.</summary>
    /// <param name="lowest">The lowest height in world units.</param>
    /// <param name="highest">The highest height in world units.</param>
    /// <returns>The cell, with the heights in clicks.</returns>
    public static string Range(int lowest, int highest)
        => lowest == highest ? Format(lowest) : Format(lowest) + "~" + Format(highest);
}
