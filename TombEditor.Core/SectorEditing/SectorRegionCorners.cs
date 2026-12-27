using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>
/// Moves the corners where the sectors of a region meet. The shape tools lay one shape over the bounds of a region and move each corner of the grid through this, so the sectors
/// of the region take the shape and the sectors outside it keep their corners.
/// </summary>
public static class SectorRegionCorners
{
    /// <summary>
    /// Moves one corner of the grid of a room for the sectors of a region that meet at it, as <see cref="SectorHeights.ChangeGridPoint"/> does for the sectors of a rectangle: a
    /// sector with a diagonal split on that surface keeps its corner.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The X of the corner: the corner at the lowest X and Z of the sector with the same X and Z.</param>
    /// <param name="z">The Z of the corner.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units.</param>
    /// <param name="region">The sectors that may move.</param>
    public static void ModifyHeight(Room room, int x, int z, SectorVerticalPart vertical, int increment, SectorRegion region)
    {
        if (region.TryGetRectangle(out RectangleInt2 rectangle))
        {
            SectorHeights.ChangeGridPoint(room, x, z, vertical, increment, rectangle);
            return;
        }

        // Each sector around the corner is passed as a rectangle of its own, so the sectors outside the region keep their corners.
        for (int sectorX = x - 1; sectorX <= x; sectorX++)
        {
            for (int sectorZ = z - 1; sectorZ <= z; sectorZ++)
            {
                if (region.Contains(sectorX, sectorZ))
                    SectorHeights.ChangeGridPoint(room, x, z, vertical, increment, new RectangleInt2(sectorX, sectorZ, sectorX, sectorZ));
            }
        }
    }
}
