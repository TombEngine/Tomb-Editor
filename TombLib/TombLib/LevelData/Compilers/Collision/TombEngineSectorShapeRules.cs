#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The shape rules of TombEngine: heights in world units, and each triangle the triangle the editor draws. The main half of a diagonal step keeps its own
/// corner heights and the step half is flat at the height of its apex, so the two corners on the diagonal get a step each.
/// </summary>
internal sealed class TombEngineSectorShapeRules : SectorShapeRules
{
    internal override SectorSurface ToEngineUnits(SectorSurface surface)
        => surface;

    // The step half of a diagonal step (the floor in front of a diagonal wall) is flat at the height of its apex, the corner opposite the split corner, as
    // the editor draws it. It is the second triangle when the split corner is on negative X.
    internal override ShapeHeights ReadDiagonalStep(ShapeHeights heights, SectorSurface surface, SectorSurface ghost, bool wall)
    {
        switch (surface.DiagonalSplit)
        {
            case DiagonalSplit.XnZn:
                return heights with { StepAtXn = surface.XpZp - surface.XnZp, StepAtXp = surface.XpZp - surface.XpZn };

            case DiagonalSplit.XnZp:
                return heights with { StepAtXn = surface.XpZn - surface.XnZn, StepAtXp = surface.XpZn - surface.XpZp };

            case DiagonalSplit.XpZn:
            {
                int stepAtXn = surface.XnZn - surface.XnZp;
                int stepAtXp = surface.XpZp - surface.XnZp;

                return heights with { XnZn = heights.XnZn - stepAtXn, XpZp = heights.XpZp - stepAtXp, StepAtXn = stepAtXn, StepAtXp = stepAtXp };
            }

            case DiagonalSplit.XpZp:
            {
                int stepAtXn = surface.XnZp - surface.XnZn;
                int stepAtXp = surface.XpZn - surface.XnZn;

                return heights with { XnZp = heights.XnZp - stepAtXn, XpZn = heights.XpZn - stepAtXp, StepAtXn = stepAtXn, StepAtXp = stepAtXp };
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(surface), surface.DiagonalSplit, "The surface has no diagonal step.");
        }
    }
}
