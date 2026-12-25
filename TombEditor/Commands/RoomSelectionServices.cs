#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Linq;
using TombEditor.Navigation;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that select rooms: the commands are about the selection, so they change it for the user and for an agent (see the remarks of <see cref="RoomServices"/>).
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Selects rooms and moves the camera to them.</param>
/// <param name="matchingRooms">Selects the rooms that match.</param>
public sealed class RoomSelectionServices(LevelSession session, ISelectionService selection, RoomNavigation navigation, MatchingRooms matchingRooms)
{
    private Level Level
        => session.Level;

    /// <summary>Selects the rooms that are connected to rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomsResult SelectConnected(RoomsArguments arguments)
    {
        navigation.SelectRooms(Level.GetConnectedRooms(RoomLookup.GetAll(Level, arguments.Rooms)).ToList());

        return new RoomsResult(RoomLookup.GetSlots(Level, selection.Rooms));
    }

    /// <summary>Selects the rooms of a kind; the selection stays as it is when there are none.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomsResult SelectWhere(SelectRoomsWhereArguments arguments)
    {
        Func<Room, bool> isOfKind = arguments.Kind switch
        {
            RoomSelectionKind.Sky => static room => room.Properties.FlagHorizon,
            RoomSelectionKind.Water => static room => room.Properties.Type == RoomType.Water,
            RoomSelectionKind.Outside => static room => room.Properties.FlagOutside,
            RoomSelectionKind.Quicksand => static room => room.Properties.Type == RoomType.Quicksand,
            _ => throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.")
        };

        return new RoomsResult(RoomLookup.GetSlots(Level, matchingRooms.Select(isOfKind)));
    }

    /// <summary>Selects the rooms that have tags; the selection stays as it is when there are none.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomsResult SelectByTags(SelectRoomsByTagsArguments arguments)
    {
        if (arguments.Tags.Length == 0 || arguments.Tags.Any(string.IsNullOrWhiteSpace))
            throw new CommandInvalidArgumentsException("Pass at least one tag, and no empty tag.");

        // A tag that is named twice is one tag, or a room could never have all of them.
        string[] tags = [.. arguments.Tags.Distinct(StringComparer.Ordinal)];

        return new RoomsResult(RoomLookup.GetSlots(Level, matchingRooms.Select(room => RoomTags.Match(room.Properties.Tags, tags, arguments.All))));
    }

    /// <summary>Selects the room that was selected before the current one.</summary>
    public RoomResult SelectPrevious()
    {
        Room previous = selection.PreviousRoom ?? throw new CommandRefusedException("There is no previous room specified or previous room was deleted.", PopupType.Info);

        navigation.SelectRoom(previous);

        return new RoomResult(RoomLookup.GetSlot(Level, previous));
    }

    /// <summary>Selects the flip room of a room, or the base room of a flip room; nothing changes for a room that has no flip room.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult SwitchFlip(RoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        Room? counterpart = null;

        if (room.Alternated)
        {
            if (room.AlternateRoom is { } alternate && room != alternate)
                counterpart = alternate;
            else if (room.AlternateBaseRoom is { } baseRoom && room != baseRoom)
                counterpart = baseRoom;
        }

        if (counterpart is not null && counterpart != selection.Room)
            selection.SelectRooms([counterpart]);

        return new RoomResult(RoomLookup.GetSlot(Level, counterpart ?? room));
    }
}
