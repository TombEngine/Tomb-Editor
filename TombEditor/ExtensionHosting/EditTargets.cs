#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// The rooms and the objects that the changes of one edit can name: those of the level and those that the edit adds.
/// </summary>
/// <param name="level">The level.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class EditTargets(Level level, LevelIds ids, LevelEditRefusals refusals)
{
    private readonly HashSet<object> _taken = [];
    private readonly HashSet<Room> _deleted = [];
    private readonly Dictionary<object, long> _newNumbers = [];
    private readonly HashSet<long> _usedNumbers = [];
    private Dictionary<RoomId, Room>? _rooms;
    private Dictionary<ObjectId, ObjectInstance>? _objects;

    /// <summary>Gets the numbers that the extension made for what the edit adds.</summary>
    public IReadOnlyDictionary<object, long> NewNumbers => _newNumbers;

    /// <summary>Gets the rooms that the level loses, flip rooms among them.</summary>
    public IReadOnlySet<Room> Deleted => _deleted;

    private Dictionary<RoomId, Room> Rooms => _rooms ??= level.ExistingRooms.ToDictionary(ids.GetId);

    private Dictionary<ObjectId, ObjectInstance> Objects => _objects ??= level.ExistingRooms.SelectMany(static room => room.AnyObjects).Distinct().ToDictionary(ids.GetId);

    /// <summary>Adds a new room.</summary>
    /// <param name="room">The room, which is not in the level yet.</param>
    /// <param name="id">The id that the extension made for it, or <see langword="null"/>.</param>
    /// <exception cref="LevelEditRefusedException">The id cannot be that of something new.</exception>
    public void Add(Room room, RoomId? id)
    {
        if (id is not { } given)
            return;

        Reserve(room, given.Number);
        Rooms.Add(given, room);
    }

    /// <summary>Adds a new object.</summary>
    /// <param name="instance">The object, which is not in the level yet.</param>
    /// <param name="id">The id that the extension made for it, or <see langword="null"/>.</param>
    /// <exception cref="LevelEditRefusedException">The id cannot be that of something new.</exception>
    public void Add(ObjectInstance instance, ObjectId? id)
    {
        if (id is not { } given)
            return;

        Reserve(instance, given.Number);
        Objects.Add(given, instance);
    }

    /// <summary>Notes that the level loses a room, which no change can use then.</summary>
    /// <param name="room">The room.</param>
    public void Delete(Room room)
        => _deleted.Add(room);

    /// <summary>Finds a room that the level has after the edit.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The room.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such room.</exception>
    public Room FindRoom(RoomId id)
    {
        Room room = FindAnyRoom(id);

        if (_deleted.Contains(room))
            throw refusals.Create("RoomDeleted");

        return room;
    }

    /// <summary>Finds a room, also one that the edit deletes.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The room.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such room.</exception>
    public Room FindAnyRoom(RoomId id)
        => Rooms.TryGetValue(id, out Room? room) ? room : throw refusals.Create("RoomGone");

    /// <summary>Looks for a room, also one that the edit deletes.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The room, or <see langword="null"/> when there is none.</returns>
    public Room? TryFindRoom(RoomId id)
        => Rooms.GetValueOrDefault(id);

    /// <summary>Finds an object that has a place, or a ghost block, and notes that a change is for it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The object, a <see cref="PositionBasedObjectInstance"/> or a <see cref="GhostBlockInstance"/>.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such object, or another change is for it.</exception>
    public ObjectInstance TakeObject(ObjectId id)
        => FindObject(id) is PortalInstance or TriggerInstance ? throw refusals.Create("ObjectFixed") : TakeObject<ObjectInstance>(id, "ObjectFixed");

    /// <summary>Finds a portal, and notes that a change is for it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The portal.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such portal, or another change is for it.</exception>
    public PortalInstance TakePortal(ObjectId id)
        => TakeObject<PortalInstance>(id, "NoPortal");

    /// <summary>Finds a trigger, and notes that a change is for it.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The trigger.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such trigger, or another change is for it.</exception>
    public TriggerInstance TakeTrigger(ObjectId id)
        => TakeObject<TriggerInstance>(id, "NoTrigger");

    /// <summary>Finds what a trigger can point at, also something that another change is for or that the edit deletes.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The object.</returns>
    /// <exception cref="LevelEditRefusedException">There is no such object.</exception>
    public ObjectInstance FindObject(ObjectId id)
        => TryFindObject(id) ?? throw refusals.Create("ObjectGone");

    /// <summary>Looks for an object, also one that the edit deletes.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The object, or <see langword="null"/> when there is none.</returns>
    public ObjectInstance? TryFindObject(ObjectId id)
        => Objects.GetValueOrDefault(id);

    /// <summary>Notes that a change is for something.</summary>
    /// <param name="target">What it is for.</param>
    /// <returns><see langword="false"/> when another change is for it already.</returns>
    public bool Take(object target)
        => _taken.Add(target);

    private void Reserve(object target, long number)
    {
        if (!ids.IsUnused(number) || !_usedNumbers.Add(number))
            throw refusals.Create("IdUsed");

        _newNumbers.Add(target, number);
    }

    private T TakeObject<T>(ObjectId id, string otherKind) where T : ObjectInstance
    {
        ObjectInstance found = FindObject(id);

        if (found is not T instance)
            throw refusals.Create(otherKind);

        if (!Take(found))
            throw refusals.Create("ObjectTwice");

        return instance;
    }
}
