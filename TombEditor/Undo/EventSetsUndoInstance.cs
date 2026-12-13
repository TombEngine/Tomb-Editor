#nullable enable

using System.Linq;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// Undoes a change of the event sets of a level: the event set editor session or the deletion of an event set.
/// The instance restores a snapshot that was captured before the change and hands out a redo instance that holds
/// the state at the moment of the undo.
/// </summary>
public class EventSetsUndoInstance : EditorUndoRedoInstance
{
    private readonly EventSetsSnapshot _snapshot;

    public EventSetsUndoInstance(EditorUndoManager parent, EventSetsSnapshot snapshot) : base(parent, null)
    {
        _snapshot = snapshot;

        UndoAction = () =>
        {
            var editor = Parent.Editor;
            var changedVolumes = _snapshot.Restore(editor.Level);

            foreach (var volume in changedVolumes.Where(volume => volume.Room is not null))
                editor.ObjectChange(volume, ObjectChangeType.Change);

            editor.EventSetsChange();
        };

        RedoInstance = () => new EventSetsUndoInstance(Parent, EventSetsSnapshot.Capture(Parent.Editor.Level));
    }
}
