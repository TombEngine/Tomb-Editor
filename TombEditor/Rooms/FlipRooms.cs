#nullable enable

using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Makes and deletes the flip room of a room, each as one structure step of the undo history.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class FlipRooms(Editor editor)
{
    /// <summary>Makes the flip room of a room: a copy with the objects that a flip room takes over. It is not locked, also when the room is.</summary>
    /// <param name="room">The room, which has no flip room.</param>
    /// <param name="group">The number of the flip map.</param>
    public void Make(Room room, short group)
    {
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room]);

        Room flipRoom = room.Clone(editor.Level, static instance => instance.CopyToAlternateRooms);

        // A locked flip room would keep its room from moving after the room was unlocked.
        flipRoom.Properties.Locked = false;
        flipRoom.Name = room + " (Flipped)";
        editor.Service<RoomRebuild>().Rebuild(flipRoom);

        editor.Level.AssignRoomToFree(flipRoom);
        editor.RoomListChange();

        room.AlternateGroup = group;
        room.AlternateRoom = flipRoom;
        flipRoom.AlternateGroup = group;
        flipRoom.AlternateBaseRoom = room;

        editor.RoomPropertiesChange(room);
        editor.RoomPropertiesChange(flipRoom);

        undo.Push();
    }

    /// <summary>Deletes the flip room of a room without a question. A room without one stays as it is.</summary>
    /// <param name="room">The room, or its flip room.</param>
    public void Delete(Room room)
    {
        room = room.AlternateBaseRoom ?? room;

        if (room.AlternateRoom is not { } flipRoom)
            return;

        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room]);

        if (editor.SelectedRoom == flipRoom)
            editor.SelectedRoom = room;

        List<Room> roomsWithoutTriggers = editor.Level.DeleteRoom(flipRoom);

        room.AlternateRoom = null;
        room.AlternateGroup = -1;

        foreach (Room changed in roomsWithoutTriggers)
        {
            editor.RoomPropertiesChange(changed);
            editor.RoomSectorPropertiesChange(changed);
        }

        editor.RoomListChange();
        editor.RoomPropertiesChange(room);

        undo.Push();
    }
}
