#nullable enable

using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undo and redo for deleting a trigger. Create it before the trigger is deleted (<c>removed</c> is <see langword="true"/>:
/// the undo brings the trigger back, at its old place in the trigger list of each sector); its redo deletes the trigger again.
/// </summary>
public sealed class TriggerRemovalUndoInstance : EditorUndoRedoInstance
{
    private readonly TriggerInstance _trigger;
    private readonly bool _removed;
    private readonly ObjectDeletionRecord? _record;

    /// <summary>
    /// Records the trigger. <paramref name="removed"/> tells that the entry is for a deletion (its undo restores the trigger),
    /// not for the redo of one (its undo deletes the trigger).
    /// </summary>
    public TriggerRemovalUndoInstance(EditorUndoManager parent, TriggerInstance trigger, bool removed = true)
        : base(parent, trigger.Room)
    {
        _trigger = trigger;
        _removed = removed;

        // The trigger is still in its room when the entry is created, before a deletion or before the undo of a creation.
        if (trigger.Room is not null)
            _record = ObjectDeletionRecord.Capture(trigger);

        Valid = () => _removed
            ? _trigger.Room is null && _record is not null && _record.CanRestore(Parent.Editor.Level)
            : _trigger.Room is { ExistsInLevel: true };

        UndoAction = () =>
        {
            if (_removed)
                _record?.Restore(Parent.Editor);
            else
                EditorActions.DeleteObjectWithoutUpdate(_trigger);
        };

        RedoInstance = () => new TriggerRemovalUndoInstance(Parent, _trigger, !_removed);
    }
}
