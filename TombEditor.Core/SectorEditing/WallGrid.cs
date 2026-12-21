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

        // The walls are divided one by one in this order: a divided wall changes the heights that the walls after it read.
        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];

                if (!sector.IsAnyWall || !TryGetCornerSteps(room, x, z, stepHeight, out int?[] floorSteps, out int?[] ceilingSteps))
                    continue;

                sector.ExtraFloorSplits.Clear();
                sector.ExtraCeilingSplits.Clear();

                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                {
                    if (IsStepApex(sector, edge))
                        continue;

                    Divide(sector, edge, ClosestStep(floorSteps, edge), ClosestStep(ceilingSteps, edge), fiveDivisions, stepHeight);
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
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];

                if (!sector.IsAnyWall || !TryGetCornerSteps(room, x, z, stepHeight, out int?[] floorSteps, out int?[] ceilingSteps))
                    continue;

                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                {
                    if (IsStepApex(sector, edge))
                        continue;

                    minFloor = Math.Min(minFloor, ClosestStep(floorSteps, edge));
                    maxCeiling = Math.Max(maxCeiling, ClosestStep(ceilingSteps, edge));
                }
            }
        }

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.Sectors[x, z];

                if (!sector.IsAnyWall)
                    continue;

                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                {
                    if (IsStepApex(sector, edge))
                        continue;

                    Divide(sector, edge, minFloor, maxCeiling, fiveDivisions, stepHeight);
                }
            }
        }
    }

    /// <summary>
    /// Gets, at each corner of a sector, the highest floor and the lowest ceiling that meet there, in whole steps. Fails when no corner has a floor or none has a ceiling.
    /// </summary>
    private static bool TryGetCornerSteps(Room room, int x, int z, int stepHeight, out int?[] floorSteps, out int?[] ceilingSteps)
    {
        floorSteps = new int?[(int)SectorEdge.Count];
        ceilingSteps = new int?[(int)SectorEdge.Count];

        for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
        {
            int cornerX = x + edge.DirectionX();
            int cornerZ = z + edge.DirectionZ();

            floorSteps[(int)edge] = room.GetHeightsAtPoint(cornerX, cornerZ, SectorVerticalPart.QA).Cast<int?>().Max() / stepHeight;
            ceilingSteps[(int)edge] = room.GetHeightsAtPoint(cornerX, cornerZ, SectorVerticalPart.WS).Cast<int?>().Min() / stepHeight;
        }

        return floorSteps.Any(step => step.HasValue) && ceilingSteps.Any(step => step.HasValue);
    }

    /// <summary>Gets the step of a corner, or of the nearest corner that has one: the next, then the previous, then the opposite.</summary>
    private static int ClosestStep(int?[] steps, SectorEdge edge)
    {
        int index = (int)edge;

        return steps[index] ?? steps[(index + 1) % 4] ?? steps[(index + 3) % 4] ?? steps[(index + 2) % 4].GetValueOrDefault();
    }

    /// <summary>Gets whether a corner is the apex of the diagonal step of the floor of a sector, which a wall grid leaves as it is.</summary>
    private static bool IsStepApex(Sector sector, SectorEdge edge)
        => sector.Floor.DiagonalSplit != DiagonalSplit.None && edge == sector.Floor.DiagonalSplit.GetApex();

    /// <summary>
    /// Sets the extra floor split, the floor, the ceiling and the extra ceiling split of a corner of a wall at even parts between a floor and a ceiling step: the extra splits at the floor
    /// and the ceiling and the surfaces at the thirds, or all four at the fifths.
    /// </summary>
    private static void Divide(Sector sector, SectorEdge edge, int floor, int ceiling, bool fiveDivisions, int stepHeight)
    {
        int edHeight = (int)Math.Round(fiveDivisions ? (floor * 4.0f + ceiling * 1.0f) / 5.0f : floor);
        int qaHeight = (int)Math.Round(fiveDivisions ? (floor * 3.0f + ceiling * 2.0f) / 5.0f : (floor * 2.0f + ceiling * 1.0f) / 3.0f);
        int wsHeight = (int)Math.Round(fiveDivisions ? (floor * 2.0f + ceiling * 3.0f) / 5.0f : (floor * 1.0f + ceiling * 2.0f) / 3.0f);
        int rfHeight = (int)Math.Round(fiveDivisions ? (floor * 1.0f + ceiling * 4.0f) / 5.0f : ceiling);

        sector.SetHeight(SectorVerticalPart.Floor2, edge, edHeight * stepHeight);
        sector.Floor.SetHeight(edge, qaHeight * stepHeight);
        sector.Ceiling.SetHeight(edge, wsHeight * stepHeight);
        sector.SetHeight(SectorVerticalPart.Ceiling2, edge, rfHeight * stepHeight);
    }
}
