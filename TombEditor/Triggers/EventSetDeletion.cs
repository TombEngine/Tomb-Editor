#nullable enable

using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>Deletes event sets of the level.</summary>
/// <param name="editor">The editor.</param>
public sealed class EventSetDeletion(Editor editor)
{
    /// <summary>Deletes an event set. The volumes that ran it run none.</summary>
    /// <param name="eventSet">The event set, or <see langword="null"/> for none, which changes nothing.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; the event set editor passes <see langword="false"/>, because its whole session is one step.</param>
    public void Delete(EventSet? eventSet, bool recordUndo = true)
    {
        if (eventSet is null)
            return;

        EventSetsSnapshot? before = recordUndo ? EventSetsSnapshot.Capture(editor.Level) : null;

        // A set is in one of the two lists.
        if (!editor.Level.Settings.GlobalEventSets.Remove(eventSet) && editor.Level.Settings.VolumeEventSets.Remove(eventSet))
        {
            foreach (VolumeInstance volume in editor.Level.GetAllObjects().OfType<VolumeInstance>().Where(volume => volume.EventSet == eventSet))
            {
                volume.EventSet = null;
                editor.ObjectChange(volume, ObjectChangeType.Change);
            }
        }

        if (before is not null)
            editor.UndoManager.PushEventSetsChanged(before);
    }
}
