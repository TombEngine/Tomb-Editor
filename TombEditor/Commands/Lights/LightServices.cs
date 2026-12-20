#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The cores of the Lights command group (see <see cref="ILightServices"/>). The service holds no state: it reads the editor of the accessor when a method runs.
/// </summary>
/// <param name="editor">Gives the editor.</param>
/// <param name="objects">Finds the rooms and the objects that the arguments name.</param>
public sealed class LightServices(EditorAccessor editor, IObjectServices objects) : ILightServices
{
    private Editor Current
        => editor.Current;

    private Level Level
        => Current.Level;

    private TRVersion.Game Version
        => Level.Settings.GameVersion;

    /// <inheritdoc />
    public LightResult Add(AddLightArguments arguments)
    {
        Room room = objects.ResolveRoom(arguments.Room);

        LightSettingsRules.CheckFinite(arguments.Height, "height");
        EnsureOpenSector(room, arguments.X, arguments.Z);
        LightSettingsRules.EnsureAvailable(arguments.Type, Version);
        LightSettingsRules.Check(arguments.Settings, arguments.Type, Version);

        var light = new LightInstance(arguments.Type);

        LightSettingsRules.Apply(light, null, arguments.Settings);
        light.Position = room.GetFloorMidpointPosition(arguments.X, arguments.Z) + new Vector3(0.0f, arguments.Height, 0.0f);

        AddToRoom(room, light);
        Current.UpdateRoomLighting(room);

        return Describe(light, ["type", "position", .. LightSettingsRules.Differences(new LightInstance(arguments.Type), light)]);
    }

    /// <inheritdoc />
    public LightResult Move(MoveLightArguments arguments)
    {
        if (arguments.X is null && arguments.Y is null && arguments.Z is null)
            throw new CommandInvalidArgumentsException("Give x, y or z: the coordinates that change.");

        LightInstance light = ResolveLight(arguments.Target);
        Room room = RoomOf(light);
        Vector3 position = new(arguments.X ?? light.Position.X, arguments.Y ?? light.Position.Y, arguments.Z ?? light.Position.Z);

        EnsureOpenPoint(room, position);

        if (position == light.Position)
            return Describe(light, []);

        Editor current = Current;

        current.UndoManager.PushObjectTransformed(light);
        light.Position = position;
        current.UpdateRoomLighting(room);
        current.ObjectChange(light, ObjectChangeType.Change);

        return Describe(light, ["position"]);
    }

    /// <inheritdoc />
    public LightResult Edit(EditLightArguments arguments)
    {
        if (arguments.Type is null && arguments.Settings is null)
            throw new CommandInvalidArgumentsException("Give a type or settings: what changes.");

        LightInstance light = ResolveLight(arguments.Target);
        LightType type = arguments.Type ?? light.Type;

        if (type != light.Type)
            LightSettingsRules.EnsureAvailable(type, Version);

        LightSettingsRules.Check(arguments.Settings, type, Version);

        List<string> changed = Change(light, arguments.Type, arguments.Settings);

        if (changed.Count > 0)
            Current.UpdateRoomLighting(RoomOf(light));

        return Describe(light, changed);
    }

    /// <inheritdoc />
    public RoomAmbientResult SetRoomAmbient(SetRoomAmbientArguments arguments)
    {
        Room[] rooms = ResolveRooms(arguments.Rooms);
        Vector3 color = RoomAmbientLight.ForVersion(LightSettingsRules.CheckColor(arguments.Color, "color"), Version);
        Room[] changing = [.. rooms.Where(room => room.Properties.AmbientLight != color)];
        Editor current = Current;

        if (changing.Length > 0)
        {
            current.UndoManager.PushRoomPropertiesChanged(changing);

            foreach (Room room in changing)
                room.Properties.AmbientLight = color;

            current.UpdateRoomsLighting(changing);

            foreach (Room room in changing)
                current.RoomPropertiesChange(room);
        }

        RoomAmbientEntry[] entries = [.. rooms.Select(room => new RoomAmbientEntry(Slot(room), ToColor(room.Properties.AmbientLight), changing.Contains(room)))];

        return new RoomAmbientResult(entries, RoomAmbientLight.IsGrayOnly(Version), rooms.Any(static room => room.PendingRelight));
    }

    /// <inheritdoc />
    public RoomSunResult SetRoomSun(SetRoomSunArguments arguments)
    {
        Room[] rooms = ResolveRooms(arguments.Rooms);

        LightSettingsRules.Check(arguments.Settings, LightType.Sun, Version);

        // Every room is checked before the first one changes.
        (Room Room, LightInstance? Sun)[] targets = [.. rooms.Select(room => (room, FindSun(room)))];
        var entries = new List<(Room Room, LightInstance Sun, bool Added, List<string> Changed)>();

        foreach ((Room room, LightInstance? sun) in targets)
        {
            if (sun is not null)
            {
                entries.Add((room, sun, false, Change(sun, null, arguments.Settings)));
                continue;
            }

            var added = new LightInstance(LightType.Sun);

            LightSettingsRules.Apply(added, null, arguments.Settings);
            added.Position = room.GetLocalCenter();

            AddToRoom(room, added);
            entries.Add((room, added, true, []));
        }

        Current.UpdateRoomsLighting(entries.Where(static entry => entry.Added || entry.Changed.Count > 0).Select(static entry => entry.Room));

        var book = new ObjectAddressBook(Level);
        RoomSunEntry[] answer = [.. entries.Select(entry => new RoomSunEntry(Slot(entry.Room), entry.Added, EntryOf(book, entry.Sun), entry.Changed))];

        return new RoomSunResult(answer, SupportOf(LightType.Sun), rooms.Any(static room => room.PendingRelight));
    }

