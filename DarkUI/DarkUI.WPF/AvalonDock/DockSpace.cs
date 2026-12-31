using System;
using System.Linq;

namespace DarkUI.WPF.AvalonDock;

/// <summary>Shares the space of a row or a column of dock panes when the smallest sizes of the panes do not fit it.</summary>
internal static class DockSpace
{
    /// <summary>Gets the minimums that fit the space.</summary>
    /// <remarks>
    /// The stated minimums hold while they fit. When they do not, each pane gives up its share of the lack twice, so that the splitters between the panes can still be moved, but no pane
    /// becomes smaller than its floor. When even the floors do not fit, all panes shrink by the same part.
    /// </remarks>
    /// <param name="stated">The minimums that the panes state.</param>
    /// <param name="floors">What a pane keeps when the stated minimums do not fit.</param>
    /// <param name="available">The space for the panes, without the splitters.</param>
    /// <returns>The minimums, which together are never larger than the space.</returns>
    public static double[] FitMinimums(double[] stated, double[] floors, double available)
    {
        double wanted = stated.Sum();
        double space = Math.Max(available, 0.0);

        if (wanted <= space)
            return stated;

        double[] least = [.. stated.Zip(floors, Math.Min)];
        double leastSum = least.Sum();

        if (leastSum >= space)
            return [.. least.Select(length => Math.Floor(length * space / leastSum))];

        double part = 1.0 - (2.0 * (wanted - space) / wanted);
        double[] reduced = [.. stated.Zip(least, (length, floor) => Math.Max(floor, length * part))];
        double reducedSum = reduced.Sum();

        if (reducedSum > space)
            reduced = [.. reduced.Zip(least, (length, floor) => floor + ((length - floor) * (space - leastSum) / (reducedSum - leastSum)))];

        return [.. reduced.Select(Math.Floor)];
    }
}
