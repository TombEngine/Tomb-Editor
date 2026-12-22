#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;

namespace TombEditor;

/// <summary>
/// The captures of <see cref="ObjectStateUndoInstance"/>: each reads every value that an edit of its kind of object can change, and returns the action that writes them back.
/// </summary>
public static class ObjectStateCaptures
{
    /// <summary>Captures the type, the target type, the parameters, the switches and the sectors of a trigger, with its place among the triggers of each sector.</summary>
    /// <param name="trigger">The trigger, which is part of a room.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Trigger(TriggerInstance trigger)
    {
        return () =>
        {
            TriggerType type = trigger.TriggerType;
            TriggerTargetType targetType = trigger.TargetType;
            ITriggerParameter? target = trigger.Target;
            ITriggerParameter? timer = trigger.Timer;
            ITriggerParameter? extra = trigger.Extra;
            ITriggerParameter? plugin = trigger.Plugin;
            bool oneShot = trigger.OneShot;
            byte codeBits = trigger.CodeBits;
            RectangleInt2 area = trigger.Area;
            SectorTriggerPlaces? places = trigger.Room is { } home ? SectorTriggerPlaces.Of(home, trigger) : null;

            return () =>
            {
                if (trigger.Area != area && trigger.Room is { } room)
                {
                    MoveTrigger(room, trigger, area);
                    places?.Restore();
                }

                trigger.TriggerType = type;
                trigger.TargetType = targetType;
                trigger.Target = target;
                trigger.Timer = timer;
                trigger.Extra = extra;
                trigger.Plugin = plugin;
                trigger.OneShot = oneShot;
                trigger.CodeBits = codeBits;
            };
        };
    }

    /// <summary>Captures the mode, the move timer and the glide out of a camera.</summary>
    /// <param name="camera">The camera.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Camera(CameraInstance camera)
    {
        return () =>
        {
            CameraInstanceMode mode = camera.CameraMode;
            byte moveTimer = camera.MoveTimer;
            bool glideOut = camera.GlideOut;

            return () =>
            {
                camera.CameraMode = mode;
                camera.MoveTimer = moveTimer;
                camera.GlideOut = glideOut;
            };
        };
    }

    /// <summary>Captures every value of a flyby camera but its position: sequence, number, timer, flags, speed, field of view, rotation and depth of field.</summary>
    /// <param name="flyby">The flyby camera.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Flyby(FlybyCameraInstance flyby)
    {
        return () =>
        {
            (ushort sequence, ushort number, short timer, ushort flags) = (flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags);
            (float speed, float fov, float roll, float rotationX, float rotationY) = (flyby.Speed, flyby.Fov, flyby.Roll, flyby.RotationX, flyby.RotationY);
            (float dofDistance, float dofRange, float dofStrength, DofMode dofMode) = (flyby.DofDistance, flyby.DofRange, flyby.DofStrength, flyby.DofMode);

            return () =>
            {
                (flyby.Sequence, flyby.Number, flyby.Timer, flyby.Flags) = (sequence, number, timer, flags);
                (flyby.Speed, flyby.Fov, flyby.Roll, flyby.RotationX, flyby.RotationY) = (speed, fov, roll, rotationX, rotationY);
                (flyby.DofDistance, flyby.DofRange, flyby.DofStrength, flyby.DofMode) = (dofDistance, dofRange, dofStrength, dofMode);
            };
        };
    }

    /// <summary>Captures the size, the rotation, the event set and the switches of a volume.</summary>
    /// <param name="volume">The volume.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Volume(VolumeInstance volume)
    {
        return () =>
        {
            EventSet? eventSet = volume.EventSet;
            bool enabled = volume.Enabled;
            bool detectInAdjacentRooms = volume.DetectInAdjacentRooms;
            Vector3? size = (volume as BoxVolumeInstance)?.Size;
            (float Y, float X, float Roll)? rotation = volume is BoxVolumeInstance box ? (box.RotationY, box.RotationX, box.Roll) : null;
            float? scale = (volume as SphereVolumeInstance)?.Scale;

            return () =>
            {
                volume.EventSet = eventSet;
                volume.Enabled = enabled;
                volume.DetectInAdjacentRooms = detectInAdjacentRooms;

                if (volume is BoxVolumeInstance restored && size is { } boxSize && rotation is { } boxRotation)
                {
                    restored.Size = boxSize;
                    (restored.RotationY, restored.RotationX, restored.Roll) = boxRotation;
                }

                if (volume is SphereVolumeInstance sphere && scale is { } sphereScale)
                    sphere.Scale = sphereScale;
            };
        };
    }

