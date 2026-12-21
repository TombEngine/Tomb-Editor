using System;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.SectorEditing;

/// <summary>
/// Raises or lowers one surface of one sector by the selection arrow, without smoothing: the whole face, the two corners of an edge or one corner. The selection arrows that the 3D view
/// draws on split sectors come from <see cref="MovedCorners"/>, the same rule, so the drawing shows what the edit moves.
/// </summary>
public static class SectorArrowEdit
{
    /// <summary>
    /// Gets the corners of the floor (Q/A) or the ceiling (W/S) of a sector that an edit by an arrow moves when the heights do not stop it. Heights stop an edit of a diagonal step in
    /// two cases: the whole face does not move the sloped half past the level of the flat half, and a corner arrow does not move its corner outward (a floor down, a ceiling up) while
    /// that corner is level with the other end of its side.
    /// </summary>
    /// <param name="arrow">The arrow; <see cref="ArrowType.EntireFace"/> is the step-wise raise of the whole face, without the key for the other diagonal half.</param>
    /// <param name="split">The diagonal split of the surface.</param>
    /// <param name="isWall">Whether the sector is a wall (with a diagonal split, a diagonal wall).</param>
    /// <returns>The corners that move; none when the arrow does not act on the sector.</returns>
    public static SectorCorners MovedCorners(ArrowType arrow, DiagonalSplit split, bool isWall)
    {
        if (arrow == ArrowType.EntireFace)
            return split == DiagonalSplit.None ? SectorCorners.All : SplitHalves.ReadCorners(split, SplitHalf.Sloped);

        return Moved(Corners(arrow), split, isStep: !isWall && split != DiagonalSplit.None);
    }

    /// <summary>
    /// Raises or lowers one surface of a sector by an arrow. The caller fixes the heights afterwards (<see cref="Sector.FixHeights"/>) and rebuilds the geometry.
    /// </summary>
    /// <param name="room">The room of the sector.</param>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <param name="arrow">The arrow.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; a positive change raises the surface.</param>
    /// <param name="oppositeDiagonalCorner">With the whole face of a diagonal step: raise the other half (the key for the other diagonal half).</param>
    /// <param name="autoSwitchDiagonals">Turn a diagonal step round when the edit would otherwise not move it (the drag tool).</param>
    /// <returns><see langword="false"/> when the sector takes no part in the edit: a diagonal step that the arrow does not move. The caller then leaves the sector alone.</returns>
    public static bool Apply(Room room, int x, int z, ArrowType arrow, SectorVerticalPart vertical, int increment, bool oppositeDiagonalCorner, bool autoSwitchDiagonals)
    {
        if (arrow == ArrowType.EntireFace)
        {
            if (vertical is SectorVerticalPart.QA or SectorVerticalPart.WS)
                room.RaiseSectorStepWise(x, z, vertical, oppositeDiagonalCorner, increment, autoSwitchDiagonals);
            else
                room.RaiseSector(x, z, vertical, increment, false);

            return true;
        }

        Sector sector = room.Sectors[x, z];
        DiagonalSplit split = vertical.IsOnFloor() ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
        bool isStep = sector.Type != SectorType.Wall && split != DiagonalSplit.None && vertical <= SectorVerticalPart.WS;
        ArrowCorners corners = Corners(arrow);

        if (isStep && arrow > ArrowType.EdgeW)
        {
            bool sideIsLevel = sector.GetHeight(vertical, corners.First) == sector.GetHeight(vertical, corners.Second);
            bool movesOutward = vertical.IsOnFloor() ? increment < 0 : increment > 0;

            if (split == corners.KeepsSecond)
            {
                if (sideIsLevel && movesOutward)
                    return false;
            }
            else if (autoSwitchDiagonals && split == corners.KeepsFirst && sideIsLevel && !movesOutward)
            {
                // A half turn makes the split name the arrow's corner.
                sector.Transform(new RectTransformation { QuadrantRotation = 2 }, vertical.IsOnFloor());
                split = corners.KeepsSecond;
            }
            else
            {
                return false;
            }
        }

        SectorCorners moved = Moved(corners, split, isStep);

        if (isStep && moved == SectorCorners.None)
            return false;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if ((moved & corner.ToCorners()) != 0)
                room.ChangeSectorHeight(x, z, vertical, corner, increment);
        }

        return true;
    }

    // The corners an arrow moves before the heights are looked at. A diagonal step takes no edge arrow, and only the corner arrow at the corner its split names; elsewhere an edge
    // arrow moves both ends of its side except an end that the split of a diagonal wall keeps, and a corner arrow moves its corner.
    private static SectorCorners Moved(ArrowCorners corners, DiagonalSplit split, bool isStep)
    {
        if (!corners.IsEdge)
            return !isStep || split == corners.KeepsSecond ? corners.First.ToCorners() : SectorCorners.None;

        if (isStep)
            return SectorCorners.None;

        SectorCorners moved = SectorCorners.None;

        if (split != corners.KeepsFirst)
            moved |= corners.First.ToCorners();

        if (split != corners.KeepsSecond)
            moved |= corners.Second.ToCorners();

        return moved;
    }

    // An edge arrow names the two corners of its side and, for each, the split of a diagonal wall that keeps that corner. A corner arrow names its corner first, the other end of the
    // side it shares with the edge arrow of the same group second, and as the second split the one that names its corner: the diagonal step it moves.
    private static ArrowCorners Corners(ArrowType arrow) => arrow switch
    {
        ArrowType.EdgeN => new(true, SectorEdge.XnZp, SectorEdge.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn),
        ArrowType.CornerNW => new(false, SectorEdge.XnZp, SectorEdge.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZp),
        ArrowType.EdgeE => new(true, SectorEdge.XpZp, SectorEdge.XpZn, DiagonalSplit.XnZn, DiagonalSplit.XnZp),
        ArrowType.CornerNE => new(false, SectorEdge.XpZp, SectorEdge.XpZn, DiagonalSplit.XnZn, DiagonalSplit.XpZp),
        ArrowType.EdgeS => new(true, SectorEdge.XpZn, SectorEdge.XnZn, DiagonalSplit.XnZp, DiagonalSplit.XpZp),
        ArrowType.CornerSE => new(false, SectorEdge.XpZn, SectorEdge.XnZn, DiagonalSplit.XnZp, DiagonalSplit.XpZn),
        ArrowType.EdgeW => new(true, SectorEdge.XnZn, SectorEdge.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn),
        ArrowType.CornerSW => new(false, SectorEdge.XnZn, SectorEdge.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XnZn),
        _ => throw new ArgumentOutOfRangeException(nameof(arrow), arrow, "The whole face has no corners of its own.")
    };

    private readonly record struct ArrowCorners(bool IsEdge, SectorEdge First, SectorEdge Second, DiagonalSplit KeepsFirst, DiagonalSplit KeepsSecond);
}
