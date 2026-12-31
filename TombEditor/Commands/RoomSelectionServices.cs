#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that select rooms (see <see cref="RoomServices"/>). They are no step of the undo history.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Selects rooms and moves the camera to them.</param>
/// <param name="matchingRooms">Selects the rooms that match.</param>
public sealed class RoomSelectionServices(LevelSession session, ISelectionService selection, RoomNavigation navigation, MatchingRooms matchingRooms)
{
    /// <summary>Selects the rooms that are connected to rooms.</summary>
    /// <param name="rooms">The rooms.</param>
    public void SelectConnected(IEnumerable<Room> rooms)
        => navigation.SelectRooms(session.Level.GetConnectedRooms(rooms).ToList());

    /// <summary>Selects the rooms of a kind; the selection stays as it is when there are none.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd SelectWhere(RoomSelectionKind kind)
    {
        Func<Room, bool> isOfKind = kind switch
        {
            RoomSelectionKind.Sky => static room => room.Properties.FlagHorizon,
            RoomSelectionKind.Water => static room => room.Properties.Type == RoomType.Water,
            RoomSelectionKind.Outside => static room => room.Properties.FlagOutside,
            RoomSelectionKind.Quicksand => static room => room.Properties.Type == RoomType.Quicksand,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

        return MatchingRooms.GetEnd(matchingRooms.Select(isOfKind));
    }

    /// <summary>Selects the room that was selected before the current one.</summary>
    /// <exception cref="CommandRefusedException">There is none.</exception>
    public void SelectPrevious()
    {
        Room previous = selection.PreviousRoom ?? throw new CommandRefusedException("There is no previous room specified or previous room was deleted.", PopupType.Info);

        navigation.SelectRoom(previous);
    }

    /// <summary>Selects the flip room of a room, or the base room of a flip room; nothing changes for a room that has no flip room.</summary>
    /// <param name="room">The room.</param>
    public void SwitchFlip(Room room)
    {
        if (room.AlternateOpposite is { } counterpart && counterpart != selection.Room)
            selection.SelectRooms([counterpart]);
    }
}
