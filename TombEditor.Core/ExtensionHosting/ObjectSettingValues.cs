using System;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads and writes what only one kind of object has. The enumerations of the extensions have the numbers of those of the level.
/// </summary>
public static class ObjectSettingValues
{
    /// <summary>Reads the settings of an object without those that its type or the engine does not have.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The settings, or <see langword="null"/> for an object of a kind without some.</returns>
    public static ObjectSettings? Read(ObjectInstance instance, LevelSettings settings)
    {
        CameraRules cameras = settings.Engine.Cameras;
        ObjectRules objects = settings.Engine.Objects;

        return ReadAll(instance) switch
        {
            LightSettings light => Hide(light, ((LightInstance)instance).Type, settings.Engine.Lights),
            MoveableSettings moveable => objects.HasNoReflectionFlag ? moveable with { ClearsBody = null } : moveable with { HasNoReflection = null },
            CameraSettings camera when !cameras.HasGlideOut => camera with { GlidesOut = null },
            FlybyCameraSettings flyby when !cameras.HasDepthOfField => flyby with { Focus = null, FocusDistance = null, FocusRange = null, FocusStrength = null },
            ImportedGeometrySettings geometry when !objects.HasAlphaTestOfImportedGeometry => geometry with { HasAlphaTest = null },
            var all => all
        };
    }

    /// <summary>Reads all settings of an object, also those that have no effect.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The settings, or <see langword="null"/> for an object of a kind without some.</returns>
    public static ObjectSettings? ReadAll(ObjectInstance instance) => instance switch
    {
        LightInstance light => new LightSettings
        {
            Intensity = light.Intensity,
            InnerRange = light.InnerRange,
            OuterRange = light.OuterRange,
            InnerAngle = light.InnerAngle,
            OuterAngle = light.OuterAngle,
            Quality = (LevelLightQuality)light.Quality,
            IsEnabled = light.Enabled,
            IsObstructed = light.IsObstructedByRoomGeometry,
            LightsRooms = light.IsStaticallyUsed,
            LightsMoveables = light.IsDynamicallyUsed,
            LightsImportedGeometry = light.IsUsedForImportedGeometry,
            CastsShadows = light.CastDynamicShadows
        },
        MoveableInstance moveable => new MoveableSettings
        {
            CodeBits = moveable.CodeBits & ObjectRules.MaxCodeBits,
            IsInvisible = moveable.Invisible,
            ClearsBody = moveable.ClearBody,
            HasNoReflection = moveable.ClearBody
        },
        CameraInstance camera => new CameraSettings
        {
            Mode = (LevelCameraMode)camera.CameraMode,
            MoveTimer = camera.MoveTimer,
            GlidesOut = camera.GlideOut
        },
        FlybyCameraInstance flyby => new FlybyCameraSettings
        {
            Sequence = flyby.Sequence,
            Number = flyby.Number,
            Timer = flyby.Timer,
            Flags = flyby.Flags,
            Speed = flyby.Speed,
            FieldOfView = flyby.Fov,
            Focus = (LevelFocus)flyby.DofMode,
            FocusDistance = flyby.DofDistance,
            FocusRange = flyby.DofRange,
            FocusStrength = flyby.DofStrength
        },
        SinkInstance sink => new SinkSettings { Strength = sink.Strength + 1 },
        SoundSourceInstance source => new SoundSourceSettings { Play = (LevelSoundPlay)source.PlayMode },
        SpriteInstance sprite => new SpriteSettings { Frame = sprite.Frame },
        ImportedGeometryInstance geometry => new ImportedGeometrySettings
        {
            Light = (LevelGeometryLight)geometry.LightingModel,
            HasSharpEdges = geometry.SharpEdges,
            IsHidden = geometry.Hidden,
            HasAlphaTest = geometry.UseAlphaTestInsteadOfAlphaBlend
        },
        VolumeInstance volume => new VolumeSettings
        {
            EventSet = volume.EventSet?.Name ?? string.Empty,
            IsEnabled = volume.Enabled,
            DetectsInAdjacentRooms = volume.DetectInAdjacentRooms
        },
        MemoInstance memo => new MemoSettings { IsAlwaysShown = memo.AlwaysDisplay },
        GhostBlockInstance ghost => new GhostBlockSettings
        {
            Floor = GetOffsets(ghost.Floor),
            Ceiling = GetOffsets(ghost.Ceiling),
            HasWallHalf = ghost.HasWallHalf
        },
        _ => null
    };

