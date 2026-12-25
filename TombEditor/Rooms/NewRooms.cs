#nullable enable

using TombEditor.Commands;
using TombEditor.Naming;
using TombEditor.SectorEditing;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Makes empty rooms and copies of rooms in free slots of the level, each as one structure step of the undo history.</summary>
/// <param name="editor">The editor whose level gets the rooms, and whose settings give the size and the grid of an empty room.</param>
public sealed class NewRooms(Editor editor)
{
    private readonly RoomRebuild _roomRebuild = new(editor);

    /// <summary>Makes an empty room.</summary>
    /// <param name="slot">The slot, which must be free.</param>
    /// <param name="select">Whether to select the room.</param>
    public void Make(int slot, bool select = true)
    {
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, []);

        int size = editor.Settings.Get(GeneralSettings.DefaultNewRoomSize);
        var room = new Room(editor.Level, size, size, editor.Level.Settings.DefaultAmbientLight, "Room " + slot);

        editor.Level.Rooms[slot] = room;
        editor.RoomListChange();

        if (select)
            editor.SelectRoom(room);

        if (editor.Settings.Get(GeneralSettings.GridNewRoom))
            GridWalls(room, room.LocalArea);

        undo.Push();
    }

    /// <summary>
    /// Divides the walls of an area of a room that is being made in squares (<see cref="WallGrid.GridSquares"/>) and builds its geometry, without an undo step and without the events of a
    /// change: a new room, a dug room and the room of a new level.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors.</param>
    public void GridWalls(Room room, RectangleInt2 area)
    {
        WallGrid.GridSquares(room, area, false, editor.IncrementReference);
        _roomRebuild.Rebuild(room);
    }

    /// <summary>Copies a room into the first free slot. The copy is not selected.</summary>
    /// <param name="source">The room.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="CommandRefusedException">The level has no free room slot.</exception>
    public Room Copy(Room source)
    {
        FreeRoomSlots.Require(editor.Level, 1);

        // The undo removes the copy with its script IDs, and the redo brings back the same room.
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, []);

        Room copy = source.Clone(editor.Level);

        copy.Name = CopyName.Of(source.Name);
        _roomRebuild.Rebuild(copy);
        editor.Level.AssignRoomToFree(copy);
        editor.RoomListChange();
        undo.Push();

        return copy;
    }
}
