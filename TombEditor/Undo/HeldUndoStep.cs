#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// An undo step that is still being made, by work that the user can cancel as a whole. It is the owner of the changes that <see cref="EditorUndoManager.RunWhole"/> makes for that work.
/// </summary>
/// <param name="title">The title of the step.</param>
internal sealed class HeldUndoStep(string title)
{
    // Whoever made the step can keep it for long, and the changes know the level.
    private List<List<UndoRedoInstance>>? _steps = [];

    /// <summary>Gets the title of the step.</summary>
    public string Title => title;

    /// <summary>
    /// Gets a value indicating whether the step takes more changes. It does until it is released or taken back, something else changes or saves the level or blocks undo, or the level goes away.
    /// </summary>
    public bool IsOpen => _steps is not null;

    /// <summary>Gets a value indicating whether the step has taken in a change. It stays so when the step ends.</summary>
    public bool HasChanges { get; private set; }

    /// <summary>Gets the id of the extension that made all the changes, or <see langword="null"/> when there is no such one.</summary>
    public string? Author { get; private set; }

    /// <summary>Takes in changes (<see cref="UndoStepJoin"/>).</summary>
    /// <param name="steps">What undoes them, the oldest first.</param>
    /// <param name="author">The id of the extension that made them, or <see langword="null"/>.</param>
    /// <exception cref="InvalidOperationException">The step has ended.</exception>
    internal void Add(List<List<UndoRedoInstance>> steps, string? author)
    {
        if (_steps is null)
            throw new InvalidOperationException("The step takes no more changes.");

        UndoStepJoin.Append(_steps, steps);
        Author = !HasChanges || Author == author ? author : null;
        HasChanges |= steps.Count > 0;
    }

    /// <summary>Ends the step and lets go of its changes.</summary>
    /// <returns>What undoes the changes, the oldest first, or <see langword="null"/> when the step has ended already.</returns>
    internal List<List<UndoRedoInstance>>? End()
    {
        List<List<UndoRedoInstance>>? steps = _steps;

        _steps = null;

        return steps;
    }
}
