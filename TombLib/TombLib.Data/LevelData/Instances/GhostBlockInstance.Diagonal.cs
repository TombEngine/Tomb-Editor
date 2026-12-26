#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>
/// The diagonal that a ghost block can have of its own: a step in the floor or the ceiling, or a wall in one half of the sector, that only the collision has. The offsets of a surface with a diagonal
/// are those of its two halves (<see cref="SectorSurface"/>): each half moves the drawn surface under it, so the ghost block still follows the drawn floor. A surface has one diagonal in every engine,
/// so the one of the ghost block replaces the drawn one where the two run along different lines. A drawn wall wins over it.
/// </summary>
public partial class GhostBlockInstance
{
    private const float DefaultMargin = -16.0f;

    // How far the two handles at an end of the diagonal are moved along the edges of the sector: the size of a handle, so they do not overlap.
    private const float DiagonalGap = 256.0f;

    private static readonly RectTransformation s_quarterTurn = new() { QuadrantRotation = -1 };

    private bool _hasWallHalf;
    private SurfaceHalf _selectedHalf;

    /// <summary>
    /// Gets whether the main half of the diagonal is a wall. The floor and the ceiling have the same diagonal then, because no engine holds a wall that is another half at the floor than at the
    /// ceiling.
    /// </summary>
    public bool HasWallHalf => _hasWallHalf && Floor.DiagonalSplit != DiagonalSplit.None && Floor.DiagonalSplit == Ceiling.DiagonalSplit;

    /// <summary>Gets the half that <see cref="SelectedCorner"/> belongs to (<see cref="SelectHandle"/>).</summary>
    public SurfaceHalf SelectedHalf => HasActingDiagonal(SelectedFloor) ? _selectedHalf : GetUndividedHalf(SelectedFloor);

    /// <summary>Gets whether the floor or the ceiling has a diagonal of the ghost block, also where it has no effect in the sector.</summary>
    public bool HasDiagonal => Floor.DiagonalSplit != DiagonalSplit.None || Ceiling.DiagonalSplit != DiagonalSplit.None;

    /// <summary>Gets whether the collision of the sector has the wall of the ghost block; a drawn wall stands in its place.</summary>
    public bool ActsAsWallHalf => HasWallHalf && (Room is null || !Sector.IsAnyWall);

    /// <summary>Gets whether the collision of the floor or the ceiling is cut along the diagonal of the ghost block. In a sector with a drawn wall it is not.</summary>
    /// <param name="floor">Whether to look at the floor instead of the ceiling.</param>
    public bool HasActingDiagonal(bool floor)
        => GetOffsets(floor).DiagonalSplit != DiagonalSplit.None && (Room is null || !Sector.IsAnyWall);

    /// <summary>
    /// Gets whether the diagonal of the ghost block takes the place of a drawn one that runs along the other line: the fold or the step drawn there is not in the collision, because an engine
    /// cuts a surface only once.
    /// </summary>
    /// <param name="floor">Whether to look at the floor instead of the ceiling.</param>
    public bool ReplacesDrawnDiagonal(bool floor)
    {
        if (Room is null || !HasActingDiagonal(floor))
            return false;

        SectorSurface drawn = floor ? Sector.Floor : Sector.Ceiling;
        return !drawn.IsQuad && drawn.SplitDirectionIsXEqualsZWithDiagonalSplit != GetOffsets(floor).SplitDirectionIsXEqualsZWithDiagonalSplit;
    }

    /// <summary>
    /// Sets the offsets and the diagonals of the ghost block. The offsets of a surface with a diagonal are those of its main half and of its step half.
    /// </summary>
    /// <param name="floor">The offsets of the floor.</param>
    /// <param name="ceiling">The offsets of the ceiling.</param>
    /// <param name="wallHalf">Whether the main half of the diagonal is a wall.</param>
    /// <exception cref="ArgumentException">There is to be a wall and the floor and the ceiling do not have the same diagonal.</exception>
    public void SetShape(SectorSurface floor, SectorSurface ceiling, bool wallHalf)
    {
        if (wallHalf && (floor.DiagonalSplit == DiagonalSplit.None || floor.DiagonalSplit != ceiling.DiagonalSplit))
            throw new ArgumentException("The wall half of a ghost block needs the same diagonal in the floor and the ceiling.", nameof(wallHalf));

        Floor = floor;
        Ceiling = ceiling;
        _hasWallHalf = wallHalf;
    }

