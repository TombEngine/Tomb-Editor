using System;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.SectorEditing;

/// <summary>
/// Divides the walls of a region into a grid of splits between the floor and the ceiling around them, in three or five parts, as the grid walls commands and a new room do. They change the
/// sectors only; the caller records the undo step and rebuilds the geometry.
/// </summary>
public static class WallGrid
{
    /// <summary>
    /// Divides each wall of a region between the highest floor and the lowest ceiling at each of its corners: the extra floor split, the floor, the ceiling and the extra ceiling split
    /// take the heights between them, in whole steps. A wall with no floor or ceiling around it stays.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="stepHeight">The step height that the heights are whole multiples of, in world units.</param>
    public static void Grid(Room room, SectorRegion region, bool fiveDivisions, int stepHeight)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];
                if (sector.IsAnyWall)
                {
                    // Figure out corner heights
                    int?[] floorHeights = new int?[(int)SectorEdge.Count];
                    int?[] ceilingHeights = new int?[(int)SectorEdge.Count];
                    for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                    {
                        int testX = x + edge.DirectionX(), testZ = z + edge.DirectionZ();
                        floorHeights[(int)edge] = room.GetHeightsAtPoint(testX, testZ, SectorVerticalPart.QA).Cast<int?>().Max();
                        ceilingHeights[(int)edge] = room.GetHeightsAtPoint(testX, testZ, SectorVerticalPart.WS).Cast<int?>().Min();

                        floorHeights[(int)edge] /= stepHeight;
                        ceilingHeights[(int)edge] /= stepHeight;
                    }

                    if (!floorHeights.Any(floorHeight => floorHeight.HasValue) || !ceilingHeights.Any(floorHeight => floorHeight.HasValue))
                        continue; // We can only do it if there is information available

                    sector.ExtraFloorSplits.Clear();
                    sector.ExtraCeilingSplits.Clear();

                    for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                    {
                        // Skip opposite diagonal step corner
                        switch (sector.Floor.DiagonalSplit)
                        {
                            case DiagonalSplit.XnZn:
                                if (edge == SectorEdge.XpZp)
                                    continue;
                                break;
                            case DiagonalSplit.XnZp:
                                if (edge == SectorEdge.XpZn)
                                    continue;
                                break;
                            case DiagonalSplit.XpZn:
                                if (edge == SectorEdge.XnZp)
                                    continue;
                                break;
                            case DiagonalSplit.XpZp:
                                if (edge == SectorEdge.XnZn)
                                    continue;
                                break;
                        }

                        // Use the closest available vertical area information and divide it equally (a wall with none at every corner was skipped)
                        int floor = floorHeights[(int)edge] ?? floorHeights[((int)edge + 1) % 4] ?? floorHeights[((int)edge + 3) % 4] ?? floorHeights[((int)edge + 2) % 4].GetValueOrDefault();
                        int ceiling = ceilingHeights[(int)edge] ?? ceilingHeights[((int)edge + 1) % 4] ?? ceilingHeights[((int)edge + 3) % 4] ?? ceilingHeights[((int)edge + 2) % 4].GetValueOrDefault();

                        // TODO: Add support for more splits

                        int edHeight = (int)Math.Round(fiveDivisions ? (floor * 4.0f + ceiling * 1.0f) / 5.0f : floor),
                            qaHeight = (int)Math.Round(fiveDivisions ? (floor * 3.0f + ceiling * 2.0f) / 5.0f : (floor * 2.0f + ceiling * 1.0f) / 3.0f),
                            wsHeight = (int)Math.Round(fiveDivisions ? (floor * 2.0f + ceiling * 3.0f) / 5.0f : (floor * 1.0f + ceiling * 2.0f) / 3.0f),
                            rfHeight = (int)Math.Round(fiveDivisions ? (floor * 1.0f + ceiling * 4.0f) / 5.0f : ceiling);

                        edHeight *= stepHeight;
                        qaHeight *= stepHeight;
                        wsHeight *= stepHeight;
                        rfHeight *= stepHeight;

                        sector.SetHeight(SectorVerticalPart.Floor2, edge, edHeight);
                        sector.Floor.SetHeight(edge, qaHeight);
                        sector.Ceiling.SetHeight(edge, wsHeight);
                        sector.SetHeight(SectorVerticalPart.Ceiling2, edge, rfHeight);
                    }
                }
            }
    }

    /// <summary>
    /// Divides the walls of a region in squares: one grid between the lowest floor and the highest ceiling around all of them, so the splits of every wall are level with each other.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="stepHeight">The step height that the heights are whole multiples of, in world units.</param>
    public static void GridSquares(Room room, SectorRegion region, bool fiveDivisions, int stepHeight)
    {
        RectangleInt2 area = region.Bounds;

        int minFloor = int.MaxValue;
        int maxCeiling = int.MinValue;

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];
                if (sector.IsAnyWall)
                {
                    // Figure out corner heights
                    int?[] floorHeights = new int?[(int)SectorEdge.Count];
                    int?[] ceilingHeights = new int?[(int)SectorEdge.Count];
                    for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                    {
                        int testX = x + edge.DirectionX(), testZ = z + edge.DirectionZ();
                        floorHeights[(int)edge] = room.GetHeightsAtPoint(testX, testZ, SectorVerticalPart.QA).Cast<int?>().Max();
                        ceilingHeights[(int)edge] = room.GetHeightsAtPoint(testX, testZ, SectorVerticalPart.WS).Cast<int?>().Min();

                        floorHeights[(int)edge] /= stepHeight;
                        ceilingHeights[(int)edge] /= stepHeight;
                    }

                    if (!floorHeights.Any(floorHeight => floorHeight.HasValue) || !ceilingHeights.Any(floorHeight => floorHeight.HasValue))
                        continue; // We can only do it if there is information available

                    for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                    {
                        // Skip opposite diagonal step corner
                        switch (sector.Floor.DiagonalSplit)
                        {
                            case DiagonalSplit.XnZn:
                                if (edge == SectorEdge.XpZp)
                                    continue;
                                break;
                            case DiagonalSplit.XnZp:
                                if (edge == SectorEdge.XpZn)
                                    continue;
                                break;
                            case DiagonalSplit.XpZn:
                                if (edge == SectorEdge.XnZp)
                                    continue;
                                break;
                            case DiagonalSplit.XpZp:
                                if (edge == SectorEdge.XnZn)
                                    continue;
                                break;
                        }

                        // Use the closest available vertical area information and divide it equally (a wall with none at every corner was skipped)
                        int floor = floorHeights[(int)edge] ?? floorHeights[((int)edge + 1) % 4] ?? floorHeights[((int)edge + 3) % 4] ?? floorHeights[((int)edge + 2) % 4].GetValueOrDefault();
                        int ceiling = ceilingHeights[(int)edge] ?? ceilingHeights[((int)edge + 1) % 4] ?? ceilingHeights[((int)edge + 3) % 4] ?? ceilingHeights[((int)edge + 2) % 4].GetValueOrDefault();

                        if (floor <= minFloor) minFloor = floor;
                        if (ceiling >= maxCeiling) maxCeiling = ceiling;
                    }
                }
            }

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];
                if (sector.IsAnyWall)
                {
                    for (SectorEdge edge = 0; edge < SectorEdge.Count; ++edge)
                    {
                        // Skip opposite diagonal step corner
                        switch (sector.Floor.DiagonalSplit)
                        {
                            case DiagonalSplit.XnZn:
                                if (edge == SectorEdge.XpZp)
                                    continue;
                                break;
                            case DiagonalSplit.XnZp:
                                if (edge == SectorEdge.XpZn)
                                    continue;
                                break;
                            case DiagonalSplit.XpZn:
                                if (edge == SectorEdge.XnZp)
                                    continue;
                                break;
                            case DiagonalSplit.XpZp:
                                if (edge == SectorEdge.XnZn)
                                    continue;
                                break;
                        }

                        // TODO: Add support for more splits

                        int edHeight = (int)Math.Round(fiveDivisions ? (minFloor * 4.0f + maxCeiling * 1.0f) / 5.0f : minFloor),
                            qaHeight = (int)Math.Round(fiveDivisions ? (minFloor * 3.0f + maxCeiling * 2.0f) / 5.0f : (minFloor * 2.0f + maxCeiling * 1.0f) / 3.0f),
                            wsHeight = (int)Math.Round(fiveDivisions ? (minFloor * 2.0f + maxCeiling * 3.0f) / 5.0f : (minFloor * 1.0f + maxCeiling * 2.0f) / 3.0f),
                            rfHeight = (int)Math.Round(fiveDivisions ? (minFloor * 1.0f + maxCeiling * 4.0f) / 5.0f : maxCeiling);

                        edHeight *= stepHeight;
                        qaHeight *= stepHeight;
                        wsHeight *= stepHeight;
                        rfHeight *= stepHeight;

                        sector.SetHeight(SectorVerticalPart.Floor2, edge, edHeight);
                        sector.Floor.SetHeight(edge, qaHeight);
                        sector.Ceiling.SetHeight(edge, wsHeight);
                        sector.SetHeight(SectorVerticalPart.Ceiling2, edge, rfHeight);
                    }
                }
            }
    }
}
