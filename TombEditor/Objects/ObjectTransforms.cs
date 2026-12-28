#nullable enable

using System;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>
/// Turns, scales and moves objects of the level. What a drag calls while the mouse moves makes no undo step, because the drag is one; everything else is a step of its own.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="lighting">Lights the rooms of changed lights again.</param>
/// <param name="placing">Puts an object into another room.</param>
public sealed class ObjectTransforms(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    ILevelLighting lighting,
    ObjectPlacing placing)
{
    /// <summary>Sets the angles of an object to zero. An object that does not turn is left alone.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis, or <see cref="RotationAxis.None"/> for all of them.</param>
    public void ResetRotation(PositionBasedObjectInstance instance, RotationAxis axis = RotationAxis.None)
    {
        if (instance is not (IRotateableY or IRotateableYX or IRotateableYXRoll))
            return;

        history.PushObjectTransformed(instance);

        foreach (RotationAxis each in axis == RotationAxis.None ? [RotationAxis.X, RotationAxis.Y, RotationAxis.Roll] : new[] { axis })
            ObjectAngles.Set(instance, each, 0.0f);

        TellTransformed(instance);
    }

    /// <summary>Gives an object its default scale or size. An object that has neither is left alone.</summary>
    /// <param name="instance">The object.</param>
    public void ResetScale(PositionBasedObjectInstance instance)
    {
        if (instance is not (IScaleable or ISizeable))
            return;

        history.PushObjectTransformed(instance);

        if (instance is IScaleable scaleable)
            scaleable.Scale = scaleable.DefaultScale;
        else if (instance is ISizeable sizeable)
            sizeable.Size = sizeable.DefaultSize;

        document.AnnounceObjectChange(instance, ObjectChangeType.Change);
    }

    /// <summary>Turns an object by an angle, as an undo step.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">An axis that the object turns around.</param>
    /// <param name="degrees">The angle to add.</param>
    /// <param name="aroundGroup">Whether the objects of a group turn around the middle of the group.</param>
    public void TurnBy(ObjectInstance instance, RotationAxis axis, float degrees, bool aroundGroup)
    {
        if (instance is PositionBasedObjectInstance positioned)
            history.PushObjectTransformed(positioned);

        TurnTo(instance, axis, degrees + (ObjectAngles.Get(instance, axis) ?? 0.0f), 0.0f, aroundGroup);
    }

    /// <summary>Gives an object an angle while the user drags it. An object that does not turn around the axis is left alone.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle.</param>
    /// <param name="step">The step that the angle is rounded to, or 0 for none.</param>
    /// <param name="aroundGroup">Whether the objects of a group turn around the middle of the group.</param>
    public void TurnTo(ObjectInstance instance, RotationAxis axis, float degrees, float step, bool aroundGroup)
    {
        if (ObjectAngles.Get(instance, axis) is null)
            return;

        if (step != 0.0f)
            degrees = MathF.Round(degrees / step) * step;

        ObjectAngles.Set(instance, axis, degrees, aroundGroup);
        TellTransformed(instance);
    }

    /// <summary>Gives an object a scale while the user drags it, and tells that the selected object changed.</summary>
    /// <param name="instance">The object, which is the selected one or one of the selected group.</param>
    /// <param name="scale">The scale.</param>
    /// <param name="powersOf">The base of the powers that the scale is rounded to, or 0 to keep it as it is.</param>
    public void ScaleTo(IScaleable instance, float scale, double powersOf)
    {
        instance.Scale = ObjectSizes.LimitScale(scale, powersOf);
        TellSelectedChanged();
    }

    /// <summary>
    /// Resizes a box volume while the user drags a side or a corner of it. The opposite sides stay where they are, so the middle of the box moves, also out of the room; or they go as far the other way
    /// and the middle stays.
    /// </summary>
    /// <param name="box">The box volume.</param>
    /// <param name="start">The size and the position at the start of the drag.</param>
    /// <param name="outward">For each axis of the box 1 when the side along the axis is dragged, -1 when the other one is, and 0 when the length stays.</param>
    /// <param name="distance">How far the dragged sides went outward, for each axis.</param>
    /// <param name="step">The step that the changed lengths are rounded to.</param>
    /// <param name="bothSides">Whether the opposite sides go as far the other way.</param>
    public void Resize(BoxVolumeInstance box, (Vector3 Size, Vector3 Position) start, Vector3 outward, Vector3 distance, float step, bool bothSides)
    {
        Vector3 size = start.Size;

        for (int axis = 0; axis < 3; axis++)
        {
            if (outward[axis] != 0.0f)
                size[axis] = ObjectSizes.ChangeEdge(size[axis], bothSides ? distance[axis] * 2.0f : distance[axis], step);
        }

        box.Size = size;

        // The box has limits of its own, so the way of its middle comes from the size that it took.
        Vector3 shift = bothSides ? Vector3.Zero : (box.Size - start.Size) * outward * 0.5f;
        box.Position = start.Position + Vector3.TransformNormal(shift, box.RotationMatrix);
        TellTransformed(box);
    }

    /// <summary>Gives an object a position in its room while the user drags it.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="position">The position in the room.</param>
    /// <param name="precision">The distance of the grid that the object keeps to along each axis, or 0 for none.</param>
    /// <param name="canLeaveRoom">Whether the object can go into a wall and out of the room; otherwise such a position leaves it where it is, unless it is outside already.</param>
    public void MoveTo(PositionBasedObjectInstance instance, Vector3 position, Vector3 precision, bool canLeaveRoom)
    {
        position = ObjectMovement.Snap(position, instance.Position, precision);

        if (!canLeaveRoom && ObjectMovement.IsInside(instance.Room, instance.Position) && !ObjectMovement.IsInside(instance.Room, position))
            return;

        instance.Position = position;
        TellTransformed(instance);
    }

    /// <summary>Moves an object by a distance, as an undo step. It can go into a wall and out of the room.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="distance">The distance.</param>
    public void MoveBy(PositionBasedObjectInstance instance, Vector3 distance)
    {
        history.PushObjectTransformed(instance);
        MoveTo(instance, instance.Position + distance, Vector3.Zero, true);
    }

    /// <summary>Puts an object into the middle of a sector, also of another room, as an undo step.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void MoveToSector(PositionBasedObjectInstance instance, Room room, VectorInt2 sector)
    {
        Room sourceRoom = instance.Room;

        history.PushObjectTransformed(instance);
        sourceRoom.RemoveObject(session.Level, instance);
        document.AnnounceObjectChange(instance, ObjectChangeType.Remove, sourceRoom);
        placing.Place(room, sector, instance, relight: false);

        if (instance is LightInstance)
            lighting.UpdateRooms([sourceRoom, room]);
    }

    private void TellSelectedChanged()
    {
        if (selection.Object is { } selected)
            document.AnnounceObjectChange(selected, ObjectChangeType.Change);
    }

    private void TellTransformed(ObjectInstance instance)
    {
        lighting.UpdateRooms(LitRooms.Of(instance).OfType<Room>());
        document.AnnounceObjectChange(instance, ObjectChangeType.Change);
    }
}
