#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData.SectorStructs;

// The two halves of a diagonally split surface. A point of the surface is addressed by its corner and its half: the main half has the corner the split
// is named after and the two diagonal corners, the step half has the apex and its own copies of the two diagonal corners.
public partial struct SectorSurface
{
    /// <summary>
    /// Gets whether the step half has heights of its own at the two diagonal corners. When it does not, or the surface has no diagonal split, the step
    /// half is flat at the height of the apex.
    /// </summary>
    public readonly bool StepHalfDetached
        => _stepHalfDetached && DiagonalSplit != DiagonalSplit.None;

    /// <summary>
    /// Gets the height of a corner of one half. The main half reads the stored corners; the step half reads the apex, and its own heights at the diagonal
    /// corners, which are the apex while it is not detached. A corner that a half does not have, and any corner of a surface with no diagonal split, reads
    /// the stored corner.
    /// </summary>
    /// <param name="corner">The corner.</param>
    /// <param name="half">The half.</param>
    /// <returns>The height, in world units.</returns>
    public readonly int GetHeight(SectorEdge corner, SurfaceHalf half)
    {
        if (half == SurfaceHalf.Main || DiagonalSplit == DiagonalSplit.None || !DiagonalSplit.IsDiagonalCorner(corner))
            return GetHeight(corner);

        if (!_stepHalfDetached)
            return GetHeight(DiagonalSplit.GetApex());

        return corner == DiagonalSplit.GetDiagonalCorners().AtLowXEnd ? _stepAtLowXEnd : _stepAtHighXEnd;
    }

    /// <summary>
    /// Sets the height of a corner of one half. A main half corner sets the stored corner, and so does the apex of the step half. Setting a diagonal corner
    /// of the step half detaches the step half first, with both its diagonal corners at the apex, so the other one keeps its place.
    /// </summary>
    /// <param name="corner">The corner.</param>
    /// <param name="half">The half.</param>
    /// <param name="value">The height, in world units.</param>
    /// <exception cref="InvalidOperationException"><paramref name="half"/> is the step half and the surface has no diagonal split.</exception>
    /// <exception cref="ArgumentException"><paramref name="half"/> is the step half and <paramref name="corner"/> is the corner only the main half has.</exception>
    public void SetHeight(SectorEdge corner, SurfaceHalf half, int value)
    {
        if (half == SurfaceHalf.Main)
        {
            SetHeight(corner, value);
            return;
        }

        if (DiagonalSplit == DiagonalSplit.None)
            throw new InvalidOperationException("A surface with no diagonal split has no step half.");

        if (corner == DiagonalSplit.GetMainCorner())
            throw new ArgumentException("The step half has no corner " + corner + " when the split is " + DiagonalSplit + ".", nameof(corner));

        if (corner == DiagonalSplit.GetApex())
        {
            SetHeight(corner, value);
            return;
        }

        if (!_stepHalfDetached)
            DetachStepHalf();

        if (corner == DiagonalSplit.GetDiagonalCorners().AtLowXEnd)
            _stepAtLowXEnd = value;
        else
            _stepAtHighXEnd = value;
    }

    /// <summary>
    /// Gets the heights of the step half at the two diagonal corners: its own heights when it is detached, otherwise the apex at both.
    /// </summary>
    /// <returns>The heights in world units, the corner with the lower X first (<see cref="DiagonalSplitExtensions.GetDiagonalCorners"/>).</returns>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public readonly (int AtLowXEnd, int AtHighXEnd) GetStepDiagonal()
    {
        if (DiagonalSplit == DiagonalSplit.None)
            throw new InvalidOperationException("A surface with no diagonal split has no step half.");

        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = DiagonalSplit.GetDiagonalCorners();
        return (GetHeight(atLowXEnd, SurfaceHalf.Step), GetHeight(atHighXEnd, SurfaceHalf.Step));
    }

    /// <summary>Gets how much higher the step half is than the main half at the two corners on the diagonal.</summary>
    /// <returns>The rises in world units, the corner with the lower X first; negative where the step half is lower.</returns>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public readonly (int AtLowXEnd, int AtHighXEnd) GetStepRise()
    {
        (int stepAtLowXEnd, int stepAtHighXEnd) = GetStepDiagonal();
        (SectorEdge lowXEnd, SectorEdge highXEnd) = DiagonalSplit.GetDiagonalCorners();

        return (stepAtLowXEnd - GetHeight(lowXEnd), stepAtHighXEnd - GetHeight(highXEnd));
    }

