using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>A corner of a sector: the sector, in the coordinates of its room, and which of its four corners.</summary>
/// <param name="Sector">The sector.</param>
/// <param name="Corner">The corner.</param>
public readonly record struct SectorCorner(VectorInt2 Sector, SectorEdge Corner);

/// <summary>
/// The ring of a region: the sectors around it that are not in it, and their corners that the region touches. A smooth edit moves those corners with the region, so the surface runs
/// smoothly from the sectors around into the region; the rest of each sector around stays where it is.
/// </summary>
public static class SectorRegionRing
{
    /// <summary>
    /// Lists the corners of the sectors around a region that a sector of the region touches, at a side or at a corner. Each corner is listed once, ordered by the Z of its sector, then
    /// the X, then the corner. The sectors can lie outside the room (a caller looks them up through the portals).
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The corners; none for an empty region.</returns>
    public static IReadOnlyList<SectorCorner> CornersAround(SectorRegion region)
    {
        var corners = new SortedSet<SectorCorner>(Comparer<SectorCorner>.Create(Compare));

        foreach (VectorInt2 sector in region.SectorsWidened())
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    var neighbor = new VectorInt2(sector.X + dx, sector.Y + dz);

                    if (region.Contains(neighbor))
                        continue;

                    // The grid points that the two sectors share; each is a corner of the neighbor.
                    for (int pointZ = sector.Y; pointZ <= sector.Y + 1; pointZ++)
                    {
                        for (int pointX = sector.X; pointX <= sector.X + 1; pointX++)
                        {
                            bool onNeighbor = pointX >= neighbor.X && pointX <= neighbor.X + 1 && pointZ >= neighbor.Y && pointZ <= neighbor.Y + 1;

                            if (onNeighbor)
                                corners.Add(new SectorCorner(neighbor, CornerAt(neighbor, pointX, pointZ)));
                        }
                    }
                }
            }
        }

        return [.. corners];
    }

    private static SectorEdge CornerAt(VectorInt2 sector, int pointX, int pointZ)
    {
        bool highX = pointX > sector.X;
        bool highZ = pointZ > sector.Y;

        if (highZ)
            return highX ? SectorEdge.XpZp : SectorEdge.XnZp;

        return highX ? SectorEdge.XpZn : SectorEdge.XnZn;
    }

    private static int Compare(SectorCorner first, SectorCorner second)
    {
        if (first.Sector.Y != second.Sector.Y)
            return first.Sector.Y.CompareTo(second.Sector.Y);

        if (first.Sector.X != second.Sector.X)
            return first.Sector.X.CompareTo(second.Sector.X);

        return first.Corner.CompareTo(second.Corner);
    }
}
