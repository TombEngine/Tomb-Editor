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
    private const int MaxListed = 3;

    private static readonly FindingFormat s_fixUneven = new("DiagonalSteps.FixUneven", "Give the step the same height at both ends of the diagonal, or keep Lara away from it.");
    private static readonly FindingFormat s_fixOneSlopeStep = new("DiagonalSteps.FixOneSlopeStep", "Make both halves flat, or keep Lara away from it.");
    private static readonly FindingFormat s_fixCrossing = new("DiagonalSteps.FixCrossing", "Move one end of a half until the halves no longer cross, or keep Lara away from it.");
    private static readonly FindingFormat s_fixMissedStep = new("DiagonalSteps.FixMissedStep", "Move one end of a half until the halves cross elsewhere or no longer, or leave it if nothing runs along the step.");
    private static readonly FindingFormat s_fixOneSlope = new("DiagonalSteps.FixOneSlope", "Give the ghost block no diagonal in this game, or keep Lara away from it.");
    private static readonly FindingFormat s_fixReplaced = new("DiagonalSteps.FixReplacedDiagonal", "Turn the diagonal of the ghost block by a quarter, if the drawn floor is meant to be in the collision.");
    private static readonly FindingFormat s_fixOpenWall = new("DiagonalSteps.FixOpenWall", "Use full walls instead, or keep Lara away from it. TR1X and TR2X support diagonal walls.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "diagonalSteps";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("DiagonalSteps.Name", "Diagonal steps and walls");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("DiagonalSteps.Description",
        "Looks for diagonal steps and walls that Lara does not collide with as they are drawn, because the engine of the level cannot hold them.");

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
            FindingText message = DiagonalStepTexts.Describe(steps.Key, [.. steps.Select(static step => (step.Position, step.Floor))], MaxListed, room.Level.Settings.Engine.Name);

            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, steps.First().Position, message, Advise(steps.Key))
            {
                Places = LevelFindingPlace.OfSectors(steps.Select(static step => (step.Position, PlaceTexts.Surface(step.Floor))))
            };
        });

        void Add(VectorInt2 position, bool floor)
        {
            DiagonalStepIssue issue = DiagonalStepIssues.Find(room, position, floor);

            if (issue != DiagonalStepIssue.None)
                found.Add((issue, position, floor));
        }
    }

    private static FindingText Advise(DiagonalStepIssue issue) => issue switch
    {
        DiagonalStepIssue.Uneven => s_fixUneven,
        DiagonalStepIssue.OneSlopeStep => s_fixOneSlopeStep,
        DiagonalStepIssue.Crossing => s_fixCrossing,
        DiagonalStepIssue.MissedStep => s_fixMissedStep,
        DiagonalStepIssue.OneSlope => s_fixOneSlope,
        DiagonalStepIssue.ReplacedDiagonal => s_fixReplaced,
        DiagonalStepIssue.OpenWall => s_fixOpenWall,
        _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, "No finding of this check.")
    };
}
