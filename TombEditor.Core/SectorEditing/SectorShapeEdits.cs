using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.SectorEditing;

/// <summary>
/// The edits of the shape of the sectors of a region: the split diagonal of a floor or a ceiling, the diagonal steps and the diagonal walls, and whether a sector is a floor or a wall. Each
/// sector changes on its own. They change the sectors only; the caller records the undo step, rebuilds the geometry and announces the change.
/// </summary>
public static class SectorShapeEdits
{
    private static readonly RectTransformation s_quarterTurn = new() { QuadrantRotation = -1 };
    private static readonly SectorEdge[] s_cornersAfterTheFirst = [SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    /// <summary>
    /// Turns the split diagonal of the floor or the ceiling of the sectors of a region that have no diagonal step; a quad surface whose ghost block surface is a quad too stays.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether the ceiling turns instead of the floor.</param>
    public static void FlipSplit(Room room, SectorRegion region, bool ceiling)
    {
        foreach (Sector sector in SectorsOf(room, region))
        {
            ref SectorSurface surface = ref ceiling ? ref sector.Ceiling : ref sector.Floor;

            if (surface.DiagonalSplit != DiagonalSplit.None)
                continue;

            bool ghostIsQuad = sector.HasGhostBlock && (ceiling ? sector.GhostBlock.Ceiling : sector.GhostBlock.Floor).IsQuad;

            if (!surface.IsQuad || !ghostIsQuad)
                surface.SplitDirectionToggled = !surface.SplitDirectionToggled;
        }
    }

    /// <summary>
    /// Gives the floor of the sectors of a region a diagonal step at its highest corner, or the ceiling one at its lowest corner, or turns an existing step by a quarter on a floor sector. The
    /// sectors become floors; border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether the ceiling gets the step instead of the floor.</param>
    public static void SetDiagonalSplit(Room room, SectorRegion region, bool ceiling)
    {
        foreach (Sector sector in SectorsOf(room, region))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            ref SectorSurface surface = ref ceiling ? ref sector.Ceiling : ref sector.Floor;

            if (surface.DiagonalSplit != DiagonalSplit.None)
            {
                if (sector.Type == SectorType.Floor)
                    sector.Transform(s_quarterTurn, !ceiling);
            }
            else
            {
                SplitAtExtremeCorner(ref surface, highest: !ceiling);
                surface.JoinStepHalf();
                surface.SplitDirectionToggled = false;
                FixHeightsAs(sector, SectorType.Floor);
            }

            sector.Type = SectorType.Floor;
        }
    }

    /// <summary>
    /// Makes the sectors of a region diagonal walls along the step of their floor, at the highest floor corner when the floor has no step, or turns an existing diagonal wall by a quarter.
    /// Border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetDiagonalWall(Room room, SectorRegion region)
    {
        foreach (Sector sector in SectorsOf(room, region))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            if (sector.Floor.DiagonalSplit != DiagonalSplit.None)
            {
                if (sector.Type == SectorType.Wall)
                {
                    sector.Transform(s_quarterTurn, null);
                }
                else
                {
                    if (sector.Ceiling.DiagonalSplit != sector.Floor.DiagonalSplit)
                        sector.Ceiling.JoinStepHalf();

                    sector.Ceiling.DiagonalSplit = sector.Floor.DiagonalSplit;
                    FixHeightsAs(sector, SectorType.Wall);
                }
            }
            else
            {
                SplitAtExtremeCorner(ref sector.Floor, highest: true);
                sector.Floor.JoinStepHalf();
                sector.Ceiling.JoinStepHalf();
                sector.Ceiling.DiagonalSplit = sector.Floor.DiagonalSplit;
                FixHeightsAs(sector, SectorType.Wall);
            }

            sector.Type = SectorType.Wall;
        }
    }

    /// <summary>Makes the sectors of a region walls without diagonal steps. Border walls stay.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void SetWall(Room room, SectorRegion region)
    {
        foreach (Sector sector in SectorsOf(room, region))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            sector.Type = SectorType.Wall;
            sector.Floor.DiagonalSplit = DiagonalSplit.None;
            sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
            sector.Floor.JoinStepHalf();
            sector.Ceiling.JoinStepHalf();
        }
    }

    /// <summary>Makes the sectors of a region floor sectors and takes the diagonal step off their floor or their ceiling. Border walls stay.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether the ceiling loses its step instead of the floor.</param>
    public static void SetSurface(Room room, SectorRegion region, bool ceiling)
    {
        foreach (Sector sector in SectorsOf(room, region))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            sector.Type = SectorType.Floor;

            ref SectorSurface surface = ref ceiling ? ref sector.Ceiling : ref sector.Floor;
            surface.DiagonalSplit = DiagonalSplit.None;
            surface.JoinStepHalf();
        }
    }

    /// <summary>
    /// Turns the floor or the ceiling of the sectors of a region by a quarter clockwise. Both surfaces of a wall turn together, and a ghost block turns with its sector. Border walls stay.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="floor">Whether the floors turn instead of the ceilings.</param>
    /// <returns><see langword="true"/> when a diagonal wall turned.</returns>
    public static bool Turn(Room room, SectorRegion region, bool floor)
    {
        bool diagonalWallsTurned = false;

        foreach (Sector sector in SectorsOf(room, region))
        {
            if (sector.Type == SectorType.BorderWall)
                continue;

            sector.Transform(s_quarterTurn, sector.IsAnyWall ? null : floor);
            diagonalWallsTurned |= sector.IsAnyWall && sector.Floor.DiagonalSplit != DiagonalSplit.None;
        }

        return diagonalWallsTurned;
    }

    // The halves of a step may cross and those of a diagonal wall may not, so the heights are fixed as those of the sector that it becomes.
    private static void FixHeightsAs(Sector sector, SectorType type)
    {
        sector.Type = type;
        sector.FixHeights();
    }

    private static IEnumerable<Sector> SectorsOf(Room room, SectorRegion region)
    {
        foreach (VectorInt2 position in region.SectorsWidened())
            yield return room.Sectors[position.X, position.Y];
    }

    /// <summary>
    /// Splits a surface that has no diagonal step at its highest or its lowest corner: the two corners beside it take its height and the split is named after it. Among corners of the same
    /// height the first of XnZp, XpZp, XpZn and XnZn wins.
    /// </summary>
    private static void SplitAtExtremeCorner(ref SectorSurface surface, bool highest)
    {
        SectorEdge corner = SectorEdge.XnZp;
        int height = surface.XnZp;

        foreach (SectorEdge candidate in s_cornersAfterTheFirst)
        {
            int candidateHeight = surface.GetHeight(candidate);

            if (highest ? candidateHeight > height : candidateHeight < height)
            {
                corner = candidate;
                height = candidateHeight;
            }
        }

        (SectorEdge first, SectorEdge second, DiagonalSplit split) = corner switch
        {
            SectorEdge.XnZp => (SectorEdge.XpZp, SectorEdge.XnZn, DiagonalSplit.XnZp),
            SectorEdge.XpZp => (SectorEdge.XnZp, SectorEdge.XpZn, DiagonalSplit.XpZp),
            SectorEdge.XpZn => (SectorEdge.XpZp, SectorEdge.XnZn, DiagonalSplit.XpZn),
            _ => (SectorEdge.XnZp, SectorEdge.XpZn, DiagonalSplit.XnZn)
        };

        surface.SetHeight(first, height);
        surface.SetHeight(second, height);
        surface.DiagonalSplit = split;
    }
}
