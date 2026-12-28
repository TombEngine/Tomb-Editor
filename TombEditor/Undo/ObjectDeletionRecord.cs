#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombLib.LevelData;

namespace TombEditor;

/// <summary>
/// What deleting some objects and triggers takes with it, recorded before the deletion so that an undo can put all of it back:
/// the place of each position based object in the object list of its room, and the triggers that the deletion removes (they can be
/// in any room), each at its place in the trigger list of every sector it covers. A trigger goes with an object when it points at the object
/// through its target, its timer or its extra. One record covers a whole delete step, so the level is scanned once for the triggers and once
/// for the Lua names, however many objects the step holds.
/// </summary>
internal sealed class ObjectDeletionRecord
{
    private readonly List<RemovedObject> _objects;
    private readonly List<RemovedTrigger> _triggers;
    private ObjectDeletionGroup? _group;

    private ObjectDeletionRecord(List<RemovedObject> objects, List<RemovedTrigger> triggers, int pointingTriggerCount)
    {
        _objects = objects;
        _triggers = triggers;
        PointingTriggerCount = pointingTriggerCount;
    }

    /// <summary>
    /// Gets the number of recorded triggers that were not given to <see cref="Capture"/> but found because they point at a recorded object
    /// (the triggers that a delete removes besides the selected ones).
    /// </summary>
    public int PointingTriggerCount { get; }

    /// <summary>
    /// Gets the number of recorded objects that a trigger can point at.
    /// </summary>
    public int ObjectCount => _objects.Count(removed => Level.IsTriggerTarget(removed.Instance));

    /// <summary>
    /// Gets the number of recorded objects and triggers.
    /// </summary>
    public int Count => _objects.Count + _triggers.Count;

    /// <summary>
    /// Gets the rooms that the recorded objects and triggers were part of, once for each of them.
    /// </summary>
    public IEnumerable<Room> Rooms => _objects.Select(static removed => removed.Room).Concat(_triggers.Select(static removed => removed.Room));

    /// <summary>
    /// Makes this record a member of a group of records that are undone as one step (the ticks of an eraser stroke): the check of an undo accepts
    /// an object or trigger that another record of the group restores, because the undo checks every record before it restores any.
    /// </summary>
    public void JoinGroup(ObjectDeletionGroup group)
    {
        _group = group;
        group.Records.Add(this);
    }

    /// <summary>
    /// Records objects and triggers that are still part of their rooms, together with the triggers that point at the objects. An object that was
    /// removed already (it has no room) is recorded with <paramref name="removedFrom"/> as its room; it comes back at the end of that room.
    /// When no object is part of a room any more, the level is not scanned: no trigger can be found, and no Lua name is protected.
    /// </summary>
    public static ObjectDeletionRecord Capture(
        Level level,
        IReadOnlyCollection<PositionBasedObjectInstance> objects,
        IReadOnlyCollection<TriggerInstance> triggers,
        Room? removedFrom = null)
    {
        var present = objects.Where(instance => instance.Room is not null).ToList();
        var triggersByReference = present.Count > 0 ? level.GetTriggersByReference() : new Dictionary<ObjectInstance, List<TriggerInstance>>();
        var uniqueNames = FindUniqueNames(level, present);
        var indexes = new Dictionary<Room, Dictionary<PositionBasedObjectInstance, int>>();
        var removedObjects = new List<RemovedObject>();

        foreach (var instance in objects)
        {
            var room = instance.Room ?? removedFrom;

            if (room is null)
                continue;

            int index = instance.Room is null ? -1 : GetIndex(indexes, room, instance);
            string? uniqueName = instance is IHasLuaName { LuaName: { Length: > 0 } luaName } && uniqueNames.Contains(luaName) ? luaName : null;

            removedObjects.Add(new RemovedObject(instance, room, index, uniqueName, IsOverSector(room, instance)));
        }

        var removedTriggers = CollectTriggers(present, triggers, triggersByReference, out int pointingTriggerCount);

        return new ObjectDeletionRecord(removedObjects, removedTriggers, pointingTriggerCount);
    }

