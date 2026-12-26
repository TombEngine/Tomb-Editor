#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>One number of a level, with what each room adds to it.</summary>
/// <param name="Measure">What is measured.</param>
/// <param name="Value">The number, or <see langword="null"/> when the level has nothing to measure it on, such as the headroom of narrow places in a level without any.</param>
/// <param name="Rooms">The number of each room that has one; empty for a number that only the whole level has.</param>
public sealed record LevelNumber(LevelMeasure Measure, double? Value, IReadOnlyList<RoomNumber> Rooms)
{
    /// <summary>Gets whether the number is that of the one room with the most, or a count over all rooms, so that no single room makes it small.</summary>
    public bool IsPeak
        => Measure is LevelMeasure.LargestRoom or LevelMeasure.LongestWall or LevelMeasure.TexturePieces;

    /// <summary>
    /// Gets the value above which a room counts, for a number that is a share of rooms, or <see langword="null"/> when the number of a room is held against the range itself.
    /// </summary>
    public double? RoomLimit { get; init; }

    /// <summary>Gets the rooms that put the number outside a range.</summary>
    /// <param name="range">The range.</param>
    /// <returns>The rooms that lie on the same side of the range as the level, the ones that pull the most first; none for a number within the range.</returns>
    public IEnumerable<RoomNumber> RoomsOutside(MeasureRange range)
    {
        RangePlace place = range.PlaceOf(Value);

        if (place is RangePlace.Unknown or RangePlace.Within || (place == RangePlace.Below && (IsPeak || RoomLimit is not null)))
            return [];

        if (RoomLimit is { } limit)
            return Rooms.Where(room => room.Value > limit).OrderByDescending(static room => room.Value);

        double bound = place == RangePlace.Above ? range.Highest : range.Lowest;

        return Rooms
            .Where(room => range.PlaceOf(room.Value) == place)
            .OrderByDescending(room => Math.Abs(room.Value - bound) * room.Weight);
    }
}
