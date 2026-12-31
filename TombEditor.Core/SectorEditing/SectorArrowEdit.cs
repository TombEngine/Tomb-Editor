using System;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.SectorEditing;

/// <summary>
/// Raises or lowers one surface of one sector by the selection arrow, without smoothing. The key picks the half of a split floor or ceiling and the arrow picks the corners of that
/// half: the raise keys of the floor (Q/A) and the ceiling (W/S) move the main half, the keys for the other diagonal half (Y/H, U/J) the step half, and a selected half moves itself
/// with the first and the other half with the second (<see cref="SectorHalf.RaisesDiagonalStep"/>). A surface with no diagonal split has only the main half. The selection arrows that
/// the 3D view draws on split sectors come from <see cref="MovedCorners"/>, the same rule, so the drawing shows what the edit moves.
/// </summary>
public static class SectorArrowEdit
{
    /// <summary>
    /// Gets the corners that an arrow names: all four for the whole face, the two ends of an edge or a diagonal, and one corner.
    /// </summary>
    /// <param name="arrow">The arrow.</param>
    /// <returns>The corners.</returns>
    public static SectorCorners Corners(ArrowType arrow) => arrow switch
    {
        ArrowType.EntireFace => SectorCorners.All,
        ArrowType.EdgeN => SectorCorners.XnZp | SectorCorners.XpZp,
        ArrowType.EdgeE => SectorCorners.XpZp | SectorCorners.XpZn,
        ArrowType.EdgeS => SectorCorners.XpZn | SectorCorners.XnZn,
        ArrowType.EdgeW => SectorCorners.XnZn | SectorCorners.XnZp,
        ArrowType.CornerNW => SectorCorners.XnZp,
        ArrowType.CornerNE => SectorCorners.XpZp,
        ArrowType.CornerSE => SectorCorners.XpZn,
        ArrowType.CornerSW => SectorCorners.XnZn,
        ArrowType.DiagonalNWSE => SectorCorners.XnZp | SectorCorners.XpZn,
        ArrowType.DiagonalNESW => SectorCorners.XpZp | SectorCorners.XnZn,
        _ => throw new ArgumentOutOfRangeException(nameof(arrow), arrow, "Not an arrow of a selection.")
    };

    /// <summary>
    /// Gets the arrow that an edit of whole sectors reads: smoothing and the shape and height map tools know the edges and the corners of a sector, and a diagonal arrow, which only a
    /// selected half offers, moves the whole sector with them.
    /// </summary>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <returns>The arrow, or <see cref="ArrowType.EntireFace"/> for a diagonal one.</returns>
    public static ArrowType ForWholeSectors(ArrowType arrow)
        => arrow is ArrowType.DiagonalNWSE or ArrowType.DiagonalNESW ? ArrowType.EntireFace : arrow;

    /// <summary>
    /// Gets the corners of a half of the floor (Q/A, Y/H) or the ceiling (W/S, U/J) that an edit by an arrow moves when the heights do not stop it: the corners of the arrow that the
    /// half has. A surface with no diagonal split moves the corners of the arrow by the main half, and nothing by the step half.
    /// </summary>
    /// <param name="arrow">The arrow.</param>
    /// <param name="split">The diagonal split of the surface.</param>
    /// <param name="half">The half that the key moves.</param>
    /// <returns>The corners of the half that move; none when the arrow does not act on the half.</returns>
    public static SectorCorners MovedCorners(ArrowType arrow, DiagonalSplit split, SurfaceHalf half)
    {
        if (split == DiagonalSplit.None)
            return half == SurfaceHalf.Main ? Corners(arrow) : SectorCorners.None;

        return Corners(arrow) & SplitHalves.Corners(split, half);
    }

    /// <summary>
    /// Gets whether the diagonal steps of a region keep their shape when an edge, corner or diagonal arrow of the raise keys moves it: a raise of several whole sectors shapes the ground
    /// around the steps. Only a corner arrow at the corner that a step's split is named after moves that corner. A step selected alone and selected halves move by <see cref="MovedCorners"/>.
    /// </summary>
    /// <param name="region">The sectors, whole or as diagonal halves.</param>
    /// <returns><see langword="true"/> when the region has more than one sector and no halves.</returns>
    public static bool KeepsSteps(SectorRegion region)
        => region.Count > 1 && !region.HasHalves;