    // The index of an object in the object list of its room; the lists of the rooms are indexed once.
    private static int GetIndex(Dictionary<Room, Dictionary<PositionBasedObjectInstance, int>> indexes, Room room, PositionBasedObjectInstance instance)
    {
        if (!indexes.TryGetValue(room, out var roomIndexes))
        {
            roomIndexes = new Dictionary<PositionBasedObjectInstance, int>(ReferenceEqualityComparer.Instance);

            for (int position = 0; position < room.Objects.Count; position++)
                roomIndexes[room.Objects[position]] = position;

            indexes[room] = roomIndexes;
        }

        return roomIndexes.GetValueOrDefault(instance, -1);
    }

    // The Lua names that only the given objects carry. A name that must stay unique when the objects come back: the deleted objects that share
    // a name are no reason to refuse the undo, and neither is a name that other objects of the level shared already.
    private static HashSet<string> FindUniqueNames(Level level, List<PositionBasedObjectInstance> present)
    {
        var deletedCounts = new Dictionary<string, int>();

        foreach (var instance in present)
        {
            if (instance is IHasLuaName { LuaName: { Length: > 0 } luaName })
                deletedCounts[luaName] = deletedCounts.GetValueOrDefault(luaName) + 1;
        }

        var result = new HashSet<string>();

        if (deletedCounts.Count == 0)
            return result;

        var levelCounts = CountLuaNames(level);

        foreach (var (name, deleted) in deletedCounts)
        {
            if (levelCounts.GetValueOrDefault(name) - deleted == 0)
                result.Add(name);
        }

        return result;
    }

    // The triggers that the deletion removes: the given ones and the ones that point at a deleted object, each with its sector lists.
    private static List<RemovedTrigger> CollectTriggers(
        List<PositionBasedObjectInstance> present,
        IReadOnlyCollection<TriggerInstance> triggers,
        Dictionary<ObjectInstance, List<TriggerInstance>> triggersByReference,
        out int pointingTriggerCount)
    {
        var given = new HashSet<TriggerInstance>(triggers, ReferenceEqualityComparer.Instance);
        var allTriggers = new HashSet<TriggerInstance>(given, ReferenceEqualityComparer.Instance);

        foreach (var instance in present)
        {
            if (triggersByReference.TryGetValue(instance, out var pointing))
                allTriggers.UnionWith(pointing);
        }

        var removedTriggers = new List<RemovedTrigger>();

        pointingTriggerCount = 0;

        foreach (var trigger in allTriggers)
        {
            if (RemovedTrigger.Capture(trigger) is not { } removed)
                continue;

            removedTriggers.Add(removed);

            if (!given.Contains(trigger))
                pointingTriggerCount++;
        }

        return removedTriggers;
    }

    /// <summary>
    /// Tells whether the instance is one of the recorded objects.
    /// </summary>
    public bool Contains(ObjectInstance instance)
        => _objects.Any(removed => ReferenceEquals(removed.Instance, instance));

    /// <summary>
    /// Tells whether every recorded object and trigger is still part of its room, so that the deletion can run again.
    /// </summary>
    public bool AllPresent()
    {
        return _objects.All(removed => removed.Instance.Room is { ExistsInLevel: true }) &&
               _triggers.All(removed => removed.Trigger.Room is { ExistsInLevel: true });
    }

    /// <summary>
    /// Tells whether a trigger that the record does not hold points at one of the recorded objects that are still part of a room, through its
    /// target, timer or extra. Such a trigger appeared after the record was made, through an edit that has no undo step, and deleting the object
    /// would leave it pointing at nothing. The triggers of the other records of the group count as known. The level is scanned once.
    /// </summary>
    public bool IsPointedAtByOtherTriggers(Level level)
    {
        if (_objects.All(removed => removed.Instance.Room is null))
            return false;

        var knownTriggers = (_group?.Records ?? [this]).SelectMany(record => record._triggers).Select(removed => removed.Trigger);
        var known = new HashSet<TriggerInstance>(knownTriggers, ReferenceEqualityComparer.Instance);
        var triggersByReference = level.GetTriggersByReference();

        return _objects.Any(removed => removed.Instance.Room is not null &&
                                       triggersByReference.TryGetValue(removed.Instance, out var pointing) &&
                                       pointing.Any(trigger => !known.Contains(trigger)));
    }

