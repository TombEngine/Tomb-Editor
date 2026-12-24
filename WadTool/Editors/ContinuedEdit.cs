#nullable enable

using System;
using TombLib.Utils;

namespace WadTool.Editors;

/// <summary>Joins the changes of one edit, such as the numbers that are typed in a field or the moves of a drag, into one undo step.</summary>
public sealed class ContinuedEdit
{
    private readonly UndoManager _undoManager;
    private object? _subject;

    /// <summary>Initializes a new instance of the <see cref="ContinuedEdit"/> class.</summary>
    /// <param name="undoManager">The undo stack that gets the steps. Every other change of it, also an undo, ends the edit.</param>
    public ContinuedEdit(UndoManager undoManager)
    {
        _undoManager = undoManager;
        _undoManager.UndoStackChanged += (_, _) => End();
    }

    /// <summary>Finds out whether an edit goes on, so that its next change needs no step.</summary>
    /// <param name="subject">What is edited, for example the name of a field.</param>
    /// <returns><see langword="true"/> when it was edited last and the edit did not end.</returns>
    public bool Is(object subject) => subject.Equals(_subject);

    /// <summary>Pushes the undo step of an edit before its first change, and nothing before the next ones.</summary>
    /// <param name="subject">What is edited.</param>
    /// <param name="createStep">Makes the step, which holds the state before the change.</param>
    public void Push(object subject, Func<UndoRedoInstance> createStep)
    {
        if (Is(subject))
            return;

        _undoManager.Push(createStep());
        _subject = subject;
    }

    /// <summary>Ends the edit, so that the next change is a step of its own.</summary>
    public void End() => _subject = null;
}
