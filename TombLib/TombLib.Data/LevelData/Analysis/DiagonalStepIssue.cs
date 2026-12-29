#nullable enable

namespace TombLib.LevelData.Analysis;

/// <summary>What the collision gets wrong on a diagonal step, a diagonal wall or a diagonal of a ghost block (<see cref="DiagonalStepIssues"/>), the worst last.</summary>
public enum DiagonalStepIssue
{
    /// <summary>The collision holds the step, or there is no diagonal step.</summary>
    None,

    /// <summary>
    /// The halves of a floor cross exactly in the middle of the diagonal, where the engine compares them, so it can miss that there is a step. The heights are right
    /// (<see cref="Engines.SectorRules.MissesStepsThatCrossInTheMiddle"/>).
    /// </summary>
    MissedStep,

    /// <summary>The diagonal of a ghost block runs along the other line than the drawn fold or step, which is not in the collision then. This holds in every engine.</summary>
    ReplacedDiagonal,

    /// <summary>The halves are a different height apart at the two ends of the diagonal, and the collision knows one step for both ends.</summary>
    Uneven,

    /// <summary>
    /// The halves are a different height apart at the two ends of the diagonal, or the step half is tilted, in a game that writes one slope for the whole surface. A flat step in such a game is no
    /// issue of its own: it is found with the other surfaces that are not one plane (<see cref="Checks.BentSurfacesCheck"/>).
    /// </summary>
    OneSlopeStep,

    /// <summary>The halves cross between the two ends of the diagonal, which the collision does not know.</summary>
    Crossing,

    /// <summary>The diagonal of a ghost block in a game that writes one slope for the whole surface, so its collision has no halves.</summary>
    OneSlope,

    /// <summary>A diagonal wall in a game that writes one slope for the whole surface. The slope is the one of the open half, and the solid half is not solid.</summary>
    OpenWall
}
