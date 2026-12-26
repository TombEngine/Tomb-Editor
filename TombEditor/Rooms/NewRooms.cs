#nullable enable

using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Naming;
using TombEditor.Navigation;
using TombEditor.SectorEditing;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Rooms;

/// <summary>Makes empty rooms and copies of rooms in free slots of the level, each as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which gives the step height and announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="navigation">Selects rooms for the user.</param>
/// <param name="settings">The settings, which give the size and the grid of an empty room.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class NewRooms(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    RoomNavigation navigation,
    ISettings settings,
    RoomRebuild roomRebuild)
{
    /// <summary>Makes an empty room.</summary>
    /// <param name="slot">The slot, which must be free.</param>
    /// <param name="select">Whether to select the room.</param>
    public void Make(int slot, bool select = true)
    {
        using var undo = new RoomStructureUndoInstance(history, []);

        int size = settings.Get(GeneralSettings.DefaultNewRoomSize);
        var room = new Room(session.Level, size, size, session.Level.Settings.DefaultAmbientLight, "Room " + slot);

        session.Level.Rooms[slot] = room;
        document.AnnounceRoomListChange();

        if (select)
            navigation.SelectRoom(room);

        if (settings.Get(GeneralSettings.GridNewRoom))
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
        WallGrid.GridSquares(room, area, false, document.IncrementReference);
        roomRebuild.Rebuild(room);
    }

    /// <summary>Copies a room into the first free slot. The copy is not selected.</summary>
    /// <param name="source">The room.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="CommandRefusedException">The level has no free room slot.</exception>
    public Room Copy(Room source)
    {
        FreeRoomSlots.Require(session.Level, 1);

        // The undo removes the copy with its script IDs, and the redo brings back the same room.
        using var undo = new RoomStructureUndoInstance(history, []);

        Room copy = source.Clone(session.Level);

        copy.Name = CopyName.Of(source.Name);
        roomRebuild.Rebuild(copy);
        session.Level.AssignRoomToFree(copy);
        document.AnnounceRoomListChange();
        undo.Push();

        return copy;
    }
}
