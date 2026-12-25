#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores that make objects: what the commands <c>objects.*</c> run for an agent, and what the interactive commands of the menu, the toolbar and the keys call.
/// </summary>
/// <remarks>
/// <para>
/// The cores are made for each level session, once for the user (<see cref="UserObjectServices"/>) and once for an agent (<see cref="AgentObjectServices"/>): a class names the ones it runs, so a
/// registration cannot give it the others.
/// </para>
/// <para>
/// A method shows nothing: a state that cannot take the change throws <see cref="CommandRefusedException"/> (the interactive wrapper turns it into the old toast), and an argument that names something that does
/// not exist throws <see cref="CommandInvalidArgumentsException"/>. A method that changes the level pushes the same undo instances as the interactive command did.
/// </para>
/// </remarks>
public abstract class ObjectServices
{
    private const string FullWallText = "A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.";

    private readonly LevelSession _session;
    private readonly EditorUndoManager _history;
    private readonly ILevelDocument _document;
    private readonly ISelectionService _selection;
    private readonly ObjectPlacing _placing;
    private readonly GhostBlockPlacing _ghostBlocks;
    private readonly ObjectTransforms _transforms;
    private readonly bool _selectResults;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectServices"/> class.
    /// </summary>
    /// <param name="session">The session of the level.</param>
    /// <param name="history">The undo history of the level.</param>
    /// <param name="document">Announces the changes of the level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="placing">Places objects.</param>
    /// <param name="ghostBlocks">Places ghost blocks.</param>
    /// <param name="transforms">Moves and turns objects.</param>
    /// <param name="selectResults">Whether the cores select what they place, as the commands of the menu and the keys do, or leave the selection of the user alone, as those of an agent do.</param>
    protected ObjectServices(
        LevelSession session,
        EditorUndoManager history,
        ILevelDocument document,
        ISelectionService selection,
        ObjectPlacing placing,
        GhostBlockPlacing ghostBlocks,
        ObjectTransforms transforms,
        bool selectResults)
    {
        _session = session;
        _history = history;
        _document = document;
        _selection = selection;
        _placing = placing;
        _ghostBlocks = ghostBlocks;
        _transforms = transforms;
        _selectResults = selectResults;
    }

    /// <summary>Refuses a kind of object that the game version of the level does not have.</summary>
    /// <param name="kind">The kind.</param>
    public void EnsureCanAdd(AddableObjectKind kind)
    {
        switch (kind)
        {
            case AddableObjectKind.Sprite:
                RequireVersion(_session.Level.Settings.Engine.Objects.HasRoomSprites, "Room sprite");
                break;

            case AddableObjectKind.BoxVolume:
            case AddableObjectKind.SphereVolume:
                RequireVersion(_session.Level.Settings.Engine.Objects.HasVolumes, "Volume");
                break;
        }
    }

    /// <summary>Adds an object of a kind to a sector of a room, as one undo step with the flyby cameras that a new one renumbers.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="itemId">The id of the moveable or the static mesh, for those kinds.</param>
    /// <param name="after">The flyby camera that a new flyby camera follows, or <see langword="null"/> for none.</param>
    /// <returns>The new object.</returns>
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

    /// <summary>Places an object in a sector of a room, with the checks of the editor (no moveable in a flipped room, one ghost block a sector and none in a full wall).</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <param name="instance">The object, which is not part of a room yet.</param>
    public void Place(Room room, VectorInt2 sector, ObjectInstance instance)
    {
        if (instance is not ISpatial)
            return;

        FlipRoomObjects.Require(room, instance);

        if (instance is ObjectGroup group)
        {
            _placing.PlaceGroup(room, sector, group, _selectResults);
        }
        else if (instance is PositionBasedObjectInstance positioned)
        {
            _placing.Place(room, sector, positioned, select: _selectResults);
            _history.PushObjectCreated(positioned);
        }
        else if (instance is GhostBlockInstance ghost)
        {
            if (room.GetSector(sector).IsFullWall)
                throw new CommandRefusedException(FullWallText, PopupType.Info);

            if (!_ghostBlocks.TryPlace(room, sector, ghost, _selectResults))
                throw new CommandRefusedException("You can't place two ghost blocks in one sector.", PopupType.Info);

            _history.PushGhostBlockCreated(ghost);
        }
    }

