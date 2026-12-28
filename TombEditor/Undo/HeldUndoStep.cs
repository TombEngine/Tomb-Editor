#nullable enable

using System.Collections.Generic;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// An undo step that is still being made, by work that the user can cancel as a whole. It is the owner of the changes that <see cref="EditorUndoManager.RunWhole"/> makes for that work.
/// </summary>
/// <param name="title">The title of the step.</param>
internal sealed class HeldUndoStep(string title)
{
    /// <summary>Gets the title of the step.</summary>
    public string Title => title;

    /// <summary>
    /// Gets a value indicating whether the step takes more changes. It does until it is released or taken back, something else changes the level, or the level goes away.
    /// </summary>
    public bool IsOpen { get; internal set; } = true;

    /// <summary>Gets a value indicating whether the step has taken in a change.</summary>
    public bool HasChanges => Steps.Count > 0;

    /// <summary>Gets what undoes the changes, the oldest first.</summary>
    internal List<List<UndoRedoInstance>> Steps { get; } = [];
}
