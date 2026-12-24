#nullable enable

using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>The names of the rooms.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomNames(Editor editor)
{
    /// <summary>Renames a room. The name that the room has is no undo step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="name">The new name.</param>
    public void Rename(Room room, string name)
    {
        if (room.Name == name)
            return;

        editor.UndoManager.PushRoomNameChanged(room);

        room.Name = name;
        editor.RoomPropertiesChange(room);
        editor.RoomListChange();
    }
}