    /// <inheritdoc />
    public RelightResult Relight(RelightArguments arguments)
    {
        Room[] rooms = arguments.Rooms is null ? [.. Level.ExistingRooms] : ResolveRooms(arguments.Rooms);
        Editor current = Current;

        current.RelightRooms(rooms);

        return new RelightResult([.. rooms.Select(Slot).Order()], current.Configuration.Rendering3D_HighQualityLightPreview);
    }

    // The sun light of a room, or null when it has none; a room with more than one is refused, because the command would not know which one to change.
    private LightInstance? FindSun(Room room)
    {
        LightInstance[] suns = [.. room.Objects.OfType<LightInstance>().Where(static light => light.Type == LightType.Sun)];

        if (suns.Length > 1)
            throw new CommandRefusedException($"Room {Slot(room)} has {suns.Length} sun lights; change each one with lights.edit (lights.list gives their addresses).", PopupType.Info);

        return suns.Length == 1 ? suns[0] : null;
    }

    // Applies a type and settings to a light as one undo instance of the editor: a copy takes them first, so a light that already has them gets no undo instance.
    private List<string> Change(LightInstance light, LightType? type, LightSettings? settings)
    {
        var changedCopy = (LightInstance)light.Clone();

        LightSettingsRules.Apply(changedCopy, type, settings);

        List<string> changed = LightSettingsRules.Differences(light, changedCopy);

        if (changed.Count == 0)
            return changed;

        Editor current = Current;

        current.UndoManager.PushObjectPropertyChanged(light);
        LightSettingsRules.Apply(light, type, settings);
        current.ObjectChange(light, ObjectChangeType.Change);

        return changed;
    }

    private void AddToRoom(Room room, LightInstance light)
    {
        Editor current = Current;

        room.AddObject(current.Level, light);
        current.ObjectChange(light, ObjectChangeType.Add);
        current.UndoManager.PushObjectCreated(light);
    }

    private LightInstance ResolveLight(ObjectTarget target)
    {
        ObjectInstance instance = objects.Resolve(target);

        return instance as LightInstance ?? throw new CommandInvalidArgumentsException($"The object is a {ObjectList.KindOf(instance)}, not a light; lights.list gives the addresses of the lights.");
    }

    private Room[] ResolveRooms(IReadOnlyList<int> slots)
    {
        if (slots.Count == 0)
            throw new CommandInvalidArgumentsException("Give at least one room.");

        return [.. slots.Distinct().Select(objects.ResolveRoom)];
    }

    private static Room RoomOf(LightInstance light)
        => light.Room ?? throw new CommandRefusedException("The light is not part of a room.", PopupType.Warning);

    private int Slot(Room room)
        => RoomLookup.GetSlot(Level, room);

    private LightResult Describe(LightInstance light, IReadOnlyList<string> changed)
        => new(EntryOf(new ObjectAddressBook(Level), light), changed, SupportOf(light.Type), RoomOf(light).PendingRelight);

    private LightGameSupport SupportOf(LightType type)
    {
        LightEngineSupport support = LightEngineSupport.For(type, Version);

        return new LightGameSupport(support.BakedIntoRooms, support.LightsMoveables, support.Notes);
    }

    private static LightEntry EntryOf(ObjectAddressBook book, LightInstance light)
    {
        ObjectAddressBook.Entry entry = book.Find(light) ?? throw new CommandRefusedException("The light is not part of a room.", PopupType.Warning);

        return new LightEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.RotationYX(light), ObjectDetailsReader.Light(light));
    }

    private static ColorValue ToColor(Vector3 color)
        => new(color.X, color.Y, color.Z);

    private static void EnsureOpenSector(Room room, int x, int z)
    {
        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is outside the room, which has {room.NumXSectors} by {room.NumZSectors} sectors.");

        if (room.Sectors[x, z].IsAnyWall)
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is a wall; place the light in a sector that is open.");
    }

    // The editor keeps a dragged light inside its room and out of the walls (EditorActions.MoveObject); the command refuses what the editor would not do.
    private static void EnsureOpenPoint(Room room, Vector3 position)
    {
        LightSettingsRules.CheckFinite(position.X, "x");
        LightSettingsRules.CheckFinite(position.Y, "y");
        LightSettingsRules.CheckFinite(position.Z, "z");

        int x = (int)MathF.Floor(position.X / Level.SectorSizeUnit);
        int z = (int)MathF.Floor(position.Z / Level.SectorSizeUnit);

        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The point ({position.X}, {position.Z}) is outside the room, which spans 0 to {room.NumXSectors * Level.SectorSizeUnit} along x and 0 to {room.NumZSectors * Level.SectorSizeUnit} along z, in world units.");

        if (room.Sectors[x, z].IsAnyWall)
            throw new CommandInvalidArgumentsException($"The point ({position.X}, {position.Z}) is in the wall sector ({x}, {z}); give a point in a sector that is open.");
    }
}