    /// <summary>Adds ghost blocks to the sectors of a region that have none and are no full wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors, in the coordinates of the room.</param>
    /// <returns>The number of ghost blocks that were added.</returns>
    public int AddGhostBlocks(Room room, SectorRegion region)
    {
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

                room.AddObject(_session.Level, ghost);
                _document.AnnounceObjectChange(ghost, ObjectChangeType.Add);
                added.Add(ghost);
            }
        }

        if (added.Count == 0)
            throw new CommandRefusedException("No ghost blocks were added. " + WhyNoneFits(hasGhostBlocks, hasFullWalls), PopupType.Warning);

        _document.AnnounceRoomSectorPropertiesChange(room);
        _history.PushGhostBlockCreated(added);

        return added.Count;
    }

    private static string WhyNoneFits(bool hasGhostBlocks, bool hasFullWalls)
        => (hasGhostBlocks, hasFullWalls) switch
        {
            (false, true) => FullWallText,
            (true, true) => "Each sector of the area has one already or is a full wall, which has no floor or ceiling for a ghost block.",
            _ => "Each sector of the area has one already."
        };

    /// <summary>Puts the Lara object in a sector: it moves the one of the level, or adds one.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector.</param>
    /// <returns>The Lara object.</returns>
    public MoveableInstance MoveLara(Room room, VectorInt2 sector)
    {
        // The first Lara of the level moves.
        foreach (Room existing in _session.Level.ExistingRooms)
        {
            foreach (PositionBasedObjectInstance instance in existing.Objects)
            {
                if (instance is not MoveableInstance lara || lara.WadObjectId != WadMoveableId.Lara)
                    continue;

                // Lara stays selected when the user had her selected: the removal clears the selection, so this is a fix-up, not a choice of the agent.
                bool wasSelected = _selection.Object == lara;

                FlipRoomObjects.Require(room, lara);

                _history.PushObjectTransformed(lara);

                existing.RemoveObject(_session.Level, instance);
                _document.AnnounceObjectChange(lara, ObjectChangeType.Remove, existing);

                _placing.Place(room, sector, lara, select: _selectResults || wasSelected);

                return lara;
            }
        }

        // There is none: add one.
        var added = new MoveableInstance { WadObjectId = WadMoveableId.Lara };

        Place(room, sector, added);

        return added;
    }

    /// <summary>Places copies of an object, with all its properties, in sectors of rooms, as Stamp does; the triggers that point at the object are not copied.</summary>
    /// <param name="source">The object to copy.</param>
    /// <param name="placements">Where the copies go; every placement is checked before the first copy is placed.</param>
    /// <returns>The copies, in the order of the placements.</returns>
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
                _transforms.MoveBy(copy, new Vector3(0.0f, placement.Height, 0.0f));

            copies.Add(copy);
        }

        return copies;
    }

    internal static void RequireVersion(bool supported, string what)
    {
        if (!supported)
            throw new CommandRefusedException(what + " is not supported in current game version.", PopupType.Info);
    }

    // Creates an object, and records what the creation changes in the level: a flyby camera that follows another one takes the next number.
    internal ObjectInstance CreateAfter(AddableObjectKind kind, ItemType? item, ObjectInstance? after)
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
        foreach (FlybyCameraInstance camera in _session.Level.GetAllObjects().OfType<FlybyCameraInstance>())
        {
            if (camera.Sequence == previous.Sequence && camera.Number > previous.Number)
                _history.Push(new ObjectStateUndoInstance(_history, camera, ObjectStateCaptures.Flyby(camera)));
        }
    }

    private ItemType FindItem(AddableObjectKind kind, int? itemId)
    {
        if (itemId is not { } id || id < 0)
            throw new CommandInvalidArgumentsException($"The kind {kind} needs the id of the item.");

        // An id that the wads of the level lack makes a missing object, as an item of a wad that was removed later does; "Delete missing objects" finds it.
        return kind == AddableObjectKind.Moveable
            ? new ItemType(new WadMoveableId((uint)id), _session.Level.Settings)
            : new ItemType(new WadStaticId((uint)id), _session.Level.Settings);
    }
}

/// <summary>Where <see cref="ObjectServices.Duplicate"/> puts one copy.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector, in the coordinates of the room.</param>
/// <param name="Height">The height above the middle of the floor of the sector, in world units.</param>
public sealed record ObjectCopyPlacement(Room Room, VectorInt2 Sector, float Height);
