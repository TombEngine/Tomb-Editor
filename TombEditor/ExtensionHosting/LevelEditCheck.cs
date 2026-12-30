#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombEditor.Sessions;
using TombLib.Extensions.GameData;
using TombLib;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.RoomEnvironment;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks every change of an edit against the open level, before the first one is made, and finds the objects and the rooms that it names.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="values">Checks the values of the objects.</param>
/// <param name="ghostBlocks">Checks what is for ghost blocks.</param>
/// <param name="structure">Checks what adds, moves, resizes, connects and deletes rooms.</param>
/// <param name="settings">Checks the settings of rooms.</param>
/// <param name="setup">Checks the settings of the level.</param>
/// <param name="files">Checks the changes of the files of the level.</param>
/// <param name="animations">Checks the changes of animated textures and of the settings of texture files.</param>
/// <param name="eventSets">Checks the changes of event sets.</param>
/// <param name="sectors">Checks the changes of sectors.</param>
/// <param name="addedFaces">Checks the changes of added faces.</param>
/// <param name="triggers">Checks the changes of triggers.</param>
/// <param name="pieces">Checks the pieces of levels.</param>
/// <param name="roomWork">Checks what turns, merges and splits rooms.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class LevelEditCheck(
    LevelSession session,
    LevelIds ids,
    ObjectValueCheck values,
    GhostBlockEditCheck ghostBlocks,
    RoomEditCheck structure,
    RoomSettingsCheck settings,
    LevelSetupCheck setup,
    LevelFileCheck files,
    TextureEditCheck animations,
    EventSetCheck eventSets,
    SectorChangeCheck sectors,
    AddedFaceCheck addedFaces,
    TriggerEditCheck triggers,
    PiecePlacement pieces,
    RoomWork roomWork,
    LevelEditRefusals refusals)
{
    /// <summary>Checks an edit. The level does not change.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="extension">The extension that it comes from.</param>
    /// <param name="loads">The files that it brings along, or <see langword="null"/> for none.</param>
    /// <returns>What to do.</returns>
    /// <exception cref="LevelEditRefusedException">One of the changes is not possible.</exception>
    public LevelEditPlan Check(LevelEdit edit, ExtensionManifest extension, LevelFileLoads? loads = null)
    {
        var targets = new EditTargets(session.Level, ids, refusals);
        var plan = new LevelEditPlan { NewNumbers = targets.NewNumbers };
        var names = new NameChanges();
        var textures = new LevelTextures(session.Level.Settings);

        if (pieces.Check(edit, targets) is { } piece)
        {
            plan.Piece = piece;

            return plan;
        }

        if (roomWork.Check(edit, targets) is { } work)
        {
            plan.RoomWork = work;

            return plan;
        }

        // The volumes of the edit can name the event sets that it brings.
        plan.EventSets = eventSets.Check(edit);

        LevelSettings known = session.Level.Settings;

        if (plan.EventSets is { } sets)
        {
            known = known.Clone();
            known.VolumeEventSets = [.. sets.Volumes.Select(static set => set.Content)];
        }

        structure.Prepare(edit, targets, plan);

        RoomDrafts? drafts = structure.CheckPlaces(edit, targets, plan.Structure);

        edit.ForEach<LevelChange>((change, index) => Check(change, index, targets, plan, names, textures, drafts, known));

        ghostBlocks.CheckSectors(edit, plan, drafts);

        // The rooms have to meet with the heights that they get.
        drafts?.Shape(plan.Sectors);
        structure.CheckPortals(edit, targets, plan, drafts);

        // Which halves a sector has depends on its new shape.
        CheckAddedFaces(edit, extension, targets, plan, textures, drafts);

        var lost = new LostTargets(targets, plan);

        triggers.Check(edit, targets, plan, drafts, lost);
        structure.CheckLostTriggers(edit, targets, plan, lost);

        edit.ForEach<LevelChange>((change, index) => CheckSettings(change, loads?.Get(index), targets, plan));

        // It can name everything that the edit adds.
        edit.ForEach<ChangeOwnData>(change => plan.ExtensionParts = targets.Take(typeof(ChangeOwnData)) ? Check(change, targets, extension) : throw refusals.Create("OwnDataTwice"));

        if (names.FindTaken(session.Level, targets.Deleted) is { } taken)
        {
            LevelEditRefusedException refusal = refusals.Create("LuaNameTaken", taken.Name);

            refusal.Change = taken.Change;
            throw refusal;
        }

        return plan;
    }

    private void Check(LevelChange change, int index, EditTargets targets, LevelEditPlan plan, NameChanges names, LevelTextures textures, RoomDrafts? drafts, LevelSettings known)
    {
        switch (change)
        {
            case ChangeObject changed:
                ObjectInstance named = targets.TakeObject(changed.Object);

                if (named is GhostBlockInstance ghost)
                {
                    ghostBlocks.Check(changed, ghost, plan, targets);
                    break;
                }

                var instance = (PositionBasedObjectInstance)named;
                ObjectChangePlan next = CheckChange(changed, instance, targets, plan.Structure, known);

                plan.Changes.Add(next);
                names.Add(index, instance, next.Values.LuaName);
                break;

            case AddObject { Kind: LevelObjectKind.GhostBlock } added:
                Room place = targets.FindRoom(added.Room);
                GhostBlockAdditionPlan block = ghostBlocks.Check(added, place, drafts?.Get(place) ?? place, plan.Structure);

                targets.Add(block.GhostBlock, added.Id);
                targets.Take(block.GhostBlock);
                plan.GhostBlocks.Additions.Add(block);
                plan.Added.Add(index, block.GhostBlock);
                break;

            case AddObject added:
                ObjectAdditionPlan addition = CheckAddition(added, targets, plan.Structure, known);

                targets.Add(addition.Instance, added.Id);
                targets.Take(addition.Instance);
                plan.Additions.Add(addition);
                plan.Added.Add(index, addition.Instance);
                names.Add(index, addition.Instance, addition.Values.LuaName);
                break;

            case DeleteObject deleted:
                ObjectInstance gone = targets.TakeObject(deleted.Object);

                plan.Deletions.Add(gone);
                names.Add(index, gone, string.Empty);
                break;

            case ChangeRoom room:
                plan.Rooms.Add(CheckRoom(room, targets));
                break;

            case ChangeSector sector:
                Room home = targets.FindRoom(sector.Room);

                if (!targets.Take((home, sector.X, sector.Z)))
                    throw refusals.Create("SectorTwice");

                plan.Sectors.Add(sectors.Check(sector, home, drafts?.Get(home) ?? home, textures));
                break;

            case AddRoom or CopyRoom or MoveRoom or ResizeRoom or DeleteRoom or AddFlipRoom or DeleteFlipRoom or AddPortal or ChangePortal or DeletePortal or AddTrigger or ChangeTrigger or DeleteTrigger or ChangeOwnData or ChangeAddedFaces
                or ChangeSetup or AddLevelFile or ReplaceLevelFile or MoveLevelFile or RemoveLevelFile or ChangeTexture or ChangeAnimatedTextures
                or AddEventSet or ChangeEventSet or DeleteEventSet:
                break;

            default:
                throw new ArgumentException("The edit has a change of an unknown kind: " + change + ".", nameof(change));
        }
    }

    private void CheckAddedFaces(LevelEdit edit, ExtensionManifest extension, EditTargets targets, LevelEditPlan plan, LevelTextures textures, RoomDrafts? drafts)
    {
        Dictionary<(Room, VectorInt2), Sector>? shapes = null;

        edit.ForEach<ChangeAddedFaces>(change =>
        {
            shapes ??= plan.Sectors.Where(static sector => sector.Shape is not null).ToDictionary(static sector => (sector.Room, sector.Position), static sector => sector.Shape!);

            Room home = targets.FindRoom(change.Room);
            Room resized = drafts?.Get(home) ?? home;

            refusals.CheckArea(new SectorArea(change.X, change.Z, 1, 1), resized);

            Sector sector = resized.Sectors[change.X, change.Z];

            bool isDrawn = resized == home && SectorFaces.Find(home.Drawn, change.X, change.Z, change.Face, isOne: false).Count > 0;

            if (shapes.TryGetValue((home, new VectorInt2(change.X, change.Z)), out Sector? shape))
            {
                isDrawn = false;
                sector = sector.Clone();
                sector.CopyShapeFrom(shape);
            }

            AddedFacesPlan next = addedFaces.Check(change, extension, home, sector, isDrawn, textures);

            if (!next.Targets.All(target => targets.Take((home, change.X, change.Z, target, change.Set))))
                throw refusals.Create(change.Face.Half != SectorCorner.None && !AddedFaceNames.HasHalves(sector, change.Face) ? "AddedTwiceOnFold" : "AddedTwice");

            plan.AddedFaces.Add(next);
        });
    }

    // What changes the settings of the level is made in a copy of them, one after the other.
    private void CheckSettings(LevelChange change, LoadedFile? file, EditTargets targets, LevelEditPlan plan)
    {
        switch (change)
        {
            case ChangeSetup changed:
                if (!targets.Take(typeof(ChangeSetup)))
                    throw refusals.Create("LevelSetupTwice");

                setup.Apply(changed.Setup, GetNext());
                break;

            case AddLevelFile or ReplaceLevelFile or MoveLevelFile or RemoveLevelFile:
                files.Apply(change, file, GetNext(), targets, plan.Notices);
                break;

            case ChangeTexture changed:
                animations.Apply(changed, file, GetNext(), targets);
                break;

            case ChangeAnimatedTextures animated:
                if (!targets.Take(typeof(ChangeAnimatedTextures)))
                    throw refusals.Create("AnimatedTwice");

                animations.Apply(animated.Textures, GetNext());
                break;
        }

        LevelSettings GetNext()
            => plan.Settings ??= session.Level.Settings.Clone();
    }

    private ExtensionParts Check(ChangeOwnData change, EditTargets targets, ExtensionManifest extension)
    {
        ExtensionParts parts = session.Level.ExtensionParts;
        var references = new LevelReferences(session.Level);
        Room?[] rooms = [.. change.Rooms.Select(id => id is { } given ? targets.FindAnyRoom(given) : null)];
        ObjectInstance?[] objects = [.. change.Objects.Select(id => id is { } given ? targets.FindObject(given) : null)];

        // A list that names the same ones stays, so that it is no change.
        return parts.Find(extension.Id) is { } old
            ? OwnData.Set(parts, extension, change.Data,
                references.FindRooms(old).SequenceEqual(rooms) ? old.Rooms : Refer(rooms),
                references.FindObjects(old).SequenceEqual(objects) ? old.Objects : Refer(objects))
            : OwnData.Set(parts, extension, change.Data, Refer(rooms), Refer(objects));

        static IReadOnlyList<ExtensionReference> Refer(IEnumerable<object?> instances)
            => [.. instances.Select(static instance => new ExtensionReference(instance))];
    }

    private ObjectChangePlan CheckChange(ChangeObject change, PositionBasedObjectInstance instance, EditTargets targets, RoomEditPlan structure, LevelSettings known)
    {
        Room? room = change.Room is { } id ? targets.FindRoom(id) : null;

        if (targets.Deleted.Contains(room ?? instance.Room))
            throw refusals.Create("RoomDeleted");

        if (room is not null && room != instance.Room)
            CheckRoomTakes(room, instance, structure);

        if (change.Position is { } position)
            values.CheckPosition(position);

        ObjectChange differing = values.Check(ObjectValues.GetNew(change, instance, session.Level.Settings), instance, known);

        return new ObjectChangePlan(instance, differing, room, change.Position);
    }

    private ObjectAdditionPlan CheckAddition(AddObject addition, EditTargets targets, RoomEditPlan structure, LevelSettings known)
    {
        Room room = targets.FindRoom(addition.Room);
        PositionBasedObjectInstance instance = Create(addition);

        CheckRoomTakes(room, instance, structure);

        values.CheckPosition(addition.Position);

        // A new object shows the slot 0, which counts as a new value too, because a wad of the level has to have it.
        ObjectChange differing = values.Check(ObjectValues.GetNew(addition, instance, session.Level.Settings) with { Slot = addition.Slot }, instance, known);

        return new ObjectAdditionPlan(instance, differing, room, addition.Position);
    }

    private void CheckRoomTakes(Room room, PositionBasedObjectInstance instance, RoomEditPlan structure)
    {
        if (!FlipRoomObjects.Takes(room.IsAlternate || structure.IsNewFlipRoom(room), instance))
            throw refusals.Create("FlipRoom");
    }

    private PositionBasedObjectInstance Create(AddObject addition)
    {
        if (addition.Type is not null && addition.Kind is not (LevelObjectKind.Light or LevelObjectKind.Volume))
            throw refusals.Create("TypeUnknown", addition.Type);

        if (addition.Slot is null && addition.Kind is LevelObjectKind.Moveable or LevelObjectKind.Static or LevelObjectKind.Sprite)
            throw refusals.Create("SlotNeeded");

        return addition.Kind switch
        {
            LevelObjectKind.Moveable => new MoveableInstance(),
            LevelObjectKind.Static => new StaticInstance(),
            LevelObjectKind.Light => new LightInstance(Parse(addition.Type, LightType.Point)),
            LevelObjectKind.Camera => new CameraInstance(),
            LevelObjectKind.FlybyCamera => new FlybyCameraInstance(),
            LevelObjectKind.Sprite => session.Level.Settings.Engine.Objects.HasRoomSprites ? new SpriteInstance() : throw refusals.Create("NoSprites"),
            LevelObjectKind.ImportedGeometry => new ImportedGeometryInstance(),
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

    private RoomChangePlan CheckRoom(ChangeRoom change, EditTargets targets)
    {
        Room room = targets.FindRoom(change.Room);

        if (!targets.Take(room))
            throw refusals.Create("RoomTwice");

        if (change.Name is not null && string.IsNullOrWhiteSpace(change.Name))
            throw refusals.Create("RoomNameEmpty");

        List<string>? tags = change.Tags is null ? null : [.. change.Tags.Select(CheckTag)];

        return new RoomChangePlan(
            room,
            change.Name == room.Name && room.ExistsInLevel ? null : change.Name,
            tags is null || tags.SequenceEqual(room.Properties.Tags) ? null : tags,
            change.IsLocked == room.Properties.Locked ? null : change.IsLocked,
            change.FlipMap is { } number ? CheckFlipMap(number, room, targets) : null,
            change.Settings is { } given ? settings.Check(given, room) : null);
    }

    private short? CheckFlipMap(int number, Room room, EditTargets targets)
    {
        if (room.AlternateOpposite is not { } other || targets.Deleted.Contains(other))
            throw refusals.Create("NoFlipRoom");

        // Both rooms have the number, so only one of them can name it.
        if (!targets.Take((room.AlternateBaseRoom ?? room, nameof(ChangeRoom.FlipMap))))
            throw refusals.Create("RoomTwice");

        return room.AlternateGroup == number && other.AlternateGroup == number ? null : structure.CheckFlipMap(number);
    }

    private string CheckTag(string tag)
    {
        if (RoomTags.Parse(tag) is [var word])
            return word;

        throw refusals.Create("TagNoWord", tag);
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

        public (string Name, int Change)? FindTaken(Level level, IReadOnlySet<Room> deleted)
        {
            if (_given.Count == 0)
                return null;

            HashSet<string> names = [.. level.GetAllObjects().Where(instance => !_objects.Contains(instance) && !deleted.Contains(instance.Room)).OfType<IHasLuaName>().Select(static named => named.LuaName).OfType<string>()];

            foreach ((string Name, int Change) given in _given)
            {
                if (!names.Add(given.Name))
                    return given;
            }

            return null;
        }
    }
}