    /// <summary>
    /// Gets whether the step half of the diagonal split has heights of its own: it is detached and not flat at the height of its apex. A step half detached at the height of its apex is the flat
    /// step and compiles as one.
    /// </summary>
    public readonly bool StepHalfHasOwnHeights
    {
        get
        {
            if (!StepHalfDetached || DiagonalSplit == DiagonalSplit.None)
                return false;

            int apex = GetHeight(DiagonalSplit.GetApex());
            return GetStepDiagonal() != (apex, apex);
        }
    }

    /// <summary>
    /// Gets how far the step half is on its own side of the main half at the two corners on the diagonal: below it on a floor, above it on a ceiling. That is also how far the halves can move
    /// toward each other there before they meet.
    /// </summary>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    /// <returns>The distances in world units, the corner with the lower X first; negative where the step half is past the main half.</returns>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public readonly (int AtLowXEnd, int AtHighXEnd) GetStepDepth(bool isFloor)
    {
        (int atLowXEnd, int atHighXEnd) = GetStepRise();
        return isFloor ? (-atLowXEnd, -atHighXEnd) : (atLowXEnd, atHighXEnd);
    }

    /// <summary>
    /// Gets whether the two halves of the diagonal step cross: the step half is higher than the main half at one end of the diagonal and lower at the other. Halves that only meet at an end do
    /// not cross, and neither does a surface with no diagonal split.
    /// </summary>
    public readonly bool HalvesCross
    {
        get
        {
            if (DiagonalSplit == DiagonalSplit.None)
                return false;

            (int atLowXEnd, int atHighXEnd) = GetStepRise();
            return Math.Sign(atLowXEnd) * Math.Sign(atHighXEnd) < 0;
        }
    }

    /// <summary>Gets whether the two halves of the diagonal step cross exactly in the middle of the diagonal: one is as far above the other at one end as it is below it at the other.</summary>
    public readonly bool HalvesCrossInTheMiddle
    {
        get
        {
            if (!HalvesCross)
                return false;

            (int atLowXEnd, int atHighXEnd) = GetStepRise();
            return atLowXEnd == -atHighXEnd;
        }
    }

    /// <summary>
    /// Gets whether the diagonal step has a wall that faces the main half: the step half is past the main half at one end of the diagonal and not at the other, so the halves cross or meet at
    /// that other end. Past it at both ends is the step turned round, which has no such wall. A step half that is flat at its apex has none either: rooms from before the halves could cross hold
    /// such steps, and they are drawn and compiled as they always were. <see cref="Sector.FixHeights"/> gives the step half its own heights when an edit makes the halves cross.
    /// </summary>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    /// <returns><see langword="true"/> when there is such a wall; <see langword="false"/> for a surface with no diagonal split.</returns>
    public readonly bool HasReverseWall(bool isFloor)
    {
        return StepHalfDetached && IsPastMainHalfAtOneEnd(isFloor);
    }

    /// <summary>Gets whether the step half is past the main half at one end of the diagonal and not at the other, whether or not it has heights of its own.</summary>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    internal readonly bool IsPastMainHalfAtOneEnd(bool isFloor)
    {
        if (DiagonalSplit == DiagonalSplit.None)
            return false;

        (int atLowXEnd, int atHighXEnd) = GetStepDepth(isFloor);
        return atLowXEnd < 0 != atHighXEnd < 0;
    }

