#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the collision of the engine holds the diagonal steps of the floors and the ceilings as they are drawn: steps that are a different height at the two ends of the diagonal
/// (<see cref="SectorRules.HasUnevenDiagonalSteps"/>) and steps whose halves cross (<see cref="SectorRules.HasCrossingDiagonalSteps"/>).
/// </summary>
/// <remarks>The editor draws and compiles such a step in every engine, and it can be out of the reach of Lara, so a finding is a warning, one for each room and issue.</remarks>
public sealed class DiagonalStepsCheck : ILevelCheck
{
    private const int MaxListed = 16;

    private const string Uneven = "is a different height at the two ends of the diagonal. The engine of the level holds one step for both ends, so Lara stands and walks at another height than the "
        + "one that is drawn.";

    private const string Crossing = "has two halves that cross in the middle of the diagonal. The collision of the engine of the level does not hold such a step, so Lara can stand at a wrong height or "
        + "walk through it.";

    /// <summary>The id of the check.</summary>
    public const string CheckId = "diagonalSteps";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Diagonal steps: steps that the collision of the engine does not hold as they are drawn, because a step is a different height at the two ends of the diagonal or its two halves "
            + "cross (rules.get tells what the engine holds).";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        SectorRules rules = level.Settings.Engine.Sectors;

        if (rules is { HasUnevenDiagonalSteps: true, HasCrossingDiagonalSteps: true })
            return [];

        return level.Rooms.Where(static room => room is not null && !room.Properties.Hidden).SelectMany(static room => Check(room));
    }

    private static IEnumerable<LevelFinding> Check(Room room)
    {
        var uneven = new List<string>();
        var crossing = new List<string>();
        VectorInt2 last = default;

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                Add(new VectorInt2(x, z), floor: true);
                Add(new VectorInt2(x, z), floor: false);
            }
        }

        if (uneven.Count > 0)
            yield return Finding(uneven, Uneven, "Give the step the same height at both ends of the diagonal (geometry.raise with halves and an arrow), or keep Lara away from it.");

        if (crossing.Count > 0)
            yield return Finding(crossing, Crossing, "Move one end of a half until the halves no longer cross (geometry.raise with halves and an arrow), or keep Lara away from it.");

        void Add(VectorInt2 position, bool floor)
        {
            List<string>? found = DiagonalStepIssues.Find(room, position, floor) switch
            {
                DiagonalStepIssue.Uneven => uneven,
                DiagonalStepIssue.Crossing => crossing,
                _ => null
            };

            if (found is null)
                return;

            found.Add($"({position.X}, {position.Y}) {(floor ? "floor" : "ceiling")}");
            last = position;
        }

        LevelFinding Finding(List<string> steps, string problem, string advice)
        {
            string more = steps.Count > MaxListed ? $" and {steps.Count - MaxListed} more" : string.Empty;

            return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, uneven.Count + crossing.Count == 1 ? last : null,
                $"The diagonal step of {string.Join(", ", steps.Take(MaxListed))}{more} {problem}", advice);
        }
    }
}
