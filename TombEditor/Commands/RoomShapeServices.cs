#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that delete, merge, split, crop and resize rooms (see the remarks of <see cref="RoomServices"/>).
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="roomDeletion">Deletes rooms.</param>
/// <param name="roomMerging">Merges rooms.</param>
/// <param name="roomSplitting">Splits rooms.</param>
/// <param name="roomCropping">Crops and resizes rooms.</param>
public sealed class RoomShapeServices(
    LevelSession session,
    RoomDeletion roomDeletion,
    RoomMerging roomMerging,
    RoomSplitting roomSplitting,
    RoomCropping roomCropping)
{
    private Level Level
        => session.Level;

    /// <summary>Deletes rooms with their flip rooms, and the triggers that point at them.</summary>
    /// <param name="arguments">The arguments.</param>
    public DeleteRoomsResult Delete(DeleteRoomsArguments arguments)
    {
        List<Room> rooms = RoomLookup.GetAll(Level, arguments.Rooms);
        HashSet<Room> versions = [.. rooms.SelectMany(static room => room.Versions)];

        // The same check that the delete makes, so that the core refuses instead of showing the toast.
        if (!Level.ExistingRooms.Any(room => !versions.Contains(room) && !versions.Contains(room.AlternateOpposite)))
            throw new CommandRefusedException("You must have at least one room in your level.", PopupType.Error);

        int[] slots = [.. versions.Select(room => RoomLookup.GetSlot(Level, room)).Order()];
        int triggers = DeletionNotice.CountForRooms(Level, versions);

        roomDeletion.Delete(rooms, announceTriggers: false);

        return new DeleteRoomsResult(slots, triggers);
    }

    /// <summary>Merges rooms side by side into the first one.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult Merge(MergeRoomsArguments arguments)
    {
        List<Room> rooms = RoomLookup.GetAll(Level, arguments.Rooms);

        // A room and its flip room are one room to merge.
        if (rooms.Select(static room => room.AlternateBaseRoom ?? room).Distinct().Count() < 2)
            throw new CommandRefusedException("Select at least 2 rooms to merge them.", PopupType.Info);

        Room merged = roomMerging.Merge(
                rooms,
                priority => ConfirmOverlap(arguments, priority),
                (size, maxSize) => ConfirmOversize(arguments, size, maxSize))
            ?? throw new InvalidOperationException("The merge was declined by a callback that never declines.");

        return new RoomResult(RoomLookup.GetSlot(Level, merged));
    }

    /// <summary>Splits an area off a room into a new room, and a flip room off its flip room.</summary>
    /// <param name="arguments">The arguments.</param>
    public SplitRoomResult Split(SplitRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);
        Room split = roomSplitting.Split(room, area);

        return new SplitRoomResult(RoomLookup.GetSlot(Level, split), split.AlternateOpposite is { } flip ? RoomLookup.GetSlot(Level, flip) : null);
    }

    /// <summary>Crops a room to an area.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult Crop(CropRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);

        if (area.Width < 2 || area.Height < 2)
            throw new CommandInvalidArgumentsException("The area must be at least 3 by 3 sectors, with the border wall sectors, to leave a room.");

        if (!arguments.RemoveOutside && RoomResize.RemovesPortalsOrTriggers(room, area))
        {
            throw new CommandRefusedException(
                "If you crop this room, all portals and triggers outside the new area will be deleted. Pass removeOutside to go on.",
                PopupType.Warning);
        }

        roomCropping.Crop(room, area, arguments.UseFloor);

        return new RoomResult(arguments.Room);
    }

    /// <summary>Grows or shrinks each side of a room, as the Resize room window does.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResizeResult Resize(ResizeRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        var sides = new RoomSides(arguments.West, arguments.East, arguments.South, arguments.North);

        if (sides.IsNone)
            throw new CommandInvalidArgumentsException("Give at least one side to move: west, east, south or north, in sectors.");

        int recommended = Level.Settings.Engine.LimitOf(Limit.RoomDimensions);
        // Tomb Engine takes rooms of any size, so its window bounds the boxes only with oversized rooms on; a room has at most 255 sectors on an axis either way.
        int maxDimensions = Math.Min(RoomResize.MaxDimensions(recommended, arguments.AllowOversized), RoomResize.MaxOversizedDimensions);

        CheckResizeAxis("X", "west", "east", room.NumXSectors, sides.West, sides.East, recommended, maxDimensions);
        CheckResizeAxis("Z", "south", "north", room.NumZSectors, sides.South, sides.North, recommended, maxDimensions);

        RectangleInt2 area = RoomResize.NewArea(room.SectorSize, sides);

        if (!arguments.RemoveOutside && RoomResize.RemovesPortalsOrTriggers(room, area))
        {
            throw new CommandRefusedException(
                "If you shrink this room, all portals on its sides and triggers outside the new area will be deleted. Pass removeOutside to go on.",
                PopupType.Warning);
        }

        roomCropping.Crop(room, area, arguments.UseFloor);

        return new RoomResizeResult(arguments.Room, room.NumXSectors, room.NumZSectors, sides.West, sides.South, RoomResize.IsOversized(area, recommended));
    }

    // Checks one axis of a resize against the limits of the Resize room window: at least 3 sectors with the border walls, and at most the size that the engine takes, or 255 when allowed.
    private static void CheckResizeAxis(string axis, string lowSide, string highSide, int size, int low, int high, int recommended, int maxDimensions)
    {
        (int min, int max) = RoomResize.SideRange(size, high, maxDimensions);

        if (low >= min && low <= max)
            return;

        int newSize = size + low + high;

        if (newSize < RoomResize.MinDimensions)
        {
            throw new CommandInvalidArgumentsException(
                $"The room would be {newSize} sectors along {axis}; it must keep at least {RoomResize.MinDimensions} with its border walls (it has {size}, so {lowSide} and {highSide} together may shrink it by at most {size - RoomResize.MinDimensions}).");
        }

        if (maxDimensions == recommended && recommended < RoomResize.MaxOversizedDimensions && newSize <= RoomResize.MaxOversizedDimensions)
        {
            throw new CommandRefusedException(
                $"The room would be {newSize} sectors along {axis}, and the engine of the level takes at most {recommended} with the border walls. Pass allowOversized to go on; the game may not load the room.",
                PopupType.Warning);
        }

        throw new CommandInvalidArgumentsException($"The room would be {newSize} sectors along {axis}; a room has at most {RoomResize.MaxOversizedDimensions}.");
    }

    private static bool ConfirmOverlap(MergeRoomsArguments arguments, IEnumerable<Room> priority)
    {
        if (arguments.AllowOverlap)
            return true;

        string names = string.Join(", ", priority.Select(static room => room.Name));

        throw new CommandRefusedException(
            $"The rooms overlap horizontally. Pass allowOverlap to go on: the rooms are then taken in this priority: {names}",
            PopupType.Warning);
    }

    private static bool ConfirmOversize(MergeRoomsArguments arguments, VectorInt2 size, int maxSize)
    {
        if (arguments.AllowOversize)
            return true;

        throw new CommandRefusedException(
            $"After merging all rooms, the new room would have size {size.X} by {size.Y}, which is bigger than the maximum of {maxSize} by {maxSize} for the engine. Pass allowOversize to go on.",
            PopupType.Warning);
    }
}
