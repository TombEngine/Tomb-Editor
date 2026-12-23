#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Gives the address of the objects of a level as the objects commands take it: the slot of the room, the index in the object list of the room and the fingerprint of that list. The list and the
/// fingerprint of a room are computed once for the life of the book, so a query that addresses many objects of one room does not hash the list for each of them.
/// </summary>
/// <remarks>A book is for one read of the level: it does not follow later changes.</remarks>
/// <param name="level">The level.</param>
internal sealed class ObjectAddressBook(Level level)
{
    private readonly Dictionary<Room, (IReadOnlyList<ObjectInstance> Objects, string Fingerprint)> _rooms = new(ReferenceEqualityComparer.Instance);

    /// <summary>An object of a room with its address.</summary>
    /// <param name="Instance">The object.</param>
    /// <param name="Summary">The summary of the object, with its room and index.</param>
    /// <param name="Fingerprint">The fingerprint of the object list of the room.</param>
    public sealed record Entry(ObjectInstance Instance, ObjectSummary Summary, string Fingerprint);

    /// <summary>Gets the object list of a room.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The objects in the order of their indexes.</returns>
    public IReadOnlyList<ObjectInstance> ObjectsOf(Room room)
        => Get(room).Objects;

    /// <summary>Gets the fingerprint of the object list of a room.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The fingerprint, as <c>objects.list</c> gives it.</returns>
    public string FingerprintOf(Room room)
        => Get(room).Fingerprint;

    /// <summary>Finds the address of an object.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The object with its address, or <see langword="null"/> when it is in no room of the level.</returns>
    public Entry? Find(ObjectInstance instance)
    {
        if (instance.Room is not { } room)
            return null;

        int slot = Array.IndexOf(level.Rooms, room);

        if (slot < 0)
            return null;

        (IReadOnlyList<ObjectInstance> objects, string fingerprint) = Get(room);

        for (int index = 0; index < objects.Count; index++)
        {
            if (ReferenceEquals(objects[index], instance))
                return new Entry(instance, ObjectList.Summarize(instance, slot, index, level.Settings), fingerprint);
        }

        return null;
    }

    /// <summary>Lists the objects of one kind in one room or in every room, with their addresses.</summary>
    /// <typeparam name="T">The kind of object.</typeparam>
    /// <param name="slot">The slot of the room, or <see langword="null"/> for every room in the order of the slots.</param>
    /// <returns>The objects, by room and then by index.</returns>
    /// <exception cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException">The slot names no room.</exception>
    public IEnumerable<Entry> ListOf<T>(int? slot)
        where T : ObjectInstance
    {
        if (slot is { } only)
            return ListOf<T>(only, RoomLookup.Get(level, only));

        var entries = new List<Entry>();

        for (int index = 0; index < level.Rooms.Length; index++)
        {
            if (level.Rooms[index] is { } room)
                entries.AddRange(ListOf<T>(index, room));
        }

        return entries;
    }

    private List<Entry> ListOf<T>(int slot, Room room)
        where T : ObjectInstance
    {
        (IReadOnlyList<ObjectInstance> objects, string fingerprint) = Get(room);
        var entries = new List<Entry>();

        for (int index = 0; index < objects.Count; index++)
        {
            if (objects[index] is T instance)
                entries.Add(new Entry(instance, ObjectList.Summarize(instance, slot, index, level.Settings), fingerprint));
        }

        return entries;
    }

    private (IReadOnlyList<ObjectInstance> Objects, string Fingerprint) Get(Room room)
    {
        if (!_rooms.TryGetValue(room, out var entry))
        {
            IReadOnlyList<ObjectInstance> objects = ObjectList.Of(room);

            entry = (objects, ObjectList.Fingerprint(objects));
            _rooms.Add(room, entry);
        }

        return entry;
    }
}
