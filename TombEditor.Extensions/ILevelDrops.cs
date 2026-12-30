using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Files that the user drops on the 3D view and that the editor itself can do nothing with.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// Levels, wads, pictures and models stay with the editor, also when they are dropped together with files for an extension.
/// </remarks>
/// <example>
/// Changes the floor of a room after a table of heights, as one undo step:
/// <code>
/// drops.Add([".csv"], drop =&gt; drop.Point is { } point
///     ? edits.RunGroupAsync("Heights from a table", () =&gt; ReadHeightsAsync(drop.Files[0], point.Room))
///     : Task.CompletedTask);
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Tools)]
public interface ILevelDrops
{
    /// <summary>Takes the files of some kinds from now on.</summary>
    /// <param name="fileExtensions">The ends of the file names with their dot, such as <c>.csv</c>. Capital and small letters are the same.</param>
    /// <param name="handler">
    /// Gets the files of these kinds that were dropped together, on the UI thread, soon after the drop. Nothing waits for it, and it belongs to no command: each edit is an undo step unless
    /// <see cref="ILevelEdits.RunGroupAsync"/> puts them together. When it fails, the user is told.
    /// </param>
    /// <exception cref="ArgumentException">There is no kind, one does not begin with a dot, or the editor opens that kind itself.</exception>
    /// <remarks>When several extensions take the same kind, the first one that added it gets the files.</remarks>
    void Add(IReadOnlyCollection<string> fileExtensions, Func<FileDrop, Task> handler);
}

/// <summary>
/// Files that were dropped on the 3D view.
/// </summary>
/// <param name="Files">The full paths, in the order that the other program gave them.</param>
/// <param name="Point">What was under the mouse, or <see langword="null"/> beside the rooms and while no level is open.</param>
[Experimental(ExperimentalTypes.Tools)]
public sealed record FileDrop(IReadOnlyList<string> Files, ToolPoint? Point);
