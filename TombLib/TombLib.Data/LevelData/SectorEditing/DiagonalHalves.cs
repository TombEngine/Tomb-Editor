#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.SectorEditing;

/// <summary>
/// Detaches and joins the two diagonal halves of a floor or a ceiling. Detaching gives the step half heights of its own at the diagonal corners, so later edits can move the halves
/// apart, and keeps the surface exactly as it is drawn; joining makes the step half flat at its apex again.
/// </summary>
public static class DiagonalHalves
{
    /// <summary>
    /// Gets whether <see cref="Detach"/> would detach the halves of a surface: they are not detached yet, the sector is no border wall, and a surface with no split is neither a full
    /// wall nor under a portal (a portal can draw it with another diagonal). A split surface, the open half of a diagonal wall included, can always be detached.
    /// </summary>
    /// <param name="sector">The sector, with its portals.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> for the floor, <see cref="SectorVerticalPart.WS"/> for the ceiling.</param>
    /// <returns><see langword="true"/> when the halves can be detached.</returns>
    public static bool CanDetach(Sector sector, SectorVerticalPart surface)
    {
        bool isFloor = IsFloor(surface);
        SectorSurface target = isFloor ? sector.Floor : sector.Ceiling;

        if (sector.Type == SectorType.BorderWall || target.StepHalfDetached)
            return false;

        if (target.DiagonalSplit != DiagonalSplit.None)
            return true;

        return sector.Type != SectorType.Wall && (isFloor ? sector.FloorPortal : sector.CeilingPortal) is null;
    }

    /// <summary>
    /// Gets whether <see cref="Join"/> would join the halves of a surface: its step half is detached. A step half that is even at its apex and past the main half at one end of the diagonal keeps
    /// its own heights for the wall beyond the crossing (<see cref="Sector.FixHeights"/>), so there is nothing left to join.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> for the floor, <see cref="SectorVerticalPart.WS"/> for the ceiling.</param>
    /// <returns><see langword="true"/> when the halves can be joined.</returns>
    public static bool CanJoin(Sector sector, SectorVerticalPart surface)
    {
        bool isFloor = IsFloor(surface);
        SectorSurface target = isFloor ? sector.Floor : sector.Ceiling;

        if (!target.StepHalfDetached)
            return false;

        if (sector.Type == SectorType.Wall || !target.IsPastMainHalfAtOneEnd(isFloor))
            return true;

        int apex = target.GetHeight(target.DiagonalSplit.GetApex());
        return target.GetStepDiagonal() != (apex, apex);
    }

    /// <summary>
    /// Detaches the halves of a surface without changing its shape. A split surface (a diagonal step, or the open half of a diagonal wall) keeps its split, and its step half takes the
    /// apex at both diagonal corners. A surface with no split is cut along the diagonal that it is drawn with: one triangle becomes the step half and the other the main half, both
    /// at the heights they had, and the textures of the two triangles are kept on them.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> for the floor, <see cref="SectorVerticalPart.WS"/> for the ceiling.</param>
    /// <param name="stepCorner">
    /// For a surface with no split, the corner of the triangle that becomes the step half, at its right angle. A corner on the diagonal, or none, takes the triangle whose corner is
    /// the lower on a floor and the higher on a ceiling (the first of the two, north-west then clockwise, when they are level). Not used for a split surface.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the halves were detached; <see langword="false"/>, and nothing changes, when <see cref="CanDetach"/> says they cannot be.
    /// </returns>
    public static bool Detach(Sector sector, SectorVerticalPart surface, SectorEdge? stepCorner)
    {
        bool isFloor = IsFloor(surface);
        ref SectorSurface target = ref isFloor ? ref sector.Floor : ref sector.Ceiling;

        if (!CanDetach(sector, surface))
            return false;

        if (target.DiagonalSplit != DiagonalSplit.None)
        {
            int apex = target.GetHeight(target.DiagonalSplit.GetApex());
            target.SetStepDiagonal(apex, apex);
            return true;
        }

        // The diagonal through XpZp and XnZn leaves the right angles at XnZp and XpZn; the other one at XpZp and XnZn.
        bool alongXEqualsZ = target.SplitDirectionIsXEqualsZ;
        SectorEdge first = alongXEqualsZ ? SectorEdge.XnZp : SectorEdge.XpZp;
        SectorEdge second = alongXEqualsZ ? SectorEdge.XpZn : SectorEdge.XnZn;
        SectorEdge step = stepCorner == first || stepCorner == second ? stepCorner.Value : DefaultStepCorner(target, first, second, isFloor);
        SectorEdge main = step == first ? second : first;

        // The split names the corner of the main half; the step half keeps the heights the surface has at the diagonal corners.
        target.DiagonalSplit = (DiagonalSplit)((int)main + 1);
        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = target.DiagonalSplit.GetDiagonalCorners();
        target.SetStepDiagonal(target.GetHeight(atLowXEnd), target.GetHeight(atHighXEnd));

        // A surface cut along XpZp and XnZn draws its triangles with the two faces the other way round once it is split, so the textures swap to stay where they are.
        if (alongXEqualsZ)
        {
            SectorFace face = isFloor ? SectorFace.Floor : SectorFace.Ceiling;
            SectorFace triangle2 = isFloor ? SectorFace.Floor_Triangle2 : SectorFace.Ceiling_Triangle2;
            TextureArea texture = sector.GetFaceTexture(face);
            sector.SetFaceTexture(face, sector.GetFaceTexture(triangle2));
            sector.SetFaceTexture(triangle2, texture);
        }

        return true;
    }

