#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>A kind of change that an undo step of the editor records.</summary>
public enum UndoChangeKind
{
    /// <summary>The floors, ceilings, walls or face textures of rooms changed.</summary>
    Geometry,

    /// <summary>The properties of rooms changed: flags, ambient light, name, flip group, or the opacity of a portal.</summary>
    RoomProperties,

    /// <summary>Rooms were added.</summary>
    RoomsAdded,

    /// <summary>Rooms were moved.</summary>
    RoomsMoved,

    /// <summary>Rooms were deleted, split, merged, cropped, transformed, or a flip room was made or removed.</summary>
    RoomsRestructured,

    /// <summary>Objects (moveables, statics, lights, cameras, triggers, volumes, portals and the like) were added.</summary>
    ObjectsAdded,

    /// <summary>Objects or triggers were deleted.</summary>
    ObjectsDeleted,

    /// <summary>Objects were moved, turned or scaled, or ghost blocks were reshaped.</summary>
    ObjectsMoved,

    /// <summary>The properties of objects changed.</summary>
    ObjectsChanged,

    /// <summary>The level settings changed (game version, wads, textures, sounds, the movement limits and the like).</summary>
    LevelSettings,

    /// <summary>The event sets changed.</summary>
    EventSets,

    /// <summary>The Lua names of objects changed.</summary>
    LuaNames,

    /// <summary>A change that none of the other kinds describes.</summary>
    Other
}

/// <summary>A room that an undo step changed, as it was when the step was recorded.</summary>
/// <param name="Slot">The slot of the room in the level, or <see langword="null"/> when the room was not part of the level then (the step deleted it).</param>
/// <param name="Name">The name of the room.</param>
public sealed record UndoStepRoom(int? Slot, string Name);

/// <summary>How many things one kind of change of an undo step touched.</summary>
/// <param name="Kind">The kind of change.</param>
/// <param name="Count">The number of rooms for the kinds of rooms, of objects and triggers for the kinds of objects, and 1 for the changes of the level as a whole.</param>
public sealed record UndoChangeCount(UndoChangeKind Kind, int Count);

/// <summary>
/// What one undo step of the editor changed, read from the instances that the step holds: the rooms that it touched and how many things of each kind of change. It is read when the step is
/// recorded, so it describes the step as it was made, whatever the level became after.
/// </summary>
/// <remarks>
/// An instance names the room it changes (<see cref="EditorUndoRedoInstance.Room"/>, or the rooms of a move, a change of the room structure or a deletion), so the rooms are exact. The
/// instances of objects do not tell which object they hold to anything outside them, so the counts of objects are counts of records: a command that records two changes of one object
/// counts it twice. Every command of the editor records one change per object, so in practice the count is the number of objects.
/// </remarks>
public sealed class UndoStepChanges
{
    private UndoStepChanges(IReadOnlyList<UndoStepRoom> rooms, IReadOnlyList<UndoChangeCount> counts)
    {
        Rooms = rooms;
        Counts = counts;
    }

    /// <summary>Gets the rooms that the step changed, in the order of their slots; the rooms that were not part of the level then come last.</summary>
    public IReadOnlyList<UndoStepRoom> Rooms { get; }

    /// <summary>Gets the kinds of change of the step with their counts, in the order of <see cref="UndoChangeKind"/>.</summary>
    public IReadOnlyList<UndoChangeCount> Counts { get; }

    /// <summary>Reads what a step changed.</summary>
    /// <param name="steps">The instances that the step holds, as it was recorded: the instances of its undo.</param>
    /// <param name="level">The level of the step, which gives the slots of its rooms.</param>
    /// <returns>The changes.</returns>
    public static UndoStepChanges Of(IReadOnlyList<IReadOnlyList<UndoRedoInstance>> steps, Level level)
    {
        var reader = new Reader();

        foreach (IReadOnlyList<UndoRedoInstance> step in steps)
        {
            foreach (UndoRedoInstance instance in step)
                reader.Read(instance);
        }

        return new UndoStepChanges(reader.ListRooms(level), reader.ListCounts());
    }

    // Collects the rooms of a step, the rooms of each kind of rooms and the counts of the other kinds, as it reads the instances one by one.
    private sealed class Reader
    {
        private readonly List<Room> _rooms = [];
        private readonly HashSet<Room> _seen = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<UndoChangeKind, HashSet<Room>> _roomsOfKind = [];
        private readonly Dictionary<UndoChangeKind, int> _counts = [];

