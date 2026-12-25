#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Objects;
using TombEditor.Sessions;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Input;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The changes of objects that are placed: they turn, move, change rooms, go, take a color or become another item. The commands <c>objects.*</c> run them for an agent, and the
/// interactive commands of the menu, the toolbar and the keys for the selected object.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="lighting">Updates the lighting of rooms.</param>
/// <param name="transforms">Moves and turns objects.</param>
/// <param name="deletion">Deletes objects.</param>
public sealed class ObjectEdits(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ILevelLighting lighting,
    ObjectTransforms transforms,
    ObjectDeletion deletion)
{
    /// <summary>Gives the changes of the open level of an editor.</summary>
    /// <param name="editor">The editor.</param>
    /// <returns>The changes, which belong to the open level: ask again at each use.</returns>
    public static ObjectEdits For(Editor editor)
        => editor.Service<ObjectEdits>();

    /// <summary>Tells whether an object turns around an axis.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <returns><see langword="true"/> when the object has that rotation.</returns>
    public bool CanRotate(ObjectInstance target, ObjectRotationAxis axis)
        => axis switch
        {
            ObjectRotationAxis.Y => target is IRotateableY,
            ObjectRotationAxis.X => target is IRotateableYX,
            ObjectRotationAxis.Roll => target is IRotateableYXRoll,
            _ => false
        };

    /// <summary>Rotates an object.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add, in degrees.</param>
    public void Rotate(ObjectInstance target, ObjectRotationAxis axis, float degrees)
    {
        if (!CanRotate(target, axis))
            throw new CommandRefusedException($"The object cannot be rotated around the {axis} axis.", PopupType.Warning);

        transforms.TurnBy(target, ToLegacy(axis), degrees, KeyboardState.ModifierKeys.HasFlag(EditorKey.Alt));
    }

    /// <summary>Moves an object; it may leave its room, as the move commands always let it.</summary>
    /// <param name="target">The object.</param>
    /// <param name="delta">The distance in world units.</param>
    public void Move(PositionBasedObjectInstance target, Vector3 delta)
        => transforms.MoveBy(target, delta);

    /// <summary>Moves an object to another room.</summary>
    /// <param name="target">The object.</param>
    /// <param name="room">The room that receives it, or <see langword="null"/> for none (a refusal).</param>
    public void MoveToRoom(PositionBasedObjectInstance target, Room? room)
    {
        if (target.Room is not { ExistsInLevel: true } sourceRoom || room is not { ExistsInLevel: true })
            throw new CommandRefusedException("Can't move object from or to non-existent room", PopupType.Error);

        if (sourceRoom == room)
            throw new CommandRefusedException("Object is already in current room", PopupType.Info);

        FlipRoomObjects.Require(room, target);

        history.PushObjectTransformed(target);
        room.MoveObjectFrom(session.Level, sourceRoom, target);

        if (target is LightInstance)
            lighting.UpdateRooms([sourceRoom, room]);

        document.AnnounceObjectChange(target, ObjectChangeType.Change);
    }

    /// <summary>Deletes an object without asking, with the triggers that point at it.</summary>
    /// <param name="target">The object.</param>
    /// <returns>The room that held it and the number of triggers that went with it.</returns>
    public DeleteObjectResult Delete(ObjectInstance target)
    {
        Room room = target.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);
        int slot = Array.IndexOf(session.Level.Rooms, room);
        int removedTriggers = DeletionNotice.CountForObjects(session.Level, [target]);

        // The count of the triggers is the answer, not a toast.
        deletion.Delete([target], announceTriggers: false);

        return new DeleteObjectResult(slot, ObjectList.Fingerprint(ObjectList.Of(room)), removedTriggers);
    }

    /// <summary>Sets the color of the static meshes of rooms, as one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    /// <returns>The number of static meshes whose color changed.</returns>
    public int ColorStaticMeshes(IReadOnlyList<Room> rooms, Vector3? color)
        => ColorStaticMeshes(rooms.SelectMany(room => room.Objects.OfType<StaticInstance>().Select(mesh => (mesh, color ?? room.Properties.AmbientLight))));

    private int ColorStaticMeshes(IEnumerable<(StaticInstance Mesh, Vector3 Color)> colors)
    {
        var changes = colors.Where(change => change.Mesh.Color != change.Color).ToList();

        if (changes.Count == 0)
            return 0;

        history.PushObjectPropertiesChanged(changes.Select(change => change.Mesh));

        foreach (var (staticMesh, color) in changes)
        {
            staticMesh.Color = color;
            document.AnnounceObjectChange(staticMesh, ObjectChangeType.Change);
        }

        return changes.Count;
    }

    /// <summary>Replaces the objects of rooms that match a source with a destination, as Search and replace objects does: each keeps its position, rotation and triggers.</summary>
    /// <param name="rooms">The rooms to search; a <see langword="null"/> entry is skipped.</param>
    /// <param name="source">What to search for.</param>
    /// <param name="destination">What the matches become.</param>
    /// <param name="searchProperties">Whether a match must have the secondary property of the source too (the OCB of an item, the color of a light).</param>
    /// <param name="replaceProperties">Whether the secondary property of the destination is copied too.</param>
    /// <returns>The objects that changed and the number of rooms that held them.</returns>
    public ObjectReplacement Replace(IEnumerable<Room?> rooms, IReplaceable source, IReplaceable destination, bool searchProperties, bool replaceProperties)
    {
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
                undoList.Add(new ChangeObjectPropertyUndoInstance(history, (PositionBasedObjectInstance)match));

                if (!match.Replace(destination, replaceProperties))
                    continue;

                replaced.Add((ObjectInstance)match);
                document.AnnounceObjectChange((ObjectInstance)match, ObjectChangeType.Change);
                anyChanged = true;
            }

            if (!anyChanged)
                continue;

            roomCount++;

            if (source is LightInstance)
                lighting.UpdateRoom(room);
        }

        if (replaced.Count > 0)
            history.Push(undoList);

        return new ObjectReplacement(replaced, roomCount);
    }

    /// <summary>Replaces every moveable or static mesh of one id with another id, keeping the OCB and the other properties of each.</summary>
    /// <param name="isStatic">Whether static meshes are replaced, not moveables.</param>
    /// <param name="from">The id that is replaced.</param>
    /// <param name="to">The id that takes its place; an id that the wads lack makes missing objects, as <see cref="ObjectServices.Add"/> does.</param>
    /// <param name="rooms">The rooms to search, or <see langword="null"/> for every room.</param>
    /// <param name="ocb">Only the objects that have this OCB, or <see langword="null"/> for any.</param>
    /// <returns>The objects that changed and the number of rooms that held them.</returns>
    public ObjectReplacement ReplaceItems(bool isStatic, uint from, uint to, IReadOnlyList<Room>? rooms, int? ocb)
    {
        LevelSettings settings = session.Level.Settings;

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

        return Replace(rooms ?? (IEnumerable<Room?>)session.Level.Rooms, source, destination, ocb is not null, false);
    }

    private static RotationAxis ToLegacy(ObjectRotationAxis axis)
        => axis switch
        {
            ObjectRotationAxis.Y => RotationAxis.Y,
            ObjectRotationAxis.X => RotationAxis.X,
            _ => RotationAxis.Roll
        };
}

/// <summary>What <see cref="ObjectEdits.Replace"/> changed.</summary>
/// <param name="Replaced">The objects that changed.</param>
/// <param name="Rooms">The number of rooms that held them.</param>
public sealed record ObjectReplacement(IReadOnlyList<ObjectInstance> Replaced, int Rooms);
