#nullable enable

using System;
using System.Globalization;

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
}
