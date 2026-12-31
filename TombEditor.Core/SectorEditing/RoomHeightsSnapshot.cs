using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.SectorEditing;

/// <summary>
/// The heights of all sectors of a room at one moment: both surfaces with their step halves, and the extra splits. A tool that shows its result while the mouse is dragged starts every
/// time from them, so the result depends only on where the mouse is and not on the way it took. Both surfaces count for either one, because putting the heights of a sector in order also
/// moves the opposite surface.
/// </summary>
public sealed class RoomHeightsSnapshot
{
    private readonly List<Entry> _entries;

    /// <summary>Initializes a new instance of the <see cref="RoomHeightsSnapshot"/> class with the present heights of a room.</summary>
    /// <param name="room">The room.</param>
    public RoomHeightsSnapshot(Room room)
        => _entries = [.. room.Sectors.Cast<Sector>().Select(sector => new Entry(sector, sector.Floor, sector.Ceiling, Copy(sector.ExtraFloorSplits), Copy(sector.ExtraCeilingSplits)))];

    /// <summary>
    /// Gives the sectors back their heights. Splits that were added since are gone. It changes the sectors only; the caller rebuilds the geometry.
    /// </summary>
    public void Restore()
    {
        foreach (Entry entry in _entries)
        {
            entry.Sector.Floor = entry.Floor;
            entry.Sector.Ceiling = entry.Ceiling;
            Refill(entry.Sector.ExtraFloorSplits, entry.FloorSplits);
            Refill(entry.Sector.ExtraCeilingSplits, entry.CeilingSplits);
        }
    }

    private static SectorSplit[] Copy(IEnumerable<SectorSplit> splits)
        => [.. splits.Select(split => (SectorSplit)split.Clone())];

    // The kept splits stay untouched, so the snapshot can be restored again.
    private static void Refill(List<SectorSplit> splits, SectorSplit[] kept)
    {
        splits.Clear();
        splits.AddRange(Copy(kept));
    }

    private sealed record Entry(Sector Sector, SectorSurface Floor, SectorSurface Ceiling, SectorSplit[] FloorSplits, SectorSplit[] CeilingSplits);
}
