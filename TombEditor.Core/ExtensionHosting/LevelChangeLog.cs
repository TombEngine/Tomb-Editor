using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Counts the changes of the open level, and remembers for each room, each object and each part the last change that touched it. So it grows only with the level.
/// </summary>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <remarks>
/// The editor names each object that gets other values, but not always one that goes or moves with something else, such as the triggers of a deleted object or those of a room that is resized, and not what shows a name or a
/// file of the settings, such as the volumes of a renamed event set. So the log looks for these itself when it is asked, and compares the settings too (<see cref="LevelReadings"/>).
/// Only the UI thread asks and says what changed; work in the background can mark the level as changed too.
/// </remarks>
internal sealed class LevelChangeLog(LevelIds ids)
{
    private readonly object _lock = new();
    private readonly Dictionary<RoomId, long> _rooms = [];
    private readonly Dictionary<ObjectId, long> _objects = [];
    private readonly Dictionary<LevelParts, long> _parts = [];

    // The rooms and the objects of the level when it was looked through last, by their ids, because another instance can take over the id of one.
    private Dictionary<RoomId, Frame> _frames = [];
    private Dictionary<ObjectId, Place> _places = [];
    private LevelReadings? _readings;
    private string? _file;
    private TRVersion.Game _engine;
    private long _looked;

    private long _first;
    private long _revision;

    /// <summary>Gets the number of changes so far, over all levels.</summary>
    public long Revision => Interlocked.Read(ref _revision);

    /// <summary>Begins with another level.</summary>
    /// <param name="level">The level, or <see langword="null"/> when none is open.</param>
    public void Open(Level? level)
    {
        lock (_lock)
        {
            _rooms.Clear();
            _objects.Clear();
            _parts.Clear();
            _frames = GetFrames(level);
            _readings = level is null ? null : new LevelReadings(level, ids);
            _places = GetPlaces(level, _readings);
            _file = level?.Settings.LevelFilePath;
            _engine = level?.Settings.GameVersion ?? default;
            _first = _looked = Interlocked.Increment(ref _revision);
        }
    }

    /// <summary>Counts a change.</summary>
    /// <param name="change">What changed, or <see langword="null"/> when that was not said, which happens only for settings and for the data of extensions.</param>
    /// <param name="level">The level.</param>
    public void Add(ILevelChange? change, Level? level)
    {
        lock (_lock)
        {
            Interlocked.Increment(ref _revision);
            _parts[GetPart(change)] = _revision;

            switch (change)
            {
                case RoomGeometryChangedMessage geometry:
                    AddRoom(geometry.Room);

                    // A face behind a portal comes and goes with the heights on this side, and its texture with it.
                    foreach (PortalInstance portal in geometry.Room.Portals)
                    {
                        AddRoom(portal.AdjoiningRoom);

                        if (portal.AdjoiningRoom.AlternateOpposite is { } other)
                            AddRoom(other);
                    }

                    break;

                case RoomSectorPropertiesChangedMessage flags:
                    AddRoom(flags.Room);
                    break;

                case RoomTextureChangedMessage textures:
                    AddRoom(textures.Room);
                    break;

                case RoomPropertiesChangedMessage settings:
                    AddRoom(settings.Room);
                    break;

                case RoomPositionChangedMessage position:
                    AddRoom(position.Room);
                    break;

                case ObjectChangedMessage { Object: ObjectGroup group }:
                    foreach (PositionBasedObjectInstance instance in group)
                        AddObject(instance);

                    break;

                case ObjectChangedMessage { Object: var instance }:
                    AddObject(instance);
                    break;

                case RoomListChangedMessage:
                    LookThroughRooms(level);
                    break;
            }
        }
    }

    /// <summary>Counts a change when the level was saved to another file, which its paths can be relative to.</summary>
    /// <param name="level">The level.</param>
    public void AddSave(Level? level)
    {
        lock (_lock)
        {
            if (level is null || level.Settings.LevelFilePath == _file)
                return;

            _file = level.Settings.LevelFilePath;
            Interlocked.Increment(ref _revision);
            _parts[LevelParts.Settings] = _revision;
        }
    }

    /// <summary>Notes how the level is now, because somebody reads it and asks later what changed since then.</summary>
    /// <param name="level">The level.</param>
    public void LookThrough(Level? level)
    {
        lock (_lock)
            LookThroughAll(level);
    }

    /// <summary>Tells what changed since a revision.</summary>
    /// <param name="revision">The revision.</param>
    /// <param name="level">The level.</param>
    /// <returns>The changes, or <see langword="null"/> when the open level never had the revision.</returns>
    public LevelChanges? GetSince(long revision, Level? level)
    {
        lock (_lock)
        {
            if (revision < _first || revision > _revision)
                return null;

            LookThroughAll(level);

            return new LevelChanges
            {
                Revision = _revision,
                Parts = _parts.Where(part => part.Value > revision).Aggregate(LevelParts.None, static (parts, part) => parts | part.Key),
                Rooms = _rooms.Where(room => room.Value > revision).Select(static room => room.Key).ToHashSet(),
                Objects = _objects.Where(instance => instance.Value > revision).Select(static instance => instance.Key).ToHashSet()
            };
        }
    }

