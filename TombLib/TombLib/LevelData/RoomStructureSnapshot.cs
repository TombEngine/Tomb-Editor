#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TombLib.LevelData;

/// <summary>
/// Records the part of a level that a room structure operation (delete, split, merge, crop, rotate, flip room
/// create/delete, split sector object) can change, and writes it back into the SAME objects.
/// </summary>
/// <remarks>
/// The snapshot keeps the <see cref="Level.Rooms"/> slots, the script ID table and the field values of every room,
/// room property object, sector and object involved. <see cref="Restore"/> writes those values back into the same
/// objects, so every other reference to a room or an object (older undo entries, selections) stays valid.
/// The rooms involved are the requested rooms and their flip rooms, every room that shares a portal with them (and its
/// flip room), and every room whose triggers point to an object or room of the set.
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
        (typeof(Room), nameof(Room.RoomGeometry), false), // Rebuilt by Room.Rebuild.
        (typeof(Room), nameof(Room.PendingRelight), false), // Set by the rebuild.
        (typeof(Room), "_portalsCache", true) // Only used by the level compiler, which fills it first.
    ];

    private static readonly ConcurrentDictionary<Type, FieldLayout[]> s_layouts = new();

    private readonly Room?[] _slots;
    private readonly IHasScriptID?[] _scriptIds;
    private readonly List<ObjectState> _states;
    private readonly HashSet<object> _capturedObjects;
    private readonly HashSet<Room> _slotRooms;
    private readonly HashSet<Room> _roomSet;

    private RoomStructureSnapshot(
        Level level,
        List<Room> rooms,
        List<ObjectState> states,
        HashSet<object> capturedObjects)
    {
        Level = level;
        Rooms = rooms;
        _roomSet = [.. rooms];
        _states = states;
        _capturedObjects = capturedObjects;
        _slots = (Room?[])level.Rooms.Clone();
        _slotRooms = [.. _slots.Where(room => room is not null).Select(room => room!)];
        _scriptIds = level.GlobalScriptingIdsTable.Capture();
    }

    /// <summary>
    /// The level the snapshot belongs to.
    /// </summary>
    public Level Level { get; }

    /// <summary>
    /// The rooms the snapshot covers: the requested rooms, their flip rooms, their portal neighbors and the rooms with triggers that point into them.
    /// </summary>
    public IReadOnlyList<Room> Rooms { get; }

    /// <summary>
    /// Records the state of the given rooms and everything that an operation on them can touch.
    /// </summary>
    public static RoomStructureSnapshot Capture(Level level, IEnumerable<Room> rooms)
    {
        var closure = GetClosure(level, rooms);
        var states = new List<ObjectState>();
        var captured = new HashSet<object>(ReferenceEqualityComparer.Instance);

        void Add(object? target)
        {
            if (target is not null && captured.Add(target))
                states.Add(new ObjectState(target));
        }

        foreach (var room in closure)
        {
            Add(room);
            Add(room.Properties);

            if (room.Sectors is null)
                continue;

            foreach (var sector in room.Sectors)
            {
                Add(sector);

                foreach (var split in sector.ExtraFloorSplits)
                    Add(split);

                foreach (var split in sector.ExtraCeilingSplits)
                    Add(split);
            }

            foreach (var instance in room.AnyObjects)
                Add(instance);
        }

        return new RoomStructureSnapshot(level, closure, states, captured);
    }

    /// <summary>
    /// The rooms that exist in the level now but did not occupy a slot when the snapshot was captured.
    /// </summary>
    public IReadOnlyList<Room> GetRoomsCreatedSinceCapture()
        => Level.Rooms.Where(room => room is not null && !_slotRooms.Contains(room)).Select(room => room!).ToList();

    /// <summary>
    /// Writes the recorded state back. Returns the rooms of the snapshot that exist in the level afterwards. They need
    /// a geometry rebuild (and a relight), which the caller decides on.
    /// </summary>
    public IReadOnlyCollection<Room> Restore()
    {
        Array.Copy(_slots, Level.Rooms, _slots.Length);

        foreach (var state in _states)
            state.Restore();

        // An entry that now belongs to an object outside the snapshot rooms (so not created by the operation) is left alone.
        Level.GlobalScriptingIdsTable.Restore(_scriptIds, instance =>
            instance is ObjectInstance { Room: { } room } candidate &&
            !_capturedObjects.Contains(candidate) &&
            !_roomSet.Contains(room) &&
            Array.IndexOf(Level.Rooms, room) >= 0);

        return Rooms.Where(room => Array.IndexOf(Level.Rooms, room) >= 0).ToList();
    }

    /// <summary>
    /// Describes how the snapshot treats each instance field of a type, including fields of its base types,
    /// as sorted lines of the form <c>Type.Field: Kind</c>. Used by the guard test, so that a new field is a deliberate decision.
    /// </summary>
    public static IReadOnlyList<string> DescribeFields(Type type)
        => GetLayout(type)
            .Select(field => $"{field.Info.DeclaringType!.Name}.{field.Name}: {field.Kind}")
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

    private static List<Room> GetClosure(Level level, IEnumerable<Room> rooms)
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
        => (CollectionAccessor)Activator.CreateInstance(definition.MakeGenericType(arguments))!;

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
