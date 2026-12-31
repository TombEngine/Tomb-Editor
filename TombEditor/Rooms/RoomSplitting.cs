#nullable enable

using System;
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
    /// <summary>Gets the area that a split takes: one sector more around the sectors, within the room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sectors">The sectors.</param>
    /// <returns>The area, or <see langword="null"/> when it is too small.</returns>
    public static RectangleInt2? GetArea(Room room, RectangleInt2 sectors)
        => sectors.Inflate(1).Intersect(room.LocalArea) is { Width: >= 2, Height: >= 2 } area ? area : null;

    /// <summary>Splits the sectors around an area off a room, and off its flip room.</summary>
    /// <param name="room">The room, or its flip room; the base room is split.</param>
    /// <param name="sectors">The sectors; the split takes one sector more around them, within the room.</param>
    /// <param name="keepsView">Whether the sectors that the room keeps stay selected; otherwise none are selected in it afterwards.</param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block that a copy takes the place of (<see cref="RoomSplit.Split"/>).</param>
    /// <returns>The new room.</returns>
    /// <exception cref="CommandRefusedException">The area is too small, or the level has no free room slot for the new room (two for a room with a flip room).</exception>
    public Room Split(Room room, RectangleInt2 sectors, bool keepsView = false, Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        Level level = session.Level;

        room = room.AlternateBaseRoom ?? room;

        RectangleInt2 area = GetArea(room, sectors) ?? throw new CommandRefusedException("Selected area is not suitable for splitting.", PopupType.Error);

        FreeRoomSlots.Require(level, room.Alternated ? 2 : 1);

        using var undo = new RoomStructureUndoInstance(history, [room]);

        HashSet<Room> changed = [.. room.Portals.Select(static portal => portal.AdjoiningRoom)];

        VectorInt2 place = room.SectorPos;
        Room newRoom = RoomSplit.Split(room, level, area, replaced: replaced);
        int slot = level.AssignRoomToFree(newRoom);

        newRoom.Name = "Room " + slot + " (split from " + room.Name + ")";

        if (room.AlternateRoom is { } flipRoom)
        {
            Room newFlipRoom = RoomSplit.Split(flipRoom, level, area, newRoom, replaced);

            level.AssignRoomToFree(newFlipRoom);
            newFlipRoom.Name = "Room " + slot + " (split from " + flipRoom.Name + ")";
        }

        changed.Add(room);
        changed.Add(newRoom);
        NeighborPortals.Fixup(level, [room, newRoom], [room, newRoom], ref changed, replaced);
        Parallel.ForEach(changed, roomRebuild.Rebuild);

        if (keepsView)
            SelectionFollow.Follow(selection, room.Versions.ToDictionary(static version => version), (_, region) => region.Translate(place - room.SectorPos));
        else if ((selection.Room == room || selection.Room == room.AlternateOpposite) && selection.Sectors.Valid)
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
