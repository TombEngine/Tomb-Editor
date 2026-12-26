#nullable enable

using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>Puts triggers on the sectors of a room.</summary>
/// <param name="editor">The editor.</param>
public sealed class TriggerPlacing(Editor editor)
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
            room.AddObject(editor.Level, trigger);
            editor.ObjectChange(trigger, ObjectChangeType.Add);
        }

        editor.RoomSectorPropertiesChange(room);
        editor.UndoManager.PushSectorObjectCreated([.. triggers]);
    }
}
