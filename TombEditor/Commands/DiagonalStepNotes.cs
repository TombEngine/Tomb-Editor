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
        string engine = room.Level.Settings.Engine.Name;

        string[] notes =
        [
            .. region.Intersect(room.LocalArea).SectorsWidened()
                .SelectMany(static position => new[] { (Position: position, Floor: true), (Position: position, Floor: false) })
                .GroupBy(step => DiagonalStepIssues.Find(room, step.Position, step.Floor))
                .Where(static steps => steps.Key != DiagonalStepIssue.None)
                .OrderByDescending(static steps => steps.Key)
                .Select(steps => DiagonalStepTexts.Describe(steps.Key, [.. steps], MaxListed, engine))
        ];

        return notes.Length > 0 ? notes : null;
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
}
