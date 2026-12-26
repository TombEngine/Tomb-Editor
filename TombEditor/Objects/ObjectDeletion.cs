#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Deletes objects of the level with the triggers that point at them. It asks nothing.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="removal">Takes the objects out of their rooms.</param>
public sealed class ObjectDeletion(
    LevelSession session,
    EditorUndoManager history,
    ISelectionService selection,
    INotificationService notifications,
    ObjectRemoval removal)
{
    /// <summary>Deletes objects, as one undo step.</summary>
    /// <param name="objects">The objects. A group stands for its members.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; a caller that records it itself passes <see langword="false"/>.</param>
    /// <param name="announceTriggers">Whether the user is told how many triggers went with the objects; a caller that asked the user with that number passes <see langword="false"/>.</param>
    public void Delete(IReadOnlyCollection<ObjectInstance> objects, bool recordUndo = true, bool announceTriggers = true)
    {
        if (objects.Count == 0)
            return;

        int pointingTriggers = announceTriggers ? DeletionNotice.CountForObjects(session.Level, objects) : 0;

        if (recordUndo)
            ObjectsDeletionStep.Capture(history, [.. objects]).Push();

        foreach (ObjectInstance instance in objects)
        {
            if (instance is ObjectGroup group)
            {
                // The group is deselected as a whole, so that no member is selected on the way.
                selection.Forget(group);

                foreach (PositionBasedObjectInstance member in group.ToList())
                    removal.Remove(member);
            }
            else if (instance.Room is not null) // A trigger has no room when the deletion of its target removed it already.
            {
                removal.Remove(instance);
            }
        }

        if (announceTriggers)
            DeletionNotice.Report(notifications, pointingTriggers, inOtherRooms: false, DeletionNotice.CountPointable(objects));
    }
}