    /// <summary>Gets whether the ghost block has these offsets and diagonals.</summary>
    /// <param name="floor">The offsets of the floor.</param>
    /// <param name="ceiling">The offsets of the ceiling.</param>
    /// <param name="wallHalf">Whether the main half of the diagonal is a wall.</param>
    public bool HasShape(SectorSurface floor, SectorSurface ceiling, bool wallHalf)
        => Floor.Equals(floor) && Ceiling.Equals(ceiling) && HasWallHalf == wallHalf;

    /// <summary>Selects a handle (<see cref="GetHandles"/>).</summary>
    /// <param name="floor">Whether the handle is one of the floor instead of the ceiling.</param>
    /// <param name="corner">The corner of the handle.</param>
    /// <param name="half">The half of the handle.</param>
    public void SelectHandle(bool floor, SectorEdge corner, SurfaceHalf half)
    {
        SelectedFloor = floor;
        SelectedCorner = corner;
        _selectedHalf = half;
    }

    /// <summary>
    /// Gives the floor or the ceiling a diagonal step, or turns the one it has by a quarter. A new step has its main half at the corner with the highest offset of the floor (the lowest of the
    /// ceiling), the first of XnZp, XpZp, XpZn and XnZn when there are several, with that offset; the step half is even at the offset of the opposite corner. Halves that would be level get a step
    /// of one click. A wall half becomes a step along the same diagonal, and the other surface keeps that diagonal with the offsets of its two halves.
    /// </summary>
    /// <param name="floor">Whether the floor gets the step instead of the ceiling.</param>
    public void SetDiagonalStep(bool floor)
    {
        DiagonalSplit wall = HasWallHalf ? Floor.DiagonalSplit : DiagonalSplit.None;

        if (wall != DiagonalSplit.None)
        {
            _hasWallHalf = false;
            SetOffsets(floor, WithoutSplit(GetOffsets(floor)));
        }

        SectorSurface offsets = GetOffsets(floor);

        if (offsets.DiagonalSplit != DiagonalSplit.None)
        {
            SetOffsets(floor, Turn(offsets, s_quarterTurn));
            return;
        }

        offsets.DiagonalSplit = wall != DiagonalSplit.None ? wall : offsets.GetSplitAtExtremeCorner(highest: floor);

        int main = offsets.GetHeight(offsets.DiagonalSplit.GetMainCorner());
        int step = offsets.GetHeight(offsets.DiagonalSplit.GetApex());

        if (main == step)
            main += floor ? Level.FullClickHeight : -Level.FullClickHeight;

        foreach (SectorEdge corner in GetCorners(offsets.DiagonalSplit, SurfaceHalf.Main))
            offsets.SetHeight(corner, main);

        SetOffsets(floor, offsets);
    }

    /// <summary>
    /// Makes one half of the sector a wall, or turns the wall that is there by a quarter. A new wall takes the half of the step in the floor, or in the ceiling when only that has one; without a step
    /// it stands at the corner with the highest offset of the floor, as a new step does. The open half keeps its offsets.
    /// </summary>
    public void SetDiagonalWall()
    {
        if (HasWallHalf)
        {
            TurnDiagonal();
            return;
        }

        DiagonalSplit split = Floor.DiagonalSplit != DiagonalSplit.None ? Floor.DiagonalSplit
            : Ceiling.DiagonalSplit != DiagonalSplit.None ? Ceiling.DiagonalSplit
            : Floor.GetSplitAtExtremeCorner(highest: true);

        Floor = WithSplit(Floor, split);
        Ceiling = WithSplit(Ceiling, split);
        _hasWallHalf = true;

        // Cut along a diagonal that the surface does not have yet, both halves keep the offsets of the four corners.
        static SectorSurface WithSplit(SectorSurface offsets, DiagonalSplit split)
        {
            if (offsets.DiagonalSplit == split)
                return offsets;

            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
            var result = new SectorSurface { XnZp = offsets.XnZp, XpZp = offsets.XpZp, XpZn = offsets.XpZn, XnZn = offsets.XnZn, DiagonalSplit = split };
            result.SetStepDiagonal(offsets.GetHeight(atLowXEnd), offsets.GetHeight(atHighXEnd));
            return result;
        }
    }