    /// <summary>
    /// Counts the extra splits, from the first on, that cut a wall of the diagonal step though they do not reach past the sectors beside it. The main half limits the splits, not the step half,
    /// so a split can be past the step half at an end of the diagonal (above it on a floor, below it on a ceiling). There it cuts the wall between the halves. Halves that cross have that wall
    /// at one end only; for others the split may not be on the other side of the step half at the other end. It also takes the place of the outer wall under a tilted step half, when that has
    /// one. Splits behind one that cuts no such wall are not drawn there.
    /// </summary>
    /// <param name="splits">The extra splits. When one is past the main half or past the split before it, as old files can hold, all of them count.</param>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    /// <param name="heightBeside">The lowest floor or the highest ceiling beside the sector, from the same zero as the surface.</param>
    /// <returns>The number of splits; zero for a surface with no diagonal split.</returns>
    internal readonly int CountSplitsOfStep(IReadOnlyList<SectorSplit> splits, bool isFloor, long heightBeside)
    {
        if (DiagonalSplit == DiagonalSplit.None)
            return 0;

        int side = isFloor ? 1 : -1;

        // Such a split is drawn in the place of another line, on the outer walls of the main half too, so none is left out.
        if (HasSplitOutOfOrder(splits, side))
            return splits.Count;

        (SectorEdge lowXEnd, SectorEdge highXEnd) = DiagonalSplit.GetDiagonalCorners();
        (int stepAtLowXEnd, int stepAtHighXEnd) = GetStepDiagonal();
        bool hasReverseWall = HasReverseWall(isFloor);
        bool hasOuterWall = side * (GetHeight(DiagonalSplit.GetApex()) - heightBeside) > 0;

        for (int i = 0; i < splits.Count; i++)
        {
            int atLowXEnd = side * (splits[i].GetEdge(lowXEnd) - stepAtLowXEnd);
            int atHighXEnd = side * (splits[i].GetEdge(highXEnd) - stepAtHighXEnd);

            bool isPastStep = atLowXEnd > 0 || atHighXEnd > 0;
            bool cutsWall = hasOuterWall || hasReverseWall || (atLowXEnd >= 0 && atHighXEnd >= 0);

            if (!isPastStep || !cutsWall)
                return i;
        }

        return splits.Count;
    }

