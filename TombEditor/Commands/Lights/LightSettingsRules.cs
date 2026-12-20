#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Numerics;
using TombEditor.Commands.Objects;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;
using TombLib.Utils;

namespace TombEditor.Commands.Lights;

/// <summary>
/// Checks the settings that a lights command gives against the type of the light and the game version of the level, applies them to a light, and names what changed.
/// </summary>
internal static class LightSettingsRules
{
    /// <summary>Gets the words for a type of light.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The words, for example <c>spot light</c>.</returns>
    public static string NameOf(LightType type)
        => type switch
        {
            LightType.Point => "point light",
            LightType.Shadow => "shadow light",
            LightType.Spot => "spot light",
            LightType.Effect => "effect light",
            LightType.Sun => "sun light",
            _ => "fog bulb"
        };

    /// <summary>Refuses a type of light that does nothing in a game version.</summary>
    /// <param name="type">The type.</param>
    /// <param name="version">The game version of the level.</param>
    /// <exception cref="CommandRefusedException">The type does nothing in the game version.</exception>
    public static void EnsureAvailable(LightType type, TRVersion.Game version)
    {
        if (!LightEngineSupport.For(type, version).Available)
            throw new CommandRefusedException($"A {NameOf(type)} does nothing in {version}: the level compiler drops it before TR4.", PopupType.Info);
    }

    /// <summary>Checks settings against the type of the light and the game version, before anything changes.</summary>
    /// <param name="settings">The settings, or <see langword="null"/> for none.</param>
    /// <param name="type">The type that the light has after the change.</param>
    /// <param name="version">The game version of the level.</param>
    /// <exception cref="CommandInvalidArgumentsException">A value is out of its range, or the type does not use a setting.</exception>
    /// <exception cref="CommandRefusedException">The game version does not have a setting.</exception>
    public static void Check(LightSettings? settings, LightType type, TRVersion.Game version)
    {
        if (settings is null)
            return;

        CheckRanges(settings);

        if (settings.CastsDynamicShadows is not null && version != TRVersion.Game.TombEngine)
            throw new CommandRefusedException($"Dynamic shadows are not supported in {version}: only Tomb Engine casts them.", PopupType.Info);

        if (settings.Color is not null && type == LightType.FogBulb && version.Native() <= TRVersion.Game.TR4)
            throw new CommandRefusedException($"A fog bulb in {version} takes its density from its intensity and has no color: give the intensity instead.", PopupType.Info);

        var unused = new List<string>();

        AddIfUnused(unused, "innerRange", settings.InnerRange, LightTypeTraits.HasInnerRange(type));
        AddIfUnused(unused, "outerRange", settings.OuterRange, LightTypeTraits.HasOuterRange(type));
        AddIfUnused(unused, "innerAngle", settings.InnerAngle, LightTypeTraits.HasConeAngles(type));
        AddIfUnused(unused, "outerAngle", settings.OuterAngle, LightTypeTraits.HasConeAngles(type));
        AddIfUnused(unused, "directionY", settings.DirectionY, LightTypeTraits.HasDirection(type));
        AddIfUnused(unused, "directionX", settings.DirectionX, LightTypeTraits.HasDirection(type));
        AddIfUnused(unused, "obstructedByGeometry", settings.ObstructedByGeometry, LightTypeTraits.CanBeObstructed(type));
        AddIfUnused(unused, "static", settings.Static, LightTypeTraits.HasUsageSwitches(type));
        AddIfUnused(unused, "dynamic", settings.Dynamic, LightTypeTraits.HasUsageSwitches(type));
        AddIfUnused(unused, "importedGeometry", settings.ImportedGeometry, LightTypeTraits.HasUsageSwitches(type));
        AddIfUnused(unused, "castsDynamicShadows", settings.CastsDynamicShadows, LightTypeTraits.CanCastDynamicShadows(type, version));

        if (unused.Count > 0)
            throw new CommandInvalidArgumentsException($"A {NameOf(type)} does not use {string.Join(", ", unused)}: leave {(unused.Count == 1 ? "it" : "them")} out.");
    }

    /// <summary>Applies a type and settings to a light. They must have been checked with <see cref="Check"/>.</summary>
    /// <param name="light">The light.</param>
    /// <param name="type">The new type, or <see langword="null"/> to keep it.</param>
    /// <param name="settings">The settings, or <see langword="null"/> for none.</param>
    public static void Apply(LightInstance light, LightType? type, LightSettings? settings)
    {
        if (type is { } newType)
            light.Type = newType;

        if (settings is null)
            return;

        if (settings.Color is { } color)
            light.Color = new Vector3(color.R, color.G, color.B);

        light.Intensity = settings.Intensity ?? light.Intensity;
        light.InnerRange = settings.InnerRange ?? light.InnerRange;
        light.OuterRange = settings.OuterRange ?? light.OuterRange;
        light.InnerAngle = settings.InnerAngle ?? light.InnerAngle;
        light.OuterAngle = settings.OuterAngle ?? light.OuterAngle;
        light.RotationY = settings.DirectionY ?? light.RotationY;
        light.RotationX = settings.DirectionX ?? light.RotationX;
        light.Enabled = settings.Enabled ?? light.Enabled;
        light.Quality = settings.Quality ?? light.Quality;
        light.IsObstructedByRoomGeometry = settings.ObstructedByGeometry ?? light.IsObstructedByRoomGeometry;
        light.IsStaticallyUsed = settings.Static ?? light.IsStaticallyUsed;
        light.IsDynamicallyUsed = settings.Dynamic ?? light.IsDynamicallyUsed;
        light.IsUsedForImportedGeometry = settings.ImportedGeometry ?? light.IsUsedForImportedGeometry;
        light.CastDynamicShadows = settings.CastsDynamicShadows ?? light.CastDynamicShadows;
    }