    /// <summary>Turns the diagonals of the ghost block by a quarter, with the offsets of their halves. A surface without one stays.</summary>
    public void TurnDiagonal()
    {
        if (Floor.DiagonalSplit != DiagonalSplit.None)
            Floor = Turn(Floor, s_quarterTurn);

        if (Ceiling.DiagonalSplit != DiagonalSplit.None)
            Ceiling = Turn(Ceiling, s_quarterTurn);
    }

    /// <summary>Takes the diagonals and the wall half off the ghost block. The offsets of the main half and of the opposite corner stay as those of the four corners.</summary>
    public void RemoveDiagonal()
    {
        _hasWallHalf = false;
        Floor = WithoutSplit(Floor);
        Ceiling = WithoutSplit(Ceiling);
    }

    /// <summary>
    /// Takes the diagonal of the floor or the ceiling off the ghost block, with a wall half, which stands in both. The other surface keeps its step; what a wall half leaves there without a step is no
    /// diagonal any more.
    /// </summary>
    /// <param name="floor">Whether to take the diagonal off the floor instead of the ceiling.</param>
    public void RemoveDiagonal(bool floor)
    {
        SectorSurface other = GetOffsets(!floor);

        if (HasWallHalf && other.GetStepRise() == (0, 0))
            SetOffsets(!floor, WithoutSplit(other));

        _hasWallHalf = false;
        SetOffsets(floor, WithoutSplit(GetOffsets(floor)));
    }

    /// <inheritdoc />
    public override void Transform(RectTransformation transformation, VectorInt2 oldRoomSize)
    {
        base.Transform(transformation, oldRoomSize);
        TransformOffsets(transformation, onlyFloor: null);
    }

    /// <summary>
    /// Turns the offsets with their sector. A wall half turns only with the whole sector, because it belongs to the floor and to the ceiling.
    /// </summary>
    /// <param name="transformation">The mirroring and the quarter turns.</param>
    /// <param name="onlyFloor">Whether only the floor turns (<see langword="true"/>) or only the ceiling (<see langword="false"/>), or both (<see langword="null"/>).</param>
    internal void TransformOffsets(RectTransformation transformation, bool? onlyFloor)
    {
        if (HasWallHalf && onlyFloor is not null)
            return;

        if (onlyFloor != false)
            Transform(ref Floor);

        if (onlyFloor != true)
            Transform(ref Ceiling);

        void Transform(ref SectorSurface offsets)
        {
            if (offsets.DiagonalSplit != DiagonalSplit.None)
                offsets = Turn(offsets, transformation);
            else
                transformation.TransformValueDiagonalQuad(ref offsets.XpZp, ref offsets.XnZp, ref offsets.XnZn, ref offsets.XpZn);
        }
    }