    /// <summary>Captures the model, the scale, the rotation, the color and the lighting switches of an imported geometry.</summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> ImportedGeometry(ImportedGeometryInstance geometry)
    {
        return () =>
        {
            TombLib.LevelData.ImportedGeometry? model = geometry.Model;
            (float scale, float rotationY, float rotationX, float roll) = (geometry.Scale, geometry.RotationY, geometry.RotationX, geometry.Roll);
            Vector3 color = geometry.Color;
            ImportedGeometryLightingModel lighting = geometry.LightingModel;
            (bool sharpEdges, bool hidden, bool alphaTest) = (geometry.SharpEdges, geometry.Hidden, geometry.UseAlphaTestInsteadOfAlphaBlend);

            return () =>
            {
                geometry.Model = model;
                (geometry.Scale, geometry.RotationY, geometry.RotationX, geometry.Roll) = (scale, rotationY, rotationX, roll);
                geometry.Color = color;
                geometry.LightingModel = lighting;
                (geometry.SharpEdges, geometry.Hidden, geometry.UseAlphaTestInsteadOfAlphaBlend) = (sharpEdges, hidden, alphaTest);
            };
        };
    }

    /// <summary>Captures the OCB, the code bits, the flags and the tint of a moveable.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Moveable(MoveableInstance moveable)
    {
        return () =>
        {
            (short ocb, byte codeBits, bool invisible, bool clearBody) = (moveable.Ocb, moveable.CodeBits, moveable.Invisible, moveable.ClearBody);
            Vector3 color = moveable.Color;

            return () =>
            {
                (moveable.Ocb, moveable.CodeBits, moveable.Invisible, moveable.ClearBody) = (ocb, codeBits, invisible, clearBody);
                moveable.Color = color;
            };
        };
    }

    /// <summary>Captures the OCB, the tint and, where it is a value of its own, the scale of a static mesh.</summary>
    /// <param name="staticMesh">The static mesh.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Static(StaticInstance staticMesh)
    {
        return () =>
        {
            short ocb = staticMesh.Ocb;
            Vector3 color = staticMesh.Color;

            // The scale can come from the OCB flags, so it is written back only where it is a value of its own.
            float? scale = staticMesh.Room?.Level?.Settings.Engine.Objects.HasStaticScale == true ? staticMesh.Scale : null;

            return () =>
            {
                staticMesh.Ocb = ocb;
                staticMesh.Color = color;

                if (scale is { } ownScale)
                    staticMesh.Scale = ownScale;
            };
        };
    }

    /// <summary>Captures the sound and the play mode of a sound source.</summary>
    /// <param name="soundSource">The sound source.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> SoundSource(SoundSourceInstance soundSource)
    {
        return () =>
        {
            (int soundId, SoundSourcePlayMode playMode) = (soundSource.SoundId, soundSource.PlayMode);

            return () => (soundSource.SoundId, soundSource.PlayMode) = (soundId, playMode);
        };
    }

    /// <summary>Captures the sequence and the frame of a room sprite.</summary>
    /// <param name="sprite">The room sprite.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Sprite(SpriteInstance sprite)
    {
        return () =>
        {
            (int sequence, int frame) = (sprite.Sequence, sprite.Frame);

            return () => (sprite.Sequence, sprite.Frame) = (sequence, frame);
        };
    }

    /// <summary>Captures the text of a memo and whether it is always shown.</summary>
    /// <param name="memo">The memo.</param>
    /// <returns>The capture.</returns>
    public static Func<Action> Memo(MemoInstance memo)
    {
        return () =>
        {
            (string text, bool alwaysDisplay) = (memo.Text, memo.AlwaysDisplay);

            return () => (memo.Text, memo.AlwaysDisplay) = (text, alwaysDisplay);
        };
    }

    /// <summary>Captures the script id of an object.</summary>
    /// <param name="scripted">The object.</param>
    /// <returns>The capture; it leaves the id as it is when another object took the captured one since.</returns>
    public static Func<Action> ScriptId(IHasScriptID scripted)
    {
        return () =>
        {
            uint? id = scripted.ScriptId;

            return () => scripted.TrySetScriptId(id);
        };
    }

    /// <summary>Captures the Lua properties that a moveable or a static mesh sets.</summary>
    /// <param name="item">The moveable or static mesh.</param>
    /// <returns>The capture; it writes the values back into the same container of the object.</returns>
    public static Func<Action> LuaProperties(ItemInstance item)
    {
        return () =>
        {
            LuaPropertyContainer? values = ItemLuaProperties.ValuesOf(item);
            KeyValuePair<string, string>[] saved = values is null ? [] : [.. values.GetAll()];

            return () =>
            {
                if (values is null)
                    return;

                values.Clear();

                foreach ((string name, string value) in saved)
                    values.SetValue(name, value);
            };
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
