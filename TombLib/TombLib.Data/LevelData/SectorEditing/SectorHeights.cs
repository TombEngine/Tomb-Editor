#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.SectorEditing;

/// <summary>Moves the floors, the ceilings and the extra splits of the sectors of a room.</summary>
public static class SectorHeights
{
    /// <summary>
    /// Moves one corner of a surface or of an extra split of a sector. An extra split that is the next one and does not exist yet is made at the floor or the ceiling beside the sector, unless
    /// it would lie where no wall is drawn; then nothing changes.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="vertical">The surface or the split.</param>
    /// <param name="edge">The corner.</param>
    /// <param name="increment">The distance in world units.</param>
    public static void ChangeCorner(Room room, int x, int z, SectorVerticalPart vertical, SectorEdge edge, int increment)
    {
        if (increment == 0)
            return;

        Sector sector = room.Sectors[x, z];

        // Check if split doesn't exist and is a valid next split
        if (vertical.IsExtraSplit() && !sector.SplitExists(vertical) && sector.IsValidNextSplit(vertical))
        {
            // Create the new split if applicable

            if (vertical.IsExtraFloorSplit())
            {
                if (sector.ExtraFloorSplits.Count == 0)
                {
                    if (ExtraSplits.IsFloorSplitInVoid(room, SectorVerticalPart.QA, x, z, out int lowestNeightborFloor))
                        return;

                    sector.ExtraFloorSplits.Add(new SectorSplit(lowestNeightborFloor));
                }
                else
                {
                    SectorVerticalPart lastVerical = SectorVerticalPartExtensions.GetExtraFloorSplit(sector.ExtraFloorSplits.Count - 1);

                    if (ExtraSplits.IsFloorSplitInVoid(room, lastVerical, x, z, out int lowestNeightborFloor))
                        return;

                    sector.ExtraFloorSplits.Add(new SectorSplit(lowestNeightborFloor));
                }
            }
            else if (vertical.IsExtraCeilingSplit())
            {
                if (sector.ExtraCeilingSplits.Count == 0)
                {
                    if (ExtraSplits.IsCeilingSplitInVoid(room, SectorVerticalPart.WS, x, z, out int highestNeighborCeiling))
                        return;

                    sector.ExtraCeilingSplits.Add(new SectorSplit(highestNeighborCeiling));
                }
                else
                {
                    SectorVerticalPart lastVerical = SectorVerticalPartExtensions.GetExtraCeilingSplit(sector.ExtraCeilingSplits.Count - 1);

                    if (ExtraSplits.IsCeilingSplitInVoid(room, lastVerical, x, z, out int highestNeighborCeiling))
                        return;

                    sector.ExtraCeilingSplits.Add(new SectorSplit(highestNeighborCeiling));
                }
            }
        }

        sector.SetHeight(vertical, edge, sector.GetHeight(vertical, edge) + increment);
    }

    /// <summary>Moves all corners of a surface or of an extra split of a sector, or one half of a surface with a diagonal step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="vertical">The surface or the split.</param>
    /// <param name="increment">The distance in world units.</param>
    /// <param name="diagonalStep">Whether the corner of the step half moves, instead of the three others. Nothing moves then on a surface with no diagonal step.</param>
    public static void Raise(Room room, int x, int z, SectorVerticalPart vertical, int increment, bool diagonalStep = false)
    {
        Sector sector = room.Sectors[x, z];
        DiagonalSplit split = vertical.IsOnFloor() ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;

        if (diagonalStep)
        {
            switch (split)
            {
                case DiagonalSplit.XpZn:
                    ChangeCorner(room, x, z, vertical, SectorEdge.XnZp, increment);
                    break;
                case DiagonalSplit.XnZn:
                    ChangeCorner(room, x, z, vertical, SectorEdge.XpZp, increment);
                    break;
                case DiagonalSplit.XnZp:
                    ChangeCorner(room, x, z, vertical, SectorEdge.XpZn, increment);
                    break;
                case DiagonalSplit.XpZp:
                    ChangeCorner(room, x, z, vertical, SectorEdge.XnZn, increment);
                    break;
            }
        }
        else
        {
            for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
            {
                if ((edge == SectorEdge.XnZp && split == DiagonalSplit.XpZn) ||
                    (edge == SectorEdge.XnZn && split == DiagonalSplit.XpZp) ||
                    (edge == SectorEdge.XpZn && split == DiagonalSplit.XnZp) ||
                    (edge == SectorEdge.XpZp && split == DiagonalSplit.XnZn))
                    continue;

                ChangeCorner(room, x, z, vertical, edge, increment);
            }
        }
    }

