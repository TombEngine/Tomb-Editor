#nullable enable

namespace TombLib.LevelData.Analysis;

/// <summary>What the collision of an engine gets wrong on a diagonal step that the editor draws (<see cref="DiagonalStepIssues"/>).</summary>
public enum DiagonalStepIssue
{
    /// <summary>The collision holds the step, or there is no diagonal step.</summary>
    None,

    /// <summary>The halves are a different height apart at the two ends of the diagonal, and the collision knows one step for both ends.</summary>
    Uneven,

    /// <summary>The halves cross between the two ends of the diagonal, which the collision does not know.</summary>
    Crossing
}