    /// <summary>
    /// Joins the halves of a split surface: its step half is even at its apex again, as a diagonal step always was. The split stays. The even step may
    /// cross a main half that slopes along the diagonal, but an apex past the main half at both diagonal corners moves back until they meet at one, because that would be the step turned
    /// round. The wall of a diagonal wall may be past its open half.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> for the floor, <see cref="SectorVerticalPart.WS"/> for the ceiling.</param>
    /// <returns><see langword="true"/> when the halves were detached and are joined now.</returns>
    public static bool Join(Sector sector, SectorVerticalPart surface)
    {
        if (!CanJoin(sector, surface))
            return false;

        if (IsFloor(surface))
            sector.Floor.JoinStepHalf();
        else
            sector.Ceiling.JoinStepHalf();

        if (sector.Type != SectorType.Wall)
        {
            sector.FixHeights(surface);
            KeepFlatStepMeeting(sector, surface);
        }

        return true;
    }

    /// <summary>
    /// Moves a flat step half that is past its main half at both ends of the diagonal back until they meet at one. An edit that gives the corners of a surface new heights one by one calls it after
    /// <see cref="Sector.FixHeights"/>, which leaves such a step alone because old levels hold some. The wall of a diagonal wall may be past its open half and stays.
    /// </summary>
    /// <param name="sector">The sector, whose heights are in order.</param>
    /// <param name="vertical">The part of the floor or of the ceiling that was edited; an extra split moves no step.</param>
    public static void KeepFlatStepMeeting(Sector sector, SectorVerticalPart vertical)
    {
        if (vertical is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            return;

        bool isFloor = IsFloor(vertical);
        ref SectorSurface target = ref isFloor ? ref sector.Floor : ref sector.Ceiling;

        if (sector.IsAnyWall || target.DiagonalSplit == DiagonalSplit.None || target.StepHalfDetached)
            return;

        (int atLowXEnd, int atHighXEnd) = target.GetStepDepth(isFloor);
        int past = -Math.Max(atLowXEnd, atHighXEnd);

        if (past <= 0)
            return;

        SectorEdge apex = target.DiagonalSplit.GetApex();
        target.SetHeight(apex, target.GetHeight(apex) + (isFloor ? -past : past));
        sector.FixHeights(vertical);
    }

    private static SectorEdge DefaultStepCorner(in SectorSurface surface, SectorEdge first, SectorEdge second, bool isFloor)
    {
        int firstHeight = surface.GetHeight(first);
        int secondHeight = surface.GetHeight(second);

        if (firstHeight == secondHeight)
            return first;

        return (firstHeight < secondHeight) == isFloor ? first : second;
    }

    private static bool IsFloor(SectorVerticalPart surface) => surface switch
    {
        SectorVerticalPart.QA => true,
        SectorVerticalPart.WS => false,
        _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Only the floor (QA) and the ceiling (WS) have diagonal halves.")
    };
}
