using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// The lowest floor and the highest ceiling of the sectors of a region that are not walls, as the status bar shows them for the selection. A region of another shape than a rectangle
/// counts only its own sectors, not the rest of its bounds.
/// </summary>
public static class SectorRegionHeights
{
    /// <summary>
    /// Gets the lowest corner of the floors of the sectors of a region that are not walls.
    /// </summary>
    /// <param name="room">The room of the region.</param>
    /// <param name="region">The sectors.</param>
    /// <returns>The height in world units, relative to the room; 0 when every sector of the region is a wall.</returns>
    public static int LowestFloor(Room room, SectorRegion region)
    {
        if (region.TryGetRectangle(out RectangleInt2 rectangle))
            return room.GetLowestCorner(rectangle);

        int lowest = int.MaxValue;

        foreach (Sector sector in SectorsThatAreNotWalls(room, region))
            lowest = Math.Min(lowest, sector.Floor.Min);

        return lowest == int.MaxValue ? 0 : lowest;
    }

    /// <summary>
    /// Gets the highest corner of the ceilings of the sectors of a region that are not walls.
    /// </summary>
    /// <param name="room">The room of the region.</param>
    /// <param name="region">The sectors.</param>
    /// <returns>The height in world units, relative to the room; <see cref="Room.DefaultHeight"/> when every sector of the region is a wall.</returns>
    public static int HighestCeiling(Room room, SectorRegion region)
    {
        if (region.TryGetRectangle(out RectangleInt2 rectangle))
            return room.GetHighestCorner(rectangle);

        int highest = int.MinValue;

        foreach (Sector sector in SectorsThatAreNotWalls(room, region))
            highest = Math.Max(highest, sector.Ceiling.Max);

        return highest == int.MinValue ? Room.DefaultHeight : highest;
    }

    private static IEnumerable<Sector> SectorsThatAreNotWalls(Room room, SectorRegion region)
    {
        foreach (VectorInt2 position in region.Intersect(room.LocalArea).SectorsWidened())
        {
            Sector sector = room.Sectors[position.X, position.Y];

            if (!sector.IsAnyWall)
                yield return sector;
        }
    }
}
