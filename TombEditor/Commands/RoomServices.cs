#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands (<see cref="IRoomServices"/>). Each core finds its rooms by their slots, checks the arguments, and calls the <see cref="EditorActions"/> method that the legacy
/// command called (or the body that moved here), so both paths push the same undo instances and raise the same events.
/// </summary>
/// <remarks>
/// The editor comes from the <see cref="EditorAccessor"/> and is read when a core runs. The <see cref="EditorActions"/> methods still reach the editor through <see cref="Editor.Instance"/>
/// (their honest limit: they are static), so the editor of the accessor must be that instance in production, as it is in every test of the editor.
/// </remarks>
public sealed class RoomServices : IRoomServices
{
    private const int MaxVerticalDepth = 64 * Level.FullClickHeight;
    private const int MaxMoveSectors = 1024;
    private const int MaxMoveUnits = MaxMoveSectors * Level.FullClickHeight;

    private readonly EditorAccessor _editor;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoomServices"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the cores change.</param>
    public RoomServices(EditorAccessor editor)
        => _editor = editor;

    /// <inheritdoc />
    public int GetSlot(Room room)
    {
        int slot = Array.IndexOf(_editor.Current.Level.Rooms, room);

        return slot >= 0 ? slot : throw new CommandInvalidArgumentsException($"The room {room.Name} is not a room of the level.");
    }

    /// <inheritdoc />
    public RoomResult Add(AddRoomArguments arguments)
    {
        Room?[] rooms = _editor.Current.Level.Rooms;
        int slot;

        if (arguments.Slot is { } requested)
        {
            if (requested < 0 || requested >= rooms.Length)
                throw new CommandInvalidArgumentsException($"Slot {requested} is not a slot of the level. Pass a slot from 0 to {rooms.Length - 1}.");

            slot = rooms[requested] is null ? requested : throw new CommandInvalidArgumentsException($"Slot {requested} already holds a room.");
        }
        else
        {
            slot = Array.FindIndex(rooms, static room => room is null);
        }

        if (slot < 0)
            throw new CommandRefusedException(EditorActions.FullLevelMessage, PopupType.Error);

        EditorActions.MakeNewRoom(slot);

        return new RoomResult(slot);
    }

    /// <inheritdoc />
    public DeleteRoomsResult Delete(DeleteRoomsArguments arguments)
    {
        Level level = _editor.Current.Level;
        List<Room> rooms = GetRooms(arguments.Rooms);
        HashSet<Room> versions = [.. rooms.SelectMany(static room => room.Versions)];

        // The same check that the delete makes, so that the core refuses instead of showing the toast.
        if (!level.ExistingRooms.Any(room => !versions.Contains(room) && !versions.Contains(room.AlternateOpposite)))
            throw new CommandRefusedException("You must have at least one room in your level.", PopupType.Error);

        int[] slots = [.. versions.Select(GetSlot).Order()];
        int triggers = DeletionNotice.CountForRooms(level, versions);

        EditorActions.DeleteRooms(rooms, null, announceTriggers: false);

        return new DeleteRoomsResult(slots, triggers);
    }

    /// <inheritdoc />
    public RoomResult Duplicate(RoomArguments arguments)
    {
        return new RoomResult(GetSlot(EditorActions.DuplicateRoom(GetRoom(arguments.Room))));
    }

    /// <inheritdoc />
    public RoomsResult Move(MoveRoomsArguments arguments)
    {
        List<Room> rooms = GetRooms(arguments.Rooms);
        var delta = new VectorInt3(arguments.X, arguments.Y, arguments.Z);

        if (delta == VectorInt3.Zero)
            throw new CommandInvalidArgumentsException("The move has no distance. Pass x, y or z.");

        bool tooFar = delta.X is < -MaxMoveSectors or > MaxMoveSectors || delta.Z is < -MaxMoveSectors or > MaxMoveSectors || delta.Y is < -MaxMoveUnits or > MaxMoveUnits;

        if (tooFar)
            throw new CommandInvalidArgumentsException($"The move is too far: x and z are at most {MaxMoveSectors} sectors, y at most {MaxMoveUnits} units.");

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

        _editor.Current.UndoManager.PushRoomsMoved(all, delta);
        EditorActions.MoveRooms(delta, all, true);

        return new RoomsResult(GetSlots(all));
    }

