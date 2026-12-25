#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombEditor.Objects;
using TombEditor.Settings;
using TombLib;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Input;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores of the Objects command group (see <see cref="IObjectServices"/>). The service holds no state: it reads the editor when a method runs.
/// </summary>
public sealed class ObjectServices : IObjectServices
{
    private const string FullWallText = "A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.";

    private readonly EditorAccessor _editor;
    private readonly bool _selectResults;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectServices"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor.</param>
    /// <param name="selectResults">
    /// Whether the cores select what they place, as the commands of the menu and the keys do. The agent leaves the selection of the user alone (the default).
    /// </param>
    public ObjectServices(EditorAccessor editor, bool selectResults = false)
    {
        _editor = editor;
        _selectResults = selectResults;
    }

    private Editor Current
        => _editor.Current;

    private Level Level
        => Current.Level;

    /// <summary>
    /// Creates the service for an editor that the caller has at hand: the interactive command bodies, which run without the container.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The service.</returns>
    public static ObjectServices For(Editor editor)
        => new(new EditorAccessor(() => editor), selectResults: true);

    /// <inheritdoc />
    public ObjectListResult List(ListObjectsArguments arguments)
    {
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        var book = new ObjectAddressBook(Level);
        ObjectAddressBook.Entry[] matches = [.. book.ListOf<ObjectInstance>(arguments.Room)
            .Where(entry => arguments.LuaName is not { } name || entry.Summary.LuaName?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)];

        if (arguments.Room is { } room)
            return new ObjectListResult(room, book.FingerprintOf(ResolveRoom(room)), [.. matches.Select(static entry => entry.Summary)]);

        (IReadOnlyList<ObjectAddressBook.Entry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        return new ObjectListResult(null, null, [.. page.Select(static entry => entry.Summary)],
            [.. page.DistinctBy(static entry => entry.Summary.Room).Select(static entry => new RoomFingerprint(entry.Summary.Room, entry.Fingerprint))], remaining);
    }

    /// <inheritdoc />
    public Room ResolveRoom(int slot)
        => RoomLookup.Get(Level, slot);

    /// <inheritdoc />
    public ObjectInstance Resolve(ObjectTarget target)
    {
        if (target.ScriptId is not null && target.LuaName is not null)
            throw new CommandInvalidArgumentsException("Give the script id or the Lua name of the object, not both.");

        if (target.ScriptId is { } scriptId)
        {
            return FindOne(
                Level.GetAllObjects().Where(instance => instance is IHasScriptID scripted && scripted.ScriptId == scriptId),
                $"No object has the script id {scriptId}.",
                $"the script id {scriptId}");
        }

        if (target.LuaName is { } luaName)
        {
            if (string.IsNullOrEmpty(luaName))
                throw new CommandInvalidArgumentsException("The Lua name must not be empty.");

            return FindOne(
                Level.GetAllObjects().Where(instance => instance is IHasLuaName named && named.LuaName == luaName),
                $"No object has the Lua name '{luaName}'.",
                $"the Lua name {luaName}");
        }

        if (target.Room is not { } slot || target.Index is not { } index || target.Fingerprint is not { } fingerprint)
            throw new CommandInvalidArgumentsException("Name the object by its room, index and fingerprint (from objects.list), or by its script id, or by its Lua name.");

        IReadOnlyList<ObjectInstance> objects = ObjectList.Of(ResolveRoom(slot));

        // The fingerprint is checked first: an index of an older list can name another object, and nothing is changed then.
        if (!string.Equals(fingerprint, ObjectList.Fingerprint(objects), StringComparison.Ordinal))
            throw new CommandRefusedException("the room changed; list again", PopupType.Warning);

        if (index < 0 || index >= objects.Count)
            throw new CommandInvalidArgumentsException($"Room {slot} has no object with the index {index}; it has {objects.Count} objects.");

        return objects[index];
    }

    /// <inheritdoc />
    public ObjectResult Describe(ObjectInstance instance)
    {
        Room room = instance.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);
        int slot = Array.IndexOf(Level.Rooms, room);
        IReadOnlyList<ObjectInstance> objects = ObjectList.Of(room);
        int index = -1;

        for (int position = 0; position < objects.Count && index < 0; position++)
        {
            if (ReferenceEquals(objects[position], instance))
                index = position;
        }

        return new ObjectResult(ObjectList.Summarize(instance, slot, index, Level.Settings), ObjectList.Fingerprint(objects));
    }

