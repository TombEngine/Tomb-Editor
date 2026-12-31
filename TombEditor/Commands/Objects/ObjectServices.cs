#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The cores that make objects for the interactive commands and the clicks of the user. A method shows no message: a state that cannot take the change throws
/// <see cref="CommandRefusedException"/>, which the command shows.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="placing">Places objects.</param>
/// <param name="ghostBlocks">Places ghost blocks.</param>
public sealed class ObjectServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ObjectPlacing placing, GhostBlockPlacing ghostBlocks)
{
    private const string FullWallText = "A full wall has no floor or ceiling for a ghost block. Make it a diagonal wall first.";

    /// <summary>Refuses a kind of object that the game version of the level does not have.</summary>
    /// <param name="kind">The kind.</param>
    public void EnsureCanAdd(AddableObjectKind kind)
    {
        switch (kind)
        {
            case AddableObjectKind.Sprite:
                RequireVersion(session.Level.Settings.Engine.Objects.HasRoomSprites, "Room sprite");
                break;

            case AddableObjectKind.BoxVolume:
            case AddableObjectKind.SphereVolume:
                RequireVersion(session.Level.Settings.Engine.Objects.HasVolumes, "Volume");
                break;
        }
    }

    /// <summary>Places an object in a sector of a room and selects it, with the checks of the editor (no moveable in a flipped room, one ghost block a sector and none in a full wall).</summary>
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
            placing.PlaceGroup(room, sector, group);
        }
        else if (instance is PositionBasedObjectInstance positioned)
        {
            placing.Place(room, sector, positioned);
            history.PushObjectCreated(positioned);
        }
        else if (instance is GhostBlockInstance ghost)
        {
            if (room.GetSector(sector).IsFullWall)
                throw new CommandRefusedException(FullWallText, PopupType.Info);

            if (!ghostBlocks.TryPlace(room, sector, ghost))
                throw new CommandRefusedException("You can't place two ghost blocks in one sector.", PopupType.Info);

            history.PushGhostBlockCreated(ghost);
        }
    }

    /// <summary>Adds ghost blocks to the sectors of a region that have none and are no full wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors, in the coordinates of the room.</param>
    public void AddGhostBlocks(Room room, SectorRegion region)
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

                room.AddObject(session.Level, ghost);
                added.Add(ghost);
            }
        }

        if (added.Count == 0)
            throw new CommandRefusedException("No ghost blocks were added. " + WhyNoneFits(hasGhostBlocks, hasFullWalls), PopupType.Warning);

        history.PushGhostBlockCreated(added);

        foreach (GhostBlockInstance ghost in added)
            document.AnnounceObjectChange(ghost, ObjectChangeType.Add);

        document.AnnounceRoomSectorPropertiesChange(room);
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
    public void MoveLara(Room room, VectorInt2 sector)
    {
        // The first Lara of the level moves.
        foreach (Room existing in session.Level.ExistingRooms)
        {
            foreach (PositionBasedObjectInstance instance in existing.Objects)
            {
                if (instance is not MoveableInstance lara || lara.WadObjectId != WadMoveableId.Lara)
                    continue;

                FlipRoomObjects.Require(room, lara);

                history.PushObjectTransformed(lara);

                existing.RemoveObject(session.Level, instance);
                document.AnnounceObjectChange(lara, ObjectChangeType.Remove, existing);

                placing.Place(room, sector, lara);

                return;
            }
        }

        // There is none: add one.
        Place(room, sector, new MoveableInstance { WadObjectId = WadMoveableId.Lara });
    }

    internal static void RequireVersion(bool supported, string what)
    {
        if (!supported)
            throw new CommandRefusedException(what + " is not supported in current game version.", PopupType.Info);
    }

    /// <summary>Creates an object, and records what the creation changes in the level: a flyby camera that follows another one takes the next number.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="after">The flyby camera that a new flyby camera follows, or <see langword="null"/> for none.</param>
    /// <returns>The object, which is not part of a room yet.</returns>
    public ObjectInstance CreateAfter(AddableObjectKind kind, ObjectInstance? after)
    {
        if (kind is AddableObjectKind.FlybyCamera && after is FlybyCameraInstance previous)
            RecordNumbersAfter(previous);

        return Create(kind, after);
    }

    private static ObjectInstance Create(AddableObjectKind kind, ObjectInstance? after)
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
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

    // A flyby camera that follows another one takes the next number and moves the cameras after it up by one (the FlybyCameraInstance constructor), so the step holds the numbers that they had.
    private void RecordNumbersAfter(FlybyCameraInstance previous)
    {
        foreach (FlybyCameraInstance camera in session.Level.GetAllObjects().OfType<FlybyCameraInstance>())
        {
            if (camera.Sequence == previous.Sequence && camera.Number > previous.Number)
                history.Push(new ObjectStateUndoInstance(history, camera, ObjectStateCaptures.Flyby(camera)));
        }
    }
}
