#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The cores of the Lights command group (see <see cref="ILightServices"/>). The service belongs to one level session.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="lighting">Updates the lighting of rooms.</param>
/// <param name="lookup">Finds the objects and the rooms that the arguments name.</param>
public sealed class LightServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ISettings settings, ILevelLighting lighting, ObjectLookup lookup) : ILightServices
{
    private Level Level
        => session.Level;

    private TRVersion.Game Version
        => Level.Settings.GameVersion;

    /// <inheritdoc />
    public LightResult Add(AddLightArguments arguments)
    {
        Room room = lookup.ResolveRoom(arguments.Room);

        LightSettingsRules.CheckFinite(arguments.Height, "height");
        Vector3 floor = FindOpenFloor(room, arguments.X, arguments.Z);

        LightSettingsRules.EnsureAvailable(arguments.Type, Version);
        LightSettingsRules.Check(arguments.Settings, arguments.Type, Version);

        var light = new LightInstance(arguments.Type);

        LightSettingsRules.Apply(light, null, arguments.Settings);
        light.Position = floor + new Vector3(0.0f, arguments.Height, 0.0f);

        AddToRoom(room, light);
        lighting.UpdateRoom(room);

        return Describe(light, ["type", "position", .. LightSettingsRules.Differences(new LightInstance(arguments.Type), light)]);
    }

    /// <inheritdoc />
    public LightResult Move(MoveLightArguments arguments)
    {
        if (arguments.ToX is null && arguments.ToY is null && arguments.ToZ is null)
            throw new CommandInvalidArgumentsException("Give toX, toY or toZ: the coordinates that change.");

        LightInstance light = ResolveLight(arguments.Target);
        Room room = RoomOf(light);
        Vector3 position = new(arguments.ToX ?? light.Position.X, arguments.ToY ?? light.Position.Y, arguments.ToZ ?? light.Position.Z);

        EnsureOpenPoint(room, position);

        if (position == light.Position)
            return Describe(light, []);

        history.PushObjectTransformed(light);
        light.Position = position;
        lighting.UpdateRoom(room);
        document.AnnounceObjectChange(light, ObjectChangeType.Change);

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
            lighting.UpdateRoom(RoomOf(light));

        return Describe(light, changed);
    }

    /// <inheritdoc />
    public RoomAmbientResult SetRoomAmbient(SetRoomAmbientArguments arguments)
    {
        Room[] rooms = ResolveRooms(arguments.Rooms);
        Vector3 color = RoomAmbientLight.ForVersion(LightSettingsRules.CheckColor(arguments.Color, "color"), Version);
        Room[] changing = [.. rooms.Where(room => room.Properties.AmbientLight != color)];

        if (changing.Length > 0)
        {
            history.PushRoomPropertiesChanged(changing);

            foreach (Room room in changing)
                room.Properties.AmbientLight = color;

            lighting.UpdateRooms(changing);

            foreach (Room room in changing)
                document.AnnounceRoomPropertiesChange(room);
        }

        RoomAmbientEntry[] entries = [.. rooms.Select(room => new RoomAmbientEntry(Slot(room), ToColor(room.Properties.AmbientLight), changing.Contains(room)))];

        return new RoomAmbientResult(entries, !Level.Settings.Engine.Lights.HasColor, rooms.Any(static room => room.PendingRelight));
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

        lighting.UpdateRooms(entries.Where(static entry => entry.Added || entry.Changed.Count > 0).Select(static entry => entry.Room));

        var book = new ObjectAddressBook(Level);
        RoomSunEntry[] answer = [.. entries.Select(entry => new RoomSunEntry(Slot(entry.Room), entry.Added, EntryOf(book, entry.Sun), entry.Changed))];

        return new RoomSunResult(answer, LightGameSupport.Of(LightType.Sun, Level.Settings), rooms.Any(static room => room.PendingRelight));
    }

    /// <inheritdoc />
    public RelightResult Relight(RelightArguments arguments)
    {
        Room[] rooms = arguments.Rooms is null ? [.. Level.ExistingRooms] : ResolveRooms(arguments.Rooms);

        lighting.Relight(rooms);

        return new RelightResult([.. rooms.Select(Slot).Order()], settings.Get(ViewportSettings.HighQualityLightPreview));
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

        history.PushObjectPropertyChanged(light);
        LightSettingsRules.Apply(light, type, settings);
        document.AnnounceObjectChange(light, ObjectChangeType.Change);

        return changed;
    }

