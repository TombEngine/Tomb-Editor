#nullable enable

using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>Deletes event sets of the level.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
public sealed class EventSetDeletion(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Deletes an event set. The volumes that ran it run none.</summary>
    /// <param name="eventSet">The event set, or <see langword="null"/> for none, which changes nothing.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; the event set editor passes <see langword="false"/>, because its whole session is one step.</param>
    public void Delete(EventSet? eventSet, bool recordUndo = true)
    {
        if (eventSet is null)
            return;

        EventSetsSnapshot? before = recordUndo ? EventSetsSnapshot.Capture(session.Level) : null;

        // A set is in one of the two lists.
        if (!session.Level.Settings.GlobalEventSets.Remove(eventSet) && session.Level.Settings.VolumeEventSets.Remove(eventSet))
        {
            foreach (VolumeInstance volume in session.Level.GetAllObjects().OfType<VolumeInstance>().Where(volume => volume.EventSet == eventSet))
            {
                volume.EventSet = null;
                document.AnnounceObjectChange(volume, ObjectChangeType.Change);
            }
        }

        if (before is not null)
            history.PushEventSetsChanged(before);
    }
}