    /// <inheritdoc />
    public ObjectDetailsResult Get(ObjectInstance instance)
    {
        var book = new ObjectAddressBook(Level);
        ObjectAddressBook.Entry entry = book.Find(instance) ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        return ObjectDetailsReader.Read(Level, book, entry);
    }

    /// <inheritdoc />
    public bool CanRotate(ObjectInstance target, ObjectRotationAxis axis)
        => axis switch
        {
            ObjectRotationAxis.Y => target is IRotateableY,
            ObjectRotationAxis.X => target is IRotateableYX,
            ObjectRotationAxis.Roll => target is IRotateableYXRoll,
            _ => false
        };

    /// <inheritdoc />
    public void Rotate(ObjectInstance target, ObjectRotationAxis axis, float degrees)
    {
        if (!CanRotate(target, axis))
            throw new CommandRefusedException($"The object cannot be rotated around the {axis} axis.", PopupType.Warning);

        new ObjectTransforms(Current).TurnBy(target, ToLegacy(axis), degrees, KeyboardState.ModifierKeys.HasFlag(EditorKey.Alt));
    }

    /// <inheritdoc />
    public void Move(PositionBasedObjectInstance target, Vector3 delta)
        => new ObjectTransforms(Current).MoveBy(target, delta);

    /// <inheritdoc />
    public void MoveToRoom(PositionBasedObjectInstance target, Room? room)
    {
        if (target.Room is not { ExistsInLevel: true } sourceRoom || room is not { ExistsInLevel: true })
            throw new CommandRefusedException("Can't move object from or to non-existent room", PopupType.Error);

        if (sourceRoom == room)
            throw new CommandRefusedException("Object is already in current room", PopupType.Info);

        FlipRoomObjects.Require(room, target);

        Editor editor = Current;

        editor.UndoManager.PushObjectTransformed(target);
        room.MoveObjectFrom(editor.Level, sourceRoom, target);

        if (target is LightInstance)
            editor.UpdateRoomsLighting([sourceRoom, room]);

        editor.ObjectChange(target, ObjectChangeType.Change);
    }

    /// <inheritdoc />
    public void Rename(ObjectInstance target, string name)
    {
        RequireVersion(Level.Settings.Engine.Objects.HasLuaNames, "Object name");

        if (target is not PositionAndScriptBasedObjectInstance named || !named.SupportsLuaName())
            throw new CommandRefusedException("The object has no Lua name in this game version.", PopupType.Warning);

        if (!named.CanSetLuaName(name))
            throw new CommandRefusedException($"The Lua name '{name}' is already used by another object.", PopupType.Warning);

        string? previous = named.LuaName;

        if ((previous ?? string.Empty) == name)
            return;

        named.LuaName = name;

        EditorUndoManager undo = Current.UndoManager;

        undo.Push(new LuaNamesUndoInstance(undo, [named], [name], [previous]));
        Current.ObjectChange(named, ObjectChangeType.Change);
    }

    /// <inheritdoc />
    public void EnsureCanAdd(AddableObjectKind kind)
    {
        switch (kind)
        {
            case AddableObjectKind.Sprite:
                RequireVersion(Level.Settings.Engine.Objects.HasRoomSprites, "Room sprite");
                break;

            case AddableObjectKind.BoxVolume:
            case AddableObjectKind.SphereVolume:
                RequireVersion(Level.Settings.Engine.Objects.HasVolumes, "Volume");
                break;
        }
    }

