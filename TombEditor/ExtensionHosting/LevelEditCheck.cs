#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.RoomEnvironment;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks every change of an edit against the open level, before the first one is made, and finds the objects and the rooms that it names.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="values">Checks the values of the objects.</param>
/// <param name="sectors">Checks the changes of sectors.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class LevelEditCheck(LevelSession session, LevelIds ids, ObjectValueCheck values, SectorChangeCheck sectors, LevelEditRefusals refusals)
{
    /// <summary>Checks an edit. The level does not change.</summary>
    /// <param name="edit">The edit.</param>
    /// <returns>What to do.</returns>
    /// <exception cref="LevelEditRefusedException">One of the changes is not possible.</exception>
    public LevelEditPlan Check(LevelEdit edit)
    {
        var plan = new LevelEditPlan();
        var names = new NameChanges();
        var objects = new Targets<ObjectId, ObjectInstance>(session.Level.ExistingRooms.SelectMany(static room => room.AnyObjects), ids.GetId);
        var rooms = new Targets<RoomId, Room>(session.Level.ExistingRooms, ids.GetId);
        var textures = new LevelTextures(session.Level.Settings);
        HashSet<(Room Room, int X, int Z)> namedSectors = [];

        for (int index = 0; index < edit.Changes.Count; index++)
        {
            try
            {
                CheckNext(edit.Changes[index]);
            }
            catch (LevelEditRefusedException refusal)
            {
                refusal.Change = index;
                throw;
            }

            void CheckNext(LevelChange change)
            {
                switch (change)
                {
                    case ChangeObject changed:
                        PositionBasedObjectInstance instance = FindObject(objects, changed.Object);
                        ObjectChangePlan next = CheckChange(changed, instance, rooms);

                        plan.Changes.Add(next);
                        names.Add(index, instance, next.Values.LuaName);
                        break;

                    case AddObject added:
                        ObjectAdditionPlan addition = CheckAddition(added, rooms);

                        plan.Additions.Add(addition);
                        names.Add(index, addition.Instance, addition.Values.LuaName);
                        break;

                    case DeleteObject deleted:
                        PositionBasedObjectInstance gone = FindObject(objects, deleted.Object);

                        plan.Deletions.Add(gone);
                        names.Add(index, gone, string.Empty);
                        break;

                    case ChangeRoom room:
                        plan.Rooms.Add(CheckRoom(room, rooms));
                        break;

                    case ChangeSector sector:
                        Room home = FindRoom(rooms, sector.Room);

                        if (!namedSectors.Add((home, sector.X, sector.Z)))
                            throw refusals.Create("SectorTwice");

                        plan.Sectors.Add(sectors.Check(sector, home, textures));
                        break;

                    default:
                        throw new ArgumentException("The edit has a change of an unknown kind: " + change + ".", nameof(edit));
                }
            }
        }

        if (names.FindTaken(session.Level) is { } taken)
        {
            LevelEditRefusedException refusal = refusals.Create("LuaNameTaken", taken.Name);

            refusal.Change = taken.Change;
            throw refusal;
        }

        return plan;
    }

    private ObjectChangePlan CheckChange(ChangeObject change, PositionBasedObjectInstance instance, Targets<RoomId, Room> rooms)
    {
        Room? room = change.Room is { } id ? FindRoom(rooms, id) : null;

        if (room is not null && room != instance.Room && !FlipRoomObjects.Takes(room, instance))
            throw refusals.Create("FlipRoom");

        if (change.Position is { } position)
            values.CheckPosition(position);

        ObjectChange differing = ObjectValues.GetNew(change, instance);

        values.Check(differing, instance, session.Level.Settings);

        return new ObjectChangePlan(instance, differing, room, change.Position);
    }

    private ObjectAdditionPlan CheckAddition(AddObject addition, Targets<RoomId, Room> rooms)
    {
        Room room = FindRoom(rooms, addition.Room);
        PositionBasedObjectInstance instance = Create(addition);

        if (!FlipRoomObjects.Takes(room, instance))
            throw refusals.Create("FlipRoom");

        values.CheckPosition(addition.Position);

        // A new object shows the slot 0, which counts as a new value too, because a wad of the level has to have it.
        ObjectChange differing = ObjectValues.GetNew(addition, instance) with { Slot = addition.Slot };

        values.Check(differing, instance, session.Level.Settings);

        return new ObjectAdditionPlan(instance, differing, room, addition.Position);
    }

    private PositionBasedObjectInstance Create(AddObject addition)
    {
        if (addition.Type is not null && addition.Kind is not (LevelObjectKind.Light or LevelObjectKind.Volume))
            throw refusals.Create("TypeUnknown", addition.Type);

        if (addition.Slot is null && addition.Kind is LevelObjectKind.Moveable or LevelObjectKind.Static)
            throw refusals.Create("SlotNeeded");

        return addition.Kind switch
        {
            LevelObjectKind.Moveable => new MoveableInstance(),
            LevelObjectKind.Static => new StaticInstance(),
            LevelObjectKind.Light => new LightInstance(Parse(addition.Type, LightType.Point)),
            LevelObjectKind.Camera => new CameraInstance(),
            LevelObjectKind.Sink => new SinkInstance(),
            LevelObjectKind.SoundSource => new SoundSourceInstance(),
            LevelObjectKind.Volume => CreateVolume(addition.Type),
            LevelObjectKind.Memo => new MemoInstance(),
            _ => throw refusals.Create("KindNotAddable")
        };
    }

    private VolumeInstance CreateVolume(string? type)
    {
        if (!session.Level.Settings.Engine.Objects.HasVolumes)
            throw refusals.Create("NoVolumes");

        return Parse(type, VolumeShape.Box) switch
        {
            VolumeShape.Box => new BoxVolumeInstance(),
            VolumeShape.Sphere => new SphereVolumeInstance(),
            _ => throw refusals.Create("TypeUnknown", type ?? string.Empty)
        };
    }

    // The names alone count, because a parse takes the numbers too.
    private T Parse<T>(string? type, T standard) where T : struct, Enum
    {
        if (type is null)
            return standard;

        if (!Enum.GetNames<T>().Contains(type))
            throw refusals.Create("TypeUnknown", type);

        return Enum.Parse<T>(type);
    }

    private RoomChangePlan CheckRoom(ChangeRoom change, Targets<RoomId, Room> rooms)
    {
        Room room = FindRoom(rooms, change.Room);

        if (!rooms.Take(room))
            throw refusals.Create("RoomTwice");

        if (change.Name is not null && string.IsNullOrWhiteSpace(change.Name))
            throw refusals.Create("RoomNameEmpty");

        List<string>? tags = change.Tags is null ? null : [.. change.Tags.Select(CheckTag)];

        return new RoomChangePlan(room, change.Name == room.Name ? null : change.Name, tags is null || tags.SequenceEqual(room.Properties.Tags) ? null : tags);
    }

    private string CheckTag(string tag)
    {
        if (RoomTags.Parse(tag) is [var word])
            return word;

        throw refusals.Create("TagNoWord", tag);
    }

    private PositionBasedObjectInstance FindObject(Targets<ObjectId, ObjectInstance> objects, ObjectId id)
    {
        if (!objects.TryFind(id, out ObjectInstance? found))
            throw refusals.Create("ObjectGone");

        if (found is not PositionBasedObjectInstance instance)
            throw refusals.Create("ObjectFixed");

        if (!objects.Take(found))
            throw refusals.Create("ObjectTwice");

        return instance;
    }

    private Room FindRoom(Targets<RoomId, Room> rooms, RoomId id)
    {
        if (!rooms.TryFind(id, out Room? room))
            throw refusals.Create("RoomGone");

        return room;
    }

    /// <summary>What the changes can name by an id, and what they named.</summary>
    private sealed class Targets<TId, T>(IEnumerable<T> all, Func<T, TId> getId) where TId : notnull where T : class
    {
        private readonly HashSet<T> _taken = [];
        private Dictionary<TId, T>? _byId;

        public bool TryFind(TId id, [NotNullWhen(true)] out T? found)
            => (_byId ??= all.Distinct().ToDictionary(getId)).TryGetValue(id, out found);

        /// <summary>Notes that a change is for something.</summary>
        /// <param name="target">What it is for.</param>
        /// <returns><see langword="false"/> when another change is for it already.</returns>
        public bool Take(T target)
            => _taken.Add(target);
    }

    /// <summary>The Lua names that the changes give, which have to differ from each other and from the names that stay.</summary>
    private sealed class NameChanges
    {
        private readonly HashSet<ObjectInstance> _objects = [];
        private readonly List<(string Name, int Change)> _given = [];

        /// <summary>Notes the name that an object has after the edit.</summary>
        /// <param name="change">The index of the change.</param>
        /// <param name="instance">The object.</param>
        /// <param name="name">The name, empty for none, or <see langword="null"/> when it stays.</param>
        public void Add(int change, ObjectInstance instance, string? name)
        {
            if (name is null)
                return;

            _objects.Add(instance);

            if (name.Length > 0)
                _given.Add((name, change));
        }

        public (string Name, int Change)? FindTaken(Level level)
        {
            if (_given.Count == 0)
                return null;

            HashSet<string> names = [.. level.GetAllObjects().Where(instance => !_objects.Contains(instance)).OfType<IHasLuaName>().Select(static named => named.LuaName).OfType<string>()];

            foreach ((string Name, int Change) given in _given)
            {
                if (!names.Add(given.Name))
                    return given;
            }

            return null;
        }
    }
}
