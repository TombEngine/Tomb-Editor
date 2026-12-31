#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Describes the issues of diagonal steps and walls (<see cref="DiagonalStepIssues"/>) in the words of the level check. The status bar has shorter texts of its own.
/// </summary>
public static class DiagonalStepTexts
{
    private static readonly FindingFormat s_uneven = new("DiagonalSteps.Uneven", "The diagonal step of {0} is a different height at the two ends of the diagonal. {1} holds one step for both ends, so Lara stands and walks at another height than the drawn one there.");
    private static readonly FindingFormat s_oneSlopeStep = new("DiagonalSteps.OneSlopeStep", "The diagonal step of {0} has a tilted step half or a main half that slopes along the diagonal. {1} writes one slope for a whole floor or ceiling, so Lara stands and walks at another height than the drawn one there.");
    private static readonly FindingFormat s_crossing = new("DiagonalSteps.Crossing", "The diagonal step of {0} has two halves that cross in the middle of the diagonal. The collision of {1} does not hold such a step, so Lara can stand at a wrong height or walk through it.");
    private static readonly FindingFormat s_missedStep = new("DiagonalSteps.MissedStep", "The diagonal step of {0} has two halves that cross exactly in the middle of the diagonal. The heights are right in {1}, but it knows a diagonal step by the heights in the middle, which are equal here, so it can miss this one: Lara is turned as by a straight wall when she runs along the step, and an electric cleaner or a squishy block can drive onto it.");
    private static readonly FindingFormat s_oneSlope = new("DiagonalSteps.OneSlope", "The diagonal step of {0} is one of a ghost block. {1} writes one slope for a whole floor or ceiling, so the two halves are not in the collision and a wall half is not solid.");
    private static readonly FindingFormat s_replacedDiagonal = new("DiagonalSteps.ReplacedDiagonal", "The diagonal step of {0} is one of a ghost block and runs along the other line than the drawn fold or step. The collision has one diagonal, which is the one of the ghost block, so Lara stands higher or lower than the drawn surface there.");
    private static readonly FindingFormat s_openWall = new("DiagonalSteps.OpenWall", "The solid half of the diagonal wall at {0} is not solid. {1} writes one floor and one ceiling for a whole sector, so Lara can walk into the wall.");
    private static readonly FindingFormat s_floorOf = new("DiagonalSteps.FloorOf", "({0}, {1}) floor");
    private static readonly FindingFormat s_sector = new("DiagonalSteps.Sector", "({0}, {1})");
    private static readonly FindingFormat s_ceilingOf = new("DiagonalSteps.CeilingOf", "({0}, {1}) ceiling");

    /// <summary>Describes the surfaces that have an issue and what the collision gets wrong there.</summary>
    /// <param name="issue">The issue.</param>
    /// <param name="steps">The surfaces that have it.</param>
    /// <param name="maxListed">How many of them are named; the rest is counted.</param>
    /// <param name="engine">The name of the engine of the level.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="issue"/> is no issue.</exception>
    public static FindingText Describe(DiagonalStepIssue issue, IReadOnlyCollection<(VectorInt2 Position, bool Floor)> steps, int maxListed, string engine)
    {
        FindingFormat format = issue switch
        {
            DiagonalStepIssue.Uneven => s_uneven,
            DiagonalStepIssue.OneSlopeStep => s_oneSlopeStep,
            DiagonalStepIssue.Crossing => s_crossing,
            DiagonalStepIssue.MissedStep => s_missedStep,
            DiagonalStepIssue.OneSlope => s_oneSlope,
            DiagonalStepIssue.ReplacedDiagonal => s_replacedDiagonal,
            DiagonalStepIssue.OpenWall => s_openWall,
            _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, "There is nothing to describe.")
        };

        return format.With(FindingText.List(steps.Select(step => (issue == DiagonalStepIssue.OpenWall ? s_sector : step.Floor ? s_floorOf : s_ceilingOf).With(step.Position.X, step.Position.Y)), maxListed), engine);
    }
}