    /// <inheritdoc />
    public void BeginPlacement(AddableObjectKind kind)
    {
        if (kind is AddableObjectKind.Moveable or AddableObjectKind.Static)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "An item is placed with BeginItemPlacement.");

        EnsureCanAdd(kind);

        Editor editor = Current;

        // A flyby camera follows the object that is selected when the user clicks.
        editor.Action = new EditorActionPlace(false, (_, _) => CreateAfter(kind, null, editor.SelectedObject));
    }

    /// <inheritdoc />
    public void BeginItemPlacement()
    {
        ItemType item = GetChosenItem();
        Room? room = Current.SelectedRoom;

        if (!item.IsStatic && room is not null && room.Alternated && room.AlternateRoom is null)
            throw new CommandRefusedException(FlipRoomObjects.Refusal, PopupType.Info);

        Current.Action = new EditorActionPlace(false, (_, _) => ItemInstance.FromItemType(item));
    }

    /// <inheritdoc />
    public ItemType GetChosenItem()
    {
        foreach (var chosen in Current.ChosenItems)
        {
            if (chosen is WadMoveable moveable)
                return new ItemType(moveable.Id);

            if (chosen is WadStatic staticMesh)
                return new ItemType(staticMesh.Id);
        }

        throw new CommandRefusedException("Select an item first.", PopupType.Error);
    }

    /// <inheritdoc />
    public ObjectInstance Add(Room room, VectorInt2 sector, AddableObjectKind kind, int? itemId, ObjectInstance? after)
    {
        RoomSectors.EnsureInside(room, sector.X, sector.Y);

        ItemType? item = kind is AddableObjectKind.Moveable or AddableObjectKind.Static ? FindItem(kind, itemId) : null;

        EnsureCanAdd(kind);

        ObjectInstance instance = CreateAfter(kind, item, after);

        Place(room, sector, instance);

        if (instance.Room is null)
            throw new CommandRefusedException("The object could not be placed.", PopupType.Warning);

        return instance;
    }

    /// <inheritdoc />
    public void Place(Room room, VectorInt2 sector, ObjectInstance instance)
    {
        if (instance is not ISpatial)
            return;

        FlipRoomObjects.Require(room, instance);

        Editor editor = Current;

        if (instance is ObjectGroup group)
        {
            new ObjectPlacing(editor).PlaceGroup(room, sector, group, _selectResults);
        }
        else if (instance is PositionBasedObjectInstance positioned)
        {
            new ObjectPlacing(editor).Place(room, sector, positioned, select: _selectResults);
            editor.UndoManager.PushObjectCreated(positioned);
        }
        else if (instance is GhostBlockInstance ghost)
        {
            if (room.GetSector(sector).IsFullWall)
                throw new CommandRefusedException(FullWallText, PopupType.Info);

            if (!new GhostBlockPlacing(editor, instance => editor.SelectedObject = instance).TryPlace(room, sector, ghost, _selectResults))
                throw new CommandRefusedException("You can't place two ghost blocks in one sector.", PopupType.Info);

            editor.UndoManager.PushGhostBlockCreated(ghost);
        }
    }

    /// <inheritdoc />
    public int AddGhostBlocks(Room room, SectorRegion region)
    {
        Editor editor = Current;
        RectangleInt2 area = region.Bounds;
        var added = new List<GhostBlockInstance>();
        bool hasGhostBlocks = false;
        bool hasFullWalls = false;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                if (room.Sectors[x, z].HasGhostBlock)
                {
                    hasGhostBlocks = true;
                    continue;
                }

                if (room.Sectors[x, z].IsFullWall)
                {
                    hasFullWalls = true;
                    continue;
                }

                var ghost = new GhostBlockInstance { SectorPosition = new VectorInt2(x, z) };

                room.AddObject(editor.Level, ghost);
                editor.ObjectChange(ghost, ObjectChangeType.Add);
                added.Add(ghost);
            }
        }

        if (added.Count == 0)
            throw new CommandRefusedException("No ghost blocks were added. " + WhyNoneFits(hasGhostBlocks, hasFullWalls), PopupType.Warning);

        editor.RoomSectorPropertiesChange(room);
        editor.UndoManager.PushGhostBlockCreated(added);

        return added.Count;
    }

    private static string WhyNoneFits(bool hasGhostBlocks, bool hasFullWalls)
        => (hasGhostBlocks, hasFullWalls) switch
        {
            (false, true) => FullWallText,
            (true, true) => "Each sector of the area has one already or is a full wall, which has no floor or ceiling for a ghost block.",
            _ => "Each sector of the area has one already."
        };

    /// <inheritdoc />
    public MoveableInstance MoveLara(Room room, VectorInt2 sector)
    {
        Editor editor = Current;

        // The first Lara of the level moves.
        foreach (Room existing in editor.Level.ExistingRooms)
        {
            foreach (PositionBasedObjectInstance instance in existing.Objects)
            {
                if (instance is not MoveableInstance lara || lara.WadObjectId != WadMoveableId.Lara)
                    continue;

                // Lara stays selected when the user had her selected: the removal clears the selection, so this is a fix-up, not a choice of the agent.
                bool wasSelected = editor.SelectedObject == lara;

                FlipRoomObjects.Require(room, lara);

                editor.UndoManager.PushObjectTransformed(lara);

                existing.RemoveObject(editor.Level, instance);
                editor.ObjectChange(lara, ObjectChangeType.Remove, existing);

                new ObjectPlacing(editor).Place(room, sector, lara, select: _selectResults || wasSelected);

                return lara;
            }
        }

        // There is none: add one.
        var added = new MoveableInstance { WadObjectId = WadMoveableId.Lara };

        Place(room, sector, added);

        return added;
    }

    /// <inheritdoc />
    public uint AssignScriptId(ObjectInstance? target)
    {
        RequireVersion(Level.Settings.Engine.Objects.HasScriptIds, "This feature");

        if (target is null)
            throw new CommandRefusedException("Select an object first.", PopupType.Warning);

        if (target is not IHasScriptID scripted)
            throw new CommandRefusedException("The selected object does not have a script ID.", PopupType.Warning);

        if (scripted.ScriptId is null)
        {
            Current.UndoManager.Push(new ObjectStateUndoInstance(Current.UndoManager, target, ObjectStateCaptures.ScriptId(scripted)));
            scripted.AllocateNewScriptId();
            Current.ObjectChange(target, ObjectChangeType.Change);
        }

        return scripted.ScriptId ?? throw new CommandRefusedException("The object could not get a script ID.", PopupType.Warning);
    }

    /// <inheritdoc />
    public int GenerateLuaNames()
    {
        Editor editor = Current;

        RequireVersion(editor.Level.Settings.Engine.Objects.HasLuaNames, "Object naming");

        int count = LuaNamesUndoInstance.GenerateMissing(editor.UndoManager);

        if (editor.SelectedObject is { } selected)
            editor.ObjectChange(selected, ObjectChangeType.Change);

        return count;
    }

    /// <inheritdoc />
    public SectorBasedObjectInstance SplitSectorObject(SectorBasedObjectInstance target, SectorRect area)
    {
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        return SplitSectorObject(target, area.ToArea(RoomLookup.GetSlot(Level, room), room));
    }

    /// <inheritdoc />
    public SectorBasedObjectInstance SplitSectorObject(SectorBasedObjectInstance target, RectangleInt2 area)
    {
        Editor editor = Current;
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        if (!target.Area.Intersects(area))
            throw new CommandRefusedException("Object and sectors don't intersect. No operation performed", PopupType.Info);

        bool wasSelected = editor.SelectedObject == target;
        using var undo = new RoomStructureUndoInstance(editor.UndoManager, [room]);

        // Figure out where the trigger was placed.
        SectorTriggerPlaces? triggerPlaces = target is TriggerInstance trigger ? SectorTriggerPlaces.Of(room, trigger) : null;

        // Handle both base room and alternated room.
        var newObjects = new List<ObjectInstance>();
        SectorBasedObjectInstance? newObject = null;

        void HandleRoomVersion(Room roomVersion, SectorBasedObjectInstance objectVersion)
        {
            // Remove the object.
            roomVersion.RemoveObjectAndSingularPortal(editor.Level, objectVersion);
            editor.ObjectChange(objectVersion, ObjectChangeType.Remove, roomVersion);

            // Add it again in smaller pieces.
            foreach (SectorBasedObjectInstance splitInstance in objectVersion.SplitIntoRectangles(pos => !area.Contains(pos), new VectorInt2()))
                newObjects.Add(roomVersion.AddObjectAndSingularPortal(editor.Level, splitInstance));

            newObject = objectVersion.Clone(objectVersion.Area.Intersect(area));
            newObjects.Add(roomVersion.AddObjectAndSingularPortal(editor.Level, newObject));
        }

        if (target is PortalInstance portal && room.Alternated)
            HandleRoomVersion(room.AlternateOpposite, portal.FindAlternatePortal(room.AlternateOpposite));

        HandleRoomVersion(room, target);

        // Handle special objects.
        if (target is PortalInstance splitPortal)
        {
            var relevantRooms = new HashSet<Room> { room, splitPortal.AdjoiningRoom };

            Room.FixupNeighborPortals(editor.Level, [room], [room], ref relevantRooms);

            Parallel.ForEach(relevantRooms, relevantRoom => relevantRoom.Rebuild(editor.ShouldRelight, editor.Settings.Get(ViewportSettings.HighQualityLightPreview)));

            foreach (Room relevantRoom in relevantRooms)
                editor.RoomPropertiesChange(relevantRoom);
        }
        else
        {
            // Make sure that the trigger is in the same place in the trigger list. We don't want to change the order.
            triggerPlaces?.Restore();
        }

        // Update.
        editor.RoomSectorPropertiesChange(room);

        if (room.AlternateOpposite is not null)
            editor.RoomSectorPropertiesChange(room.AlternateOpposite);

        editor.ObjectChange(newObjects, ObjectChangeType.Add);

        if (wasSelected)
            editor.SelectedObject = newObject;

        undo.Push();

        return newObject ?? throw new InvalidOperationException("The split made no new object.");
    }

    /// <inheritdoc />
    public DeleteObjectResult Delete(ObjectInstance target)
    {
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);
        int slot = Array.IndexOf(Level.Rooms, room);
        int removedTriggers = DeletionNotice.CountForObjects(Level, [target]);

        // The count of the triggers is the answer, not a toast.
        new ObjectDeletion(Current).Delete([target], announceTriggers: false);

        return new DeleteObjectResult(slot, ObjectList.Fingerprint(ObjectList.Of(room)), removedTriggers);
    }

    /// <inheritdoc />
    public int ColorStaticMeshes(IReadOnlyList<Room> rooms, Vector3? color)
        => ColorStaticMeshes(rooms.SelectMany(room => room.Objects.OfType<StaticInstance>().Select(mesh => (mesh, color ?? room.Properties.AmbientLight))));

    private int ColorStaticMeshes(IEnumerable<(StaticInstance Mesh, Vector3 Color)> colors)
    {
        var changes = colors.Where(change => change.Mesh.Color != change.Color).ToList();

        if (changes.Count == 0)
            return 0;

        Editor editor = Current;

        editor.UndoManager.PushObjectPropertiesChanged(changes.Select(change => change.Mesh));

        foreach (var (staticMesh, color) in changes)
        {
            staticMesh.Color = color;
            editor.ObjectChange(staticMesh, ObjectChangeType.Change);
        }

        return changes.Count;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Edit(ObjectInstance target, EditObjectArguments arguments, TriangleGuard triangles)
        => new ObjectPropertyEdit(Current).Apply(target, arguments, triangles);

    /// <inheritdoc />
    public LuaPropertiesResult GetLuaProperties(ObjectInstance target)
    {
        IReadOnlyList<LuaPropertyEntry> properties = new ObjectLuaProperties(Current).Read(target);
        ObjectResult described = Describe(target);

        return new LuaPropertiesResult(described.Object, described.Fingerprint, properties);
    }

    /// <inheritdoc />
    public IReadOnlyList<string> SetLuaProperties(ObjectInstance target, IReadOnlyList<LuaPropertyChange>? changes)
        => new ObjectLuaProperties(Current).Set(target, changes);

    /// <inheritdoc />
    public IReadOnlyList<PositionBasedObjectInstance> Duplicate(PositionBasedObjectInstance source, IReadOnlyList<ObjectCopyPlacement> placements)
    {
        if (source.Room is null)
            throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        // Every placement is checked before the first copy is placed: a refusal changes nothing.
        foreach (ObjectCopyPlacement placement in placements)
        {
            RoomSectors.EnsureInside(placement.Room, placement.Sector.X, placement.Sector.Y);

            if (!float.IsFinite(placement.Height))
                throw new CommandInvalidArgumentsException("The height must be a finite number.");

            FlipRoomObjects.Require(placement.Room, source);
        }

        var copies = new List<PositionBasedObjectInstance>(placements.Count);

        foreach (ObjectCopyPlacement placement in placements)
        {
            var copy = (PositionBasedObjectInstance)source.Clone();

            // The clone shares the Lua properties of the source; each copy gets its own.
            if (copy is MoveableInstance moveable)
                moveable.LuaProperties = moveable.LuaProperties.Clone();
            else if (copy is StaticInstance staticMesh)
                staticMesh.LuaProperties = staticMesh.LuaProperties.Clone();

            Place(placement.Room, placement.Sector, copy);

            if (placement.Height != 0.0f)
                Move(copy, new Vector3(0.0f, placement.Height, 0.0f));

            copies.Add(copy);
        }

        return copies;
    }

    /// <inheritdoc />
    public ObjectReplacement ReplaceItems(bool isStatic, uint from, uint to, IReadOnlyList<Room>? rooms, int? ocb)
    {
        LevelSettings settings = Level.Settings;

        if (ocb is { } searched)
        {
            if (isStatic && !settings.Engine.Objects.HasStaticOcb)
                throw new CommandRefusedException($"Static meshes have no OCB in {settings.GameVersion}; leave ocb out.", PopupType.Info);

            if (searched < short.MinValue || searched > short.MaxValue)
                throw new CommandInvalidArgumentsException($"The OCB must be from {short.MinValue} to {short.MaxValue}.");
        }

        // An id that the wads of the level lack makes missing objects, as objects.add does; "Delete missing objects" finds them.
        short sourceOcb = (short)(ocb ?? 0);
        ItemInstance source = isStatic
            ? new StaticInstance { WadObjectId = new WadStaticId(from), Ocb = sourceOcb }
            : new MoveableInstance { WadObjectId = new WadMoveableId(from), Ocb = sourceOcb };
        ItemInstance destination = isStatic
            ? new StaticInstance { WadObjectId = new WadStaticId(to) }
            : new MoveableInstance { WadObjectId = new WadMoveableId(to) };

        return Replace(rooms ?? (IEnumerable<Room?>)Level.Rooms, source, destination, ocb is not null, false);
    }

    /// <inheritdoc />
    public ObjectReplacement Replace(IEnumerable<Room?> rooms, IReplaceable source, IReplaceable destination, bool searchProperties, bool replaceProperties)
    {
        Editor editor = Current;
        var undoList = new List<UndoRedoInstance>();
        var replaced = new List<ObjectInstance>();
        int roomCount = 0;

        foreach (Room? room in rooms)
        {
            if (room is null)
                continue;

            bool anyChanged = false;
            IReplaceable[] matches = [.. room.Objects.OfType<IReplaceable>().Where(candidate => candidate.ReplaceableEquals(source, searchProperties))];

            foreach (IReplaceable match in matches)
            {
                undoList.Add(new ChangeObjectPropertyUndoInstance(editor.UndoManager, (PositionBasedObjectInstance)match));

                if (!match.Replace(destination, replaceProperties))
                    continue;

                replaced.Add((ObjectInstance)match);
                editor.ObjectChange((ObjectInstance)match, ObjectChangeType.Change);
                anyChanged = true;
            }

            if (!anyChanged)
                continue;

            roomCount++;

            if (source is LightInstance)
                editor.UpdateRoomLighting(room);
        }

        if (replaced.Count > 0)
            editor.UndoManager.Push(undoList);

        return new ObjectReplacement(replaced, roomCount);
    }

    // A script id or a Lua name is unique when the editor sets it, but a loaded level or an import can carry a duplicate: the address then names no single object.
    private static ObjectInstance FindOne(IEnumerable<ObjectInstance> matches, string none, string what)
    {
        List<ObjectInstance> found = [.. matches];

        return found.Count switch
        {
            0 => throw new CommandInvalidArgumentsException(none),
            1 => found[0],
            _ => throw new CommandRefusedException($"{found.Count} objects have {what}; use room, index and fingerprint", PopupType.Warning)
        };
    }

    private static RotationAxis ToLegacy(ObjectRotationAxis axis)
        => axis switch
        {
            ObjectRotationAxis.Y => RotationAxis.Y,
            ObjectRotationAxis.X => RotationAxis.X,
            _ => RotationAxis.Roll
        };

    private static void RequireVersion(bool supported, string what)
    {
        if (!supported)
            throw new CommandRefusedException(what + " is not supported in current game version.", PopupType.Info);
    }

    // Creates an object, and records what the creation changes in the level: a flyby camera that follows another one takes the next number.
    private ObjectInstance CreateAfter(AddableObjectKind kind, ItemType? item, ObjectInstance? after)
    {
        if (kind is AddableObjectKind.FlybyCamera && after is FlybyCameraInstance previous)
            RecordNumbersAfter(previous);

        return Create(kind, item, after);
    }

    private static ObjectInstance Create(AddableObjectKind kind, ItemType? item, ObjectInstance? after)
        => kind switch
        {
            AddableObjectKind.Camera => new CameraInstance(),
            AddableObjectKind.FlybyCamera => new FlybyCameraInstance(after),
            AddableObjectKind.Sprite => new SpriteInstance(),
            AddableObjectKind.Sink => new SinkInstance(),
            AddableObjectKind.Memo => new MemoInstance(),
            AddableObjectKind.GhostBlock => new GhostBlockInstance(),
            AddableObjectKind.SoundSource => new SoundSourceInstance(),
            AddableObjectKind.BoxVolume => new BoxVolumeInstance(),
            AddableObjectKind.SphereVolume => new SphereVolumeInstance(),
            _ => ItemInstance.FromItemType(item ?? throw new ArgumentNullException(nameof(item)))
        };

    // A flyby camera that follows another one takes the next number and moves the cameras after it up by one (the FlybyCameraInstance constructor), so the step holds the numbers that they had.
    private void RecordNumbersAfter(FlybyCameraInstance previous)
    {
        EditorUndoManager undo = Current.UndoManager;

        foreach (FlybyCameraInstance camera in Level.GetAllObjects().OfType<FlybyCameraInstance>())
        {
            if (camera.Sequence == previous.Sequence && camera.Number > previous.Number)
                undo.Push(new ObjectStateUndoInstance(undo, camera, ObjectStateCaptures.Flyby(camera)));
        }
    }

    private ItemType FindItem(AddableObjectKind kind, int? itemId)
    {
        if (itemId is not { } id || id < 0)
            throw new CommandInvalidArgumentsException($"The kind {kind} needs the id of the item.");

        // An id that the wads of the level lack makes a missing object, as an item of a wad that was removed later does; "Delete missing objects" finds it.
        return kind == AddableObjectKind.Moveable
            ? new ItemType(new WadMoveableId((uint)id), Level.Settings)
            : new ItemType(new WadStaticId((uint)id), Level.Settings);
    }
}
