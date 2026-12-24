#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the collision of the engine holds the diagonal steps of the floors and the ceilings as they are drawn: steps that are a different height at the two ends of the diagonal
/// (<see cref="SectorRules.HasUnevenDiagonalSteps"/>) and steps whose halves cross (<see cref="SectorRules.HasCrossingDiagonalSteps"/>). It also finds the diagonals of ghost blocks that do not
/// fit the drawn sector or the engine.
/// </summary>
/// <remarks>The editor draws and compiles such a step in every engine, and it can be out of the reach of Lara, so a finding is a warning, one for each room and issue.</remarks>
public sealed class DiagonalStepsCheck : ILevelCheck
{
    private const int MaxListed = 16;

    private const string Uneven = "is a different height at the two ends of the diagonal. The engine of the level holds one step for both ends, so Lara stands and walks at another height than the "
        + "one that is drawn.";

    private const string Crossing = "has two halves that cross in the middle of the diagonal. The collision of the engine of the level does not hold such a step, so Lara can stand at a wrong height or "
        + "walk through it.";

    private const string OneSlope = "is one of a ghost block. The game of the level writes one slope for a whole floor or ceiling, so the two halves are not in the collision and a wall half is not "
        + "solid.";

    private const string ReplacedDiagonal = "is one of a ghost block and runs along the other line than the drawn fold or step. The collision has one diagonal, which is the one of the ghost block, so "
        + "Lara stands higher or lower than the drawn floor there.";

    /// <summary>The id of the check.</summary>
    public const string CheckId = "diagonalSteps";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Diagonal steps: steps that the collision of the engine does not hold as they are drawn, because a step is a different height at the two ends of the diagonal or its two halves "
            + "cross (rules.get tells what the engine holds), and diagonals of ghost blocks that do not fit the drawn sector or the game.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        return level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).SelectMany(static room => Check(room));
    }

    private static IEnumerable<LevelFinding> Check(Room room)
    {
        var found = new List<(DiagonalStepIssue Issue, VectorInt2 Position, bool Floor)>();

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                Add(new VectorInt2(x, z), floor: true);
                Add(new VectorInt2(x, z), floor: false);
            }
        }

        return found.GroupBy(static step => step.Issue).OrderBy(static steps => steps.Key).Select(steps =>
        {
            (string problem, string advice) = Describe(steps.Key);
            string listed = string.Join(", ", steps.Take(MaxListed).Select(static step => $"({step.Position.X}, {step.Position.Y}) {(step.Floor ? "floor" : "ceiling")}"));
            string more = steps.Count() > MaxListed ? $" and {steps.Count() - MaxListed} more" : string.Empty;

            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, found.Count == 1 ? found[0].Position : null, $"The diagonal step of {listed}{more} {problem}", advice);
        });

        void Add(VectorInt2 position, bool floor)
        {
            DiagonalStepIssue issue = DiagonalStepIssues.Find(room, position, floor);

            if (issue != DiagonalStepIssue.None)
                found.Add((issue, position, floor));
        }
    }

    private static (string Problem, string Advice) Describe(DiagonalStepIssue issue) => issue switch
    {
        DiagonalStepIssue.Uneven => (Uneven, "Give the step the same height at both ends of the diagonal (geometry.raise with halves and an arrow), or keep Lara away from it."),
        DiagonalStepIssue.Crossing => (Crossing, "Move one end of a half until the halves no longer cross (geometry.raise with halves and an arrow), or keep Lara away from it."),
        DiagonalStepIssue.OneSlope => (OneSlope, "Give the ghost block no diagonal in this game (objects.edit), or keep Lara away from it."),
        DiagonalStepIssue.ReplacedDiagonal => (ReplacedDiagonal, "Turn the diagonal of the ghost block by a quarter (objects.edit), if the drawn floor is meant to be in the collision."),
        _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, "No finding of this check.")
    };
}
