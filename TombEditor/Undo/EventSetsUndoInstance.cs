#nullable enable

using System.Linq;
using TombEditor.Documents;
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
            var changedVolumes = _snapshot.Restore(Parent.Level);

            foreach (var volume in changedVolumes.Where(volume => volume.Room is not null))
                Parent.Document.AnnounceObjectChange(volume, ObjectChangeType.Change);

            Parent.Document.AnnounceEventSetsChange();
        };

        RedoInstance = () => new EventSetsUndoInstance(Parent, EventSetsSnapshot.Capture(Parent.Level));
    }
}