    /// <inheritdoc />
    public RoomsResult Transform(TransformRoomsArguments arguments)
    {
        List<Room> rooms = GetRooms(arguments.Rooms);
        IReadOnlyList<PortalInstance>? outsidePortals = null;

        var transformation = arguments.Transformation switch
        {
            RoomTransformation.RotateClockwise => new RectTransformation { QuadrantRotation = -1 },
            RoomTransformation.RotateCounterClockwise => new RectTransformation { QuadrantRotation = 1 },
            RoomTransformation.MirrorX => new RectTransformation { MirrorX = true },
            RoomTransformation.MirrorZ => new RectTransformation { MirrorX = true, QuadrantRotation = 2 },
            _ => throw new CommandInvalidArgumentsException($"The transformation {arguments.Transformation} is not known.")
        };

        bool done = EditorActions.TransformRooms(
            rooms,
            transformation,
            portals =>
            {
                outsidePortals = portals;

                return arguments.RemoveOutsidePortals;
            });

        if (!done)
        {
            string portals = string.Join("\n", outsidePortals ?? Array.Empty<PortalInstance>());

            throw new CommandRefusedException(
                "The rooms can't have portals to the outside. Pass removeOutsidePortals to remove all portals to the outside. Portals to remove: " + portals,
                PopupType.Warning);
        }

        return new RoomsResult(GetSlots(_editor.Current.SelectedRooms));
    }

    /// <inheritdoc />
    public RoomResult Merge(MergeRoomsArguments arguments)
    {
        List<Room> rooms = GetRooms(arguments.Rooms);

        // A room and its flip room are one room to merge.
        if (rooms.Select(static room => room.AlternateBaseRoom ?? room).Distinct().Count() < 2)
            throw new CommandRefusedException("Select at least 2 rooms to merge them.", PopupType.Info);

        Room merged = EditorActions.MergeRoomsHorizontally(
                rooms,
                priority => ConfirmOverlap(arguments, priority),
                (size, maxSize) => ConfirmOversize(arguments, size, maxSize))
            ?? throw new InvalidOperationException("The merge was declined by a callback that never declines.");

        return new RoomResult(GetSlot(merged));
    }

    /// <inheritdoc />
    public SplitRoomResult Split(SplitRoomArguments arguments)
    {
        Room room = GetRoom(arguments.Room);
        RectangleInt2 area = GetArea(arguments.Room, room, arguments.Area);
        Room split = EditorActions.SplitRoom(room, area);

        return new SplitRoomResult(GetSlot(split), split.AlternateOpposite is { } flip ? GetSlot(flip) : null);
    }

    /// <inheritdoc />
    public RoomResult Crop(CropRoomArguments arguments)
    {
        Room room = GetRoom(arguments.Room);
        RectangleInt2 area = GetArea(arguments.Room, room, arguments.Area);

        if (area.Width < 2 || area.Height < 2)
            throw new CommandInvalidArgumentsException("The area must be at least 3 by 3 sectors, with the border wall sectors, to leave a room.");

        if (!arguments.RemoveOutside && EditorActions.CropRemovesPortalsOrTriggers(room, area))
        {
            throw new CommandRefusedException(
                "If you crop this room, all portals and triggers outside the new area will be deleted. Pass removeOutside to go on.",
                PopupType.Warning);
        }

        EditorActions.CropRoomToArea(room, area, arguments.UseFloor);

        return new RoomResult(arguments.Room);
    }

    /// <inheritdoc />
    public RoomResult CreateAdjoining(CreateAdjoiningRoomArguments arguments)
    {
        Room room = GetRoom(arguments.Room);
        bool vertical = arguments.Side is RoomSide.Up or RoomSide.Down;

        PortalDirection direction = ToPortalDirection(arguments.Side);

        int depth = arguments.Depth ?? (vertical ? Room.DefaultHeight : 12);

        if (vertical)
        {
            if (depth < Level.FullClickHeight || depth > MaxVerticalDepth || depth % Level.FullClickHeight != 0)
            {
                throw new CommandInvalidArgumentsException(
                    $"The depth {depth} must be a whole number of clicks (a multiple of {Level.FullClickHeight}) from {Level.FullClickHeight} to {MaxVerticalDepth} units.");
            }
        }
        else
        {
            // The new room is the depth and two border sectors long, and the engine calls a room of its limit too big (as the merge does), so the room stays below the limit; the cap of 256 keeps an
            // engine that has no limit from allocating a room that no level needs.
            int limit = TrCatalog.GetLimit(_editor.Current.Level.Settings.GameVersion, Limit.RoomDimensions);
            int maxDepth = Math.Min(limit, 256) - 3;

            if (depth < 1 || depth > maxDepth)
                throw new CommandInvalidArgumentsException($"The depth {depth} must be from 1 to {maxDepth} sectors.");
        }

        SectorSelection selection = arguments.Area is { } rectangle
            ? new SectorSelection { Area = GetArea(arguments.Room, room, rectangle) }
            : SectorSelection.None;

        return new RoomResult(GetSlot(EditorActions.CreateAdjoiningRoomOrRefuse(room, selection, direction, true, depth)));
    }

