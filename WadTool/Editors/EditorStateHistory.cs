#nullable enable

using System;
using TombLib.Utils;

namespace WadTool.Editors;

/// <summary>
/// The undo steps of an editor whose state is small: a step is the state before a change. The editor reports a change after it was made, and the states before and after are compared, so an
/// action that changed nothing leaves no step.
/// </summary>
/// <typeparam name="TState">
/// The state. It never changes, it equals another state when the content is the same, and it shares the large parts, such as meshes and images, with the editor. The selection belongs to it
/// but does not count when two states are compared.
/// </typeparam>
public sealed class EditorStateHistory<TState> : EditorHistory
    where TState : class, IEquatable<TState>
{
    private readonly UndoManager _undoManager;
    private readonly Func<TState> _take;
    private readonly Action<TState> _restore;

    // The state after the last change, or null before the editor shows its object and while a step is played.
    private TState? _current;

    /// <summary>Initializes a new instance of the <see cref="EditorStateHistory{TState}"/> class.</summary>
    /// <param name="undoManager">The undo stack of the editor.</param>
    /// <param name="take">Takes the state that the editor has now.</param>
    /// <param name="restore">Puts a state into the editor.</param>
    public EditorStateHistory(UndoManager undoManager, Func<TState> take, Action<TState> restore)
        : base(undoManager)
    {
        _undoManager = undoManager;
        _take = take;
        _restore = restore;
    }

    /// <summary>Starts to record. What the editor did before belongs to no step.</summary>
    public void Start()
        => _current = _take();

    /// <summary>Records a step when something changed since the last call.</summary>
    /// <param name="subject">What is edited, when the changes of it join until the edit ends: a field that is typed in or a drag. <see langword="null"/> for an action that is a step alone.</param>
    public void Commit(object? subject = null)
    {
        if (_current is not { } before)
            return;

        TState after = _take();

        if (after.Equals(before))
            return;

        _current = after;

        if (subject is null)
            _undoManager.Push(new Step(this, before));
        else
            Edit.Push(subject, () => new Step(this, before));
    }

    /// <summary>Remembers another selection, which the undo of the next change brings back.</summary>
    public void NoteSelection()
    {
        // A selection that moves in the middle of a change is the one after it.
        if (_current is not null && _take() is { } now && now.Equals(_current))
            _current = now;
    }

    private void Restore(TState state)
    {
        _current = null;

        try
        {
            _restore(state);
        }
        finally
        {
            _current = _take();
        }
    }

    private sealed class Step : UndoRedoInstance
    {
        public Step(EditorStateHistory<TState> history, TState state)
        {
            UndoAction = () => history.Restore(state);
            RedoInstance = () => new Step(history, history._take());
        }
    }
}
