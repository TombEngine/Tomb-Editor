#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TombLib.IO;

namespace TombLib.LevelData;

/// <summary>
/// Records the part of a level that a room structure operation (delete, split, merge, crop, rotate, flip room
/// create/delete, split sector object) can change, and writes it back into the SAME objects.
/// </summary>
/// <remarks>
/// The snapshot keeps the slots of the rooms involved, the script ID table, what the extensions keep and the field values of every room and
/// object involved. <see cref="Restore"/> writes those values back into the same objects, so every other reference to a
/// room or an object (older undo entries, selections) stays valid.
/// The primary rooms are the requested rooms and their flip rooms. They are recorded in full: room properties, every
/// sector and its splits. The other rooms involved (every room that shares a portal with a primary room, with its flip
/// room, and every room whose triggers point to an object or room of the set) are recorded lightly: the room and its
/// objects, and per sector only the portal, ghost block and trigger links. An edit to the geometry or the textures of
/// such a room therefore survives <see cref="Restore"/>.
/// <see cref="Commit"/> marks the end of the operation. It records the rooms the operation created, so that
/// <see cref="Restore"/> clears exactly their slots and leaves rooms that arrived later (for example a paste) alone.
/// <see cref="CanRestore"/> tells whether the level still allows a restore without breaking script IDs, Lua names or room slots.
/// </remarks>
public sealed class RoomStructureSnapshot
{
    /// <summary>
    /// How the snapshot treats one instance field.
    /// </summary>
    public enum FieldKind
    {
        /// <summary>A value type or a string: copied by value.</summary>
        Value,

        /// <summary>A delegate (for example an event field): the delegate instance is stored.</summary>
        Delegate,

        /// <summary>A reference to another object, stored by identity. The referenced object must be snapshotted on its own if the operations change it.</summary>
        Reference,

        /// <summary>A <see cref="List{T}"/>: the content is copied and refilled into the same list.</summary>
        List,

        /// <summary>A <see cref="HashSet{T}"/>: the content is copied and refilled into the same set.</summary>
        Set,

        /// <summary>A <see cref="Dictionary{TKey, TValue}"/>: the content is copied and refilled into the same dictionary.</summary>
        Dictionary,

        /// <summary>An array: the elements are copied and written back into the same array.</summary>
        Array,

        /// <summary>A derived cache that is not snapshotted (see the skip list).</summary>
        Skipped
    }

    // Fields that are not snapshotted. A rebuilt field is left alone, a reset field is set back to its default value.
    private static readonly (Type Owner, string Name, bool Reset)[] s_skippedFields =
    [
        (typeof(Room), nameof(Room.Plain), false), // Rebuilt by Room.Rebuild.
        (typeof(Room), nameof(Room.Added), false), // Rebuilt by Room.Rebuild.
        (typeof(Room), nameof(Room.RoomLight), false), // Compares the room with what it was last lit from.
        (typeof(Room), nameof(Room.RoomPicker), false), // Notices the rebuild of the faces.
        (typeof(Room), nameof(Room.PendingRelight), false), // Set by the rebuild.
        (typeof(Room), "_portalsCache", true) // Only used by the level compiler, which fills it first.
    ];

    private static readonly ConcurrentDictionary<Type, FieldLayout[]> s_layouts = new();

    private readonly List<(int Index, Room Room)> _closureSlots;
    private readonly IHasScriptID[] _scriptIds;
    private readonly ExtensionParts _extensionParts;
    private readonly List<ObjectState> _states;
    private readonly List<SectorLinks> _sectorLinks;
    private readonly HashSet<object> _capturedObjects;
    private readonly HashSet<string> _capturedLuaNames;
    private readonly HashSet<string> _sharedLuaNames;
    private readonly HashSet<Room> _slotRooms;
    private readonly HashSet<Room> _roomSet;
    private List<Room> _createdRooms = [];

    private RoomStructureSnapshot(
        Level level,
        List<Room> rooms,
        int primaryCount,
        List<ObjectState> states,
        List<SectorLinks> sectorLinks,
        HashSet<object> capturedObjects)
    {
        Level = level;
        Rooms = rooms;
        PrimaryRooms = rooms.Take(primaryCount).ToList();
        _roomSet = [.. rooms];
        _states = states;
        _sectorLinks = sectorLinks;
        _capturedObjects = capturedObjects;
        _slotRooms = [.. level.Rooms.OfType<Room>()];
        _closureSlots = [.. rooms.Select(room => (Index: Array.IndexOf(level.Rooms, room), Room: room)).Where(entry => entry.Index >= 0)];
        _scriptIds = level.GlobalScriptingIdsTable.Capture();
        _extensionParts = level.ExtensionParts;
        _capturedLuaNames = [.. capturedObjects.OfType<IHasLuaName>().Select(instance => instance.LuaName).Where(name => !string.IsNullOrEmpty(name))];
        _sharedLuaNames = FindSharedLuaNames();
    }