    /// <summary>Gives an object settings that were checked. A ghost block gets its own ones as a whole (<see cref="GhostBlockInstance.SetShape"/>).</summary>
    /// <param name="values">The settings, whose <see langword="null"/> values stay.</param>
    /// <param name="instance">The object, of the kind that the settings are for.</param>
    /// <param name="settings">The settings of the level, which has the event sets.</param>
    /// <exception cref="ArgumentException">The settings are for another kind of object.</exception>
    public static void Write(ObjectSettings values, ObjectInstance instance, LevelSettings settings)
    {
        switch (values, instance)
        {
            case (LightSettings next, LightInstance light):
                light.Intensity = next.Intensity ?? light.Intensity;
                light.InnerRange = next.InnerRange ?? light.InnerRange;
                light.OuterRange = next.OuterRange ?? light.OuterRange;
                light.InnerAngle = next.InnerAngle ?? light.InnerAngle;
                light.OuterAngle = next.OuterAngle ?? light.OuterAngle;
                light.Quality = (LightQuality?)next.Quality ?? light.Quality;
                light.Enabled = next.IsEnabled ?? light.Enabled;
                light.IsObstructedByRoomGeometry = next.IsObstructed ?? light.IsObstructedByRoomGeometry;
                light.IsStaticallyUsed = next.LightsRooms ?? light.IsStaticallyUsed;
                light.IsDynamicallyUsed = next.LightsMoveables ?? light.IsDynamicallyUsed;
                light.IsUsedForImportedGeometry = next.LightsImportedGeometry ?? light.IsUsedForImportedGeometry;
                light.CastDynamicShadows = next.CastsShadows ?? light.CastDynamicShadows;
                break;

            case (MoveableSettings next, MoveableInstance moveable):
                // The other bits of the byte have no meaning and stay.
                if (next.CodeBits is { } bits && bits != (moveable.CodeBits & ObjectRules.MaxCodeBits))
                    moveable.CodeBits = (byte)bits;

                moveable.Invisible = next.IsInvisible ?? moveable.Invisible;
                moveable.ClearBody = next.ClearsBody ?? next.HasNoReflection ?? moveable.ClearBody;
                break;

            case (CameraSettings next, CameraInstance camera):
                camera.CameraMode = (CameraInstanceMode?)next.Mode ?? camera.CameraMode;
                camera.MoveTimer = (byte?)next.MoveTimer ?? camera.MoveTimer;
                camera.GlideOut = next.GlidesOut ?? camera.GlideOut;
                break;

            case (FlybyCameraSettings next, FlybyCameraInstance flyby):
                flyby.Sequence = (ushort?)next.Sequence ?? flyby.Sequence;
                flyby.Number = (ushort?)next.Number ?? flyby.Number;
                flyby.Timer = (short?)next.Timer ?? flyby.Timer;
                flyby.Flags = (ushort?)next.Flags ?? flyby.Flags;
                flyby.Speed = next.Speed ?? flyby.Speed;
                flyby.Fov = next.FieldOfView ?? flyby.Fov;
                flyby.DofMode = (DofMode?)next.Focus ?? flyby.DofMode;
                flyby.DofDistance = next.FocusDistance ?? flyby.DofDistance;
                flyby.DofRange = next.FocusRange ?? flyby.DofRange;
                flyby.DofStrength = next.FocusStrength ?? flyby.DofStrength;
                break;

            case (SinkSettings next, SinkInstance sink):
                sink.Strength = (short?)(next.Strength - 1) ?? sink.Strength;
                break;

            case (SoundSourceSettings next, SoundSourceInstance source):
                source.PlayMode = (SoundSourcePlayMode?)next.Play ?? source.PlayMode;
                break;

            case (SpriteSettings next, SpriteInstance sprite):
                sprite.Frame = next.Frame ?? sprite.Frame;
                break;

            case (ImportedGeometrySettings next, ImportedGeometryInstance geometry):
                geometry.LightingModel = (ImportedGeometryLightingModel?)next.Light ?? geometry.LightingModel;
                geometry.SharpEdges = next.HasSharpEdges ?? geometry.SharpEdges;
                geometry.Hidden = next.IsHidden ?? geometry.Hidden;
                geometry.UseAlphaTestInsteadOfAlphaBlend = next.HasAlphaTest ?? geometry.UseAlphaTestInsteadOfAlphaBlend;
                break;

            case (VolumeSettings next, VolumeInstance volume):
                volume.EventSet = next.EventSet is { } name && name != (volume.EventSet?.Name ?? string.Empty) ? settings.VolumeEventSets.FirstOrDefault(set => set.Name == name) : volume.EventSet;
                volume.Enabled = next.IsEnabled ?? volume.Enabled;
                volume.DetectInAdjacentRooms = next.DetectsInAdjacentRooms ?? volume.DetectInAdjacentRooms;
                break;

            case (MemoSettings next, MemoInstance memo):
                memo.AlwaysDisplay = next.IsAlwaysShown ?? memo.AlwaysDisplay;
                break;

            default:
                throw new ArgumentException("The settings are for another kind of object.", nameof(values));
        }
    }

    private static LightSettings Hide(LightSettings light, LightType type, LightRules rules) => light with
    {
        InnerRange = LightTypeTraits.HasInnerRange(type) ? light.InnerRange : null,
        OuterRange = LightTypeTraits.HasOuterRange(type) ? light.OuterRange : null,
        InnerAngle = LightTypeTraits.HasConeAngles(type) ? light.InnerAngle : null,
        OuterAngle = LightTypeTraits.HasConeAngles(type) ? light.OuterAngle : null,
        IsObstructed = LightTypeTraits.CanBeObstructed(type) ? light.IsObstructed : null,
        LightsRooms = LightTypeTraits.HasUsageSwitches(type) ? light.LightsRooms : null,
        LightsMoveables = LightTypeTraits.HasUsageSwitches(type) ? light.LightsMoveables : null,
        LightsImportedGeometry = LightTypeTraits.HasUsageSwitches(type) ? light.LightsImportedGeometry : null,
        CastsShadows = rules.DynamicShadowCasters.Contains(type) ? light.CastsShadows : null
    };

    private static LevelSurface GetOffsets(in SectorSurface offsets) => new()
    {
        Heights = SectorShapes.GetHeights(offsets),
        Diagonal = (SectorCorner)offsets.DiagonalSplit,
        Step = SectorShapes.GetStep(offsets)
    };
}
