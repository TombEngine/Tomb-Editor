#nullable enable

using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The shape rules of TombEngine: heights in world units, and each triangle the triangle the editor draws. TombEngine stores a plane per triangle, so the
/// main half of a diagonal step keeps its own corner heights and the step half gets its own three corners: the apex and its heights at the two diagonal
/// corners (the apex, while the step half is not detached). The two corners on the diagonal get a step each.
/// </summary>
internal sealed class TombEngineSectorShapeRules : SectorShapeRules
{
    internal override SectorSurface ToEngineUnits(SectorSurface surface)
        => surface;

    // The step half (the floor in front of a diagonal wall) is the second triangle when the split corner is on negative X: its corners on the diagonal
    // are the main half's raised by the step. Otherwise it is the first triangle: its corners on the diagonal are moved onto the step half, and the main
    // half, now the second triangle, is higher by the opposite step. The ghost block offset of a diagonal corner applies to both triangles.
    internal override ShapeHeights ReadDiagonalStep(ShapeHeights heights, SectorSurface surface, SectorSurface ghost, bool wall)
    {
        DiagonalSplit split = surface.DiagonalSplit;
        (int riseAtXn, int riseAtXp) = StepHalfShape.RiseOverMainHalf(surface);

        if (split is DiagonalSplit.XnZn or DiagonalSplit.XnZp)
            return heights with { StepAtXn = riseAtXn, StepAtXp = riseAtXp };

        (SectorEdge lowXEnd, SectorEdge highXEnd) = split.GetDiagonalCorners();
        return heights.Raise(lowXEnd, riseAtXn).Raise(highXEnd, riseAtXp) with { StepAtXn = -riseAtXn, StepAtXp = -riseAtXp };
    }
}
