#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;

namespace TombEditor.Rooms;

/// <summary>Makes and deletes the flip room of a room, each as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class FlipRooms(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomRebuild roomRebuild)
{
    /// <summary>Makes the flip room of a room: a copy with the objects that a flip room takes over. It is not locked, also when the room is.</summary>
    /// <param name="room">The room, which has no flip room.</param>
    /// <param name="group">The number of the flip map.</param>
    public void Make(Room room, short group)
    {
        using var undo = new RoomStructureUndoInstance(history, [room]);

        Room flipRoom = RoomCopy.Create(room, session.Level, static instance => instance.CopyToAlternateRooms);

        roomRebuild.Rebuild(flipRoom);
        Add(session.Level, room, flipRoom, group);
        document.AnnounceRoomListChange();

        document.AnnounceRoomPropertiesChange(room);
        document.AnnounceRoomPropertiesChange(flipRoom);

        undo.Push();
    }

    /// <summary>Puts a copy of a room into a level as the flip room of it, without an undo step and without a message.</summary>
    /// <param name="level">The level, which has a free room slot.</param>
    /// <param name="room">The room, which has no flip room.</param>
    /// <param name="flipRoom">The copy.</param>
    /// <param name="group">The number of the flip map.</param>
    internal static void Add(Level level, Room room, Room flipRoom, short group)
    {
        // A locked flip room would keep its room from moving after the room was unlocked.
        flipRoom.Properties.Locked = false;
        flipRoom.Name = room + " (Flipped)";
        level.AssignRoomToFree(flipRoom);

        room.AlternateGroup = group;
        room.AlternateRoom = flipRoom;
        flipRoom.AlternateGroup = group;
        flipRoom.AlternateBaseRoom = room;
    }

    /// <summary>Deletes the flip room of a room without a question. A room without one stays as it is.</summary>
    /// <param name="room">The room, or its flip room.</param>
    public void Delete(Room room)
    {
        room = room.AlternateBaseRoom ?? room;

        if (room.AlternateRoom is not { } flipRoom)
            return;

        using var undo = new RoomStructureUndoInstance(history, [room]);

        if (selection.Room == flipRoom)
            selection.SelectRooms([room]);

        List<Room> roomsWithoutTriggers = session.Level.DeleteRoom(flipRoom);

        room.AlternateRoom = null;
        room.AlternateGroup = -1;

        foreach (Room changed in roomsWithoutTriggers)
        {
            document.AnnounceRoomPropertiesChange(changed);
            document.AnnounceRoomSectorPropertiesChange(changed);
        }

        document.AnnounceRoomListChange();
        document.AnnounceRoomPropertiesChange(room);

        undo.Push();
    }
}