    /// <summary>Names the settings in which two states of a light differ, as the arguments name them.</summary>
    /// <param name="before">The light before the change.</param>
    /// <param name="after">The light after the change.</param>
    /// <returns>The names, in the order of the arguments; empty when nothing differs.</returns>
    public static List<string> Differences(LightInstance before, LightInstance after)
    {
        var changed = new List<string>();

        AddIfChanged(changed, "type", before.Type, after.Type);
        AddIfChanged(changed, "color", before.Color, after.Color);
        AddIfChanged(changed, "intensity", before.Intensity, after.Intensity);
        AddIfChanged(changed, "innerRange", before.InnerRange, after.InnerRange);
        AddIfChanged(changed, "outerRange", before.OuterRange, after.OuterRange);
        AddIfChanged(changed, "innerAngle", before.InnerAngle, after.InnerAngle);
        AddIfChanged(changed, "outerAngle", before.OuterAngle, after.OuterAngle);
        AddIfChanged(changed, "directionY", before.RotationY, after.RotationY);
        AddIfChanged(changed, "directionX", before.RotationX, after.RotationX);
        AddIfChanged(changed, "enabled", before.Enabled, after.Enabled);
        AddIfChanged(changed, "quality", before.Quality, after.Quality);
        AddIfChanged(changed, "obstructedByGeometry", before.IsObstructedByRoomGeometry, after.IsObstructedByRoomGeometry);
        AddIfChanged(changed, "static", before.IsStaticallyUsed, after.IsStaticallyUsed);
        AddIfChanged(changed, "dynamic", before.IsDynamicallyUsed, after.IsDynamicallyUsed);
        AddIfChanged(changed, "importedGeometry", before.IsUsedForImportedGeometry, after.IsUsedForImportedGeometry);
        AddIfChanged(changed, "castsDynamicShadows", before.CastDynamicShadows, after.CastDynamicShadows);

        return changed;
    }

    /// <summary>Checks a color against the range of a light color or an ambient light.</summary>
    /// <param name="color">The color.</param>
    /// <param name="name">The name of the argument.</param>
    /// <returns>The color as a vector.</returns>
    /// <exception cref="CommandInvalidArgumentsException">A component is out of its range.</exception>
    public static Vector3 CheckColor(ColorValue color, string name)
    {
        CheckRange(color.R, 0.0f, LightValueRanges.MaxColor, name + ".r");
        CheckRange(color.G, 0.0f, LightValueRanges.MaxColor, name + ".g");
        CheckRange(color.B, 0.0f, LightValueRanges.MaxColor, name + ".b");

        return new Vector3(color.R, color.G, color.B);
    }

    /// <summary>Checks that a number is finite and inside a range, borders included.</summary>
    /// <param name="value">The number.</param>
    /// <param name="minimum">The lowest value.</param>
    /// <param name="maximum">The highest value.</param>
    /// <param name="name">The name of the argument.</param>
    /// <exception cref="CommandInvalidArgumentsException">The number is not finite or out of the range.</exception>
    public static void CheckRange(float value, float minimum, float maximum, string name)
    {
        if (!float.IsFinite(value) || value < minimum || value > maximum)
            throw new CommandInvalidArgumentsException($"{name} is {value}; it must be from {minimum} to {maximum}.");
    }

    /// <summary>Checks that a number is finite.</summary>
    /// <param name="value">The number.</param>
    /// <param name="name">The name of the argument.</param>
    /// <exception cref="CommandInvalidArgumentsException">The number is not finite.</exception>
    public static void CheckFinite(float value, string name)
    {
        if (!float.IsFinite(value))
            throw new CommandInvalidArgumentsException($"{name} must be a finite number.");
    }

    private static void CheckRanges(LightSettings settings)
    {
        if (settings.Color is { } color)
            CheckColor(color, "color");

        CheckOptional(settings.Intensity, LightValueRanges.MinIntensity, LightValueRanges.MaxIntensity, "intensity");
        CheckOptional(settings.InnerRange, 0.0f, LightValueRanges.MaxRange, "innerRange");
        CheckOptional(settings.OuterRange, 0.0f, LightValueRanges.MaxRange, "outerRange");
        CheckOptional(settings.InnerAngle, 0.0f, LightValueRanges.MaxConeAngle, "innerAngle");
        CheckOptional(settings.OuterAngle, 0.0f, LightValueRanges.MaxConeAngle, "outerAngle");
        CheckOptional(settings.DirectionX, LightValueRanges.MinTilt, LightValueRanges.MaxTilt, "directionX");

        if (settings.DirectionY is { } heading)
            CheckFinite(heading, "directionY");
    }

    private static void CheckOptional(float? value, float minimum, float maximum, string name)
    {
        if (value is { } given)
            CheckRange(given, minimum, maximum, name);
    }

    private static void AddIfUnused<T>(List<string> unused, string name, T? value, bool used)
        where T : struct
    {
        if (value is not null && !used)
            unused.Add(name);
    }

    private static void AddIfChanged<T>(List<string> changed, string name, T before, T after)
    {
        if (!EqualityComparer<T>.Default.Equals(before, after))
            changed.Add(name);
    }
}
