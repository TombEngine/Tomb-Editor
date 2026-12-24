#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.RoomEnvironment;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands (<see cref="IRoomServices"/>). Each core finds its rooms by their slots, checks the arguments, and calls the <see cref="EditorActions"/> method that the interactive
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
    private readonly bool _selectResults;

    /// <summary>
    /// Initializes a new instance of the <see cref="RoomServices"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the cores change.</param>
    /// <param name="selectResults">
    /// Whether the cores select what they made or moved, as the commands of the menu and the keys do. The agent leaves the selection of the user alone (the default); the commands of the user
    /// run the cores with <see langword="true"/>.
    /// </param>
    public RoomServices(EditorAccessor editor, bool selectResults = false)
    {
        _editor = editor;
        _selectResults = selectResults;
    }

    private Level Level
        => _editor.Current.Level;

    /// <inheritdoc />
    public int GetSlot(Room room)
        => RoomLookup.GetSlot(Level, room);

    /// <inheritdoc />
    public RoomListResult List()
    {
        Room?[] slots = Level.Rooms;
        var rooms = new List<RoomSummary>();

        for (int slot = 0; slot < slots.Length; slot++)
        {
            if (slots[slot] is { } room)
                rooms.Add(Summarize(slot, room));
        }

        return new RoomListResult(rooms);
    }

    /// <inheritdoc />
    public RoomDetailsResult Get(RoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RoomProperties properties = room.Properties;
        var book = new ObjectAddressBook(Level);

        RoomDetailsResult details = new(
            Summarize(arguments.Room, room),
            properties.Type,
            properties.TypeStrength,
            new ColorValue(properties.AmbientLight.X, properties.AmbientLight.Y, properties.AmbientLight.Z),
            (RoomEffect)properties.LightEffect,
            properties.LightEffectStrength,
            properties.LightInterpolationMode,
            properties.Reverberation,
            room.GetLowestCorner(),
            room.GetHighestCorner(),
            ObjectDetailsReader.Portals(book, arguments.Room, Level),
            book.ObjectsOf(room).Count,
            book.FingerprintOf(room),
            string.Empty);

        return details with { Fingerprint = QueryFingerprint.Of(details) };
    }

    /// <inheritdoc />
    public RoomResult Add(AddRoomArguments arguments)
    {
        Room?[] rooms = Level.Rooms;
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
            throw new CommandRefusedException(FreeRoomSlots.FullLevelMessage, PopupType.Error);

        new NewRooms(_editor.Current).Make(slot, _selectResults);

        return new RoomResult(slot);
    }

    /// <inheritdoc />
    public DeleteRoomsResult Delete(DeleteRoomsArguments arguments)
    {
        List<Room> rooms = GetRooms(arguments.Rooms);
        HashSet<Room> versions = [.. rooms.SelectMany(static room => room.Versions)];

        // The same check that the delete makes, so that the core refuses instead of showing the toast.
        if (!Level.ExistingRooms.Any(room => !versions.Contains(room) && !versions.Contains(room.AlternateOpposite)))
            throw new CommandRefusedException("You must have at least one room in your level.", PopupType.Error);

        int[] slots = [.. versions.Select(GetSlot).Order()];
        int triggers = DeletionNotice.CountForRooms(Level, versions);

        new RoomDeletion(_editor.Current).Delete(rooms, announceTriggers: false);

        return new DeleteRoomsResult(slots, triggers);
    }

    /// <inheritdoc />
    public RoomResult Duplicate(RoomArguments arguments)
    {
        Room copy = new NewRooms(_editor.Current).Copy(RoomLookup.Get(Level, arguments.Room));

        if (_selectResults)
            _editor.Current.SelectedRoom = copy;

        return new RoomResult(GetSlot(copy));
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

        // The step of the toolbar moves the rooms of the user; only an agent is held to whole clicks. A move that brings rooms back to whole clicks is what the check of the level asks for.
        if (!_selectResults && !rooms.All(room => (room.Position.Y + delta.Y) % Level.FullClickHeight == 0))
            WholeClicks.Require(Level, delta.Y, "The move on y", arguments.VisualOffset);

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
        new RoomMoves(_editor.Current).Move(all, delta);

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

        IReadOnlyList<Room>? transformed = new RoomTransforms(_editor.Current).Transform(
            rooms,
            transformation,
            portals =>
            {
                outsidePortals = portals;

                return arguments.RemoveOutsidePortals;
            },
            _selectResults);

        if (transformed is null)
        {
            string portals = string.Join("\n", outsidePortals ?? Array.Empty<PortalInstance>());

            throw new CommandRefusedException(
                "The rooms can't have portals to the outside. Pass removeOutsidePortals to remove all portals to the outside. Portals to remove: " + portals,
                PopupType.Warning);
        }

        return new RoomsResult(GetSlots(transformed));
    }

    /// <inheritdoc />
    public RoomResult Merge(MergeRoomsArguments arguments)
    {
        List<Room> rooms = GetRooms(arguments.Rooms);

        // A room and its flip room are one room to merge.
        if (rooms.Select(static room => room.AlternateBaseRoom ?? room).Distinct().Count() < 2)
            throw new CommandRefusedException("Select at least 2 rooms to merge them.", PopupType.Info);

        Room merged = new RoomMerging(_editor.Current).Merge(
                rooms,
                priority => ConfirmOverlap(arguments, priority),
                (size, maxSize) => ConfirmOversize(arguments, size, maxSize))
            ?? throw new InvalidOperationException("The merge was declined by a callback that never declines.");

        return new RoomResult(GetSlot(merged));
    }

    /// <inheritdoc />
    public SplitRoomResult Split(SplitRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RectangleInt2 area = arguments.Area.ToArea(arguments.Room, room);
        Room split = new RoomSplitting(_editor.Current).Split(room, area);

        return new SplitRoomResult(GetSlot(split), split.AlternateOpposite is { } flip ? GetSlot(flip) : null);
    }

    /// <inheritdoc />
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

        new RoomCropping(_editor.Current).Crop(room, area, arguments.UseFloor);

        return new RoomResult(arguments.Room);
    }

    /// <inheritdoc />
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

        new RoomCropping(_editor.Current).Crop(room, area, arguments.UseFloor);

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

    /// <inheritdoc />
    public RoomResult CreateAdjoining(CreateAdjoiningRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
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
            int limit = Level.Settings.Engine.LimitOf(Limit.RoomDimensions);
            int maxDepth = Math.Min(limit, 256) - 3;

            if (depth < 1 || depth > maxDepth)
                throw new CommandInvalidArgumentsException($"The depth {depth} must be from 1 to {maxDepth} sectors.");
        }

        SectorSelection selection = arguments.Area is { } rectangle
            ? new SectorSelection { Region = rectangle.ToArea(arguments.Room, room) }
            : SectorSelection.None;

        return new RoomResult(GetSlot(new AdjoiningRooms(_editor.Current).Make(room, selection, direction, true, depth, _selectResults)));
    }

    /// <inheritdoc />
    public RoomFlagResult SetFlag(SetRoomFlagArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        Editor editor = _editor.Current;
        RoomProperties properties = room.Properties;
        RoomRules rules = editor.Level.Settings.Engine.Rooms;

        // The flags that the game version does not have are refused with the words of the old toast.
        (bool Supported, string Feature, Action<bool> Set) flag = arguments.Flag switch
        {
            RoomFlag.Outside => (true, string.Empty, state => properties.FlagOutside = state),
            RoomFlag.Skybox => (true, string.Empty, state => properties.FlagHorizon = state),
            RoomFlag.NoLensflare => (rules.HasLensFlareSwitch, "NL flag", state => properties.FlagNoLensflare = state),
            RoomFlag.NoPathfinding => (true, string.Empty, state => properties.FlagExcludeFromPathFinding = state),
            RoomFlag.Cold => (rules.HasCold, "Cold flag", state => properties.FlagCold = state),
            RoomFlag.NoCaustics => (rules.HasCausticsSwitch, "No caustics", state => properties.FlagNoCaustics = state),
            RoomFlag.Damage => (rules.HasDamage, "Damage flag", state => properties.FlagDamage = state),
            RoomFlag.Locked => (true, string.Empty, state => properties.Locked = state),
            RoomFlag.Hidden => (true, string.Empty, state => properties.Hidden = state),
            _ => throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} is not known.")
        };

        if (!flag.Supported)
            throw new CommandRefusedException(flag.Feature + " is not supported in current game version.", PopupType.Info);

        bool current = IsFlagSet(properties, arguments.Flag);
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
    public RoomEditResult Edit(EditRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        RoomProperties properties = room.Properties;
        LevelSettings settings = Level.Settings;
        var changed = new List<string>();

        // Every value is checked before anything changes, so a refusal leaves the room as it was.
        (RoomType type, int strength) = CheckType(arguments, properties, settings);
        CheckLighting(arguments, settings);
        CheckReverberation(arguments, settings);
        List<string>? tags = CheckTags(arguments);

        // The values that differ from the room are the change.
        changed.AddIf("type", type != properties.Type);
        changed.AddIf("typeStrength", strength != properties.TypeStrength);
        changed.AddIf("effect", arguments.Effect is { } newEffect && (RoomLightEffect)newEffect != properties.LightEffect);
        changed.AddIf("effectStrength", arguments.EffectStrength is { } newEffectStrength && newEffectStrength != properties.LightEffectStrength);
        changed.AddIf("lightInterpolation", arguments.LightInterpolation is { } newInterpolation && newInterpolation != properties.LightInterpolationMode);
        changed.AddIf("reverberation", arguments.Reverberation is { } newReverb && newReverb != properties.Reverberation);
        changed.AddIf("tags", tags is not null && !tags.SequenceEqual(properties.Tags, StringComparer.Ordinal));

        if (changed.Count > 0)
        {
            Editor editor = _editor.Current;

            editor.UndoManager.PushRoomPropertiesChanged(room);

            properties.Type = type;
            properties.TypeStrength = (byte)strength;
            properties.LightEffect = arguments.Effect is { } setEffect ? (RoomLightEffect)setEffect : properties.LightEffect;
            properties.LightEffectStrength = arguments.EffectStrength is { } setEffectStrength ? (byte)setEffectStrength : properties.LightEffectStrength;
            properties.LightInterpolationMode = arguments.LightInterpolation ?? properties.LightInterpolationMode;
            properties.Reverberation = arguments.Reverberation is { } setReverb ? (byte)setReverb : properties.Reverberation;
            properties.Tags = tags ?? properties.Tags;

            editor.RoomPropertiesChange(room);
        }

        return new RoomEditResult(Get(new RoomArguments(arguments.Room)), changed);
    }

    // The room type and its strength that the edit gives the room; a new type starts at the weakest strength, as the room options panel sets it.
    private static (RoomType Type, int Strength) CheckType(EditRoomArguments arguments, RoomProperties properties, LevelSettings settings)
    {
        RoomType type = arguments.Type ?? properties.Type;
        TRVersion.Game version = settings.GameVersion;
        IReadOnlyList<RoomType> types = settings.Engine.Rooms.Types;

        if (arguments.Type is { } newType && !types.Contains(newType))
        {
            throw new CommandRefusedException(
                $"A room in {version} cannot be {EnumNames.Of(newType)}; rain and snow rooms are TRNG only (Tomb Engine sets rain and snow by triggers or the script), quicksand is from TR3 on. The room types of {version}: {string.Join(", ", types.Select(EnumNames.Of))}.",
                PopupType.Info);
        }

        int strength = arguments.TypeStrength ?? (type == properties.Type ? properties.TypeStrength : 0);
        int maxStrength = settings.Engine.Rooms.MaxTypeStrength(type);

        if (arguments.TypeStrength is { } givenStrength && (givenStrength < 0 || givenStrength > maxStrength))
        {
            throw new CommandInvalidArgumentsException(maxStrength == 0
                ? $"A {EnumNames.Of(type)} room has no strength; only the rain and snow rooms of TRNG have one. Leave typeStrength out or pass 0."
                : $"The strength {givenStrength} of a {EnumNames.Of(type)} room is out of range; give from 0 to {maxStrength}.");
        }

        return (type, strength);
    }

    // Checks the light effect, its strength and the light interpolation that the edit gives.
    private static void CheckLighting(EditRoomArguments arguments, LevelSettings settings)
    {
        if ((arguments.Effect is not null || arguments.EffectStrength is not null) && !settings.Engine.Rooms.HasLightEffect)
            throw new CommandRefusedException($"The rooms of {settings.GameVersion} have no light effect; it is from TR2 on.", PopupType.Info);

        if (arguments.Effect is { } effect && !Enum.IsDefined(effect))
            throw new CommandInvalidArgumentsException($"The light effect {effect} is not known.");

        if (arguments.EffectStrength is { } effectStrength && (effectStrength < 0 || effectStrength > RoomRules.MaxEffectStrength))
            throw new CommandInvalidArgumentsException($"The strength {effectStrength} of the light effect is out of range; give from 0 to {RoomRules.MaxEffectStrength}.");

        if (arguments.LightInterpolation is { } interpolation && !Enum.IsDefined(interpolation))
            throw new CommandInvalidArgumentsException($"The light interpolation {interpolation} is not known.");
    }

    // Checks the reverb that the edit gives against the game version and the reverbs that the level has.
    private static void CheckReverberation(EditRoomArguments arguments, LevelSettings settings)
    {
        if (arguments.Reverberation is not { } reverb)
            return;

        if (!settings.Engine.Rooms.HasReverb)
            throw new CommandRefusedException($"The rooms of {settings.GameVersion} have no reverb; it is from TR3 on.", PopupType.Info);

        int count = settings.Engine.Rooms.ReverbCount(settings);

        if (reverb < 0 || reverb >= count)
            throw new CommandInvalidArgumentsException($"The reverb {reverb} is out of range; give from 0 to {count - 1} (rooms.get describes the numbers).");
    }

    // The tags that the edit gives the room, or null when it leaves them.
    private static List<string>? CheckTags(EditRoomArguments arguments)
    {
        if (arguments.Tags is not { } givenTags)
            return null;

        if (RoomTags.FindInvalid(givenTags) is { } invalid)
            throw new CommandInvalidArgumentsException($"The tag '{invalid}' is empty or has a space; a tag is one word, so give each word as a tag of its own.");

        return RoomTags.Parse(string.Join(' ', givenTags));
    }

    /// <inheritdoc />
    public RoomResult Rename(RenameRoomArguments arguments)
    {
        // The arguments come from JSON, where a name can be null although the record says that it cannot.
        if (arguments.Name is null)
            throw new CommandInvalidArgumentsException("The name of the room is missing.");

        new RoomNames(_editor.Current).Rename(RoomLookup.Get(Level, arguments.Room), arguments.Name);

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
        Func<Room, bool> isOfKind = arguments.Kind switch
        {
            RoomSelectionKind.Sky => static room => room.Properties.FlagHorizon,
            RoomSelectionKind.Water => static room => room.Properties.Type == RoomType.Water,
            RoomSelectionKind.Outside => static room => room.Properties.FlagOutside,
            RoomSelectionKind.Quicksand => static room => room.Properties.Type == RoomType.Quicksand,
            _ => throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.")
        };

        return new RoomsResult(GetSlots(new MatchingRooms(_editor.Current).Select(isOfKind)));
    }

    /// <inheritdoc />
    public RoomsResult SelectByTags(SelectRoomsByTagsArguments arguments)
    {
        if (arguments.Tags.Length == 0 || arguments.Tags.Any(string.IsNullOrWhiteSpace))
            throw new CommandInvalidArgumentsException("Pass at least one tag, and no empty tag.");

        // A tag that is named twice is one tag, or a room could never have all of them.
        string[] tags = [.. arguments.Tags.Distinct(StringComparer.Ordinal)];

        return new RoomsResult(GetSlots(new MatchingRooms(_editor.Current).Select(room => RoomTags.Match(room.Properties.Tags, tags, arguments.All))));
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
        Room room = RoomLookup.Get(Level, arguments.Room);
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

    // The flags that rooms.set-flag sets, read from the properties of a room.
    private static bool IsFlagSet(RoomProperties properties, RoomFlag flag)
        => flag switch
        {
            RoomFlag.Outside => properties.FlagOutside,
            RoomFlag.Skybox => properties.FlagHorizon,
            RoomFlag.NoLensflare => properties.FlagNoLensflare,
            RoomFlag.NoPathfinding => properties.FlagExcludeFromPathFinding,
            RoomFlag.Cold => properties.FlagCold,
            RoomFlag.NoCaustics => properties.FlagNoCaustics,
            RoomFlag.Damage => properties.FlagDamage,
            RoomFlag.Locked => properties.Locked,
            RoomFlag.Hidden => properties.Hidden,
            _ => throw new CommandInvalidArgumentsException($"The flag {flag} is not known.")
        };

    private RoomSummary Summarize(int slot, Room room)
    {
        RoomFlipInfo? flip = room.AlternateOpposite is { } opposite
            ? new RoomFlipInfo(Array.IndexOf(Level.Rooms, opposite) is >= 0 and var partner ? partner : null, room.IsAlternate, room.AlternateGroup >= 0 ? room.AlternateGroup : null)
            : null;

        return new RoomSummary(
            slot,
            room.Name,
            room.Position.X,
            room.Position.Y,
            room.Position.Z,
            room.NumXSectors,
            room.NumZSectors,
            [.. Enum.GetValues<RoomFlag>().Where(flag => IsFlagSet(room.Properties, flag))],
            flip,
            [.. room.Properties.Tags]);
    }

    private List<Room> GetRooms(int[] slots)
    {
        if (slots.Length == 0)
            throw new CommandInvalidArgumentsException("Pass the slot of at least one room.");

        if (slots.Distinct().Count() != slots.Length)
            throw new CommandInvalidArgumentsException("A slot is named twice.");

        return [.. slots.Select(slot => RoomLookup.Get(Level, slot))];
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
}
