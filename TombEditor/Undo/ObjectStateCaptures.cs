#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;

namespace TombEditor;

/// <summary>
/// The captures of <see cref="ObjectStateUndoInstance"/>: each reads every value that an edit of its kind of object can change, and returns them as a state that can be written back and compared.
/// </summary>
public static class ObjectStateCaptures
{
    private static readonly EqualityComparer<LuaPropertyContainer> s_sameProperties = EqualityComparer<LuaPropertyContainer>.Create(
        static (first, second) => first?.Count == second?.Count && first?.GetAll().All(entry => second?.GetValue(entry.Key) == entry.Value) != false,
        static container => container.Count);

    /// <summary>Gives the capture of every value that the window of an object edits.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The capture; or <see langword="null"/> for a kind of object whose window is not edited as one state.</returns>
    public static Func<ObjectState>? OfWindow(ObjectInstance instance) => instance switch
    {
        MoveableInstance moveable => Moveable(moveable),
        StaticInstance staticMesh => Static(staticMesh),
        ImportedGeometryInstance geometry => ImportedGeometry(geometry),
        CameraInstance camera => Camera(camera),
        SinkInstance sink => Sink(sink),
        SoundSourceInstance soundSource => SoundSource(soundSource),
        SpriteInstance sprite => Sprite(sprite),
        MemoInstance memo => Memo(memo),
        TriggerInstance trigger => Trigger(trigger),
        _ => null
    };

    /// <summary>Captures the type, the target type, the parameters, the switches and the sectors of a trigger, with its place among the triggers of each sector.</summary>
    /// <param name="trigger">The trigger, which is part of a room.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Trigger(TriggerInstance trigger)
    {
        return () =>
        {
            SectorTriggerPlaces? places = trigger.Room is { } home ? SectorTriggerPlaces.Of(home, trigger) : null;

            return ObjectState.Read(
                () => (trigger.TriggerType, trigger.TargetType, trigger.Target, trigger.Timer, trigger.Extra, trigger.Plugin, trigger.OneShot, trigger.CodeBits, trigger.Area),
                values =>
                {
                    if (trigger.Area != values.Area && trigger.Room is { } room)
                    {
                        MoveTrigger(room, trigger, values.Area);
                        places?.Restore();
                    }

                    (trigger.TriggerType, trigger.TargetType) = (values.TriggerType, values.TargetType);
                    (trigger.Target, trigger.Timer, trigger.Extra, trigger.Plugin) = (values.Target, values.Timer, values.Extra, values.Plugin);
                    (trigger.OneShot, trigger.CodeBits) = (values.OneShot, values.CodeBits);
                });
        };
    }

    /// <summary>Captures the mode, the move timer and the glide out of a camera.</summary>
    /// <param name="camera">The camera.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Camera(CameraInstance camera)
    {
        return () => ObjectState.Read(
            () => (camera.CameraMode, camera.MoveTimer, camera.GlideOut),
            values => (camera.CameraMode, camera.MoveTimer, camera.GlideOut) = values);
    }

    /// <summary>Captures every value of a flyby camera but its position: sequence, number, timer, flags, speed, field of view, rotation and depth of field.</summary>
    /// <param name="flyby">The flyby camera.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Flyby(FlybyCameraInstance flyby)
    {
        return () => ObjectState.Read(
            () => (Path: (flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags),
                View: (flyby.Speed, flyby.Fov, flyby.Roll, flyby.RotationX, flyby.RotationY),
                Focus: (flyby.DofDistance, flyby.DofRange, flyby.DofStrength, flyby.DofMode)),
            values =>
            {
                (flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags) = values.Path;
                (flyby.Speed, flyby.Fov, flyby.Roll, flyby.RotationX, flyby.RotationY) = values.View;
                (flyby.DofDistance, flyby.DofRange, flyby.DofStrength, flyby.DofMode) = values.Focus;
            });
    }

    /// <summary>Captures every value of a light but its position: color, type, ranges, angles, rotation and switches.</summary>
    /// <param name="light">The light.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Light(LightInstance light)
    {
        return () => ObjectState.Read(
            () => (Look: (light.Color, light.Type, light.Quality, light.Intensity),
                Shape: (light.InnerRange, light.OuterRange, light.InnerAngle, light.OuterAngle, light.RotationX, light.RotationY),
                Switches: (light.Enabled, light.IsObstructedByRoomGeometry, light.IsDynamicallyUsed, light.IsStaticallyUsed, light.IsUsedForImportedGeometry, light.CastDynamicShadows)),
            values =>
            {
                (light.Color, light.Type, light.Quality, light.Intensity) = values.Look;
                (light.InnerRange, light.OuterRange, light.InnerAngle, light.OuterAngle, light.RotationX, light.RotationY) = values.Shape;
                (light.Enabled, light.IsObstructedByRoomGeometry, light.IsDynamicallyUsed, light.IsStaticallyUsed, light.IsUsedForImportedGeometry, light.CastDynamicShadows) = values.Switches;
            });
    }

    /// <summary>Captures the size, the rotation, the event set and the switches of a volume.</summary>
    /// <param name="volume">The volume.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Volume(VolumeInstance volume)
    {
        return () => ObjectState.Read(
            () => (volume.EventSet, volume.Enabled, volume.DetectInAdjacentRooms,
                Box: volume is BoxVolumeInstance box ? (box.Size, box.RotationY, box.RotationX, box.Roll) : default((Vector3 Size, float Y, float X, float Roll)?),
                (volume as SphereVolumeInstance)?.Scale),
            values =>
            {
                volume.EventSet = values.EventSet;
                volume.Enabled = values.Enabled;
                volume.DetectInAdjacentRooms = values.DetectInAdjacentRooms;

                if (volume is BoxVolumeInstance restored && values.Box is { } savedBox)
                    (restored.Size, restored.RotationY, restored.RotationX, restored.Roll) = savedBox;

                if (volume is SphereVolumeInstance sphere && values.Scale is { } scale)
                    sphere.Scale = scale;
            });
    }