    // Whether a split is past the main half, or past the split before it, at a corner of the main half. The height rules allow neither.
    private readonly bool HasSplitOutOfOrder(IReadOnlyList<SectorSplit> splits, int side)
    {
        SectorEdge apex = DiagonalSplit.GetApex();

        for (int i = 0; i < splits.Count; i++)
        {
            for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
            {
                int limit = i == 0 ? GetHeight(edge) : splits[i - 1].GetEdge(edge);

                if (edge != apex && side * (splits[i].GetEdge(edge) - limit) > 0)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the diagonal split whose main half stands at the highest or at the lowest corner. Among corners of the same height the first of XnZp, XpZp, XpZn and XnZn wins.
    /// </summary>
    /// <param name="highest">Whether to take the highest corner instead of the lowest.</param>
    public readonly DiagonalSplit GetSplitAtExtremeCorner(bool highest)
    {
        ReadOnlySpan<DiagonalSplit> splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
        DiagonalSplit result = splits[0];

        foreach (DiagonalSplit split in splits)
        {
            int height = GetHeight(split.GetMainCorner());
            int extreme = GetHeight(result.GetMainCorner());

            if (highest ? height > extreme : height < extreme)
                result = split;
        }

        return result;
    }

    /// <summary>
    /// Detaches the step half and gives it its own heights at the two diagonal corners. The heights are kept by their place on the diagonal, so they can be
    /// set before the diagonal split is, as a file loader does; they count while the surface has a diagonal split.
    /// </summary>
    /// <param name="atLowXEnd">The height at the diagonal corner with the lower X, in world units.</param>
    /// <param name="atHighXEnd">The height at the diagonal corner with the higher X, in world units.</param>
    public void SetStepDiagonal(int atLowXEnd, int atHighXEnd)
    {
        _stepHalfDetached = true;
        _stepAtLowXEnd = atLowXEnd;
        _stepAtHighXEnd = atHighXEnd;
    }

    /// <summary>
    /// Joins the step half to its apex again: it drops its own heights at the diagonal corners and is flat at the apex.
    /// </summary>
    public void JoinStepHalf()
    {
        _stepHalfDetached = false;
        _stepAtLowXEnd = 0;
        _stepAtHighXEnd = 0;
    }

    /// <summary>
    /// Moves the whole surface up or down: the four stored corners and, while it is detached, the step half's own heights at the diagonal corners, so both
    /// halves keep their shape and their place relative to each other. Heights are relative to the room, so an edit that moves a sector into the height
    /// frame of another room uses this.
    /// </summary>
    /// <param name="delta">The distance to add to every height, in world units.</param>
    public void Offset(int delta)
    {
        XnZp += delta;
        XpZp += delta;
        XpZn += delta;
        XnZn += delta;

        if (_stepHalfDetached)
        {
            _stepAtLowXEnd += delta;
            _stepAtHighXEnd += delta;
        }
    }

    /// <summary>
    /// Gets the surface with an offset added at each corner, as a ghost block moves the collision away from the drawn surface. The surface stays cut the
    /// same way: it keeps its diagonal split and the direction of the split that it has without the offsets. The offset of a diagonal corner moves both
    /// halves there, so a step half that is flat at its apex tilts, and is detached in the result, when the offsets of its three corners differ.
    /// <para>Offsets with a diagonal split cut the result along that split instead, and each of their halves moves the part of the surface under it: the half on its side when the surface is
    /// split along the same line, otherwise the four stored corners.</para>
    /// </summary>
    /// <param name="offsets">The offsets, of the four corners or of the two halves of a split.</param>
    /// <returns>The moved surface.</returns>
    public readonly SectorSurface WithOffsets(SectorSurface offsets)
    {
        if (offsets.DiagonalSplit != DiagonalSplit.None)
            return WithOffsetsOfHalves(offsets);

        SectorSurface moved = this;
        moved.XnZp += offsets.XnZp;
        moved.XpZp += offsets.XpZp;
        moved.XpZn += offsets.XpZn;
        moved.XnZn += offsets.XnZn;

        if (DiagonalSplit == DiagonalSplit.None)
        {
            moved.SplitDirectionIsXEqualsZ = SplitDirectionIsXEqualsZ;
            return moved;
        }

        (SectorEdge lowXEnd, SectorEdge highXEnd) = DiagonalSplit.GetDiagonalCorners();
        int atApex = offsets.GetHeight(DiagonalSplit.GetApex());

        if (_stepHalfDetached || offsets.GetHeight(lowXEnd) != atApex || offsets.GetHeight(highXEnd) != atApex)
        {
            (int atLowXEnd, int atHighXEnd) = GetStepDiagonal();
            moved.SetStepDiagonal(atLowXEnd + offsets.GetHeight(lowXEnd), atHighXEnd + offsets.GetHeight(highXEnd));
        }

        return moved;
    }

    private readonly SectorSurface WithOffsetsOfHalves(SectorSurface offsets)
    {
        DiagonalSplit split = offsets.DiagonalSplit;
        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();
        SurfaceHalf underMain = GetHalfBeside(split.GetMainCorner());
        SurfaceHalf underStep = GetHalfBeside(split.GetApex());
        var moved = new SectorSurface { DiagonalSplit = split };

        moved.SetHeight(split.GetMainCorner(), GetHeight(split.GetMainCorner()) + offsets.GetHeight(split.GetMainCorner()));
        moved.SetHeight(lowXEnd, GetHeight(lowXEnd, underMain) + offsets.GetHeight(lowXEnd));
        moved.SetHeight(highXEnd, GetHeight(highXEnd, underMain) + offsets.GetHeight(highXEnd));
        moved.SetHeight(split.GetApex(), GetHeight(split.GetApex()) + offsets.GetHeight(split.GetApex()));
        moved.SetStepDiagonal(GetHeight(lowXEnd, underStep) + offsets.GetHeight(lowXEnd, SurfaceHalf.Step), GetHeight(highXEnd, underStep) + offsets.GetHeight(highXEnd, SurfaceHalf.Step));

        return moved;
    }

    /// <summary>
    /// Gets the half on the side of a corner, for a line that cuts this corner off: the step half when the corner is the apex of the diagonal split, otherwise the main half, whose heights are the
    /// stored corners.
    /// </summary>
    /// <param name="corner">The corner.</param>
    public readonly SurfaceHalf GetHalfBeside(SectorEdge corner)
        => DiagonalSplit != DiagonalSplit.None && corner == DiagonalSplit.GetApex() ? SurfaceHalf.Step : SurfaceHalf.Main;

    /// <summary>
    /// Gets the half that a cardinal edge of the sector belongs to: the step half has the two edges at the apex, the main half the other two. Every edge of
    /// a surface with no diagonal split belongs to the main half.
    /// </summary>
    /// <param name="side">The edge: one of the four axis directions.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not an axis direction.</exception>
    public readonly SurfaceHalf HalfOf(Direction side)
    {
        (SectorEdge first, SectorEdge second) = GetEdgeCorners(side);

        if (DiagonalSplit == DiagonalSplit.None)
            return SurfaceHalf.Main;

        SectorEdge apex = DiagonalSplit.GetApex();
        return first == apex || second == apex ? SurfaceHalf.Step : SurfaceHalf.Main;
    }

    /// <summary>
    /// Gets the half that a floor or ceiling face of the sector shows for the current split. With no diagonal split, both faces belong to the main half.
    /// </summary>
    /// <param name="face">One of <see cref="SectorFace.Floor"/>, <see cref="SectorFace.Floor_Triangle2"/>, <see cref="SectorFace.Ceiling"/> and
    /// <see cref="SectorFace.Ceiling_Triangle2"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> is not a floor or ceiling face.</exception>
    public readonly SurfaceHalf HalfOf(SectorFace face)
    {
        if (DiagonalSplit != DiagonalSplit.None)
            return DiagonalSplit.GetHalfOf(face);

        if (face is not (SectorFace.Floor or SectorFace.Floor_Triangle2 or SectorFace.Ceiling or SectorFace.Ceiling_Triangle2))
            throw new ArgumentOutOfRangeException(nameof(face), face, "Not a floor or ceiling face.");

        return SurfaceHalf.Main;
    }

    /// <summary>
    /// Gets the floor or ceiling face of the sector that shows a half for the current split. With no diagonal split, the main half has the first of the two faces, which is all that an even surface draws.
    /// </summary>
    /// <param name="half">The half.</param>
    /// <param name="isFloor">Whether the surface is a floor; otherwise it is a ceiling.</param>
    /// <exception cref="InvalidOperationException"><paramref name="half"/> is the step half and the surface has no diagonal split.</exception>
    public readonly SectorFace FaceOf(SurfaceHalf half, bool isFloor)
    {
        if (half == SurfaceHalf.Step && DiagonalSplit == DiagonalSplit.None)
            throw new InvalidOperationException("A surface with no diagonal split has no step half.");

        (SectorFace first, SectorFace second) = isFloor ? (SectorFace.Floor, SectorFace.Floor_Triangle2) : (SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);

        return HalfOf(first) == half ? first : second;
    }

    /// <summary>
    /// Gets the height at a corner of the sector as seen from one of its cardinal edges: the height of that corner in the half the edge belongs to.
    /// </summary>
    /// <param name="side">The edge: one of the four axis directions.</param>
    /// <param name="corner">One of the two corners of that edge.</param>
    /// <returns>The height, in world units.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not an axis direction.</exception>
    /// <exception cref="ArgumentException"><paramref name="corner"/> is not a corner of the edge.</exception>
    public readonly int GetEdgeHeight(Direction side, SectorEdge corner)
    {
        (SectorEdge first, SectorEdge second) = GetEdgeCorners(side);

        if (corner != first && corner != second)
            throw new ArgumentException("The corner " + corner + " is not on the edge " + side + ".", nameof(corner));

        return GetHeight(corner, HalfOf(side));
    }

    /// <summary>
    /// Gets the three corners of one half and their heights, in the order <see cref="SectorEdge.XnZp"/>, <see cref="SectorEdge.XpZp"/>,
    /// <see cref="SectorEdge.XpZn"/>, <see cref="SectorEdge.XnZn"/> without the corner the half does not have.
    /// </summary>
    /// <param name="half">The half.</param>
    /// <returns>The corners and their heights, in world units.</returns>
    /// <exception cref="InvalidOperationException">The surface has no diagonal split.</exception>
    public readonly (SectorEdge Corner, int Height)[] GetTriangle(SurfaceHalf half)
    {
        if (DiagonalSplit == DiagonalSplit.None)
            throw new InvalidOperationException("A surface with no diagonal split has no halves.");

        SectorEdge missing = DiagonalSplit.GetOwnCorner(half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main);
        var triangle = new (SectorEdge Corner, int Height)[3];
        int index = 0;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if (corner != missing)
                triangle[index++] = (corner, GetHeight(corner, half));
        }

        return triangle;
    }

    /// <summary>
    /// Copies the apex into both diagonal corners of the step half and detaches it, so its shape stays the same.
    /// </summary>
    internal void DetachStepHalf()
    {
        int apex = GetHeight(DiagonalSplit.GetApex());
        SetStepDiagonal(apex, apex);
    }

    private static (SectorEdge First, SectorEdge Second) GetEdgeCorners(Direction side) => side switch
    {
        Direction.PositiveZ => (SectorEdge.XnZp, SectorEdge.XpZp),
        Direction.PositiveX => (SectorEdge.XpZp, SectorEdge.XpZn),
        Direction.NegativeZ => (SectorEdge.XpZn, SectorEdge.XnZn),
        Direction.NegativeX => (SectorEdge.XnZn, SectorEdge.XnZp),
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Not an axis direction.")
    };
}
