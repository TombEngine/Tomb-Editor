#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>Puts triggers on the sectors of a room.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
public sealed class TriggerPlacing(LevelSession session, ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Puts triggers on an area, as one undo step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the room.</param>
    /// <param name="triggers">The triggers, which get this area.</param>
    public void Place(Room room, RectangleInt2 area, IReadOnlyList<TriggerInstance> triggers)
    {
        foreach (TriggerInstance trigger in triggers)
        {
            trigger.Area = area;
            room.AddObject(session.Level, trigger);
        }

        // First of all, because a listener can fail, and the step is what takes the triggers back.
        history.PushSectorObjectCreated([.. triggers]);

        foreach (TriggerInstance trigger in triggers)
            document.AnnounceObjectChange(trigger, ObjectChangeType.Add);

        document.AnnounceRoomSectorPropertiesChange(room);
    }
}