    /// <summary>Moves a surface or an extra split of a sector as <see cref="Raise"/> does, but keeps the halves of a diagonal step from passing each other.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="vertical">The surface or the split.</param>
    /// <param name="diagonalStep">Whether the step half moves, instead of the other one.</param>
    /// <param name="increment">The distance in world units.</param>
    /// <param name="autoSwitch">Whether a half that has met the other one goes on, with the step turned round, instead of stopping there.</param>
    public static void RaiseStepWise(Room room, int x, int z, SectorVerticalPart vertical, bool diagonalStep, int increment, bool autoSwitch = false)
    {
        Sector sector = room.Sectors[x, z];
        DiagonalSplit split = vertical.IsOnFloor() ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;

        if (split != DiagonalSplit.None)
        {
            bool stepIsLimited = increment != 0 && increment > 0 == (vertical.IsOnCeiling() ^ diagonalStep);

            if (stepIsLimited && !sector.IsAnyWall && vertical is SectorVerticalPart.QA or SectorVerticalPart.WS)
            {
                RaiseTowardOtherHalf(room, sector, x, z, vertical, diagonalStep, increment, autoSwitch);
                return;
            }

            if ((split == DiagonalSplit.XpZn && sector.GetHeight(vertical, SectorEdge.XnZp) == sector.GetHeight(vertical, SectorEdge.XpZp) && stepIsLimited) ||
                (split == DiagonalSplit.XnZn && sector.GetHeight(vertical, SectorEdge.XpZp) == sector.GetHeight(vertical, SectorEdge.XpZn) && stepIsLimited) ||
                (split == DiagonalSplit.XnZp && sector.GetHeight(vertical, SectorEdge.XpZn) == sector.GetHeight(vertical, SectorEdge.XnZn) && stepIsLimited) ||
                (split == DiagonalSplit.XpZp && sector.GetHeight(vertical, SectorEdge.XnZn) == sector.GetHeight(vertical, SectorEdge.XnZp) && stepIsLimited))
            {
                if (!autoSwitch)
                    return;

                Raise(room, x, z, vertical, increment, !diagonalStep);
            }
        }

        Raise(room, x, z, vertical, increment, diagonalStep);
    }

    // Moves one half of a diagonal step toward the other half, until they have met at both ends of the diagonal: past that the step would be turned round. The drag tool turns it there.
    private static void RaiseTowardOtherHalf(Room room, Sector sector, int x, int z, SectorVerticalPart vertical, bool diagonalStep, int increment, bool autoSwitch)
    {
        bool isFloor = vertical.IsOnFloor();
        (int atLowXEnd, int atHighXEnd) = (isFloor ? sector.Floor : sector.Ceiling).GetStepDepth(isFloor);
        int distance = Math.Max(atLowXEnd, atHighXEnd);

        if (distance > 0)
        {
            Raise(room, x, z, vertical, Math.Sign(increment) * Math.Min(Math.Abs(increment), distance), diagonalStep);
        }
        else if (autoSwitch)
        {
            sector.Transform(new RectTransformation { QuadrantRotation = 2 }, isFloor);
            Raise(room, x, z, vertical, increment, !diagonalStep);
        }
    }

    /// <summary>
    /// Moves the corners that meet at a point of the sector grid of a room, those of the sectors in an area. Surfaces with a diagonal step stay as they are.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The point on X: the low side of the sector with this index.</param>
    /// <param name="z">The point on Z: the low side of the sector with this index.</param>
    /// <param name="vertical">The surface or the split to move.</param>
    /// <param name="increment">The distance in world units.</param>
    /// <param name="area">The sectors that may change.</param>
    public static void ChangeGridPoint(Room room, int x, int z, SectorVerticalPart vertical, int increment, RectangleInt2 area)
    {
        if (x <= 0 || z <= 0 || x >= room.NumXSectors || z >= room.NumZSectors)
            return;

        if (area.Contains(new VectorInt2(x, z)))
        {
            if (vertical.IsOnFloor() && room.Sectors[x, z].Floor.DiagonalSplit == DiagonalSplit.None || vertical.IsOnCeiling() && room.Sectors[x, z].Ceiling.DiagonalSplit == DiagonalSplit.None)
            {
                ChangeCorner(room, x, z, vertical, SectorEdge.XnZn, increment);
                room.Sectors[x, z].FixHeights(vertical);
            }
        }
        if (area.Contains(new VectorInt2(x - 1, z)))
        {
            var adjacentLeftSector = room.GetSectorTry(x - 1, z);
            if (adjacentLeftSector != null && (vertical.IsOnFloor() && adjacentLeftSector.Floor.DiagonalSplit == DiagonalSplit.None || vertical.IsOnCeiling() && adjacentLeftSector.Ceiling.DiagonalSplit == DiagonalSplit.None))
            {
                ChangeCorner(room, x - 1, z, vertical, SectorEdge.XpZn, increment);
                adjacentLeftSector.FixHeights(vertical);
            }
        }
        if (area.Contains(new VectorInt2(x, z - 1)))
        {
            var adjacentBottomSector = room.GetSectorTry(x, z - 1);
            if (adjacentBottomSector != null && (vertical.IsOnFloor() && adjacentBottomSector.Floor.DiagonalSplit == DiagonalSplit.None || vertical.IsOnCeiling() && adjacentBottomSector.Ceiling.DiagonalSplit == DiagonalSplit.None))
            {
                ChangeCorner(room, x, z - 1, vertical, SectorEdge.XnZp, increment);
                adjacentBottomSector.FixHeights(vertical);
            }
        }
        if (area.Contains(new VectorInt2(x - 1, z - 1)))
        {
            var adjacentBottomLeftSector = room.GetSectorTry(x - 1, z - 1);
            if (adjacentBottomLeftSector != null && (vertical.IsOnFloor() && adjacentBottomLeftSector.Floor.DiagonalSplit == DiagonalSplit.None || vertical.IsOnCeiling() && adjacentBottomLeftSector.Ceiling.DiagonalSplit == DiagonalSplit.None))
            {
                ChangeCorner(room, x - 1, z - 1, vertical, SectorEdge.XpZp, increment);
                adjacentBottomLeftSector.FixHeights(vertical);
            }
        }
    }
}
