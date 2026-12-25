#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Describes the issues of diagonal steps (<see cref="DiagonalStepIssues"/>) in the words of the level check and of the notes of the agent commands, which are in English. The status bar has
/// translated texts of its own.
/// </summary>
public static class DiagonalStepTexts
{
    /// <summary>Describes the surfaces that have an issue and what the collision gets wrong there.</summary>
    /// <param name="issue">The issue.</param>
    /// <param name="steps">The surfaces that have it.</param>
    /// <param name="maxListed">How many of them are named; the rest is counted.</param>
    /// <param name="engine">The name of the engine of the level.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="issue"/> is no issue.</exception>
    public static string Describe(DiagonalStepIssue issue, IReadOnlyCollection<(VectorInt2 Position, bool Floor)> steps, int maxListed, string engine)
    {
        string problem = issue switch
        {
            DiagonalStepIssue.Uneven => $"is a different height at the two ends of the diagonal. {engine} holds one step for both ends, so Lara stands and walks at another height than the drawn one there.",

            DiagonalStepIssue.OneSlopeStep => $"has a tilted step half or a main half that slopes along the diagonal. {engine} writes one slope for a whole floor or ceiling, so Lara stands and walks "
                + "at another height than the drawn one there.",

            DiagonalStepIssue.Crossing => $"has two halves that cross in the middle of the diagonal. The collision of {engine} does not hold such a step, so Lara can stand at a wrong height or walk "
                + "through it.",

            DiagonalStepIssue.MissedStep => $"has two halves that cross exactly in the middle of the diagonal. The heights are right in {engine}, but it knows a diagonal step by the heights in the "
                + "middle, which are equal here, so it can miss this one: Lara is turned as by a straight wall when she runs along the step, and an electric cleaner or a squishy block can drive onto it.",

            DiagonalStepIssue.OneSlope => $"is one of a ghost block. {engine} writes one slope for a whole floor or ceiling, so the two halves are not in the collision and a wall half is not solid.",

            DiagonalStepIssue.ReplacedDiagonal => "is one of a ghost block and runs along the other line than the drawn fold or step. The collision has one diagonal, which is the one of the ghost "
                + "block, so Lara stands higher or lower than the drawn surface there.",

            _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, "There is nothing to describe.")
        };

        string listed = string.Join(", ", steps.Take(maxListed).Select(static step => $"({step.Position.X}, {step.Position.Y}) {(step.Floor ? "floor" : "ceiling")}"));
        string more = steps.Count > maxListed ? $" and {steps.Count - maxListed} more" : string.Empty;

        return $"The diagonal step of {listed}{more} {problem}";
    }
}
