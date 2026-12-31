#nullable enable

using TombEditor.Documents;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>The names of the rooms.</summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
public sealed class RoomNames(ILevelDocument document, EditorUndoManager history)
{
    /// <summary>Renames a room. The name that the room has is no undo step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="name">The new name.</param>
    public void Rename(Room room, string name)
    {
        if (room.Name == name)
            return;

        var undo = new RoomNameUndoInstance(history, room);

        // The history of the level has the new name.
        room.Name = name;
        history.Push(undo);
        document.AnnounceRoomPropertiesChange(room);
        document.AnnounceRoomListChange();
    }
}
