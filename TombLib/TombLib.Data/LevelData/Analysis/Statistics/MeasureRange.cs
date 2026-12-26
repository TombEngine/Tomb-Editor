#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>The range of a number over several levels.</summary>
/// <param name="Lowest">The number of the level with the least.</param>
/// <param name="Middle">The number in the middle: as many levels have more as have less.</param>
/// <param name="Highest">The number of the level with the most.</param>
public sealed record MeasureRange(double Lowest, double Middle, double Highest)
{
    /// <summary>Gets the range of some numbers.</summary>
    /// <param name="values">The numbers, at least one.</param>
    /// <returns>The range.</returns>
    public static MeasureRange Of(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];

        return new MeasureRange(sorted[0], Math.Round((sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0, 1), sorted[^1]);
    }

    /// <summary>Tells where a number lies beside the range.</summary>
    /// <param name="value">The number, or <see langword="null"/> for none.</param>
    /// <returns>The place.</returns>
    public RangePlace PlaceOf(double? value) => value switch
    {
        null => RangePlace.Unknown,
        { } number when number < Lowest => RangePlace.Below,
        { } number when number > Highest => RangePlace.Above,
        _ => RangePlace.Within
    };
}
