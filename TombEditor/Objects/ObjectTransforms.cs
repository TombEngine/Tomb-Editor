#nullable enable

using System;
using System.Numerics;
using TombEditor.Lighting;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Objects;

/// <summary>
/// Turns, scales and moves objects of the level. What a drag calls while the mouse moves makes no undo step, because the drag is one; everything else is a step of its own.
/// </summary>
/// <param name="editor">The editor.</param>
public sealed class ObjectTransforms(Editor editor)
{
    /// <summary>Sets the angles of an object to zero. An object that does not turn is left alone.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis, or <see cref="RotationAxis.None"/> for all of them.</param>
    public void ResetRotation(PositionBasedObjectInstance instance, RotationAxis axis = RotationAxis.None)
    {
        if (instance is not (IRotateableY or IRotateableYX or IRotateableYXRoll))
            return;

        editor.UndoManager.PushObjectTransformed(instance);

        foreach (RotationAxis each in axis == RotationAxis.None ? [RotationAxis.X, RotationAxis.Y, RotationAxis.Roll] : new[] { axis })
            ObjectRotation.Set(instance, each, 0.0f);

        TellTransformed(instance);
    }

    /// <summary>Gives an object its default scale or size. An object that has neither is left alone.</summary>
    /// <param name="instance">The object.</param>
    public void ResetScale(PositionBasedObjectInstance instance)
    {
        if (instance is not (IScaleable or ISizeable))
            return;

        editor.UndoManager.PushObjectTransformed(instance);

        if (instance is IScaleable scaleable)
            scaleable.Scale = scaleable.DefaultScale;
        else if (instance is ISizeable sizeable)
            sizeable.Size = sizeable.DefaultSize;

        editor.ObjectChange(instance, ObjectChangeType.Change);
    }

    /// <summary>Turns an object by an angle, as an undo step.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">An axis that the object turns around.</param>
    /// <param name="degrees">The angle to add.</param>
    /// <param name="aroundGroup">Whether the objects of a group turn around the middle of the group.</param>
    public void TurnBy(ObjectInstance instance, RotationAxis axis, float degrees, bool aroundGroup)
    {
        if (instance is PositionBasedObjectInstance positioned)
            editor.UndoManager.PushObjectTransformed(positioned);

        TurnTo(instance, axis, degrees + (ObjectRotation.Get(instance, axis) ?? 0.0f), 0.0f, aroundGroup);
    }

    /// <summary>Gives an object an angle while the user drags it. An object that does not turn around the axis is left alone.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="axis">The axis.</param>
    /// <param name="degrees">The angle.</param>
    /// <param name="step">The step that the angle is rounded to, or 0 for none.</param>
    /// <param name="aroundGroup">Whether the objects of a group turn around the middle of the group.</param>
    public void TurnTo(ObjectInstance instance, RotationAxis axis, float degrees, float step, bool aroundGroup)
    {
        if (ObjectRotation.Get(instance, axis) is null)
            return;

        if (step != 0.0f)
            degrees = MathF.Round(degrees / step) * step;

        ObjectRotation.Set(instance, axis, degrees, aroundGroup);
        TellTransformed(instance);
    }

    /// <summary>Gives an object a scale while the user drags it, and tells that the selected object changed.</summary>
    /// <param name="instance">The object, which is the selected one or one of the selected group.</param>
    /// <param name="scale">The scale.</param>
    /// <param name="powersOf">The base of the powers that the scale is rounded to, or 0 to keep it as it is.</param>
    public void ScaleTo(IScaleable instance, float scale, double powersOf)
    {
        instance.Scale = ObjectSizes.LimitScale(scale, powersOf);
        editor.ObjectChange(editor.SelectedObject, ObjectChangeType.Change);
    }

    /// <summary>Gives an object a size while the user drags it, and tells that the selected object changed.</summary>
    /// <param name="instance">The object, which is the selected one.</param>
    /// <param name="size">The size.</param>
    /// <param name="step">The step that the edges are rounded to.</param>
    public void ResizeTo(ISizeable instance, Vector3 size, double step)
    {
        instance.Size = ObjectSizes.LimitSize(size, step);
        editor.ObjectChange(editor.SelectedObject, ObjectChangeType.Change);
    }

    /// <summary>Gives an object a position in its room while the user drags it.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="position">The position in the room.</param>
    /// <param name="precision">The distance of the grid that the object keeps to along each axis, or 0 for none.</param>
    /// <param name="canLeaveRoom">Whether the object can go into a wall and out of the room; otherwise such a position leaves it where it is.</param>
    public void MoveTo(PositionBasedObjectInstance instance, Vector3 position, Vector3 precision, bool canLeaveRoom)
    {
        position = ObjectMovement.Snap(position, instance.Position, precision);

        if (!canLeaveRoom && !ObjectMovement.IsInside(instance.Room, position))
            return;

        instance.Position = position;
        TellTransformed(instance);
    }

    /// <summary>Moves an object by a distance, as an undo step. It can go into a wall and out of the room.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="distance">The distance.</param>
    public void MoveBy(PositionBasedObjectInstance instance, Vector3 distance)
    {
        editor.UndoManager.PushObjectTransformed(instance);
        MoveTo(instance, instance.Position + distance, Vector3.Zero, true);
    }

    /// <summary>Puts an object into the middle of a sector, also of another room, as an undo step.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void MoveToSector(PositionBasedObjectInstance instance, Room room, VectorInt2 sector)
    {
        Room sourceRoom = instance.Room;

        editor.UndoManager.PushObjectTransformed(instance);
        sourceRoom.RemoveObject(editor.Level, instance);
        editor.ObjectChange(instance, ObjectChangeType.Remove, sourceRoom);
        EditorActions.PlaceObjectWithoutUpdate(room, sector, instance, updateLighting: false);

        if (instance is LightInstance)
            editor.UpdateRoomsLighting([sourceRoom, room]);
    }

    private void TellTransformed(ObjectInstance instance)
    {
        editor.UpdateRoomsLighting(LitRooms.Of(instance));
        editor.ObjectChange(instance, ObjectChangeType.Change);
    }
}
