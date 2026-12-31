using System;
using System.Collections.Generic;

namespace TombLib.Workbench.StatusBars;

/// <summary>
/// Decides what fits into a status bar and where it stands. All sizes are in one unit, whichever it is.
/// </summary>
public static class StatusBarArrangement
{
    // The layout rounds the sizes to whole pixels, so a sum can be off by a part of one.
    private const double Tolerance = 0.5;

    /// <summary>
    /// Counts the items of a row that are shown. The others are behind a button at the left end of the row, so the items stay in their order.
    /// </summary>
    /// <param name="widths">The widths of the items from left to right, each with the space beside it.</param>
    /// <param name="buttonWidth">The width of the button.</param>
    /// <param name="room">The width that the row has.</param>
    /// <returns>How many items are shown, counted from the right end: all of them without the button, or as many as fit beside it.</returns>
    public static int CountShown(IReadOnlyList<double> widths, double buttonWidth, double room)
    {
        double used = 0.0;
        int fitting = 0;

        for (int i = widths.Count - 1; i >= 0; i--)
        {
            used += widths[i];

            if (used > room + Tolerance)
                return fitting;

            if (used + buttonWidth <= room + Tolerance)
                fitting++;
        }

        return widths.Count;
    }

    /// <summary>
    /// Finds the place of a text in the middle of a bar. Where that is taken, it moves aside as far as it must.
    /// </summary>
    /// <param name="width">The width of the text.</param>
    /// <param name="barWidth">The width of the bar.</param>
    /// <param name="from">Where the free part of the bar starts.</param>
    /// <param name="to">Where the free part of the bar ends.</param>
    /// <returns>The left edge of the text, or <see langword="null"/> when the free part is too narrow.</returns>
    public static double? FindCenter(double width, double barWidth, double from, double to)
    {
        double last = to - width;

        if (last < from - Tolerance)
            return null;

        return Math.Clamp((barWidth - width) / 2.0, from, Math.Max(from, last));
    }
}
