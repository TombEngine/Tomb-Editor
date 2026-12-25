#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Selection;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>Deletes objects of the level with the triggers that point at them. It asks nothing.</summary>
/// <param name="editor">The editor.</param>
public sealed class ObjectDeletion(Editor editor)
{
    /// <summary>Deletes objects, as one undo step.</summary>
    /// <param name="objects">The objects. A group stands for its members.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; a caller that records it itself passes <see langword="false"/>.</param>
    /// <param name="announceTriggers">Whether the user is told how many triggers went with the objects; a caller that asked the user with that number passes <see langword="false"/>.</param>
    public void Delete(IReadOnlyCollection<ObjectInstance> objects, bool recordUndo = true, bool announceTriggers = true)
    {
        if (objects.Count == 0)
            return;

        int pointingTriggers = announceTriggers ? DeletionNotice.CountForObjects(editor.Level, objects) : 0;

        if (recordUndo)
            ObjectsDeletionStep.Capture(editor.UndoManager, [.. objects]).Push();

        var removal = editor.Service<ObjectRemoval>();

        foreach (ObjectInstance instance in objects)
        {
            if (instance is ObjectGroup group)
            {
                // The group is deselected as a whole, so that no member is selected on the way.
                editor.Service<ISelectionService>().Forget(group);

                foreach (PositionBasedObjectInstance member in group.ToList())
                    removal.Remove(member);
            }
            else if (instance.Room is not null) // A trigger has no room when the deletion of its target removed it already.
            {
                removal.Remove(instance);
            }
        }

        if (announceTriggers)
            DeletionNotice.Report(editor, pointingTriggers, inOtherRooms: false, DeletionNotice.CountPointable(objects));
    }
}
