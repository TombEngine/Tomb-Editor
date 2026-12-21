#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The shape rules of the classic engines: heights in clicks, and one diagonal step for both corners on the diagonal, because the triangle encoding
/// shares the corner values of the two triangles and gives each triangle only an offset of its own. A step half on a sector whose main half slopes along
/// the diagonal can therefore not be flat; on a diagonal wall the walkable half is written exactly instead.
/// </summary>
internal sealed class ClassicSectorShapeRules : SectorShapeRules
{
    internal override SectorSurface ToEngineUnits(SectorSurface surface)
        => surface.WorldToClicks();

    internal override ShapeHeights ReadDiagonalStep(ShapeHeights heights, SectorSurface surface, SectorSurface ghost, bool wall)
    {
        int heightXnZn = heights.XnZn;
        int heightXnZp = heights.XnZp;
        int heightXpZn = heights.XpZn;
        int heightXpZp = heights.XpZp;
        int diagonalStep;

        switch (surface.DiagonalSplit)
        {
            case DiagonalSplit.XnZn:
                diagonalStep = surface.XpZp - surface.XnZp;
                break;
            case DiagonalSplit.XnZp:
                diagonalStep = surface.XpZn - surface.XpZp;
                break;
            case DiagonalSplit.XpZn:
                diagonalStep = surface.XnZp - surface.XnZn;
                heightXnZn += diagonalStep;
                heightXpZp += diagonalStep;
                diagonalStep = -diagonalStep;
                break;
            case DiagonalSplit.XpZp:
                diagonalStep = surface.XnZn - surface.XpZn;
                heightXpZn += diagonalStep;
                heightXnZp += diagonalStep;
                diagonalStep = -diagonalStep;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(surface), surface.DiagonalSplit, "The surface has no diagonal step.");
        }

        // The editor draws the step half of a diagonal step flat at the height of its apex. The two triangles share the corner values, so this is
        // written exactly only while the main half is level along the diagonal; otherwise the step half gets the slope of the main half.
        if (!MainHalfSlopesAlongDiagonal(surface))
            return new(heightXnZn, heightXnZp, heightXpZn, heightXpZp, diagonalStep, diagonalStep, StepHalfIsApproximated: false);

        if (!wall)
            return new(heightXnZn, heightXnZp, heightXpZn, heightXpZp, diagonalStep, diagonalStep, StepHalfIsApproximated: true);

        // On a diagonal wall the main half is the wall: it is raised out of reach whatever its shape, so the corner values describe the walkable step
        // half alone, with the wall corner on its plane. This holds for every game: TR1 and TR2 write one quad for the whole surface, which is then the
        // flat walkable half.
        int apex = surface.DiagonalSplit switch
        {
            DiagonalSplit.XnZn => surface.XpZp,
            DiagonalSplit.XnZp => surface.XpZn,
            DiagonalSplit.XpZn => surface.XnZp,
            _ => surface.XnZn
        };

        heightXnZn = apex + ghost.XnZn;
        heightXpZn = apex + ghost.XpZn;
        heightXnZp = apex + ghost.XnZp;
        heightXpZp = apex + ghost.XpZp;

        switch (surface.DiagonalSplit)
        {
            case DiagonalSplit.XnZn:
                heightXnZn = heightXnZp + heightXpZn - heightXpZp;
                break;
            case DiagonalSplit.XnZp:
                heightXnZp = heightXnZn + heightXpZp - heightXpZn;
                break;
            case DiagonalSplit.XpZn:
                heightXpZn = heightXnZn + heightXpZp - heightXnZp;
                break;
            case DiagonalSplit.XpZp:
                heightXpZp = heightXnZp + heightXpZn - heightXnZn;
                break;
        }

        return new(heightXnZn, heightXnZp, heightXpZn, heightXpZp, 0, 0, StepHalfIsApproximated: false);
    }

    private static bool MainHalfSlopesAlongDiagonal(SectorSurface surface) => surface.DiagonalSplit switch
    {
        DiagonalSplit.XnZn or DiagonalSplit.XpZp => surface.XnZp != surface.XpZn,
        DiagonalSplit.XnZp or DiagonalSplit.XpZn => surface.XnZn != surface.XpZp,
        _ => false
    };
}
