using System.Collections.Generic;
using System.Linq;
using TombLib;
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
    private readonly int _numZSectors;

    /// <summary>Initializes a new instance of the <see cref="RoomHeightsSnapshot"/> class with the present heights of a room.</summary>
    /// <param name="room">The room.</param>
    public RoomHeightsSnapshot(Room room)
    {
        _entries = [.. room.Sectors.Cast<Sector>().Select(sector => new Entry(sector, sector.Floor, sector.Ceiling, Copy(sector.ExtraFloorSplits), Copy(sector.ExtraCeilingSplits)))];
        _numZSectors = room.NumZSectors;
    }

    /// <summary>Compares the sectors with the heights that the snapshot holds. The room must have the size that it had.</summary>
    /// <returns>The sectors that changed, with what a player sees of the change: the heights of a full wall are lines between the parts of its faces, as those of the extra splits are.</returns>
    public IEnumerable<SectorHeightChange> FindChanges()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            Sector sector = entry.Sector;
            bool floor = !sector.Floor.Equals(entry.Floor);
            bool ceiling = !sector.Ceiling.Equals(entry.Ceiling);
            bool splits = !HaveSameHeights(sector.ExtraFloorSplits, entry.FloorSplits) || !HaveSameHeights(sector.ExtraCeilingSplits, entry.CeilingSplits);

            if (floor || ceiling || splits)
            {
                bool isOpen = !sector.IsFullWall;

                yield return new SectorHeightChange(new VectorInt2(i / _numZSectors, i % _numZSectors), floor && isOpen, ceiling && isOpen, splits || !isOpen);
            }
        }
    }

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

    private static bool HaveSameHeights(IEnumerable<SectorSplit> splits, IEnumerable<SectorSplit> others)
        => splits.Select(HeightsOf).SequenceEqual(others.Select(HeightsOf));

    private static (int, int, int, int) HeightsOf(SectorSplit split)
        => (split.XnZp, split.XpZp, split.XpZn, split.XnZn);

    // The kept splits stay untouched, so the snapshot can be restored again.
    private static void Refill(List<SectorSplit> splits, SectorSplit[] kept)
    {
        splits.Clear();
        splits.AddRange(Copy(kept));
    }

    private sealed record Entry(Sector Sector, SectorSurface Floor, SectorSurface Ceiling, SectorSplit[] FloorSplits, SectorSplit[] CeilingSplits);
}

/// <summary>What changed in the heights of a sector.</summary>
/// <param name="Position">The sector.</param>
/// <param name="Floor">Whether the floor of the sector moved. A full wall has none.</param>
/// <param name="Ceiling">Whether the ceiling of the sector moved. A full wall has none.</param>
/// <param name="WallParts">Whether the lines between the parts of a wall moved: the heights of a full wall, or the extra splits.</param>
public readonly record struct SectorHeightChange(VectorInt2 Position, bool Floor, bool Ceiling, bool WallParts);
