#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Joins the changes of work that goes on, such as a stroke or a run of a command, to those that it has made before.
/// </summary>
internal static class UndoStepJoin
{
    /// <summary>
    /// Adds the changes at the end. When nothing but sectors changed since the sectors of a room were copied, that copy brings back everything, so no other one of the room is taken in.
    /// </summary>
    /// <param name="steps">What undoes the changes before, the oldest first.</param>
    /// <param name="added">What undoes the new changes, the oldest first. The list stays as it is.</param>
    public static void Append(List<List<UndoRedoInstance>> steps, IReadOnlyList<List<UndoRedoInstance>> added)
    {
        foreach (List<UndoRedoInstance> step in added)
        {
            if (steps is [.., var newest] && GetCopies(newest) is { } older && GetCopies(step) is { } newer)
                steps[^1] = Join(newest, older, newer);
            else
                steps.Add(step);
        }
    }

    private static List<UndoRedoInstance> Join(List<UndoRedoInstance> step, IReadOnlyList<GeometryUndoInstance> older, IReadOnlyList<GeometryUndoInstance> newer)
    {
        GeometryUndoInstance[] missing = [.. newer.Where(copy => older.All(other => other.Room != copy.Room))];

        // Rooms that were changed by turns come back together, because their single steps would no longer pass through the shapes that were there.
        return missing.Length == 0 && step.Count == 1 ? step : [new RoomsGeometryUndoInstance(older[0].Parent, [.. older, .. missing])];
    }

    // The copies of rooms that a step consists of, or null when it undoes anything else.
    private static IReadOnlyList<GeometryUndoInstance>? GetCopies(List<UndoRedoInstance> step)
    {
        if (step is [RoomsGeometryUndoInstance rooms])
            return rooms.Copies;

        GeometryUndoInstance[] copies = [.. step.OfType<GeometryUndoInstance>()];

        return copies.Length > 0 && copies.Length == step.Count ? copies : null;
    }
}