    /// <inheritdoc />
    public RoomFlagResult SetFlag(SetRoomFlagArguments arguments)
    {
        Room room = GetRoom(arguments.Room);
        Editor editor = _editor.Current;
        RoomProperties properties = room.Properties;
        TRVersion.Game version = editor.Level.Settings.GameVersion;

        // The flags that the game version does not have are refused with the words of the old toast.
        (bool Supported, string Feature, Func<bool> Get, Action<bool> Set) flag = arguments.Flag switch
        {
            RoomFlag.Outside => (true, string.Empty, () => properties.FlagOutside, state => properties.FlagOutside = state),
            RoomFlag.Skybox => (true, string.Empty, () => properties.FlagHorizon, state => properties.FlagHorizon = state),
            RoomFlag.NoLensflare => (version.Native() >= TRVersion.Game.TR4, "NL flag", () => properties.FlagNoLensflare, state => properties.FlagNoLensflare = state),
            RoomFlag.NoPathfinding => (true, string.Empty, () => properties.FlagExcludeFromPathFinding, state => properties.FlagExcludeFromPathFinding = state),
            RoomFlag.Cold => (version >= TRVersion.Game.TR1X, "Cold flag", () => properties.FlagCold, state => properties.FlagCold = state),
            RoomFlag.NoCaustics => (version == TRVersion.Game.TombEngine, "No caustics", () => properties.FlagNoCaustics, state => properties.FlagNoCaustics = state),
            RoomFlag.Damage => (version >= TRVersion.Game.TR1X, "Damage flag", () => properties.FlagDamage, state => properties.FlagDamage = state),
            RoomFlag.Locked => (true, string.Empty, () => properties.Locked, state => properties.Locked = state),
            RoomFlag.Hidden => (true, string.Empty, () => properties.Hidden, state => properties.Hidden = state),
            _ => throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} is not known.")
        };

        if (!flag.Supported)
            throw new CommandRefusedException(flag.Feature + " is not supported in current game version.", PopupType.Info);

        bool current = flag.Get();
        bool value = arguments.Value ?? !current;

        // Setting a flag to the value that it has is no change, so it is no step of the history either.
        if (value != current)
        {
            editor.UndoManager.PushRoomPropertiesChanged(room);
            flag.Set(value);
            editor.RoomPropertiesChange(room);
        }