    /// <summary>
    /// Tells whether <see cref="Restore"/> can run without damaging the level: the rooms of the objects and triggers exist and still have
    /// their sectors, no other object took over a script ID, and no other object took over a Lua name that was unique.
    /// </summary>
    public bool CanRestore(Level level)
    {
        if (_triggers.Any(removed => !removed.CanRestore() || !AllReferencesExist(removed.Trigger)))
            return false;

        foreach (var removed in _objects)
        {
            if (removed.Instance.Room is not null)
                continue;

            var room = removed.Room;

            // An object that stood outside already, such as a volume that reaches through a wall, goes back there. For the others the room became smaller.
            if (!room.ExistsInLevel || (removed.WasOverSector && !IsOverSector(room, removed.Instance)))
                return false;

            if (removed.Instance is IHasScriptID { ScriptId: { } scriptId } &&
                scriptId < level.GlobalScriptingIdsTable.Length &&
                level.GlobalScriptingIdsTable[(int)scriptId] is { } holder &&
                !ReferenceEquals(holder, removed.Instance))
            {
                return false;
            }
        }

        if (_objects.Any(removed => removed.UniqueLuaName is not null))
        {
            var currentNames = CountLuaNames(level);

            if (_objects.Any(removed => removed.Instance.Room is null && removed.UniqueLuaName is { } name && currentNames.ContainsKey(name)))
                return false;
        }

        return true;
    }

    // A restored trigger must not point at an object or a room that is gone from the level: an edit that has no undo step can have
    // removed it after the delete that this record belongs to. The objects of this record count as present, because the restore brings them back first.
    private bool AllReferencesExist(TriggerInstance trigger)
        => ReferenceExists(trigger.Target) && ReferenceExists(trigger.Timer) && ReferenceExists(trigger.Extra);

    private bool ReferenceExists(ITriggerParameter? parameter)
        => parameter switch
        {
            Room room => room.ExistsInLevel,
            ObjectInstance { Room: null } instance => RestoresInstance(instance),
            _ => true
        };

    // Whether this record, or another record of its group, brings the object or trigger back.
    private bool RestoresInstance(ObjectInstance instance)
        => (_group?.Records ?? [this]).Any(record => record.Contains(instance) ||
                                                      record._triggers.Any(removed => ReferenceEquals(removed.Trigger, instance)));

    /// <summary>
    /// Puts the objects back into their rooms at their old indexes and brings back the triggers, and returns the objects that it put back.
    /// The caller handles lighting and selection.
    /// </summary>
    /// <param name="level">The level of the record.</param>
    /// <param name="document">The document of the level, which announces what came back.</param>
    public List<PositionBasedObjectInstance> Restore(Level level, ILevelDocument document)
    {
        var restored = new List<PositionBasedObjectInstance>();
        var changedRooms = new HashSet<Room>();

        // Ascending by old index, so that every object finds the objects before it in place again.
        foreach (var removed in _objects.OrderBy(item => item.Index < 0 ? int.MaxValue : item.Index))
        {
            if (removed.Instance.Room is not null)
                continue;

            removed.Room.AddObject(level, removed.Instance);

            if (removed.Index >= 0)
                removed.Room.MoveObjectToIndex(removed.Instance, removed.Index);

            document.AnnounceObjectChange(removed.Instance, ObjectChangeType.Add);
            restored.Add(removed.Instance);
        }

        foreach (var removed in _triggers)
        {
            removed.Restore(level, document);
            changedRooms.Add(removed.Room);
        }

        foreach (var room in changedRooms)
            document.AnnounceRoomSectorPropertiesChange(room);

        return restored;
    }

    /// <summary>
    /// Deletes the recorded triggers (the selected ones and the ones that point at the objects) and the recorded objects as one batch,
    /// and raises the events once: a remove event per instance, one sector change per room that lost a trigger, and one lighting update
    /// per room that lost a light. What is not part of a room any more is skipped. The record already knows the triggers, so the level
    /// is not scanned again per object.
    /// </summary>
    /// <param name="level">The level of the record.</param>
    /// <param name="document">The document of the level, which announces what was deleted.</param>
    /// <param name="lighting">The lighting of the rooms of the level, which updates the rooms that lost a light.</param>
    public void Delete(Level level, ILevelDocument document, ILevelLighting lighting)
    {
        var removedInstances = new List<(ObjectInstance Instance, Room Room)>();
        var triggerRooms = new HashSet<Room>();
        var lightRooms = new HashSet<Room>();

        foreach (var removed in _triggers)
        {
            if (removed.Trigger.Room is { } room)
            {
                room.RemoveObject(level, removed.Trigger);
                removedInstances.Add((removed.Trigger, room));
                triggerRooms.Add(room);
            }
        }

        foreach (var removed in _objects)
        {
            if (removed.Instance.Room is { } room)
            {
                room.RemoveObject(level, removed.Instance);
                removedInstances.Add((removed.Instance, room));

                if (removed.Instance is LightInstance)
                    lightRooms.Add(room);
            }
        }

        foreach (var (instance, room) in removedInstances)
            document.AnnounceObjectChange(instance, ObjectChangeType.Remove, room);

        foreach (var room in triggerRooms)
            document.AnnounceRoomSectorPropertiesChange(room);

        foreach (var room in lightRooms)
            lighting.UpdateRoom(room);
    }

