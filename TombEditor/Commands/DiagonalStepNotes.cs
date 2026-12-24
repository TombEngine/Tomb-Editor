#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;

namespace TombEditor.Commands;

/// <summary>
/// What an agent is told after an edit about the diagonal steps that the collision of the engine does not hold as they are drawn (<see cref="DiagonalStepIssues"/>). The edit itself is made: the
/// engine of a level can change, and Lara may never get there.
/// </summary>
internal static class DiagonalStepNotes
{
    private const int MaxListed = 8;

    /// <summary>Describes the diagonal steps of the sectors of an edit.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <returns>A note for each issue, or <see langword="null"/> when the engine holds every step.</returns>
    public static IReadOnlyList<string>? Of(Room room, SectorRegion region)
    {
        ILookup<DiagonalStepIssue, string> found = region.SectorsWidened()
            .SelectMany(static position => new[] { (Position: position, Floor: true), (Position: position, Floor: false) })
            .Select(step => (step.Position, step.Floor, Issue: DiagonalStepIssues.Find(room, step.Position, step.Floor)))
            .ToLookup(static step => step.Issue, static step => $"({step.Position.X}, {step.Position.Y}) {(step.Floor ? "floor" : "ceiling")}");

        string engine = room.Level.Settings.Engine.Name;
        var notes = new List<string>();

        if (found.Contains(DiagonalStepIssue.Uneven))
        {
            notes.Add($"The diagonal step of {Listed(found[DiagonalStepIssue.Uneven])} is a different height at the two ends of the diagonal. {engine} knows one step for both ends, so Lara "
                + "stands at another height than the drawn one there.");
        }

        if (found.Contains(DiagonalStepIssue.Crossing))
        {
            notes.Add($"The two halves of the diagonal step of {Listed(found[DiagonalStepIssue.Crossing])} cross. The collision of {engine} does not hold such a step, so Lara can stand at a "
                + "wrong height or walk through it.");
        }

        if (found.Contains(DiagonalStepIssue.OneSlope))
        {
            notes.Add($"The ghost block of {Listed(found[DiagonalStepIssue.OneSlope])} has a diagonal. {engine} writes one slope for a whole floor or ceiling, so the two halves are not in the "
                + "collision and a wall half is not solid.");
        }

        if (found.Contains(DiagonalStepIssue.ReplacedDiagonal))
        {
            notes.Add($"The ghost block of {Listed(found[DiagonalStepIssue.ReplacedDiagonal])} has its diagonal along the other line than the drawn fold or step. The collision has one diagonal, "
                + "which is the one of the ghost block, so the drawn one is not in it.");
        }

        return notes.Count > 0 ? notes : null;
    }

    /// <summary>Describes what the collision does not hold of the diagonal of a ghost block.</summary>
    /// <param name="ghostBlock">The ghost block.</param>
    /// <returns>A note for each issue, or <see langword="null"/> when the ghost block has no diagonal or the engine holds it.</returns>
    public static IReadOnlyList<string>? Of(GhostBlockInstance ghostBlock)
    {
        if (!ghostBlock.HasDiagonal || ghostBlock.Room is not { } room)
            return null;

        if (ghostBlock.Sector.IsAnyWall)
            return ["The sector of the ghost block is a drawn wall, which stands in place of the diagonal of the ghost block. The diagonal is kept for when the wall is removed."];

        return Of(room, new SectorRegion(ghostBlock.Area));
    }

    private static string Listed(IEnumerable<string> steps)
    {
        string[] all = [.. steps];

        return string.Join(", ", all.Take(MaxListed)) + (all.Length > MaxListed ? $" and {all.Length - MaxListed} more" : string.Empty);
    }
}
