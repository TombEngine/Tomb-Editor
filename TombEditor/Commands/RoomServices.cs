#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that make or move rooms. A core shows no dialog and no toast: a state that cannot take the change (a locked room, a level that has no free slot) is a
/// <see cref="CommandRefusedException"/>, which the command shows. <see cref="RoomPropertyServices"/> and <see cref="RoomSelectionServices"/> hold the other cores of rooms.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="newRooms">Makes and copies rooms.</param>
/// <param name="roomMoves">Moves rooms.</param>
/// <param name="adjoiningRooms">Makes rooms next to rooms.</param>
public sealed class RoomServices(
    LevelSession session,
    ISelectionService selection,
    EditorUndoManager history,
    NewRooms newRooms,
    RoomMoves roomMoves,
    AdjoiningRooms adjoiningRooms)
{
    // How far a room next to a room at a wall reaches from it, in sectors.
    private const int AdjoiningDepth = 12;

    /// <summary>Adds a new room in the first free slot and selects it.</summary>
    /// <exception cref="CommandRefusedException">The level has no free slot.</exception>
    public void Add()
    {
        int slot = Array.FindIndex(session.Level.Rooms, static room => room is null);

        if (slot < 0)
            throw new CommandRefusedException(FreeRoomSlots.FullLevelMessage, PopupType.Error);

        newRooms.Make(slot);
    }

    /// <summary>Copies a room into the first free slot and selects the copy.</summary>
    /// <param name="room">The room.</param>
    /// <exception cref="CommandRefusedException">The level has no free slot.</exception>
    public void Duplicate(Room room)
        => selection.SelectRooms([newRooms.Copy(room)]);

    /// <summary>Moves rooms, with their flip rooms.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="delta">The distance: sectors on X and Z, units on Y.</param>
    /// <exception cref="CommandRefusedException">A room is locked, or the rooms would move sideways away from a room that they are connected to.</exception>
    public void Move(IEnumerable<Room> rooms, VectorInt3 delta)
    {
        List<Room> all = [.. rooms.SelectMany(static room => room.Versions).Distinct()];

        // Don't move rooms if any of them is locked.
        if (all.Any(static room => room.Properties.Locked))
        {
            string locked = string.Join(" ,", all.Where(static room => room.Properties.Locked).Select(static room => room.Name));

            throw new CommandRefusedException("Can't move rooms because some rooms are locked.\nLocked rooms: " + locked, PopupType.Info);
        }

        // Rooms that are connected to rooms that stay would end up with portals that do not meet, so the rooms may not move sideways then.
        if ((delta.X != 0 || delta.Z != 0) && all.Any(room => room.Portals.Any(portal => !all.Contains(portal.AdjoiningRoom))))
        {
            throw new CommandRefusedException(
                "Can't perform room movement because there are other rooms\nconnected to selected. Remove portals and try again.",
                PopupType.Warning);
        }

        history.PushRoomsMoved(all, delta);
        roomMoves.Move(all, delta);
    }

    /// <summary>Creates a room next to a room, connected by a portal, and selects it when the room or its flip room is selected.</summary>
    /// <param name="room">The room.</param>
    /// <param name="direction">The side of the room where the new room is.</param>
    /// <param name="sectors">The sectors that the new room is at, or no sectors for the whole room.</param>
    /// <exception cref="CommandRefusedException">No room can be made there (see <see cref="AdjoiningRooms.Make"/>).</exception>
    public void CreateAdjoining(Room room, PortalDirection direction, SectorSelection sectors)
    {
        int depth = direction is PortalDirection.Floor or PortalDirection.Ceiling ? Room.DefaultHeight : AdjoiningDepth;

        adjoiningRooms.Make(room, sectors, direction, true, depth);
    }
}