    // The number of objects of the level per non-empty Lua name.
    private static Dictionary<string, int> CountLuaNames(Level level)
    {
        var counts = new Dictionary<string, int>();

        foreach (var instance in level.GetAllObjects().OfType<IHasLuaName>())
        {
            if (!string.IsNullOrEmpty(instance.LuaName))
                counts[instance.LuaName] = counts.GetValueOrDefault(instance.LuaName) + 1;
        }

        return counts;
    }

    private static bool IsOverSector(Room room, PositionBasedObjectInstance instance)
        => instance.SectorPosition.X < room.LocalArea.Width && instance.SectorPosition.Y < room.LocalArea.Height;

    private sealed record RemovedObject(PositionBasedObjectInstance Instance, Room Room, int Index, string? UniqueLuaName, bool WasOverSector);

    // A trigger with the trigger lists of its sectors as they were.
    private sealed class RemovedTrigger
    {
        private readonly List<(List<TriggerInstance> Sector, TriggerInstance[] Order)> _sectors;

        private RemovedTrigger(TriggerInstance trigger, Room room, List<(List<TriggerInstance>, TriggerInstance[])> sectors)
        {
            Trigger = trigger;
            Room = room;
            _sectors = sectors;
        }

        public TriggerInstance Trigger { get; }

        public Room Room { get; }

        public static RemovedTrigger? Capture(TriggerInstance trigger)
        {
            if (trigger.Room is not { Sectors: not null } room)
                return null;

            var sectors = new List<(List<TriggerInstance>, TriggerInstance[])>();

            for (int x = trigger.Area.X0; x <= trigger.Area.X1; x++)
            {
                for (int z = trigger.Area.Y0; z <= trigger.Area.Y1; z++)
                {
                    if (!room.CoordinateInvalid(x, z))
                        sectors.Add((room.Sectors[x, z].Triggers, [.. room.Sectors[x, z].Triggers]));
                }
            }

            return new RemovedTrigger(trigger, room, sectors);
        }

        public bool CanRestore()
            => Trigger.Room is not null || (Room.ExistsInLevel && Room.LocalArea.Contains(Trigger.Area));

        public void Restore(Level level, ILevelDocument document)
        {
            if (Trigger.Room is null)
            {
                Room.AddObject(level, Trigger);
                document.AnnounceObjectChange(Trigger, ObjectChangeType.Add);
            }

            // Put the trigger back where it was in the lists of the sectors. The other triggers of the list keep their places,
            // so this does not depend on the order in which the triggers of one step come back.
            foreach (var (sector, order) in _sectors)
                Reorder(sector, order);
        }

        private static void Reorder(List<TriggerInstance> sector, TriggerInstance[] order)
        {
            var places = new List<int>();
            var known = new List<TriggerInstance>();

            for (int index = 0; index < sector.Count; index++)
            {
                if (Array.IndexOf(order, sector[index]) >= 0)
                {
                    places.Add(index);
                    known.Add(sector[index]);
                }
            }

            known.Sort((first, second) => Array.IndexOf(order, first).CompareTo(Array.IndexOf(order, second)));

            for (int index = 0; index < places.Count; index++)
                sector[places[index]] = known[index];
        }
    }
}

/// <summary>
/// The records that one undo step holds together, for example the ticks of an eraser stroke.
/// </summary>
internal sealed class ObjectDeletionGroup
{
    /// <summary>Gets the records of the group.</summary>
    public List<ObjectDeletionRecord> Records { get; } = [];
}
