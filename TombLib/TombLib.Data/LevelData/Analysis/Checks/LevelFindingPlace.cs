#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>One of several places of a <see cref="LevelFinding"/>.</summary>
/// <param name="Sector">The sector (X and Z in sectors from the corner of the room), or <see langword="null"/> for the whole room.</param>
/// <param name="Text">What is there, in a few words, such as the faces or the object.</param>
public sealed record LevelFindingPlace(VectorInt2? Sector, FindingText Text)
{
    /// <summary>Gets the room of the place, or <see langword="null"/> when it is that of the finding (<see cref="LevelFinding.Room"/>).</summary>
    public Room? Room { get; init; }

    /// <summary>Gets the sectors when the place has more than one, of which <see cref="Sector"/> is the first, or <see langword="null"/>.</summary>
    public RectangleInt2? Area { get; init; }

    /// <summary>Gets the object of the place, or <see langword="null"/> when it is none of an object.</summary>
    public ObjectInstance? Object { get; init; }

    /// <summary>Makes one place of each sector, in the order of the sectors.</summary>
    /// <param name="parts">What was found, each with its sector. The parts of one sector are named in the order in which they come.</param>
    /// <returns>The places, or an empty list when there is one sector only, which the finding names itself.</returns>
    internal static IReadOnlyList<LevelFindingPlace> OfSectors(IEnumerable<(VectorInt2 Sector, FindingText Text)> parts)
    {
        LevelFindingPlace[] places = [.. parts
            .GroupBy(static part => part.Sector, static part => part.Text)
            .OrderBy(static sector => sector.Key.X)
            .ThenBy(static sector => sector.Key.Y)
            .Select(static sector => new LevelFindingPlace(sector.Key, FindingText.List(sector)))];

        return places.Length > 1 ? places : [];
    }
}
