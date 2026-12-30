#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;

namespace TombEditor.Rooms;

/// <summary>Splits rooms, each as one structure step of the undo history.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class RoomSplitting(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    RoomRebuild roomRebuild)
{
    /// <summary>Splits the sectors around an area off a room, and off its flip room.</summary>
    /// <param name="room">The room, or its flip room; the base room is split.</param>
    /// <param name="sectors">The sectors; the split takes one sector more around them, within the room.</param>
    /// <returns>The new room.</returns>
    /// <exception cref="CommandRefusedException">The area is too small, or the level has no free room slot for the new room (two for a room with a flip room).</exception>
    public Room Split(Room room, RectangleInt2 sectors)
    {
        Level level = session.Level;

        room = room.AlternateBaseRoom ?? room;

        RectangleInt2 area = sectors.Inflate(1).Intersect(room.LocalArea);

        if (area.Width < 2 || area.Height < 2)
            throw new CommandRefusedException("Selected area is not suitable for splitting.", PopupType.Error);

        FreeRoomSlots.Require(level, room.Alternated ? 2 : 1);

        using var undo = new RoomStructureUndoInstance(history, [room]);

        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        Room newRoom = RoomSplit.Split(room, level, area);
        int slot = level.AssignRoomToFree(newRoom);

        newRoom.Name = "Room " + slot + " (split from " + room.Name + ")";

        if (room.AlternateRoom is { } flipRoom)
        {
            Room newFlipRoom = RoomSplit.Split(flipRoom, level, area, newRoom);

            level.AssignRoomToFree(newFlipRoom);
            newFlipRoom.Name = "Room " + slot + " Split from " + flipRoom.Name + ")";
        }

        changed.Add(room);
        changed.Add(newRoom);
        NeighborPortals.Fixup(level, [room, newRoom], [room, newRoom], ref changed);
        Parallel.ForEach(changed, roomRebuild.Rebuild);

        if ((selection.Room == room || selection.Room == room.AlternateOpposite) && selection.Sectors.Valid)
            selection.SelectSectors(SectorSelection.None);

        foreach (Room changedRoom in changed)
        {
            document.AnnounceRoomGeometryChange(changedRoom);
            document.AnnounceRoomPropertiesChange(changedRoom);
            document.AnnounceRoomSectorPropertiesChange(changedRoom);
        }

        document.AnnounceRoomListChange();
        undo.Push();

        return newRoom;
    }
}
