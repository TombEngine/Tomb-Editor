#nullable enable

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// How the collision of the step half of a diagonal step differs from its drawn shape, when the encoding of an engine cannot write that shape.
/// </summary>
internal enum StepHalfApproximation
{
    /// <summary>The step half gets its drawn shape.</summary>
    None,

    /// <summary>
    /// The step half is flat, but the main half slopes along the diagonal. The triangle encoding shares the corner values on the diagonal, so the step
    /// half gets the slope of the main half; the main half stays exact.
    /// </summary>
    SlopeOfMainHalf,

    /// <summary>
    /// The step half has heights of its own and rises over the main half by a different height at the two ends of the diagonal (a twisted step). The
    /// triangle encoding has one step for both ends, so the step half is written with the average step, rounded away from zero; the main half stays
    /// exact.
    /// </summary>
    AverageStep
}
