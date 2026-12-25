#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the collision of the engine holds the diagonal steps of the floors and the ceilings as they are drawn: steps that are a different height at the two ends of the diagonal
/// (<see cref="SectorRules.HasUnevenDiagonalSteps"/>) and steps whose halves cross (<see cref="SectorRules.HasCrossingDiagonalSteps"/>, <see cref="SectorRules.MissesStepsThatCrossInTheMiddle"/>). It also finds the diagonals of ghost blocks that do not
/// fit the drawn sector or the engine.
/// </summary>
/// <remarks>The editor draws and compiles such a step in every engine, and it can be out of the reach of Lara, so a finding is a warning, one for each room and issue.</remarks>
public sealed class DiagonalStepsCheck : ILevelCheck
{
    private const int MaxListed = 16;

    /// <summary>The id of the check.</summary>
    public const string CheckId = "diagonalSteps";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Diagonal steps: steps that the collision of the engine does not hold as they are drawn, because a step is a different height at the two ends of the diagonal, its two halves "
            + "cross, or a half is tilted in a game with one slope for a whole surface (rules.get tells what the engine holds), and diagonals of ghost blocks that do not fit the drawn sector or the game.";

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
            string message = DiagonalStepTexts.Describe(steps.Key, [.. steps.Select(static step => (step.Position, step.Floor))], MaxListed, room.Level.Settings.Engine.Name);

            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, found.Count == 1 ? found[0].Position : null, message, Advise(steps.Key));
        });

        void Add(VectorInt2 position, bool floor)
        {
            DiagonalStepIssue issue = DiagonalStepIssues.Find(room, position, floor);

            if (issue != DiagonalStepIssue.None)
                found.Add((issue, position, floor));
        }
    }

    private static string Advise(DiagonalStepIssue issue) => issue switch
    {
        DiagonalStepIssue.Uneven => "Give the step the same height at both ends of the diagonal (geometry.raise with halves and an arrow), or keep Lara away from it.",
        DiagonalStepIssue.OneSlopeStep => "Make both halves flat (geometry.join-halves, geometry.raise with halves and an arrow), or keep Lara away from it.",
        DiagonalStepIssue.Crossing => "Move one end of a half until the halves no longer cross (geometry.raise with halves and an arrow), or keep Lara away from it.",
        DiagonalStepIssue.MissedStep => "Move one end of a half until the halves cross elsewhere or no longer (geometry.raise with halves and an arrow), or leave it if nothing runs along the step.",
        DiagonalStepIssue.OneSlope => "Give the ghost block no diagonal in this game (objects.edit), or keep Lara away from it.",
        DiagonalStepIssue.ReplacedDiagonal => "Turn the diagonal of the ghost block by a quarter (objects.edit), if the drawn floor is meant to be in the collision.",
        _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, "No finding of this check.")
    };
}
