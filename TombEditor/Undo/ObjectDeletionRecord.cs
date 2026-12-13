#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// What deleting an object takes with it, recorded before the deletion so that an undo can put all of it back: the place of a
/// position based object in the object list of its room, and the triggers that the deletion removes with it (they can be
/// in any room), each at its place in the trigger list of every sector it covers.
/// </summary>
internal sealed class ObjectDeletionRecord
{
    private readonly PositionBasedObjectInstance? _object;
    private readonly Room? _room;
    private readonly List<RemovedTrigger> _triggers;

    private ObjectDeletionRecord(PositionBasedObjectInstance? instance, Room? room, int index, List<RemovedTrigger> triggers)
    {
        _object = instance;
        _room = room;
        Index = index;
        _triggers = triggers;
    }

    /// <summary>
    /// The index of the object in <see cref="Room.Objects"/> before the deletion, or <c>-1</c> if it was not known.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Records an object that is still part of its room, together with the triggers that its deletion removes. If the object was
    /// removed already, only the room that it was removed from is known, and the object comes back at the end of that room.
    /// </summary>
    public static ObjectDeletionRecord Capture(PositionBasedObjectInstance instance, Room? removedFrom = null)
    {
        var room = instance.Room;

        if (room is null)
            return new ObjectDeletionRecord(instance, removedFrom, -1, []);

        var triggers = room.Level.GetTriggersForObject(instance).Select(RemovedTrigger.Capture).OfType<RemovedTrigger>().ToList();
        return new ObjectDeletionRecord(instance, room, IndexOf(room, instance), triggers);
    }

    /// <summary>
    /// Records a trigger that is still part of its room.
    /// </summary>
    public static ObjectDeletionRecord Capture(TriggerInstance trigger)
    {
        var removed = RemovedTrigger.Capture(trigger);
        return new ObjectDeletionRecord(null, null, -1, removed is null ? [] : [removed]);
    }

    /// <summary>
    /// Tells whether <see cref="Restore"/> can run without damaging the level: the rooms of the triggers exist and still have
    /// their sectors, and no other object took over the script ID or the Lua name of the object.
    /// </summary>
    public bool CanRestore(Level level)
    {
        if (_triggers.Any(removed => !removed.CanRestore()))
            return false;

        if (_object is null)
            return true;

        if (_object is IHasScriptID { ScriptId: { } scriptId } &&
            scriptId < level.GlobalScriptingIdsTable.Length &&
            level.GlobalScriptingIdsTable[(int)scriptId] is { } holder &&
            !ReferenceEquals(holder, _object))
            return false;

        if (_object is IHasLuaName { LuaName: { Length: > 0 } luaName } &&
            level.GetAllObjects().Any(other => !ReferenceEquals(other, _object) && other is IHasLuaName named && named.LuaName == luaName))
            return false;

        return true;
    }

    /// <summary>
    /// Puts the object back into its room at its old index and brings back its triggers. The caller handles lighting and selection.
    /// </summary>
    public void Restore(Editor editor)
    {
        if (_object is not null && _room is not null && _object.Room is null)
        {
            _room.AddObject(editor.Level, _object);

            if (Index >= 0)
                _room.MoveObjectToIndex(_object, Index);

            editor.ObjectChange(_object, ObjectChangeType.Add);
        }

        foreach (var removed in _triggers)
            removed.Restore(editor);
    }

    /// <summary>
    /// Orders the entries of a delete step so that their undo puts the objects back in the order of their old indexes.
    /// </summary>
    public static List<UndoRedoInstance> OrderForRestore(IEnumerable<UndoRedoInstance> instances)
        => [.. instances.OrderBy(instance => instance is AddRemoveObjectUndoInstance { RestoreIndex: var index } ? index : -1)];

    private static int IndexOf(Room room, PositionBasedObjectInstance instance)
    {
        for (int index = 0; index < room.Objects.Count; index++)
        {
            if (ReferenceEquals(room.Objects[index], instance))
                return index;
        }

        return -1;
    }

    // A trigger with the trigger lists of its sectors as they were.
    private sealed class RemovedTrigger
    {
        private readonly TriggerInstance _trigger;
        private readonly Room _room;
        private readonly List<(List<TriggerInstance> Sector, TriggerInstance[] Order)> _sectors;

        private RemovedTrigger(TriggerInstance trigger, Room room, List<(List<TriggerInstance>, TriggerInstance[])> sectors)
        {
            _trigger = trigger;
            _room = room;
            _sectors = sectors;
        }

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
            => _trigger.Room is not null || (_room.ExistsInLevel && _room.LocalArea.Contains(_trigger.Area));

        public void Restore(Editor editor)
        {
            if (_trigger.Room is null)
            {
                _room.AddObject(editor.Level, _trigger);
                editor.ObjectChange(_trigger, ObjectChangeType.Add);
            }

            // Put the trigger back where it was in the lists of the sectors. The other triggers of the list keep their places,
            // so this does not depend on the order in which the triggers of one step come back.
            foreach (var (sector, order) in _sectors)
                Reorder(sector, order);

            editor.RoomSectorPropertiesChange(_room);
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