        public void Read(UndoRedoInstance instance)
        {
            switch (instance)
            {
                case EditorUndoRedoBatch batch:
                    foreach (EditorUndoRedoInstance inner in batch.Instances)
                        Read(inner);

                    break;

                case GeometryUndoInstance geometry:
                    AddRooms(UndoChangeKind.Geometry, [geometry.Room]);
                    break;

                case RoomPropertyUndoInstance or RoomNameUndoInstance or AlternateGroupUndoInstance or PortalPropertyUndoInstance:
                    AddRooms(UndoChangeKind.RoomProperties, [((EditorUndoRedoInstance)instance).Room]);
                    break;

                case AddRoomUndoInstance or AddAdjoiningRoomUndoInstance:
                    AddRooms(UndoChangeKind.RoomsAdded, [((EditorUndoRedoInstance)instance).Room]);
                    break;

                case MoveRoomsUndoInstance move:
                    AddRooms(UndoChangeKind.RoomsMoved, move.MovedRooms);
                    break;

                case RoomStructureUndoInstance structure:
                    AddRooms(UndoChangeKind.RoomsRestructured, structure.ChangedRooms);
                    break;

                case AddRemoveObjectUndoInstance addRemove:
                    AddObjects(addRemove.IsCreation ? UndoChangeKind.ObjectsAdded : UndoChangeKind.ObjectsDeleted, 1, addRemove.Room);
                    break;

                case AddRemoveGhostBlockUndoInstance ghost:
                    AddObjects(ghost.IsCreation ? UndoChangeKind.ObjectsAdded : UndoChangeKind.ObjectsDeleted, 1, ghost.Room);
                    break;

                case AddSectorBasedObjectUndoInstance added:
                    AddObjects(UndoChangeKind.ObjectsAdded, 1, added.Room);
                    break;

                case ObjectsDeletionUndoInstance deletion:
                    AddObjects(UndoChangeKind.ObjectsDeleted, deletion.DeletedCount, null);
                    AddRoomsOnly(deletion.DeletedFrom);
                    break;

                case TransformObjectUndoInstance or TransformGhostBlockUndoInstance:
                    AddObjects(UndoChangeKind.ObjectsMoved, 1, ((EditorUndoRedoInstance)instance).Room);
                    break;

                case ChangeObjectPropertyUndoInstance or ObjectStateUndoInstance:
                    AddObjects(UndoChangeKind.ObjectsChanged, 1, ((EditorUndoRedoInstance)instance).Room);
                    break;

                case LevelSettingsUndoInstance or PaletteUndoInstance:
                    _counts[UndoChangeKind.LevelSettings] = 1;
                    break;

                case EventSetsUndoInstance:
                    _counts[UndoChangeKind.EventSets] = 1;
                    break;

                case LuaNamesUndoInstance:
                    _counts[UndoChangeKind.LuaNames] = 1;
                    break;

                default:
                    AddObjects(UndoChangeKind.Other, 1, (instance as EditorUndoRedoInstance)?.Room);
                    break;
            }
        }

        public IReadOnlyList<UndoStepRoom> ListRooms(Level level)
        {
            return [.. _rooms
                .Select(room => (Room: room, Slot: Array.IndexOf(level.Rooms, room)))
                .OrderBy(static entry => entry.Slot < 0 ? int.MaxValue : entry.Slot)
                .Select(static entry => new UndoStepRoom(entry.Slot < 0 ? null : entry.Slot, entry.Room.Name ?? string.Empty))];
        }

        public IReadOnlyList<UndoChangeCount> ListCounts()
        {
            return [.. Enum.GetValues<UndoChangeKind>()
                .Select(kind => new UndoChangeCount(kind, _roomsOfKind.TryGetValue(kind, out HashSet<Room>? rooms) ? rooms.Count : _counts.GetValueOrDefault(kind)))
                .Where(static count => count.Count > 0)];
        }

        private void AddRooms(UndoChangeKind kind, IEnumerable<Room?> rooms)
        {
            if (!_roomsOfKind.TryGetValue(kind, out HashSet<Room>? ofKind))
                _roomsOfKind[kind] = ofKind = new HashSet<Room>(ReferenceEqualityComparer.Instance);

            foreach (Room? room in rooms)
            {
                if (room is null)
                    continue;

                ofKind.Add(room);
                AddRoom(room);
            }
        }

        private void AddObjects(UndoChangeKind kind, int count, Room? room)
        {
            _counts[kind] = _counts.GetValueOrDefault(kind) + count;

            if (room is not null)
                AddRoom(room);
        }

        private void AddRoomsOnly(IEnumerable<Room> rooms)
        {
            foreach (Room room in rooms)
                AddRoom(room);
        }

        private void AddRoom(Room room)
        {
            if (_seen.Add(room))
                _rooms.Add(room);
        }
    }
}