    private void AddToRoom(Room room, LightInstance light)
    {
        room.AddObject(Level, light);
        document.AnnounceObjectChange(light, ObjectChangeType.Add);
        history.PushObjectCreated(light);
    }

    private LightInstance ResolveLight(ObjectTarget target)
    {
        ObjectInstance instance = lookup.Resolve(target);

        return instance as LightInstance ?? throw new CommandInvalidArgumentsException($"The object is a {ObjectList.KindOf(instance)}, not a light; lights.list gives the addresses of the lights.");
    }

    private Room[] ResolveRooms(IReadOnlyList<int> slots)
    {
        if (slots.Count == 0)
            throw new CommandInvalidArgumentsException("Give at least one room.");

        return [.. slots.Distinct().Select(lookup.ResolveRoom)];
    }

    private static Room RoomOf(LightInstance light)
        => light.Room ?? throw new CommandRefusedException("The light is not part of a room.", PopupType.Warning);

    private int Slot(Room room)
        => RoomLookup.GetSlot(Level, room);

    private LightResult Describe(LightInstance light, IReadOnlyList<string> changed)
        => new(EntryOf(new ObjectAddressBook(Level), light), changed, SupportOf(light), RoomOf(light).PendingRelight);

    // The baking of the lights knows only whole sectors: a diagonal wall blocks its light as a full wall does, on its open side too.
    private LightGameSupport SupportOf(LightInstance light)
    {
        LightGameSupport support = LightGameSupport.Of(light.Type, Level.Settings);

        if (!light.IsObstructedByRoomGeometry || !LightTypeTraits.CanBeObstructed(light.Type) || RoomOf(light).GetSectorTry(light.SectorPosition) is not { IsDiagonalWall: true })
            return support;

        return support with { Notes = [.. support.Notes, "The light is in a sector with a diagonal wall. The baking takes the whole sector as solid, so the light does not reach the other sectors of the room; set obstructedByGeometry to false to light them."] };
    }

    private static LightEntry EntryOf(ObjectAddressBook book, LightInstance light)
    {
        ObjectAddressBook.Entry entry = book.Find(light) ?? throw new CommandRefusedException("The light is not part of a room.", PopupType.Warning);

        return ObjectDetailsReader.LightEntryOf(entry);
    }

    private static ColorValue ToColor(Vector3 color)
        => new(color.X, color.Y, color.Z);

    // The middle of the floor of a sector, or of the open half of a sector with a diagonal wall.
    private static Vector3 FindOpenFloor(Room room, int x, int z)
    {
        RoomSectors.EnsureInside(room, x, z);

        Sector sector = room.Sectors[x, z];

        if (sector.IsFullWall)
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is a wall; place the light in a sector that is open.");

        return sector.IsDiagonalWall ? new DiagonalWallOpening(room, new VectorInt2(x, z)).Middle : room.GetFloorMidpointPosition(x, z);
    }

    // The editor keeps a dragged light inside its room and out of the walls (ObjectTransforms.MoveTo). It also stops at a sector with a diagonal wall, whose open half the command takes.
    private static void EnsureOpenPoint(Room room, Vector3 position)
    {
        LightSettingsRules.CheckFinite(position.X, "x");
        LightSettingsRules.CheckFinite(position.Y, "y");
        LightSettingsRules.CheckFinite(position.Z, "z");

        int x = (int)MathF.Floor(position.X / Level.SectorSizeUnit);
        int z = (int)MathF.Floor(position.Z / Level.SectorSizeUnit);

        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The point ({position.X}, {position.Z}) is outside the room, which spans 0 to {room.NumXSectors * Level.SectorSizeUnit} along x and 0 to {room.NumZSectors * Level.SectorSizeUnit} along z, in world units.");

        Sector sector = room.Sectors[x, z];

        if (sector.IsFullWall)
            throw new CommandInvalidArgumentsException($"The point ({position.X}, {position.Z}) is in the wall sector ({x}, {z}); give a point in a sector that is open.");

        if (!sector.IsDiagonalWall)
            return;

        var opening = new DiagonalWallOpening(room, new VectorInt2(x, z));

        if (!opening.Contains(position))
        {
            throw new CommandInvalidArgumentsException(
                $"The point ({position.X}, {position.Z}) is in the solid half of the sector ({x}, {z}), on its diagonal wall or behind it. "
                + $"The open half is at the corner {EnumNames.Of(opening.Corner)}, and its middle is ({opening.Middle.X:0}, {opening.Middle.Z:0}).");
        }
    }
}