    /// <summary>Gets the part of the level that a change belongs to.</summary>
    /// <param name="change">The change, or <see langword="null"/> when it was not said what changed.</param>
    /// <returns>The part.</returns>
    internal static LevelParts GetPart(ILevelChange? change) => change switch
    {
        RoomListChangedMessage => LevelParts.RoomList,
        RoomGeometryChangedMessage => LevelParts.RoomGeometry,
        RoomSectorPropertiesChangedMessage => LevelParts.SectorFlags,
        RoomTextureChangedMessage => LevelParts.FaceTextures,
        RoomPropertiesChangedMessage or RoomPositionChangedMessage => LevelParts.RoomSettings,
        ObjectChangedMessage => LevelParts.Objects,
        LoadedImportedGeometriesChangedMessage or LoadedScriptsChangedMessage or LoadedSoundCatalogsChangedMessage or LoadedTexturesChangedMessage or LoadedWadsChangedMessage
            or BumpmapsChangedMessage or TextureSoundsChangedMessage => LevelParts.Files,
        AnimatedTexturesChangedMessage => LevelParts.AnimatedTextures,
        EventSetsChangedMessage => LevelParts.EventSets,
        _ => LevelParts.Settings
    };

    private Dictionary<ObjectId, Place> GetPlaces(Level? level, LevelReadings? readings)
    {
        var places = new Dictionary<ObjectId, Place>();

        foreach (Room room in level?.ExistingRooms ?? [])
        {
            foreach (ObjectInstance instance in room.AnyObjects)
                places.TryAdd(ids.GetId(instance), CreatePlace(instance, room, readings));
        }

        return places;
    }

    private Place CreatePlace(ObjectInstance instance, Room room, LevelReadings? readings) => new(
        ids.GetId(room),
        room.WorldPos + ((instance as PositionBasedObjectInstance)?.Position ?? default),
        new Vector3((instance as IRotateableYX)?.RotationX ?? 0.0f, (instance as IRotateableY)?.RotationY ?? 0.0f, (instance as IRotateableYXRoll)?.Roll ?? 0.0f),
        (instance as SectorBasedObjectInstance)?.Area,
        ((instance as PortalInstance)?.AdjoiningRoom ?? (instance as TriggerInstance)?.Target as Room) is { } target ? ids.GetId(target) : null,
        readings?.GetSource(instance));

    private Dictionary<RoomId, Frame> GetFrames(Level? level)
    {
        var frames = new Dictionary<RoomId, Frame>();

        for (int number = 0; number < level?.Rooms.Length; number++)
        {
            if (level.Rooms[number] is { } room)
                frames.TryAdd(ids.GetId(room), new Frame(number, room.Position, room.SectorSize, room.AlternateGroup, room.AlternateOpposite is { } other ? ids.GetId(other) : null));
        }

        return frames;
    }

    private void AddRoom(Room room)
        => AddRoom(ids.GetId(room));

    private void AddRoom(RoomId id)
        => _rooms[id] = _revision;

    private void LookThroughAll(Level? level)
    {
        if (level is null || _looked == _revision)
            return;

        LookThroughRooms(level);

        var readings = new LevelReadings(level, ids);

        if (_readings is not null)
            Add(readings.Compare(_readings));

        _readings = readings;

        Dictionary<ObjectId, Place> places = GetPlaces(level, readings);

        // Which values an object and a room have depends on the engine.
        bool hasOtherEngine = _engine != level.Settings.GameVersion;

        if (hasOtherEngine)
        {
            _engine = level.Settings.GameVersion;

            foreach (Room room in level.ExistingRooms)
                AddRoom(room);
        }

        foreach ((ObjectId id, Place place) in places)
        {
            if (!_places.TryGetValue(id, out Place before) || before != place || hasOtherEngine)
                AddObject(id, before, place);
        }

        foreach ((ObjectId id, Place before) in _places)
        {
            if (!places.ContainsKey(id))
                AddObject(id, before, default);
        }

        (_places, _looked) = (places, _revision);
    }

    private void Add((LevelParts Parts, IReadOnlyList<Room> Rooms) differences)
    {
        foreach (LevelParts part in Enum.GetValues<LevelParts>())
        {
            if (part != LevelParts.None && differences.Parts.HasFlag(part))
                _parts[part] = _revision;
        }

        foreach (Room room in differences.Rooms)
            AddRoom(room);
    }

    private void LookThroughRooms(Level? level)
    {
        Dictionary<RoomId, Frame> frames = GetFrames(level);

        foreach (RoomId id in _frames.Keys.Union(frames.Keys))
        {
            bool isInBoth = _frames.TryGetValue(id, out Frame before) & frames.TryGetValue(id, out Frame now);

            if (isInBoth && before == now)
                continue;

            AddRoom(id);
            _parts[isInBoth && before.Number == now.Number ? LevelParts.RoomSettings : LevelParts.RoomList] = _revision;
        }

        _frames = frames;
    }

    // The place is noted at once, so that a later look finds out when the object has gone from there.
    private void AddObject(ObjectInstance instance)
    {
        ObjectId id = ids.GetId(instance);
        Place before = _places.GetValueOrDefault(id);
        Place now = instance.Room is { } room ? CreatePlace(instance, room, _readings) : default;

        AddObject(id, before, now);

        if (now == default)
            _places.Remove(id);
        else
            _places[id] = now;
    }

    // The sectors of a room name the triggers and portals on them.
    private void AddObject(ObjectId id, Place before, Place now)
    {
        _objects[id] = _revision;
        _parts[LevelParts.Objects] = _revision;

        if (before.Area is not null)
            AddRoom(before.Room);

        if (now.Area is not null)
            AddRoom(now.Room);
    }

    // What a room can get by a change of another room, or without a word.
    private readonly record struct Frame(int Number, VectorInt3 Position, VectorInt2 Size, short FlipMap, RoomId? FlipRoom);

    // Where an object is, in the level and on the sectors of its room, which room it leads to, and what it shows of the settings.
    private readonly record struct Place(RoomId Room, Vector3 Position, Vector3 Rotation, RectangleInt2? Area, RoomId? Target, string? Source);
}
