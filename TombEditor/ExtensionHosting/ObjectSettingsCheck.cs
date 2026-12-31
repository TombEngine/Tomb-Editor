#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.FlybyCameras;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting;
using TombLib.Wad;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks whether an object can have what only its kind has. A value that the object has already is fine, whatever it is.
/// </summary>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class ObjectSettingsCheck(LevelEditRefusals refusals)
{
    // The limits of the number boxes of the lighting panel and of the window of a flyby camera.
    private const float MaxIntensity = 128.0f;
    private const float MaxLightRange = 256.0f;
    private const float MaxLightAngle = 180.0f;
    private const float MaxFlybySpeed = 100.0f;
    private const float MaxFocusDistance = 1000000.0f;

    /// <summary>Checks the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="instance">The object, which need not be in a room.</param>
    /// <param name="change">The other values that the object gets.</param>
    /// <param name="level">The settings of the level.</param>
    /// <exception cref="LevelEditRefusedException">The object cannot have one of them.</exception>
    public void Check(ObjectSettings settings, PositionBasedObjectInstance instance, ObjectChange change, LevelSettings level)
    {
        switch (settings, ObjectSettingValues.ReadAll(instance))
        {
            case (LightSettings next, LightSettings now):
                Check(next, now, change.Type is { } type ? Enum.Parse<LightType>(type) : ((LightInstance)instance).Type, level.Engine.Lights);
                break;

            case (MoveableSettings next, MoveableSettings now):
                Check(next, now, level.Engine.Objects.HasNoReflectionFlag);
                break;

            case (CameraSettings next, CameraSettings now):
                Check(next, now, level.Engine.Cameras);
                break;

            case (FlybyCameraSettings next, FlybyCameraSettings now):
                Check(next, now, level.Engine.Cameras);
                break;

            case (SinkSettings next, SinkSettings now):
                CheckRange(next.Strength, now.Strength, 1, CameraRules.MaxSinkStrength + 1, nameof(next.Strength));
                break;

            case (SoundSourceSettings next, SoundSourceSettings):
                refusals.CheckKnown(next.Play);
                break;

            case (SpriteSettings, SpriteSettings):
                break;

            case (ImportedGeometrySettings next, ImportedGeometrySettings now):
                refusals.CheckKnown(next.Light);
                CheckHas(next.HasAlphaTest, now.HasAlphaTest, level.Engine.Objects.HasAlphaTestOfImportedGeometry, nameof(next.HasAlphaTest));
                break;

            case (VolumeSettings next, VolumeSettings now):
                if (next.EventSet is { Length: > 0 } name && level.VolumeEventSets.Count(set => set.Name == name) is var count && count != 1 && (count == 0 || name != now.EventSet))
                    throw refusals.Create("NoEventSet", name);

                break;

            case (MemoSettings, MemoSettings):
                break;

            default:
                throw refusals.Create("SettingsKind");
        }
    }

    private void Check(LightSettings next, LightSettings now, LightType type, LightRules rules)
    {
        CheckHas(next.InnerRange, now.InnerRange, LightTypeTraits.HasInnerRange(type), nameof(next.InnerRange));
        CheckHas(next.OuterRange, now.OuterRange, LightTypeTraits.HasOuterRange(type), nameof(next.OuterRange));
        CheckHas(next.InnerAngle, now.InnerAngle, LightTypeTraits.HasConeAngles(type), nameof(next.InnerAngle));
        CheckHas(next.OuterAngle, now.OuterAngle, LightTypeTraits.HasConeAngles(type), nameof(next.OuterAngle));
        CheckHas(next.IsObstructed, now.IsObstructed, LightTypeTraits.CanBeObstructed(type), nameof(next.IsObstructed));
        CheckHas(next.LightsRooms, now.LightsRooms, LightTypeTraits.HasUsageSwitches(type), nameof(next.LightsRooms));
        CheckHas(next.LightsMoveables, now.LightsMoveables, LightTypeTraits.HasUsageSwitches(type), nameof(next.LightsMoveables));
        CheckHas(next.LightsImportedGeometry, now.LightsImportedGeometry, LightTypeTraits.HasUsageSwitches(type), nameof(next.LightsImportedGeometry));
        CheckHas(next.CastsShadows, now.CastsShadows, rules.DynamicShadowCasters.Contains(type), nameof(next.CastsShadows));

        CheckRange(next.Intensity, now.Intensity, -MaxIntensity, MaxIntensity, nameof(next.Intensity));
        CheckRange(next.InnerRange, now.InnerRange, 0, MaxLightRange, nameof(next.InnerRange));
        CheckRange(next.OuterRange, now.OuterRange, 0, MaxLightRange, nameof(next.OuterRange));
        CheckRange(next.InnerAngle, now.InnerAngle, 0, MaxLightAngle, nameof(next.InnerAngle));
        CheckRange(next.OuterAngle, now.OuterAngle, 0, MaxLightAngle, nameof(next.OuterAngle));
        refusals.CheckKnown(next.Quality);
    }

    private void Check(MoveableSettings next, MoveableSettings now, bool hasNoReflection)
    {
        CheckRange(next.CodeBits, now.CodeBits, 0, ObjectRules.MaxCodeBits, nameof(next.CodeBits));
        CheckHas(next.ClearsBody, now.ClearsBody, !hasNoReflection, nameof(next.ClearsBody));
        CheckHas(next.HasNoReflection, now.HasNoReflection, hasNoReflection, nameof(next.HasNoReflection));
    }

    private void Check(CameraSettings next, CameraSettings now, CameraRules rules)
    {
        refusals.CheckKnown(next.Mode);

        if (next.Mode is { } mode)
            CheckHas(next.Mode, now.Mode, rules.Modes.Contains((CameraInstanceMode)mode), $"{nameof(next.Mode)}: {mode}");

        CheckRange(next.MoveTimer, now.MoveTimer, 0, CameraRules.MaxMoveTimer, nameof(next.MoveTimer));
        CheckHas(next.GlidesOut, now.GlidesOut, rules.HasGlideOut, nameof(next.GlidesOut));
    }

    private void Check(FlybyCameraSettings next, FlybyCameraSettings now, CameraRules rules)
    {
        CheckHas(next.Focus, now.Focus, rules.HasDepthOfField, nameof(next.Focus));
        CheckHas(next.FocusDistance, now.FocusDistance, rules.HasDepthOfField, nameof(next.FocusDistance));
        CheckHas(next.FocusRange, now.FocusRange, rules.HasDepthOfField, nameof(next.FocusRange));
        CheckHas(next.FocusStrength, now.FocusStrength, rules.HasDepthOfField, nameof(next.FocusStrength));

        CheckRange(next.Sequence, now.Sequence, 0, rules.MaxFlybySequence, nameof(next.Sequence));
        CheckRange(next.Number, now.Number, 0, CameraRules.MaxFlybyNumber, nameof(next.Number));
        CheckRange(next.Timer, now.Timer, short.MinValue, short.MaxValue, nameof(next.Timer));
        CheckRange(next.Flags, now.Flags, 0, ushort.MaxValue, nameof(next.Flags));
        CheckRange(next.Speed, now.Speed, 0, MaxFlybySpeed, nameof(next.Speed));
        CheckRange(next.FieldOfView, now.FieldOfView, 0, FlybyFieldOfView.MaxDegrees, nameof(next.FieldOfView));
        CheckRange(next.FocusDistance, now.FocusDistance, 0, MaxFocusDistance, nameof(next.FocusDistance));
        CheckRange(next.FocusRange, now.FocusRange, 0, MaxFocusDistance, nameof(next.FocusRange));
        CheckRange(next.FocusStrength, now.FocusStrength, 0, 1, nameof(next.FocusStrength));
        refusals.CheckKnown(next.Focus);
    }

    /// <summary>Checks that a sprite shows a picture that its sequence has. One that shows none already may stay so.</summary>
    /// <param name="change">The values that the sprite gets.</param>
    /// <param name="sprite">The sprite.</param>
    /// <param name="level">The settings of the level.</param>
    /// <exception cref="LevelEditRefusedException">The sequence has no such picture.</exception>
    public void CheckFrame(ObjectChange change, SpriteInstance sprite, LevelSettings level)
    {
        int frame = (change.Settings as SpriteSettings)?.Frame ?? sprite.Frame;
        uint sequence = change.Slot?.Number ?? (uint)sprite.Sequence;

        if (frame == sprite.Frame && sequence == sprite.Sequence)
            return;

        int count = level.WadGetAllSpriteSequences().GetValueOrDefault(new WadSpriteSequenceId(sequence))?.Sprites.Count ?? 0;

        if (frame < 0 || frame >= count)
            throw refusals.Create("NoFrame", frame, count);
    }

    private void CheckHas<T>(T? given, T? present, bool isKnown, string name) where T : struct
    {
        if (given is not null && !isKnown && !Equals(given, present))
            throw refusals.Create("NoSetting", name);
    }

    private void CheckRange(float? given, float? present, float min, float max, string name)
    {
        // A number that is none is in no range.
        if (given is { } number && number != present && !(number >= min && number <= max))
            throw refusals.Create("SettingRange", name, min, max);
    }
}
