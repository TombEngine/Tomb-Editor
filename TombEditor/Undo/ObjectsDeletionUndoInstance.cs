#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undo and redo for deleting objects and triggers in one step. Create it before the deletion with <see cref="Capture"/>: the undo puts the
/// objects back at their old indexes and brings back the triggers that were deleted (the selected ones and the ones that pointed at the
/// objects through their target, timer or extra) at their old places in the trigger lists of the sectors; the redo deletes them again.
/// Several objects come back in their old order.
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

        // A delete (the redo) is refused when a trigger that the step does not know points at one of its objects (as its target, timer or extra):
        // it would be left dangling.
        Valid = () => _removed
            ? _record.CanRestore(Parent.Editor.Level)
            : _record.AllPresent() && !_record.IsPointedAtByOtherTriggers(Parent.Editor.Level);
        UndoAction = _removed ? Restore : Delete;
        RedoInstance = () => new ObjectsDeletionUndoInstance(Parent, _record, !_removed);
    }

    /// <summary>
    /// Gets the number of triggers that the deletion removes besides the triggers that were given: the ones that point at a deleted object.
    /// </summary>
    public int PointingTriggerCount => _record.PointingTriggerCount;

    /// <summary>
    /// Gets the number of recorded objects that a trigger can point at.
    /// </summary>
    public int ObjectCount => _record.ObjectCount;

    /// <summary>
    /// Gets the number of objects and triggers that the deletion removes.
    /// </summary>
    internal int DeletedCount => _record.Count;

    /// <summary>
    /// Gets the rooms that the deleted objects and triggers were part of.
    /// </summary>
    internal IEnumerable<Room> DeletedFrom => _record.Rooms;

    /// <summary>
    /// Records the objects (the children of a group instead of the group) and triggers among the given instances, which must still be
    /// part of their rooms. Returns <see langword="null"/> if there is none.
    /// </summary>
    public static ObjectsDeletionUndoInstance? Capture(EditorUndoManager parent, IEnumerable<ObjectInstance> instances)
        => Capture(parent, instances, null);

    /// <summary>
    /// Records a trigger that is still part of its room, so that the undo of the record brings it back after it was deleted: the redo of the
    /// step that created the trigger.
    /// </summary>
    internal static ObjectsDeletionUndoInstance Capture(EditorUndoManager parent, TriggerInstance trigger)
        => new(parent, ObjectDeletionRecord.Capture(parent.Editor.Level, [], [trigger]), removed: true);

    /// <summary>
    /// Records like <see cref="Capture(EditorUndoManager, IEnumerable{ObjectInstance})"/>, and makes the record a member of a group of records
    /// that are undone as one step: the undo of a record accepts what the other records of the group bring back.
    /// </summary>
    internal static ObjectsDeletionUndoInstance? Capture(EditorUndoManager parent, IEnumerable<ObjectInstance> instances, ObjectDeletionGroup? deletionGroup)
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

        var record = ObjectDeletionRecord.Capture(parent.Editor.Level, objects, triggers);

        if (deletionGroup is not null)
            record.JoinGroup(deletionGroup);

        return new ObjectsDeletionUndoInstance(parent, record, removed: true);
    }

    // The editor drops a deleted item from a selected group when the remove event arrives, and clears a group that ends up empty. It never drops
    // other members (lights, imported geometry), so the selection is cleared first if the selected object is deleted or a group holds such a member.
    private bool ClearsSelection(ObjectInstance selected)
        => _record.Contains(selected) || (selected is ObjectGroup group && group.Any(member => member is not ItemInstance && _record.Contains(member)));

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

        if (editor.SelectedObject is { } selected && ClearsSelection(selected))
            editor.SelectedObject = null;

        _record.Delete(editor);
    }
}