    /// <summary>Gets the corners that an arrow of the raise keys moves on a diagonal step of a region that keeps its steps (<see cref="KeepsSteps"/>).</summary>
    /// <param name="arrow">The arrow.</param>
    /// <param name="split">The diagonal split of the step.</param>
    /// <returns>The corners; the main half for the whole face.</returns>
    public static SectorCorners MovedCornersOfKeptStep(ArrowType arrow, DiagonalSplit split)
    {
        SectorCorners main = MovedCorners(arrow, split, SurfaceHalf.Main);
        SectorCorners mainCorner = split.GetMainCorner().ToCorners();

        return arrow == ArrowType.EntireFace || Corners(arrow) == mainCorner ? main : SectorCorners.None;
    }

    /// <summary>
    /// Gets whether a raise of a region by an edge, corner or diagonal arrow names a corner of any sector: a split sector moves only the corners of the arrow that the key's half has,
    /// so an arrow at the corner that only the other half has moves nothing there. The whole face and the extra splits always take part.
    /// </summary>
    /// <param name="room">The room of the region.</param>
    /// <param name="region">The sectors, whole or as diagonal halves.</param>
    /// <param name="arrow">The arrow.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="otherDiagonalHalf">Whether the keys for the other diagonal half are used.</param>
    /// <returns><see langword="true"/> when at least one sector has a corner to move.</returns>
    public static bool NamesAnyCorner(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, bool otherDiagonalHalf)
    {
        if (arrow == ArrowType.EntireFace || vertical is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return true;

        foreach (SectorCell cell in region.Resolve(room).Cells)
        {
            Sector sector = room.Sectors[cell.Position.X, cell.Position.Y];
            SurfaceHalf half = SectorHalf.RaisesDiagonalStep(sector, cell.Part, vertical, otherDiagonalHalf) ? SurfaceHalf.Step : SurfaceHalf.Main;
            DiagonalSplit split = vertical == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
            bool isKept = !otherDiagonalHalf && KeepsSteps(region) && IsStep(sector, vertical);

            if ((isKept ? MovedCornersOfKeptStep(arrow, split) : MovedCorners(arrow, split, half)) != SectorCorners.None)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Raises or lowers one surface of a sector by an arrow. The caller fixes the heights afterwards (<see cref="Sector.FixHeights"/>) and rebuilds the geometry.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The whole face of a split surface whose step half is not detached, and of a surface with no split, moves as the diagonal step always has (<see cref="SectorHeights.RaiseStepWise"/>):
    /// the main half stops where its halves touch, and the drag tool turns a step round there. A detached half moves whole until it meets the other half at a diagonal corner.
    /// </para>
    /// <para>
    /// An edge, corner or diagonal arrow moves only the corners of the key's half that the arrow names (<see cref="MovedCorners"/>). The step half detaches first, so its own corners can
    /// move apart from the apex. The halves of a step may cross: one end of the diagonal may have the step half past the main half, above it on a floor and below it on a ceiling.
    /// Not both, which is the step turned round: the second end moves at most to the other half. The halves of a diagonal wall do not cross, so there each end stops. The main half of
    /// a diagonal wall whose open half is not detached is the wall, which is not limited, as before.
    /// </para>
    /// <para>The extra floor and ceiling splits have no halves: they move by the arrow as before, except the corners that the split of a diagonal wall keeps.</para>
    /// </remarks>
    /// <param name="room">The room of the sector.</param>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <param name="arrow">The arrow.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; a positive change raises the surface.</param>
    /// <param name="half">The half that the key moves.</param>
    /// <param name="autoSwitchDiagonals">Turn a diagonal step round when a raise of its whole face would otherwise not move it (the drag tool).</param>
    /// <returns><see langword="false"/> when the sector takes no part in the edit: nothing of it moves. The caller then leaves the sector alone.</returns>
    public static bool Apply(Room room, int x, int z, ArrowType arrow, SectorVerticalPart vertical, int increment, SurfaceHalf half, bool autoSwitchDiagonals)
    {
        if (vertical is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return ApplyToExtraSplit(room, x, z, arrow, vertical, increment);

        Sector sector = room.Sectors[x, z];
        bool isFloor = vertical == SectorVerticalPart.QA;
        ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
        DiagonalSplit split = surface.DiagonalSplit;

        if (arrow == ArrowType.EntireFace && !surface.StepHalfDetached)
        {
            SectorHeights.RaiseStepWise(room, x, z, vertical, half == SurfaceHalf.Step, increment, autoSwitchDiagonals);
            return true;
        }

        SectorCorners moved = MovedCorners(arrow, split, half);

        if (moved == SectorCorners.None)
            return false;

        if (split == DiagonalSplit.None)
        {
            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                if ((moved & corner.ToCorners()) != 0)
                    SectorHeights.ChangeCorner(room, x, z, vertical, corner, increment);
            }

            return true;
        }

        // The halves of a diagonal wall whose open half has no heights of its own do not limit each other, as the wall's corners never did.
        bool canCross = sector.Type != SectorType.Wall;
        bool limited = surface.StepHalfDetached || canCross;

        if (arrow == ArrowType.EntireFace)
            return MoveWholeHalf(ref surface, half, isFloor, canCross, increment);

        // The edit works on a copy, so a step half that ends up not moving is not left detached.
        SectorSurface edited = surface;

        if (half == SurfaceHalf.Step && !edited.StepHalfDetached)
        {
            int apex = edited.GetHeight(split.GetApex());
            edited.SetStepDiagonal(apex, apex);
            limited = true;
        }

        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        SectorCorners diagonal = atLowXEnd.ToCorners() | atHighXEnd.ToCorners();
        bool movesBothEnds = (moved & diagonal) == diagonal;
        SectorSurface before = edited;
        bool changed = false;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if ((moved & corner.ToCorners()) == 0)
                continue;

            int height = before.GetHeight(corner, half);
            int target = limited && split.IsDiagonalCorner(corner) ? Limit(before, corner, half, isFloor, canCross, movesBothEnds, height, increment) : height + increment;

            if (target == height)
                continue;

            edited.SetHeight(corner, half, target);
            changed = true;
        }

        if (changed)
            surface = edited;

        return changed;
    }

    /// <summary>
    /// Raises or lowers one surface of a sector of a region that keeps its diagonal steps (<see cref="KeepsSteps"/>): a step moves by <see cref="MovedCornersOfKeptStep"/>, every other
    /// sector and the whole face as <see cref="Apply"/> moves them.
    /// </summary>
    /// <param name="room">The room of the sector.</param>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <param name="arrow">The arrow.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; a positive change raises the surface.</param>
    /// <param name="half">The half that the key moves.</param>
    /// <param name="autoSwitchDiagonals">Turn a diagonal step round when the raise would otherwise not move it (the drag tool).</param>
    /// <returns><see langword="false"/> when the sector takes no part in the edit, as from <see cref="Apply"/>.</returns>
    public static bool ApplyKeepingSteps(Room room, int x, int z, ArrowType arrow, SectorVerticalPart vertical, int increment, SurfaceHalf half, bool autoSwitchDiagonals)
    {
        Sector sector = room.Sectors[x, z];

        if (arrow == ArrowType.EntireFace || !IsStep(sector, vertical))
            return Apply(room, x, z, arrow, vertical, increment, half, autoSwitchDiagonals);

        if (arrow is not (ArrowType.CornerNW or ArrowType.CornerNE or ArrowType.CornerSE or ArrowType.CornerSW))
            return false;

        bool isFloor = vertical == SectorVerticalPart.QA;
        SectorSurface surface = isFloor ? sector.Floor : sector.Ceiling;
        SectorCorners named = Corners(arrow);
        SectorEdge corner = Enumerable.Range(0, (int)SectorEdge.Count).Select(static index => (SectorEdge)index).First(edge => edge.ToCorners() == named);
        bool sideIsLevel = surface.GetHeight(corner) == surface.GetHeight((SectorEdge)(((int)corner + 1) % (int)SectorEdge.Count));
        bool movesTowardStepHalf = MovesTowardOther(SurfaceHalf.Main, isFloor, increment);

        if (corner == surface.DiagonalSplit.GetMainCorner())
        {
            if (sideIsLevel && movesTowardStepHalf)
                return false;
        }
        else if (autoSwitchDiagonals && !surface.StepHalfDetached && corner == surface.DiagonalSplit.GetApex() && sideIsLevel && !movesTowardStepHalf)
        {
            // A half turn makes the split name the corner of the arrow.
            sector.Transform(new RectTransformation { QuadrantRotation = 2 }, isFloor);
        }
        else
        {
            return false;
        }

        SectorHeights.ChangeCorner(room, x, z, vertical, corner, increment);

        return true;
    }

    /// <summary>Gets whether a surface of a sector is a diagonal step: it has a diagonal split and the sector is no wall.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="vertical">The surface.</param>
    /// <returns><see langword="true"/> for a diagonal step; <see langword="false"/> for an extra split.</returns>
    public static bool IsStep(Sector sector, SectorVerticalPart vertical)
        => sector.Type != SectorType.Wall && vertical switch
        {
            SectorVerticalPart.QA => sector.Floor.DiagonalSplit != DiagonalSplit.None,
            SectorVerticalPart.WS => sector.Ceiling.DiagonalSplit != DiagonalSplit.None,
            _ => false
        };

    // A detached half moves whole by the increment, or less when it would pass the other half at both ends of the diagonal (at one end of a diagonal wall); it keeps its shape.
    private static bool MoveWholeHalf(ref SectorSurface surface, SurfaceHalf half, bool isFloor, bool canCross, int increment)
    {
        SectorEdge apex = surface.DiagonalSplit.GetApex();
        (int first, int second) = surface.GetStepDepth(isFloor);
        int shift = LimitedShift(half, isFloor, canCross ? Math.Max(first, second) : Math.Min(first, second), increment);

        if (shift == 0)
            return false;

        if (half == SurfaceHalf.Main)
        {
            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                if (corner != apex)
                    surface.SetHeight(corner, surface.GetHeight(corner) + shift);
            }
        }
        else
        {
            (int stepAtLowXEnd, int stepAtHighXEnd) = surface.GetStepDiagonal();
            surface.SetHeight(apex, surface.GetHeight(apex) + shift);
            surface.SetStepDiagonal(stepAtLowXEnd + shift, stepAtHighXEnd + shift);
        }

        return true;
    }

    // The height that a corner of a half moves to at a diagonal corner: the increment, but not past the other half when it moves toward it, unless the halves can cross and are not past
    // each other at the other end of the diagonal. A corner already past the other half does not move further toward it then. Two ends that move together where the halves can cross keep
    // their shape: both stop where the second one meets the other half.
    private static int Limit(in SectorSurface surface, SectorEdge corner, SurfaceHalf half, bool isFloor, bool canCross, bool movesBothEnds, int height, int increment)
    {
        (int atLowXEnd, int atHighXEnd) = surface.GetStepDepth(isFloor);
        bool isLowXEnd = corner == surface.DiagonalSplit.GetDiagonalCorners().AtLowXEnd;
        (int distance, int otherDistance) = isLowXEnd ? (atLowXEnd, atHighXEnd) : (atHighXEnd, atLowXEnd);

        if (canCross && !movesBothEnds && otherDistance >= 0)
            return height + increment;

        return height + LimitedShift(half, isFloor, canCross && movesBothEnds ? Math.Max(distance, otherDistance) : distance, increment);
    }

    // The increment, but no more than a distance when the half moves toward the other one.
    private static int LimitedShift(SurfaceHalf half, bool isFloor, int distance, int increment)
        => MovesTowardOther(half, isFloor, increment) ? Math.Sign(increment) * Math.Min(Math.Abs(increment), Math.Max(distance, 0)) : increment;

    /// <summary>
    /// Gets whether a half of a split surface moves toward the other half. The step half of a floor is below its main half and that of a ceiling above it, so on a floor the main half moves toward
    /// the step half downward and the step half toward the main half upward, and the other way round on a ceiling.
    /// </summary>
    /// <param name="half">The half that moves.</param>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    /// <param name="increment">The change, in world units; negative lowers.</param>
    /// <returns><see langword="true"/> when the other half can stop the move.</returns>
    public static bool MovesTowardOther(SurfaceHalf half, bool isFloor, int increment)
        => (half == SurfaceHalf.Main) == isFloor ? increment < 0 : increment > 0;

    // An extra split has no halves: the whole face raises all of it, a corner arrow its corner, and an edge or a diagonal its two corners except the one that the split of a diagonal
    // wall keeps (the apex of the split).
    private static bool ApplyToExtraSplit(Room room, int x, int z, ArrowType arrow, SectorVerticalPart vertical, int increment)
    {
        if (arrow == ArrowType.EntireFace)
        {
            SectorHeights.Raise(room, x, z, vertical, increment, false);
            return true;
        }

        Sector sector = room.Sectors[x, z];
        DiagonalSplit split = vertical.IsOnFloor() ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
        SectorCorners moved = Corners(arrow);

        if (split != DiagonalSplit.None && arrow is not (ArrowType.CornerNW or ArrowType.CornerNE or ArrowType.CornerSE or ArrowType.CornerSW))
            moved &= ~split.GetApex().ToCorners();

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if ((moved & corner.ToCorners()) != 0)
                SectorHeights.ChangeCorner(room, x, z, vertical, corner, increment);
        }

        return true;
    }
}
