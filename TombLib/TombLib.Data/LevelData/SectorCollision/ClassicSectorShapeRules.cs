#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorCollision;

/// <summary>
/// The shape rules of the classic engines: heights in clicks, and one diagonal step for both corners on the diagonal, because the triangle encoding
/// shares the corner values of the two triangles and gives each triangle only an offset of its own. Each half can therefore have its own slope, but the
/// step between them must be the same at both ends of the diagonal. A step that is not (a flat step half on a main half that slopes along the diagonal, or
/// a detached step half that rises by a different height at the two ends) is approximated; on a diagonal wall the walkable half is written exactly
/// instead.
/// </summary>
/// <param name="hasTriangles">Whether the engine reads the triangles. One without them has a single slope for the whole surface, which is always the walkable half beside a diagonal wall.</param>
internal sealed class ClassicSectorShapeRules(bool hasTriangles) : SectorShapeRules
{
    internal override SectorSurface ToEngineUnits(SectorSurface surface)
        => surface.WorldToClicks();

    internal override ShapeHeights ReadDiagonalStep(ShapeHeights heights, SectorSurface surface, SectorSurface ghost, bool wall)
    {
        (int riseAtXn, int riseAtXp) = surface.GetStepRise();
        bool ownHeights = surface.StepHalfHasOwnHeights;

        // Offsets on one surface only: the other one is written as without the ghost block.
        bool offset = ghost.Min != 0 || ghost.Max != 0;

        // On a diagonal wall the main half is the wall: it is raised out of reach whatever its shape, so the corner values can describe the walkable step
        // half alone. TR1 and TR2 write one quad for the whole surface, which is then the walkable half.
        if (wall && (!hasTriangles || riseAtXn != riseAtXp || ownHeights || offset))
            return WalkableHalf(surface, ghost);

        if (riseAtXn == riseAtXp)
            return WithStep(heights, surface.DiagonalSplit, riseAtXn, StepHalfApproximation.None);

        // A flat step half keeps the step that the compiler has always taken, at one end of the diagonal.
        if (!ownHeights)
            return WithStep(heights, surface.DiagonalSplit, FlatStepRise(surface.DiagonalSplit, riseAtXn, riseAtXp), StepHalfApproximation.SlopeOfMainHalf);

        int averageRise = (int)Math.Round((riseAtXn + riseAtXp) / 2.0, MidpointRounding.AwayFromZero);
        return WithStep(heights, surface.DiagonalSplit, averageRise, StepHalfApproximation.AverageStep);
    }

    // One step for both corners on the diagonal. The step half is the second triangle when the split corner is on negative X, and is raised by the step
    // over the main half's corner values. Otherwise it is the first triangle: the corner values on the diagonal are moved onto it, and the main half, now
    // the second triangle, is raised by the opposite step.
    private static ShapeHeights WithStep(ShapeHeights heights, DiagonalSplit split, int rise, StepHalfApproximation approximation)
    {
        if (split is DiagonalSplit.XnZn or DiagonalSplit.XnZp)
            return heights with { StepAtXn = rise, StepAtXp = rise, StepHalfApproximation = approximation };

        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();
        return heights.Raise(lowXEnd, rise).Raise(highXEnd, rise) with { StepAtXn = -rise, StepAtXp = -rise, StepHalfApproximation = approximation };
    }

    // The corner values of the step half alone, with the ghost block, and the main half's corner on its plane.
    private static ShapeHeights WalkableHalf(SectorSurface surface, SectorSurface ghost)
    {
        DiagonalSplit split = surface.DiagonalSplit;
        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();
        SectorEdge apex = split.GetApex();
        int atLowXEnd = surface.GetHeight(lowXEnd, SurfaceHalf.Step) + ghost.GetHeight(lowXEnd);
        int atHighXEnd = surface.GetHeight(highXEnd, SurfaceHalf.Step) + ghost.GetHeight(highXEnd);
        int atApex = surface.GetHeight(apex) + ghost.GetHeight(apex);

        var heights = new ShapeHeights(0, 0, 0, 0, 0, 0, StepHalfApproximation.None);
        return heights.Raise(lowXEnd, atLowXEnd).Raise(highXEnd, atHighXEnd).Raise(apex, atApex)
            .Raise(split.GetMainCorner(), atLowXEnd + atHighXEnd - atApex);
    }

    // The end of the diagonal whose step the compiler takes for a flat step half that the encoding cannot keep flat: the diagonal corner that shares an
    // edge with the split corner along Z for the splits XnZn and XpZp, and along X for the other two.
    private static int FlatStepRise(DiagonalSplit split, int riseAtXn, int riseAtXp)
        => split is DiagonalSplit.XnZn or DiagonalSplit.XpZn ? riseAtXn : riseAtXp;
}
