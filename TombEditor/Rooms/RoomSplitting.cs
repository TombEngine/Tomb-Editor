#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>Splits rooms, each as one structure step of the undo history.</summary>
/// <param name="editor">The editor whose level holds the rooms.</param>
public sealed class RoomSplitting(Editor editor)
{
    /// <summary>Splits the sectors around an area off a room, and off its flip room.</summary>
    /// <param name="room">The room, or its flip room; the base room is split.</param>
    /// <param name="sectors">The sectors; the split takes one sector more around them, within the room.</param>
    /// <returns>The new room.</returns>
    /// <exception cref="CommandRefusedException">The area is too small, or the level has no free room slot for the new room (two for a room with a flip room).</exception>
    public Room Split(Room room, RectangleInt2 sectors)
    {
        Level level = editor.Level;

        room = room.AlternateBaseRoom ?? room;

        RectangleInt2 area = sectors.Inflate(1).Intersect(room.LocalArea);

        if (area.Width < 2 || area.Height < 2)
            throw new CommandRefusedException("Selected area is not suitable for splitting.", PopupType.Error);

        FreeRoomSlots.Require(level, room.Alternated ? 2 : 1);

        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room]);

        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        Room newRoom = room.Split(level, area);
        int slot = level.AssignRoomToFree(newRoom);

        newRoom.Name = "Room " + slot + " (split from " + room.Name + ")";

        if (room.AlternateRoom is { } flipRoom)
        {
            Room newFlipRoom = flipRoom.Split(level, area, newRoom);

            level.AssignRoomToFree(newFlipRoom);
            newFlipRoom.Name = "Room " + slot + " Split from " + flipRoom.Name + ")";
        }

        changed.Add(room);
        changed.Add(newRoom);
        Room.FixupNeighborPortals(level, [room, newRoom], [room, newRoom], ref changed);
        Parallel.ForEach(changed, editor.Service<RoomRebuild>().Rebuild);

        if ((editor.SelectedRoom == room || editor.SelectedRoom == room.AlternateOpposite) && editor.SelectedSectors.Valid)
            editor.SelectedSectors = SectorSelection.None;

        foreach (Room changedRoom in changed)
        {
            editor.RoomPropertiesChange(changedRoom);
            editor.RoomSectorPropertiesChange(changedRoom);
        }

        editor.RoomListChange();
        undo.Push();

        return newRoom;
    }
}