    // The captured Lua names that objects outside the recorded rooms carried already. An old level can hold such duplicates, and a restore
    // that brings back the same duplicate is no reason to refuse; only a name that an outside object takes later is.
    private HashSet<string> FindSharedLuaNames()
    {
        var shared = new HashSet<string>();

        if (_capturedLuaNames.Count == 0)
            return shared;

        foreach (var room in Level.Rooms)
        {
            if (room is null || _roomSet.Contains(room))
                continue;

            foreach (var instance in room.Objects.OfType<IHasLuaName>())
            {
                if (!string.IsNullOrEmpty(instance.LuaName) && _capturedLuaNames.Contains(instance.LuaName))
                    shared.Add(instance.LuaName);
            }
        }

        return shared;
    }

    /// <summary>
    /// The level the snapshot belongs to.
    /// </summary>
    public Level Level { get; }

    /// <summary>
    /// The rooms the snapshot covers: the primary rooms first, then their portal neighbors and the rooms with triggers that point into them.
    /// </summary>
    public IReadOnlyList<Room> Rooms { get; }

    /// <summary>
    /// The requested rooms and their flip rooms, which the snapshot records in full.
    /// </summary>
    public IReadOnlyList<Room> PrimaryRooms { get; }

    /// <summary>
    /// The rooms that the operation created, known after <see cref="Commit"/>. Empty before.
    /// </summary>
    public IReadOnlyList<Room> CreatedRooms => _createdRooms;

    /// <summary>
    /// The objects the snapshot recorded (the objects of the recorded rooms, and the extra objects given to <see cref="Capture"/>).
    /// </summary>
    public IReadOnlyCollection<ObjectInstance> CapturedObjects => [.. _capturedObjects.OfType<ObjectInstance>()];

    /// <summary>
    /// Records the state of the given (primary) rooms and everything that an operation on them can touch. The light rooms are
    /// added to the rooms recorded lightly; they are for the caller that knows rooms the portals of the primary rooms no longer reach.
    /// The extra objects are recorded as well, wherever they are: an object that an earlier state held and the operation removed is
    /// part of no room any more, and recording it is what lets a restore put its room link back to "removed" instead of leaving it stale.
    /// </summary>
    public static RoomStructureSnapshot Capture(
        Level level,
        IEnumerable<Room> rooms,
        IEnumerable<Room>? lightRooms = null,
        IEnumerable<ObjectInstance>? extraObjects = null)
    {
        var closure = GetClosure(level, rooms, lightRooms ?? [], out var primaryCount);
        var states = new List<ObjectState>();
        var sectorLinks = new List<SectorLinks>();
        var captured = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var capturedObjects = new HashSet<object>(ReferenceEqualityComparer.Instance);

        void Add(object target)
        {
            if (captured.Add(target))
                states.Add(new ObjectState(target));
        }

        for (int index = 0; index < closure.Count; index++)
        {
            var room = closure[index];
            bool primary = index < primaryCount;

            Add(room);

            if (room.Sectors is null)
                continue;

            if (primary)
                AddFullSectors(room, Add);
            else
                AddSectorLinks(room, sectorLinks);

            foreach (var instance in room.AnyObjects)
            {
                Add(instance);
                capturedObjects.Add(instance);
            }
        }

        foreach (var instance in extraObjects ?? [])
        {
            if (capturedObjects.Add(instance))
                Add(instance);
        }

        return new RoomStructureSnapshot(level, closure, primaryCount, states, sectorLinks, capturedObjects);
    }

    private static void AddFullSectors(Room room, Action<object> add)
    {
        add(room.Properties);

        foreach (var sector in room.Sectors)
        {
            add(sector);
            add(sector.Looks);

            foreach (var split in sector.ExtraFloorSplits)
                add(split);

            foreach (var split in sector.ExtraCeilingSplits)
                add(split);
        }
    }

    private static void AddSectorLinks(Room room, List<SectorLinks> sectorLinks)
    {
        foreach (var sector in room.Sectors)
            sectorLinks.Add(new SectorLinks(sector));
    }

