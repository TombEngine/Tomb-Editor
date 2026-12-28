#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.SectorEditing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using SectorCorner = TombEditor.Extensions.SectorCorner;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives a copy of a sector the kind and the heights of a change, by the rules of the work by hand. The rules move what the change leaves open. When they would move what it gives, the change is refused.
/// </summary>
/// <param name="sector">The copy.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class SectorShapeChange(Sector sector, LevelEditRefusals refusals)
{
    // Far beyond every level, and small enough for the heights to be added up and to be exact as the coordinates of a vertex.
    private const int MaxHeight = 1 << 20;

    /// <summary>Makes the change.</summary>
    /// <param name="change">The change.</param>
    /// <exception cref="LevelEditRefusedException">The change is not possible.</exception>
    public void Apply(ChangeSector change)
    {
        SurfaceChange floor = change.Floor ?? new SurfaceChange();
        SurfaceChange ceiling = change.Ceiling ?? new SurfaceChange();

        refusals.CheckKnown(change.Kind);
        refusals.CheckKnown(floor.Diagonal);
        refusals.CheckKnown(floor.Fold);
        refusals.CheckKnown(ceiling.Diagonal);
        refusals.CheckKnown(ceiling.Fold);

        // The rules put the halves in order after the heights are given, so they never move anything for the sake of a height that the sector loses.
        bool isCeilingLeading = floor.Heights is null && IsNew(ceiling, sector.Ceiling);
        bool isOtherKind = SetKind(change.Kind ?? SectorShapes.GetKind(sector), floor, ceiling);
        SectorSurface floorBefore = sector.Floor;
        SectorSurface ceilingBefore = sector.Ceiling;
        bool isFloorSplit = SetSurface(ref sector.Floor, sector.ExtraFloorSplits, floor);
        bool isCeilingSplit = SetSurface(ref sector.Ceiling, sector.ExtraCeilingSplits, ceiling);
        bool isFloorMoved = !sector.Floor.Equals(floorBefore) || (isOtherKind && sector.Floor.DiagonalSplit != DiagonalSplit.None);
        bool isCeilingMoved = !sector.Ceiling.Equals(ceilingBefore) || (isOtherKind && sector.Ceiling.DiagonalSplit != DiagonalSplit.None);

        // Heights that are not given make way for the other surface only where a surface gets a new step, and in the floor of a new diagonal wall. The floor does not make way for a given ceiling.
        bool isFloorFree = !isCeilingLeading && ((isOtherKind && sector.IsDiagonalWall) || sector.Floor.DiagonalSplit != floorBefore.DiagonalSplit);
        bool isCeilingFree = sector.Ceiling.DiagonalSplit != ceilingBefore.DiagonalSplit;
        CornerHeights? floorHeld = isFloorFree ? floor.Heights : SectorShapes.GetHeights(sector.Floor);
        CornerHeights? ceilingHeld = isCeilingFree ? ceiling.Heights : SectorShapes.GetHeights(sector.Ceiling);

        if (isCeilingLeading)
            Settle(ceiling, isFloor: false, isCeilingMoved, isCeilingSplit, ceilingHeld);

        Settle(floor, isFloor: true, isFloorMoved, isFloorSplit, floorHeld);

        if (!isCeilingLeading)
            Settle(ceiling, isFloor: false, isCeilingMoved, isCeilingSplit, ceilingHeld);

        Fold(ref sector.Floor, floor.Fold);
        Fold(ref sector.Ceiling, ceiling.Fold);
    }

    private static bool IsNew(SurfaceChange change, SectorSurface surface)
        => (change.Heights is { } heights && heights != SectorShapes.GetHeights(surface)) || (change.Step is { } step && step != SectorShapes.GetStep(surface));

    // Answers whether the sector becomes another kind or a diagonal wall at another corner. The heights are not in order then.
    private bool SetKind(LevelSectorKind kind, SurfaceChange floor, SurfaceChange ceiling)
    {
        LevelSectorKind before = SectorShapes.GetKind(sector);

        if (kind != before && (kind == LevelSectorKind.Border || before == LevelSectorKind.Border))
            throw refusals.Create("BorderKind");

        switch (kind)
        {
            case LevelSectorKind.Floor:
                if (before == LevelSectorKind.DiagonalWall)
                {
                    TakeStepOffUnlessNamed(ref sector.Floor, floor);
                    TakeStepOffUnlessNamed(ref sector.Ceiling, ceiling);
                }

                sector.Type = SectorType.Floor;
                break;

            case LevelSectorKind.DiagonalWall:
                if (floor.Diagonal == SectorCorner.None || ceiling.Diagonal == SectorCorner.None || (floor.Diagonal is { } first && ceiling.Diagonal is { } second && first != second))
                    throw refusals.Create("DiagonalWall");

                return SetDiagonalWall(floor, floor.Diagonal ?? ceiling.Diagonal, before);

            case LevelSectorKind.Wall or LevelSectorKind.Border:
                // A paste by hand can leave a whole wall a diagonal that it does not show.
                if (IsNewDiagonal(sector.Floor, floor, kind != before) || IsNewDiagonal(sector.Ceiling, ceiling, kind != before))
                    throw refusals.Create("DiagonalInWall");

                if (kind != before)
                    SectorShapeEdits.MakeWall(sector);

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "There is no such kind of sector.");
        }

        return kind != before;
    }

    private static void TakeStepOffUnlessNamed(ref SectorSurface surface, SurfaceChange change)
    {
        if (change.Diagonal is not { } corner || SectorShapes.GetSplit(corner) != surface.DiagonalSplit)
            SectorShapeEdits.TakeStepOff(ref surface);
    }

    private static bool IsNewDiagonal(SectorSurface surface, SurfaceChange change, bool isOtherKind)
        => change.Diagonal is { } corner && corner != SectorCorner.None && (isOtherKind || SectorShapes.GetSplit(corner) != surface.DiagonalSplit);

    private bool SetDiagonalWall(SurfaceChange floor, SectorCorner? corner, LevelSectorKind before)
    {
        if (corner is { } given && SectorShapes.GetSplit(given) != sector.Floor.DiagonalSplit)
            SectorShapeEdits.SplitAt(ref sector.Floor, SectorShapes.GetSplit(given));
        else if (before == LevelSectorKind.DiagonalWall)
            return false;
        else if (sector.Floor.DiagonalSplit == DiagonalSplit.None && floor.Heights is { } heights)
            SetHeights(ref sector.Floor, heights); // The wall stands at the highest corner of the floor that the sector gets.

        SectorShapeEdits.SplitAsDiagonalWall(sector);

        return true;
    }

    // Writes only what differs, because an old level can hold a shape that the rules would change, and answers whether the splits are other ones.
    private bool SetSurface(ref SectorSurface surface, List<SectorSplit> splits, SurfaceChange change)
    {
        if (change.Diagonal is { } corner && SectorShapes.GetSplit(corner) != surface.DiagonalSplit)
            SetDiagonal(ref surface, SectorShapes.GetSplit(corner));

        if (change.Heights is { } heights && heights != SectorShapes.GetHeights(surface))
            SetHeights(ref surface, heights);

        if (change.Step is { } step && step != SectorShapes.GetStep(surface))
            SetStep(ref surface, step);

        if (change.Splits is not { } given || given.SequenceEqual(splits.Select(SectorShapes.GetHeights)))
            return false;

        if (given.Count > Sector.MAX_EXTRA_SPLITS)
            throw refusals.Create("TooManySplits", Sector.MAX_EXTRA_SPLITS);

        foreach (CornerHeights split in given)
            CheckHeights(split);

        splits.Clear();
        splits.AddRange(given.Select(SectorShapes.CreateSplit));

        return true;
    }

    private void SetHeights(ref SectorSurface surface, CornerHeights heights)
    {
        CheckHeights(heights);
        (surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn) = (heights.NorthWest, heights.NorthEast, heights.SouthEast, heights.SouthWest);
    }

    private static void SetDiagonal(ref SectorSurface surface, DiagonalSplit split)
    {
        if (split == DiagonalSplit.None)
        {
            SectorShapeEdits.TakeStepOff(ref surface);
            return;
        }

        SectorShapeEdits.SplitAt(ref surface, split);
        surface.SplitDirectionToggled = false;
    }

    private void SetStep(ref SectorSurface surface, StepEnds step)
    {
        if (surface.DiagonalSplit == DiagonalSplit.None)
            throw refusals.Create("StepWithoutDiagonal");

        CheckHeights(new CornerHeights(step.West, step.East, step.East, step.West));

        int corner = surface.GetHeight(surface.DiagonalSplit.GetApex());

        // A flat half follows its corner again.
        if (step == new StepEnds(corner, corner))
            surface.JoinStepHalf();
        else
            surface.SetStepDiagonal(step.West, step.East);
    }

    // The held heights are those that cannot make way for the other surface.
    private void Settle(SurfaceChange change, bool isFloor, bool isMoved, bool isSplit, CornerHeights? held)
    {
        SectorVerticalPart part = isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS;

        if (!isMoved)
        {
            // New splits alone move nothing else, also when the surface is not in order.
            if (isSplit && !AreInOrder(change.Splits ?? [], SectorShapes.GetHeights(GetSurface()), isFloor))
                throw refusals.Create("SplitOrder");

            return;
        }

        sector.FixHeights(part);

        if (IsOther(held))
            throw refusals.Create("FloorAboveCeiling");

        DiagonalHalves.KeepFlatStepMeeting(sector, part);

        if (IsOther(change.Heights))
            throw refusals.Create("StepTurned");

        SectorSurface surface = GetSurface();

        if (change.Step is { } step && step != SectorShapes.GetStep(surface))
            throw refusals.Create(IsPastOtherSurface(step) ? "FloorAboveCeiling" : "StepTurned");

        if (change.Splits is { } splits && !splits.SequenceEqual((isFloor ? sector.ExtraFloorSplits : sector.ExtraCeilingSplits).Select(SectorShapes.GetHeights)))
            throw refusals.Create("SplitOrder");

        SectorSurface GetSurface()
            => isFloor ? sector.Floor : sector.Ceiling;

        bool IsOther(CornerHeights? given)
            => given is { } heights && heights != SectorShapes.GetHeights(GetSurface());

        bool IsPastOtherSurface(StepEnds given)
            => isFloor ? Math.Max(given.West, given.East) > sector.Ceiling.Min : Math.Min(given.West, given.East) < sector.Floor.Max;
    }

    private static bool AreInOrder(IReadOnlyList<CornerHeights> splits, CornerHeights surface, bool isFloor)
        => splits.Prepend(surface).Zip(splits).All(pair => isFloor ? IsAtOrBelow(pair.Second, pair.First) : IsAtOrBelow(pair.First, pair.Second));

    private static bool IsAtOrBelow(CornerHeights lower, CornerHeights upper)
        => lower.NorthWest <= upper.NorthWest && lower.NorthEast <= upper.NorthEast && lower.SouthEast <= upper.SouthEast && lower.SouthWest <= upper.SouthWest;

    private void Fold(ref SectorSurface surface, SurfaceFold? fold)
    {
        if (fold is not { } given || given == SectorShapes.GetFold(surface))
            return;

        if (surface.DiagonalSplit != DiagonalSplit.None)
            throw refusals.Create("FoldOnStep");

        if (surface.IsQuad)
            return;

        if (given == SurfaceFold.None)
            throw refusals.Create("FoldNeeded");

        surface.SplitDirectionIsXEqualsZ = given == SurfaceFold.SouthWestToNorthEast;
    }

    private void CheckHeights(CornerHeights heights)
    {
        if (heights.Highest > MaxHeight || heights.Lowest < -MaxHeight)
            throw refusals.Create("HeightRange", -MaxHeight, MaxHeight);
    }
}
