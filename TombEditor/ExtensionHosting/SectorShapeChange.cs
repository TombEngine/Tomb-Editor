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
        SetKind(change.Kind ?? SectorShapes.GetKind(sector), change.Floor?.Diagonal, change.Ceiling?.Diagonal);

        SurfaceChange floor = change.Floor ?? new SurfaceChange();
        SurfaceChange ceiling = change.Ceiling ?? new SurfaceChange();
        SectorSurface floorBefore = sector.Floor;
        SectorSurface ceilingBefore = sector.Ceiling;

        // Both get their heights before the rules compare them.
        bool isFloorSplit = SetSurface(ref sector.Floor, sector.ExtraFloorSplits, floor);
        bool isCeilingSplit = SetSurface(ref sector.Ceiling, sector.ExtraCeilingSplits, ceiling);

        Settle(floor, isFloor: true, !sector.Floor.Equals(floorBefore), isFloorSplit);
        Settle(ceiling, isFloor: false, !sector.Ceiling.Equals(ceilingBefore), isCeilingSplit);
        Fold(ref sector.Floor, floor.Fold);
        Fold(ref sector.Ceiling, ceiling.Fold);
    }

    private void SetKind(LevelSectorKind kind, SectorCorner? floorCorner, SectorCorner? ceilingCorner)
    {
        LevelSectorKind before = SectorShapes.GetKind(sector);

        if (kind != before && (kind == LevelSectorKind.Border || before == LevelSectorKind.Border))
            throw refusals.Create("BorderKind");

        switch (kind)
        {
            case LevelSectorKind.Floor:
                if (before == LevelSectorKind.DiagonalWall)
                {
                    SectorShapeEdits.TakeStepOff(ref sector.Floor);
                    SectorShapeEdits.TakeStepOff(ref sector.Ceiling);
                }

                sector.Type = SectorType.Floor;
                break;

            case LevelSectorKind.DiagonalWall:
                if (floorCorner == SectorCorner.None || ceilingCorner == SectorCorner.None || (floorCorner is not null && ceilingCorner is not null && floorCorner != ceilingCorner))
                    throw refusals.Create("DiagonalWall");

                SetDiagonalWall(floorCorner ?? ceilingCorner, before);
                break;

            case LevelSectorKind.Wall or LevelSectorKind.Border:
                if (floorCorner is not (null or SectorCorner.None) || ceilingCorner is not (null or SectorCorner.None))
                    throw refusals.Create("DiagonalInWall");

                if (kind != before)
                    SectorShapeEdits.MakeWall(sector);

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "There is no such kind of sector.");
        }
    }

    private void SetDiagonalWall(SectorCorner? corner, LevelSectorKind before)
    {
        bool isMoved = corner is { } given && SectorShapes.GetSplit(given) != sector.Floor.DiagonalSplit;

        if (isMoved)
            SectorShapeEdits.SplitAt(ref sector.Floor, SectorShapes.GetSplit(corner ?? SectorCorner.None));

        if (isMoved || before != LevelSectorKind.DiagonalWall)
            SectorShapeEdits.MakeDiagonalWall(sector);
    }

    // Writes only what differs, because an old level can hold a shape that the rules would change, and answers whether the splits are other ones.
    private bool SetSurface(ref SectorSurface surface, List<SectorSplit> splits, SurfaceChange change)
    {
        if (change.Diagonal is { } corner && SectorShapes.GetSplit(corner) != surface.DiagonalSplit)
            SetDiagonal(ref surface, SectorShapes.GetSplit(corner));

        if (change.Heights is { } heights && heights != SectorShapes.GetHeights(surface))
        {
            CheckHeights(heights);
            (surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn) = (heights.NorthWest, heights.NorthEast, heights.SouthEast, heights.SouthWest);
        }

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

    private void Settle(SurfaceChange change, bool isFloor, bool isMoved, bool isSplit)
    {
        SectorVerticalPart part = isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS;

        if (!isMoved && !isSplit)
            return;

        sector.FixHeights(part);

        if (IsOther(change.Heights))
            throw refusals.Create("FloorAboveCeiling");

        if (isMoved)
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
