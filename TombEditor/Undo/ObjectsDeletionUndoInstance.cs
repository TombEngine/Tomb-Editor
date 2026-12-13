#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undo and redo for deleting objects and triggers in one step. Create it before the deletion with <see cref="Capture"/>: the undo puts the
/// objects back at their old indexes and brings back the triggers that were deleted (the selected ones and the ones that pointed at the
/// objects) at their old places in the trigger lists of the sectors; the redo deletes them again. Several objects come back in their old order.
/// </summary>
public sealed class ObjectsDeletionUndoInstance : EditorUndoRedoInstance
{
    private readonly ObjectDeletionRecord _record;
    private readonly bool _removed;

    private ObjectsDeletionUndoInstance(EditorUndoManager parent, ObjectDeletionRecord record, bool removed)
        : base(parent, null)
    {
        _record = record;
        _removed = removed;

        Valid = () => _removed ? _record.CanRestore(Parent.Editor.Level) : _record.AllPresent();
        UndoAction = _removed ? Restore : Delete;
        RedoInstance = () => new ObjectsDeletionUndoInstance(Parent, _record, !_removed);
    }

    /// <summary>
    /// Records the objects (the children of a group instead of the group) and triggers among the given instances, which must still be
    /// part of their rooms. Returns <see langword="null"/> if there is none.
    /// </summary>
    public static ObjectsDeletionUndoInstance? Capture(EditorUndoManager parent, IEnumerable<ObjectInstance> instances)
    {
        var objects = new List<PositionBasedObjectInstance>();
        var triggers = new List<TriggerInstance>();

        foreach (var instance in instances)
        {
            switch (instance)
            {
                case ObjectGroup group:
                    objects.AddRange(group);
                    break;

                case PositionBasedObjectInstance positionBased:
                    objects.Add(positionBased);
                    break;

                case TriggerInstance trigger:
                    triggers.Add(trigger);
                    break;
            }
        }

        if (objects.Count == 0 && triggers.Count == 0)
            return null;

        return new ObjectsDeletionUndoInstance(parent, ObjectDeletionRecord.Capture(parent.Editor.Level, objects, triggers), removed: true);
    }

    private void Restore()
    {
        var editor = Parent.Editor;
        var restored = _record.Restore(editor);

        foreach (var instance in restored)
        {
            EditorActions.RebuildLightsForObject(instance);
            editor.ObjectChange(instance, ObjectChangeType.Change);
        }

        if (restored.Count > 0)
            editor.SelectedObject = restored[^1];
    }

    /// <summary>
    /// Deletes the recorded objects and triggers now, as one batch. This is what the redo does, and what a caller that records the
    /// objects first does for the first time. A selection that holds a deleted object is cleared.
    /// </summary>
    public void Delete()
    {
        var editor = Parent.Editor;

        if (editor.SelectedObject is { } selected && (_record.Contains(selected) || (selected is ObjectGroup group && group.Any(_record.Contains))))
            editor.SelectedObject = null;

        _record.Delete(editor);
    }
}
