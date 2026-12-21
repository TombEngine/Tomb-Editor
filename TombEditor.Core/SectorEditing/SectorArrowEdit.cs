using System;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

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

            if (MovedCorners(arrow, split, half) != SectorCorners.None)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Raises or lowers one surface of a sector by an arrow. The caller fixes the heights afterwards (<see cref="Sector.FixHeights"/>) and rebuilds the geometry.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The whole face of a split surface whose step half is not detached, and of a surface with no split, moves as the diagonal step always has (<see cref="Room.RaiseSectorStepWise"/>):
    /// the main half stops where its halves touch, and the drag tool turns a step round there. A detached half moves whole until it meets the other half at a diagonal corner.
    /// </para>
    /// <para>
    /// An edge, corner or diagonal arrow moves only the corners of the key's half that the arrow names (<see cref="MovedCorners"/>). The step half detaches first, so its own corners can
    /// move apart from the apex. At a diagonal corner a half moves at most to the other half, so the halves never cross: a floor's step half stays at or below its main half, a
    /// ceiling's at or above. The main half of a diagonal wall whose open half is not detached is the wall, which is not limited, as before.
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
            room.RaiseSectorStepWise(x, z, vertical, half == SurfaceHalf.Step, increment, autoSwitchDiagonals);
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
                    room.ChangeSectorHeight(x, z, vertical, corner, increment);
            }

            return true;
        }

        // The halves of a diagonal wall whose open half has no heights of its own do not limit each other, as the wall's corners never did.
        bool limited = surface.StepHalfDetached || sector.Type != SectorType.Wall;

        if (arrow == ArrowType.EntireFace)
            return MoveWholeHalf(ref surface, half, isFloor, increment);

        // The edit works on a copy, so a step half that ends up not moving is not left detached.
        SectorSurface edited = surface;

        if (half == SurfaceHalf.Step && !edited.StepHalfDetached)
        {
            int apex = edited.GetHeight(split.GetApex());
            edited.SetStepDiagonal(apex, apex);
            limited = true;
        }

        bool changed = false;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if ((moved & corner.ToCorners()) == 0)
                continue;

            int height = edited.GetHeight(corner, half);
            int target = limited && split.IsDiagonalCorner(corner) ? Limit(edited, corner, half, isFloor, height, increment) : height + increment;

            if (target == height)
                continue;

            edited.SetHeight(corner, half, target);
            changed = true;
        }

        if (changed)
            surface = edited;

        return changed;
    }

    // A detached half moves whole by the increment, or less when it would pass the other half at a diagonal corner; it keeps its shape.
    private static bool MoveWholeHalf(ref SectorSurface surface, SurfaceHalf half, bool isFloor, int increment)
    {
        DiagonalSplit split = surface.DiagonalSplit;
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        int shift = increment;

        foreach (SectorEdge corner in (ReadOnlySpan<SectorEdge>)[atLowXEnd, atHighXEnd])
        {
            int height = surface.GetHeight(corner, half);
            int allowed = Limit(surface, corner, half, isFloor, height, increment) - height;

            if (Math.Abs(allowed) < Math.Abs(shift))
                shift = allowed;
        }

        if (shift == 0)
            return false;

        if (half == SurfaceHalf.Main)
        {
            SectorEdge apex = split.GetApex();

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                if (corner != apex)
                    surface.SetHeight(corner, surface.GetHeight(corner) + shift);
            }
        }
        else
        {
            (int stepAtLowXEnd, int stepAtHighXEnd) = surface.GetStepDiagonal();
            SectorEdge apex = split.GetApex();
            surface.SetHeight(apex, surface.GetHeight(apex) + shift);
            surface.SetStepDiagonal(stepAtLowXEnd + shift, stepAtHighXEnd + shift);
        }

        return true;
    }

    // The height that a corner of a half moves to at a diagonal corner: the increment, but not past the other half when it moves toward it. A floor's step half stays at or below
    // its main half and a ceiling's at or above, so on a floor the main half moves toward the step half downward and the step half toward the main half upward, and the other way
    // round on a ceiling. A corner already past the other half does not move further toward it.
    private static int Limit(in SectorSurface surface, SectorEdge corner, SurfaceHalf half, bool isFloor, int height, int increment)
    {
        int target = height + increment;
        bool towardOther = (half == SurfaceHalf.Main) == isFloor ? increment < 0 : increment > 0;

        if (!towardOther)
            return target;

        int other = surface.GetHeight(corner, half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main);
        return increment < 0 ? Math.Max(target, Math.Min(height, other)) : Math.Min(target, Math.Max(height, other));
    }

    // An extra split has no halves: the whole face raises all of it, a corner arrow its corner, and an edge or a diagonal its two corners except the one that the split of a diagonal
    // wall keeps (the apex of the split).
    private static bool ApplyToExtraSplit(Room room, int x, int z, ArrowType arrow, SectorVerticalPart vertical, int increment)
    {
        if (arrow == ArrowType.EntireFace)
        {
            room.RaiseSector(x, z, vertical, increment, false);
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
                room.ChangeSectorHeight(x, z, vertical, corner, increment);
        }

        return true;
    }
}