        return new RoomFlagResult(arguments.Room, value);
    }

    /// <inheritdoc />
    public RoomResult Rename(RenameRoomArguments arguments)
    {
        // The arguments come from JSON, where a name can be null although the record says that it cannot.
        if (arguments.Name is null)
            throw new CommandInvalidArgumentsException("The name of the room is missing.");

        EditorActions.RenameRoom(GetRoom(arguments.Room), arguments.Name);

        return new RoomResult(arguments.Room);
    }

    /// <inheritdoc />
    public RoomsResult SelectConnected(RoomsArguments arguments)
    {
        Editor editor = _editor.Current;

        editor.SelectRooms(editor.Level.GetConnectedRooms(GetRooms(arguments.Rooms)).ToList());

        return new RoomsResult(GetSlots(editor.SelectedRooms));
    }

    /// <inheritdoc />
    public RoomsResult SelectWhere(SelectRoomsWhereArguments arguments)
    {
        IReadOnlyList<Room> matches = arguments.Kind switch
        {
            RoomSelectionKind.Sky => EditorActions.SelectSkyRooms(),
            RoomSelectionKind.Water => EditorActions.SelectWaterRooms(),
            RoomSelectionKind.Outside => EditorActions.SelectOutsideRooms(),
            RoomSelectionKind.Quicksand => EditorActions.SelectQuicksandRooms(),
            _ => throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.")
        };

        return new RoomsResult(GetSlots(matches));
    }

    /// <inheritdoc />
    public RoomsResult SelectByTags(SelectRoomsByTagsArguments arguments)
    {
        if (arguments.Tags.Length == 0 || arguments.Tags.Any(string.IsNullOrWhiteSpace))
            throw new CommandInvalidArgumentsException("Pass at least one tag, and no empty tag.");

        // A tag that is named twice is one tag, or a room could never have all of them.
        IReadOnlyList<Room> matches = EditorActions.SelectRoomsByTags([.. arguments.Tags.Distinct(StringComparer.Ordinal)], arguments.All);

        return new RoomsResult(GetSlots(matches));
    }

    /// <inheritdoc />
    public RoomResult SelectPrevious()
    {
        Editor editor = _editor.Current;
        Room previous = editor.PreviousRoom ?? throw new CommandRefusedException("There is no previous room specified or previous room was deleted.", PopupType.Info);

        editor.SelectRoom(previous);

        return new RoomResult(GetSlot(previous));
    }

    /// <inheritdoc />
    public RoomResult SwitchFlip(RoomArguments arguments)
    {
        Room room = GetRoom(arguments.Room);
        Room? counterpart = null;

        if (room.Alternated)
        {
            if (room.AlternateRoom is { } alternate && room != alternate)
                counterpart = alternate;
            else if (room.AlternateBaseRoom is { } baseRoom && room != baseRoom)
                counterpart = baseRoom;
        }

        if (counterpart is not null)
            _editor.Current.SelectedRoom = counterpart;

        return new RoomResult(GetSlot(counterpart ?? room));
    }

    /// <summary>
    /// Gets the direction of the portal of a room at a side.
    /// </summary>
    /// <param name="side">The side.</param>
    /// <returns>The direction.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The side is not known.</exception>
    internal static PortalDirection ToPortalDirection(RoomSide side)
        => side switch
        {
            RoomSide.Up => PortalDirection.Ceiling,
            RoomSide.Down => PortalDirection.Floor,
            RoomSide.Left => PortalDirection.WallNegativeX,
            RoomSide.Right => PortalDirection.WallPositiveX,
            RoomSide.Front => PortalDirection.WallPositiveZ,
            RoomSide.Back => PortalDirection.WallNegativeZ,
            _ => throw new CommandInvalidArgumentsException($"The side {side} is not known.")
        };

    private Room GetRoom(int slot)
    {
        Room?[] rooms = _editor.Current.Level.Rooms;

        if (slot < 0 || slot >= rooms.Length || rooms[slot] is not { } room)
            throw new CommandInvalidArgumentsException($"Room {slot} does not exist. Pass the slot of a room of the level, from 0 to {rooms.Length - 1}.");

        return room;
    }

    private List<Room> GetRooms(int[] slots)
    {
        if (slots.Length == 0)
            throw new CommandInvalidArgumentsException("Pass the slot of at least one room.");

        if (slots.Distinct().Count() != slots.Length)
            throw new CommandInvalidArgumentsException("A slot is named twice.");

        return [.. slots.Select(GetRoom)];
    }

    private int[] GetSlots(IEnumerable<Room> rooms)
        => [.. rooms.Select(GetSlot)];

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

    private static RectangleInt2 GetArea(int slot, Room room, SectorRect rectangle)
    {
        if (rectangle.X0 > rectangle.X1 || rectangle.Z0 > rectangle.Z1)
            throw new CommandInvalidArgumentsException($"The area ({rectangle.X0}, {rectangle.Z0})-({rectangle.X1}, {rectangle.Z1}) is empty: the lowest corner must not be above the highest.");

        if (rectangle.X0 < 0 || rectangle.Z0 < 0 || rectangle.X1 >= room.NumXSectors || rectangle.Z1 >= room.NumZSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The area ({rectangle.X0}, {rectangle.Z0})-({rectangle.X1}, {rectangle.Z1}) is not inside room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
        }

        return new RectangleInt2(rectangle.X0, rectangle.Z0, rectangle.X1, rectangle.Z1);
    }
}
