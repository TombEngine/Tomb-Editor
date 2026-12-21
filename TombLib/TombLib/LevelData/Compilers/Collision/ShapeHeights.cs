#nullable enable

using System;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// The heights of a floor or ceiling shape: the first triangle at its three corners and the second triangle at its own corner, and how much higher the
/// second triangle is than the first at the two corners on the diagonal. The rules of an engine write a diagonal step into these.
/// </summary>
/// <param name="XnZn">The height of the corner of the lower X and the lower Z.</param>
/// <param name="XnZp">The height of the corner of the lower X and the higher Z.</param>
/// <param name="XpZn">The height of the corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The height of the corner of the higher X and the higher Z.</param>
/// <param name="StepAtXn">How much higher the second triangle is at the corner of the diagonal on negative X.</param>
/// <param name="StepAtXp">How much higher the second triangle is at the corner of the diagonal on positive X.</param>
/// <param name="StepHalfApproximation">How the step half of a diagonal step differs from its drawn shape (see
/// <see cref="RoomSectorShape.StepHalfApproximation"/>).</param>
internal readonly record struct ShapeHeights(int XnZn, int XnZp, int XpZn, int XpZp, int StepAtXn, int StepAtXp, StepHalfApproximation StepHalfApproximation)
{
    /// <summary>Gets these heights with one corner raised.</summary>
    /// <param name="corner">The corner.</param>
    /// <param name="delta">How much to raise it.</param>
    public ShapeHeights Raise(SectorEdge corner, int delta) => corner switch
    {
        SectorEdge.XnZn => this with { XnZn = XnZn + delta },
        SectorEdge.XnZp => this with { XnZp = XnZp + delta },
        SectorEdge.XpZn => this with { XpZn = XpZn + delta },
        SectorEdge.XpZp => this with { XpZp = XpZp + delta },
        _ => throw new ArgumentOutOfRangeException(nameof(corner), corner, "Not a corner.")
    };
}