    /// <summary>Captures the model, the scale, the rotation, the color and the lighting switches of an imported geometry.</summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> ImportedGeometry(ImportedGeometryInstance geometry)
    {
        return () => ObjectState.Read(
            () => (geometry.Model,
                Transform: (geometry.Scale, geometry.RotationY, geometry.RotationX, geometry.Roll),
                Look: (geometry.Color, geometry.LightingModel, geometry.SharpEdges, geometry.Hidden, geometry.UseAlphaTestInsteadOfAlphaBlend)),
            values =>
            {
                geometry.Model = values.Model;
                (geometry.Scale, geometry.RotationY, geometry.RotationX, geometry.Roll) = values.Transform;
                (geometry.Color, geometry.LightingModel, geometry.SharpEdges, geometry.Hidden, geometry.UseAlphaTestInsteadOfAlphaBlend) = values.Look;
            });
    }

    /// <summary>Captures the slot, the OCB, the code bits, the flags and the tint of a moveable.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Moveable(MoveableInstance moveable)
    {
        return () => ObjectState.Read(
            () => (moveable.WadObjectId, moveable.Ocb, moveable.CodeBits, moveable.Invisible, moveable.ClearBody, moveable.Color),
            values => (moveable.WadObjectId, moveable.Ocb, moveable.CodeBits, moveable.Invisible, moveable.ClearBody, moveable.Color) = values);
    }

    /// <summary>Captures the slot, the OCB, the tint and, where it is a value of its own, the scale of a static mesh.</summary>
    /// <param name="staticMesh">The static mesh.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Static(StaticInstance staticMesh)
    {
        // The scale can come from the OCB flags, so it is read and written back only where it is a value of its own.
        return () => ObjectState.Read(
            () => (staticMesh.WadObjectId, staticMesh.Ocb, staticMesh.Color, Scale: staticMesh.Room?.Level?.Settings.Engine.Objects.HasStaticScale == true ? staticMesh.Scale : default(float?)),
            values =>
            {
                staticMesh.WadObjectId = values.WadObjectId;
                staticMesh.Ocb = values.Ocb;
                staticMesh.Color = values.Color;

                if (values.Scale is { } ownScale)
                    staticMesh.Scale = ownScale;
            });
    }

    /// <summary>Captures the strength of a sink.</summary>
    /// <param name="sink">The sink.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Sink(SinkInstance sink)
        => () => ObjectState.Read(() => sink.Strength, value => sink.Strength = value);

    /// <summary>Captures the sound and the play mode of a sound source.</summary>
    /// <param name="soundSource">The sound source.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> SoundSource(SoundSourceInstance soundSource)
    {
        return () => ObjectState.Read(
            () => (soundSource.SoundId, soundSource.PlayMode),
            values => (soundSource.SoundId, soundSource.PlayMode) = values);
    }

    /// <summary>Captures the sequence and the frame of a room sprite.</summary>
    /// <param name="sprite">The room sprite.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Sprite(SpriteInstance sprite)
        => () => ObjectState.Read(() => (sprite.Sequence, sprite.Frame, sprite.Color), values => (sprite.Sequence, sprite.Frame, sprite.Color) = values);

    /// <summary>Captures the text of a memo and whether it is always shown.</summary>
    /// <param name="memo">The memo.</param>
    /// <returns>The capture.</returns>
    public static Func<ObjectState> Memo(MemoInstance memo)
        => () => ObjectState.Read(() => (memo.Text, memo.AlwaysDisplay), values => (memo.Text, memo.AlwaysDisplay) = values);

    /// <summary>Captures the script id of an object.</summary>
    /// <param name="scripted">The object.</param>
    /// <returns>The capture; it leaves the id as it is when another object took the captured one since.</returns>
    public static Func<ObjectState> ScriptId(IHasScriptID scripted)
        => () => ObjectState.Read(() => scripted.ScriptId, id => scripted.TrySetScriptId(id));

    /// <summary>Captures the Lua properties that a moveable or a static mesh sets.</summary>
    /// <param name="item">The moveable or static mesh.</param>
    /// <returns>The capture; it writes the values back into the same container of the object.</returns>
    public static Func<ObjectState> LuaProperties(ItemInstance item)
    {
        return () =>
        {
            LuaPropertyContainer? values = ItemLuaProperties.ValuesOf(item);

            return ObjectState.Read(
                () => values?.Clone() ?? new LuaPropertyContainer(),
                saved =>
                {
                    values?.Clear();

                    foreach ((string name, string value) in saved.GetAll())
                        values?.SetValue(name, value);
                },
                s_sameProperties);
        };
    }

    /// <summary>Gives a trigger other sectors of its room: it leaves the sectors that it covered and joins the sectors of the new area.</summary>
    /// <param name="room">The room of the trigger.</param>
    /// <param name="trigger">The trigger.</param>
    /// <param name="area">The new sectors, in the coordinates of the room.</param>
    public static void MoveTrigger(Room room, TriggerInstance trigger, RectangleInt2 area)
    {
        Level level = room.Level;

        room.RemoveObjectAndSingularPortalAndKeepAlive(level, trigger);
        trigger.Area = area;
        room.AddObjectAndSingularPortal(level, trigger);
    }
}