    /// <summary>
    /// Gets the handles of the floor or the ceiling: one for each corner that has an offset with an effect. A surface with a diagonal of the ghost block has three for each half; a half that is a wall
    /// has none.
    /// </summary>
    /// <param name="floor">Whether to get the handles of the floor instead of those of the ceiling.</param>
    /// <returns>The corner and the half of each handle; the half is the main half on a surface without a diagonal of the ghost block.</returns>
    public IEnumerable<(SectorEdge Corner, SurfaceHalf Half)> GetHandles(bool floor)
    {
        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            if (IsHandle(floor, corner, SurfaceHalf.Main))
                yield return (corner, SurfaceHalf.Main);

            if (IsHandle(floor, corner, SurfaceHalf.Step))
                yield return (corner, SurfaceHalf.Step);
        }
    }

    /// <summary>
    /// Gets the point of a handle in the world. The two handles at an end of the diagonal of the ghost block stand apart, each in its own half.
    /// </summary>
    /// <param name="floor">Whether the handle is one of the floor instead of the ceiling.</param>
    /// <param name="corner">The corner of the handle.</param>
    /// <param name="half">The half of the handle.</param>
    /// <param name="original">Whether to leave the offset out, which gives the point at the drawn surface.</param>
    /// <param name="margin">How far the point is away from the corner of the sector; a negative value moves it into the sector.</param>
    /// <param name="apart">Whether two handles at one corner stand apart; otherwise the point is the one of the corner.</param>
    public Vector3 GetHandlePosition(bool floor, SectorEdge corner, SurfaceHalf half, bool original = false, float margin = DefaultMargin, bool apart = true)
    {
        SectorSurface drawn = floor ? Sector.Floor : Sector.Ceiling;
        SectorSurface offsets = GetOffsets(floor);

        int height = HasActingDiagonal(floor)
            ? drawn.GetHeight(corner, drawn.GetHalfBeside(offsets.DiagonalSplit.GetOwnCorner(half)))
            : drawn.GetHeight(corner, Sector.IsDiagonalWall ? SurfaceHalf.Step : SurfaceHalf.Main);

        if (!original)
            height += offsets.GetHeight(corner, half);

        float reach = Level.HalfSectorSizeUnit + margin;
        var shift = new Vector3(corner is SectorEdge.XpZp or SectorEdge.XpZn ? reach : -reach, height + (floor ? -margin : margin),
            corner is SectorEdge.XnZp or SectorEdge.XpZp ? reach : -reach);

        // Away from the diagonal, toward the corner that only this half has.
        if (apart && HasActingDiagonal(floor) && offsets.DiagonalSplit.IsDiagonalCorner(corner))
        {
            SectorEdge own = offsets.DiagonalSplit.GetOwnCorner(half);
            shift.X += own is SectorEdge.XpZp or SectorEdge.XpZn ? DiagonalGap : -DiagonalGap;
            shift.Z += own is SectorEdge.XnZp or SectorEdge.XpZp ? DiagonalGap : -DiagonalGap;

            // The gap must not move the handle out of the sector.
            shift.X = Math.Clamp(shift.X, -reach, reach);
            shift.Z = Math.Clamp(shift.Z, -reach, reach);
        }

        var middle = new Vector3((SectorPosition.X * Level.SectorSizeUnit) + Level.HalfSectorSizeUnit, 0.0f, (SectorPosition.Y * Level.SectorSizeUnit) + Level.HalfSectorSizeUnit);
        return Room.WorldPos + middle + shift;
    }

    /// <summary>
    /// Moves the offsets of one half of the floor or the ceiling. While the step half is even it moves as one piece; one corner of it moved alone gives it offsets of its own.
    /// </summary>
    /// <param name="delta">How far to move them, in world units.</param>
    /// <param name="floor">Whether to move the floor instead of the ceiling.</param>
    /// <param name="half">The half. A surface without a diagonal of the ghost block is all main half; beside a wall half only the open half moves, whichever is asked for.</param>
    /// <returns><see langword="true"/> when an offset changed.</returns>
    public bool MoveHalf(int delta, bool floor, SurfaceHalf half)
    {
        SectorSurface before = GetOffsets(floor);

        if (ActsAsWallHalf)
            half = SurfaceHalf.Step;

        if (!HasActingDiagonal(floor))
        {
            if (half == SurfaceHalf.Main)
                Move(delta, floor);
        }
        else if (SelectedFloor == floor && SelectedHalf == half && SelectedCorner is { } corner)
        {
            MoveHandle(floor, corner, half, delta);
        }
        else
        {
            MoveWholeHalf(floor, half, delta);
        }

        return !before.Equals(GetOffsets(floor));
    }

    // The direction of a fold that a turn can change with the split means nothing for offsets.
    private static SectorSurface Turn(SectorSurface offsets, RectTransformation transformation)
    {
        offsets.Transform(transformation);
        offsets.SplitDirectionToggled = false;

        return offsets;
    }

    private bool IsHandle(bool floor, SectorEdge corner, SurfaceHalf half)
    {
        if (!HasActingDiagonal(floor))
            return half == GetUndividedHalf(floor) && !IsHiddenCorner(corner);

        return corner != GetOffsets(floor).DiagonalSplit.GetOwnCorner(half == SurfaceHalf.Main ? SurfaceHalf.Step : SurfaceHalf.Main)
            && !(half == SurfaceHalf.Main && ActsAsWallHalf);
    }

    // The half with the offsets that move a surface that the ghost block does not cut. Beside a drawn wall it is the one on the open side.
    private SurfaceHalf GetUndividedHalf(bool floor)
        => Room is not null && Sector.IsDiagonalWall ? GetOffsets(floor).GetHalfBeside(Sector.Floor.DiagonalSplit.GetApex()) : SurfaceHalf.Main;

    private void MoveHandle(bool floor, SectorEdge corner, SurfaceHalf half, int delta)
    {
        if (!IsHandle(floor, corner, half))
            return;

        SectorSurface offsets = GetOffsets(floor);
        int height = offsets.GetHeight(corner, half) + delta;

        if (half == SurfaceHalf.Step && !offsets.StepHalfDetached)
        {
            int apex = offsets.GetHeight(offsets.DiagonalSplit.GetApex());
            offsets.SetStepDiagonal(apex, apex);
        }

        offsets.SetHeight(corner, half, height);
        SetOffsets(floor, offsets);
    }

    private void MoveUndivided(bool floor, int delta)
    {
        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            MoveHandle(floor, corner, GetUndividedHalf(floor), delta);
    }

    private void MoveWholeHalf(bool floor, SurfaceHalf half, int delta)
    {
        SectorSurface offsets = GetOffsets(floor);

        if (half == SurfaceHalf.Step)
        {
            SectorEdge apex = offsets.DiagonalSplit.GetApex();

            if (offsets.StepHalfDetached)
            {
                (int atLowXEnd, int atHighXEnd) = offsets.GetStepDiagonal();
                offsets.SetStepDiagonal(atLowXEnd + delta, atHighXEnd + delta);
            }

            offsets.SetHeight(apex, offsets.GetHeight(apex) + delta);
        }
        else
        {
            foreach (SectorEdge corner in GetCorners(offsets.DiagonalSplit, SurfaceHalf.Main))
                offsets.SetHeight(corner, offsets.GetHeight(corner) + delta);
        }

        SetOffsets(floor, offsets);
    }

    // Only the half beside the drawn wall is open, so its offsets move the corners there: those of the half of the ghost block on that side, or those of the four corners when the ghost block
    // is cut along the other line.
    private SectorSurface GetOffsetsBesideWall(bool floor)
    {
        SectorSurface offsets = GetOffsets(floor);
        SurfaceHalf half = GetUndividedHalf(floor);
        var result = new SectorSurface();

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            result.SetHeight(corner, offsets.GetHeight(corner, half));

        return result;
    }

    // Between the wall and the open half there is no step, so the hidden offsets of the main half are not written.
    private static SectorSurface WithoutWallOffsets(SectorSurface offsets)
    {
        (int atLowXEnd, int atHighXEnd) = offsets.GetStepDiagonal();
        offsets.SetStepDiagonal(atLowXEnd, atHighXEnd);

        foreach (SectorEdge corner in GetCorners(offsets.DiagonalSplit, SurfaceHalf.Main))
            offsets.SetHeight(corner, 0);

        return offsets;
    }

    private SectorSurface GetOffsets(bool floor) => floor ? Floor : Ceiling;

    private void SetOffsets(bool floor, SectorSurface offsets)
    {
        if (floor)
            Floor = offsets;
        else
            Ceiling = offsets;
    }

    private static SectorSurface WithoutSplit(SectorSurface offsets)
        => offsets.DiagonalSplit == DiagonalSplit.None ? offsets : new SectorSurface { XnZp = offsets.XnZp, XpZp = offsets.XpZp, XpZn = offsets.XpZn, XnZn = offsets.XnZn };

    private static SectorEdge[] GetCorners(DiagonalSplit split, SurfaceHalf half)
    {
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = split.GetDiagonalCorners();
        return [split.GetOwnCorner(half), atLowXEnd, atHighXEnd];
    }
}
