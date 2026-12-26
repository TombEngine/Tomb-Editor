#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Commands.LevelStyle;

/// <summary>One number of the level with its range over the sample levels.</summary>
/// <param name="Measure">What is measured.</param>
/// <param name="Meaning">What is measured, in words.</param>
/// <param name="Value">The number of the level.</param>
/// <param name="Lowest">The lowest number of a sample level.</param>
/// <param name="Middle">The number in the middle of the sample levels.</param>
/// <param name="Highest">The highest number of a sample level.</param>
/// <param name="Place">Where the number lies beside the range.</param>
/// <param name="Rooms">The rooms that put it outside.</param>
/// <param name="MoreRooms">How many more rooms do.</param>
public sealed record LevelStyleNumber(
    [property: Description("What is measured. The table of the design guide has the same names.")] LevelMeasure Measure,
    [property: Description("What is measured, in words, with its unit.")] string Meaning,
    [property: Description("The number of this level, or null when it has nothing to measure it on (no narrow place, no texture loaded).")] double? Value,
    [property: Description("The number of the sample level with the least, or null without sample numbers.")] double? Lowest,
    [property: Description("The number in the middle: as many sample levels have more as have less. Null without sample numbers.")] double? Middle,
    [property: Description("The number of the sample level with the most, or null without sample numbers.")] double? Highest,
    [property: Description("Where the number lies beside the range: below, within or above it, or unknown when either is missing. Outside is a hint to look, not a fault.")] RangePlace Place,
    [property: Description("For a number outside the range, the rooms to look at first: at most five that lie on the same side of the range, the ones that pull the most first. Empty when no single room makes the number.")] IReadOnlyList<LevelStyleRoom> Rooms,
    [property: Description("How many more rooms lie on that side.")] int MoreRooms);