    /// <summary>
    /// Marks the end of the operation: records the rooms that now occupy a slot without having occupied one at capture time.
    /// </summary>
    public void Commit()
        => _createdRooms = [.. Level.Rooms.OfType<Room>().Where(room => !_slotRooms.Contains(room))];

    /// <summary>
    /// Tells whether <see cref="Restore"/> can run without damaging the level. It cannot when a room that arrived after the
    /// operation holds one of the slots the snapshot rooms need, when an object outside the snapshot rooms took over a script ID
    /// of a captured object, or when such an object took over the Lua name of a captured object
    /// (a name that outside objects already carried when the snapshot was taken does not count).
    /// </summary>
    public bool CanRestore()
    {
        foreach (var (index, room) in _closureSlots)
        {
            var current = Level.Rooms[index];

            if (current is not null && current != room && !_createdRooms.Contains(current))
                return false;
        }

        for (int index = 0; index < _scriptIds.Length; index++)
        {
            var wanted = _scriptIds[index];

            if (wanted is null || !_capturedObjects.Contains(wanted))
                continue;

            var holder = Level.GlobalScriptingIdsTable[index];

            if (holder is ObjectInstance candidate && !ReferenceEquals(holder, wanted) && IsOutsideObject(candidate))
                return false;
        }

        if (_capturedLuaNames.Count == 0)
            return true;

        foreach (var room in Level.Rooms)
        {
            if (room is null || _roomSet.Contains(room) || _createdRooms.Contains(room))
                continue;

            foreach (var instance in room.Objects.OfType<IHasLuaName>())
            {
                if (!string.IsNullOrEmpty(instance.LuaName) && _capturedLuaNames.Contains(instance.LuaName) && !_sharedLuaNames.Contains(instance.LuaName))
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Writes the recorded state back. Returns the rooms of the snapshot that exist in the level afterwards. They need
    /// a geometry rebuild (and a relight), which the caller decides on.
    /// </summary>
    public IReadOnlyCollection<Room> Restore()
    {
        // Free the slots of the rooms the operation created, then put the snapshot rooms back. Other slots stay as they are.
        foreach (var room in _createdRooms)
        {
            int index = Array.IndexOf(Level.Rooms, room);

            if (index >= 0)
                Level.Rooms[index] = null;
        }

        foreach (var (index, room) in _closureSlots)
            Level.Rooms[index] = room;

        foreach (var state in _states)
            state.Restore();

        foreach (var links in _sectorLinks)
            links.Restore();

        // The operation can have made them mean other rooms and objects.
        Level.ExtensionParts = _extensionParts;

        // An entry held by an object outside the snapshot rooms is left alone, and only captured objects are written back.
        Level.GlobalScriptingIdsTable.Restore(
            _scriptIds,
            instance => instance is ObjectInstance candidate && IsOutsideObject(candidate),
            instance => _capturedObjects.Contains(instance));

        return Rooms.Where(room => Array.IndexOf(Level.Rooms, room) >= 0).ToList();
    }

    // An object that lives in a room the snapshot neither covers nor created.
    private bool IsOutsideObject(ObjectInstance candidate)
        => candidate is { Room: { } room } &&
           !_capturedObjects.Contains(candidate) &&
           !_roomSet.Contains(room) &&
           !_createdRooms.Contains(room) &&
           Array.IndexOf(Level.Rooms, room) >= 0;

    /// <summary>
    /// Describes how the snapshot treats each instance field of a type, including fields of its base types,
    /// as sorted lines of the form <c>Type.Field: Kind</c>. Used by the guard test, so that a new field is a deliberate decision.
    /// </summary>
    internal static IReadOnlyList<string> DescribeFields(Type type)
        => GetLayout(type)
            .Select(field => $"{field.Info.DeclaringType?.Name}.{field.Name}: {field.Kind}")
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

    private static List<Room> GetClosure(Level level, IEnumerable<Room> rooms, IEnumerable<Room> lightRooms, out int primaryCount)
    {
        var closure = new List<Room>();
        var set = new HashSet<Room>();

        void Add(Room? room)
        {
            if (room is not null && set.Add(room))
                closure.Add(room);
        }

        foreach (var room in rooms)
        {
            if (room is null)
                continue;

            foreach (var version in room.Versions)
                Add(version);
        }

        var primary = closure.ToList();
        primaryCount = primary.Count;

        // Rooms that share a portal with the primary rooms, with their flip rooms.
        foreach (var room in primary)
        {
            if (room.Sectors is null)
                continue;

            foreach (var portal in room.Portals)
            {
                Add(portal.AdjoiningRoom);
                Add(portal.AdjoiningRoom?.AlternateOpposite);
            }
        }

        // Rooms the caller names as light rooms. A redo records the neighbors of rooms that no longer have portals this way.
        foreach (var room in lightRooms)
            Add(room);

        // Rooms whose triggers point to a primary room or to an object in a primary room.
        var referenced = new HashSet<object>(ReferenceEqualityComparer.Instance);

        foreach (var room in primary)
        {
            referenced.Add(room);

            if (room.Sectors is null)
                continue;

            foreach (var instance in room.AnyObjects)
                referenced.Add(instance);
        }

        foreach (var room in level.Rooms)
        {
            if (room?.Sectors is null || set.Contains(room))
                continue;

            if (room.Triggers.Any(trigger => PointsToAny(trigger, referenced)))
                Add(room);
        }

        return closure;
    }

    private static bool PointsToAny(TriggerInstance trigger, HashSet<object> referenced)
        => IsReferenced(trigger.Plugin, referenced) || IsReferenced(trigger.Target, referenced) ||
           IsReferenced(trigger.Timer, referenced) || IsReferenced(trigger.Extra, referenced);

    private static bool IsReferenced(ITriggerParameter? parameter, HashSet<object> referenced)
        => parameter is not null && referenced.Contains(parameter);

    private static FieldLayout[] GetLayout(Type type)
        => s_layouts.GetOrAdd(type, BuildLayout);

    private static FieldLayout[] BuildLayout(Type type)
    {
        var layout = new List<FieldLayout>();
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (var info in current.GetFields(flags))
            {
                var name = GetFieldName(info);
                var skip = s_skippedFields.FirstOrDefault(entry => entry.Owner == current && entry.Name == name);

                if (skip.Owner is not null)
                    layout.Add(new FieldLayout(info, name, FieldKind.Skipped, null, skip.Reset));
                else
                    layout.Add(CreateLayout(info, name));
            }
        }

        return [.. layout];
    }

    private static FieldLayout CreateLayout(FieldInfo info, string name)
    {
        var type = info.FieldType;

        if (type.IsValueType || type == typeof(string))
            return new FieldLayout(info, name, FieldKind.Value, null, false);

        if (typeof(Delegate).IsAssignableFrom(type))
            return new FieldLayout(info, name, FieldKind.Delegate, null, false);

        if (type.IsArray)
            return new FieldLayout(info, name, FieldKind.Array, new ArrayAccessor(), false);

        if (type.IsGenericType)
        {
            var definition = type.GetGenericTypeDefinition();
            var arguments = type.GetGenericArguments();

            if (definition == typeof(List<>))
                return new FieldLayout(info, name, FieldKind.List, CreateAccessor(typeof(ListAccessor<>), arguments), false);

            if (definition == typeof(HashSet<>))
                return new FieldLayout(info, name, FieldKind.Set, CreateAccessor(typeof(SetAccessor<>), arguments), false);

            if (definition == typeof(Dictionary<,>))
                return new FieldLayout(info, name, FieldKind.Dictionary, CreateAccessor(typeof(DictionaryAccessor<,>), arguments), false);
        }

        return new FieldLayout(info, name, FieldKind.Reference, null, false);
    }

    private static CollectionAccessor CreateAccessor(Type definition, Type[] arguments)
        => Activator.CreateInstance(definition.MakeGenericType(arguments)) as CollectionAccessor
            ?? throw new InvalidOperationException($"Cannot create a collection accessor for {definition.Name}.");

    // Auto-property backing fields are named <Name>k__BackingField.
    private static string GetFieldName(FieldInfo info)
    {
        var name = info.Name;

        if (name.StartsWith('<') && name.EndsWith(">k__BackingField", StringComparison.Ordinal))
            return name[1..name.IndexOf('>')];

        return name;
    }

    private sealed class FieldLayout(FieldInfo info, string name, FieldKind kind, CollectionAccessor? accessor, bool reset)
    {
        public FieldInfo Info { get; } = info;

        public string Name { get; } = name;

        public FieldKind Kind { get; } = kind;

        public CollectionAccessor? Accessor { get; } = accessor;

        public bool Reset { get; } = reset;
    }

    // The light record of a sector in a room that is not primary: the links to sector based objects.
    private sealed class SectorLinks
    {
        private readonly Sector _sector;
        private readonly PortalInstance? _floorPortal;
        private readonly PortalInstance? _wallPortal;
        private readonly PortalInstance? _ceilingPortal;
        private readonly GhostBlockInstance? _ghostBlock;
        private readonly TriggerInstance[] _triggers;

        public SectorLinks(Sector sector)
        {
            _sector = sector;
            _floorPortal = sector.FloorPortal;
            _wallPortal = sector.WallPortal;
            _ceilingPortal = sector.CeilingPortal;
            _ghostBlock = sector.GhostBlock;
            _triggers = [.. sector.Triggers];
        }

        public void Restore()
        {
            _sector.FloorPortal = _floorPortal;
            _sector.WallPortal = _wallPortal;
            _sector.CeilingPortal = _ceilingPortal;
            _sector.GhostBlock = _ghostBlock;
            _sector.Triggers.Clear();
            _sector.Triggers.AddRange(_triggers);
        }
    }

    private sealed class ObjectState
    {
        private readonly object _target;
        private readonly FieldLayout[] _layout;
        private readonly object?[] _values;
        private readonly object?[] _contents;

        public ObjectState(object target)
        {
            _target = target;
            _layout = GetLayout(target.GetType());
            _values = new object?[_layout.Length];
            _contents = new object?[_layout.Length];

            for (int i = 0; i < _layout.Length; i++)
            {
                var field = _layout[i];

                if (field.Kind == FieldKind.Skipped)
                    continue;

                var value = field.Info.GetValue(target);
                _values[i] = value;

                if (field.Accessor is not null && value is not null)
                    _contents[i] = field.Accessor.Copy(value);
            }
        }

        public void Restore()
        {
            for (int i = 0; i < _layout.Length; i++)
            {
                var field = _layout[i];

                if (field.Kind == FieldKind.Skipped)
                {
                    if (field.Reset)
                        field.Info.SetValue(_target, null);

                    continue;
                }

                if (field.Accessor is null)
                {
                    field.Info.SetValue(_target, _values[i]);
                    continue;
                }

                // A collection keeps its identity: put the original back and refill it.
                var collection = _values[i];

                if (!ReferenceEquals(field.Info.GetValue(_target), collection))
                    field.Info.SetValue(_target, collection);

                if (collection is not null)
                    field.Accessor.Refill(collection, _contents[i]);
            }
        }
    }

    // Copies are null for an empty collection, which keeps the snapshot of a large room small.
    private abstract class CollectionAccessor
    {
        public abstract object? Copy(object collection);

        public abstract void Refill(object collection, object? copy);
    }

    private sealed class ListAccessor<T> : CollectionAccessor
    {
        public override object? Copy(object collection)
            => ((List<T>)collection).Count == 0 ? null : new List<T>((List<T>)collection);

        public override void Refill(object collection, object? copy)
        {
            var list = (List<T>)collection;
            list.Clear();

            if (copy is not null)
                list.AddRange((List<T>)copy);
        }
    }

    private sealed class SetAccessor<T> : CollectionAccessor
    {
        public override object? Copy(object collection)
        {
            var set = (HashSet<T>)collection;
            return set.Count == 0 ? null : new HashSet<T>(set, set.Comparer);
        }

        public override void Refill(object collection, object? copy)
        {
            var set = (HashSet<T>)collection;
            set.Clear();

            if (copy is not null)
                set.UnionWith((HashSet<T>)copy);
        }
    }

    private sealed class DictionaryAccessor<TKey, TValue> : CollectionAccessor
        where TKey : notnull
    {
        public override object? Copy(object collection)
        {
            var dictionary = (Dictionary<TKey, TValue>)collection;
            return dictionary.Count == 0 ? null : new Dictionary<TKey, TValue>(dictionary, dictionary.Comparer);
        }

        public override void Refill(object collection, object? copy)
        {
            var dictionary = (Dictionary<TKey, TValue>)collection;
            dictionary.Clear();

            if (copy is null)
                return;

            foreach (var entry in (Dictionary<TKey, TValue>)copy)
                dictionary.Add(entry.Key, entry.Value);
        }
    }

    private sealed class ArrayAccessor : CollectionAccessor
    {
        public override object? Copy(object collection)
            => ((Array)collection).Length == 0 ? null : ((Array)collection).Clone();

        public override void Refill(object collection, object? copy)
        {
            if (copy is not null)
                Array.Copy((Array)copy, (Array)collection, ((Array)collection).Length);
        }
    }
}
