#nullable enable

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
using TombLib.WPF.Input;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The changes of objects that are placed: they turn, move, change rooms, go, take a color or become another item. The
/// interactive commands of the menu, the toolbar and the keys run them for the selected object.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="lighting">Updates the lighting of rooms.</param>
/// <param name="transforms">Moves and turns objects.</param>
public sealed class ObjectEdits(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ILevelLighting lighting,
    ObjectTransforms transforms)
{
    /// <summary>Tells whether an object turns around an axis.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <returns><see langword="true"/> when the object has that rotation.</returns>
    public bool CanRotate(ObjectInstance target, RotationAxis axis)
        => axis switch
        {
            RotationAxis.Y => target is IRotateableY,
            RotationAxis.X => target is IRotateableYX,
            RotationAxis.Roll => target is IRotateableYXRoll,
            _ => false
        };

    /// <summary>Rotates an object.</summary>
    /// <param name="target">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle to add, in degrees.</param>
    public void Rotate(ObjectInstance target, RotationAxis axis, float degrees)
    {
        if (!CanRotate(target, axis))
            throw new CommandRefusedException($"The object cannot be rotated around the {axis} axis.", PopupType.Warning);

        transforms.TurnBy(target, axis, degrees, KeyboardState.ModifierKeys.HasFlag(EditorKey.Alt));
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

    /// <summary>Sets the color of the static meshes of rooms, as one undo step.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="color">The color, or <see langword="null"/> for the ambient light of each room.</param>
    public void ColorStaticMeshes(IReadOnlyList<Room> rooms, Vector3? color)
        => ColorStaticMeshes(rooms.SelectMany(room => room.Objects.OfType<StaticInstance>().Select(mesh => (mesh, color ?? room.Properties.AmbientLight))));

    private void ColorStaticMeshes(IEnumerable<(StaticInstance Mesh, Vector3 Color)> colors)
    {
        var changes = colors.Where(change => change.Mesh.Color != change.Color).ToList();

        if (changes.Count == 0)
            return;

        history.PushObjectPropertiesChanged(changes.Select(change => change.Mesh));

        foreach (var (staticMesh, color) in changes)
        {
            staticMesh.Color = color;
            document.AnnounceObjectChange(staticMesh, ObjectChangeType.Change);
        }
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
}

/// <summary>What <see cref="ObjectEdits.Replace"/> changed.</summary>
/// <param name="Replaced">The objects that changed.</param>
/// <param name="Rooms">The number of rooms that held them.</param>
public sealed record ObjectReplacement(IReadOnlyList<ObjectInstance> Replaced, int Rooms);
