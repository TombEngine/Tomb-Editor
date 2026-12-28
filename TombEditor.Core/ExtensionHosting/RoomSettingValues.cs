#nullable enable

using System;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads and writes the settings of a room that an extension sees.
/// </summary>
public static class RoomSettingValues
{
    private static readonly (LevelRoomFlags Flag, Func<RoomProperties, bool> Read, Action<RoomProperties, bool> Write)[] s_flags =
    [
        (LevelRoomFlags.Sky, static properties => properties.FlagHorizon, static (properties, isSet) => properties.FlagHorizon = isSet),
        (LevelRoomFlags.Wind, static properties => properties.FlagOutside, static (properties, isSet) => properties.FlagOutside = isSet),
        (LevelRoomFlags.Cold, static properties => properties.FlagCold, static (properties, isSet) => properties.FlagCold = isSet),
        (LevelRoomFlags.Damage, static properties => properties.FlagDamage, static (properties, isSet) => properties.FlagDamage = isSet),
        (LevelRoomFlags.NoPathfinding, static properties => properties.FlagExcludeFromPathFinding, static (properties, isSet) => properties.FlagExcludeFromPathFinding = isSet),
        (LevelRoomFlags.NoLensFlare, static properties => properties.FlagNoLensflare, static (properties, isSet) => properties.FlagNoLensflare = isSet),
        (LevelRoomFlags.NoCaustics, static properties => properties.FlagNoCaustics, static (properties, isSet) => properties.FlagNoCaustics = isSet)
    ];

    private static readonly (LevelRoomType Value, RoomType Type)[] s_types =
    [
        (LevelRoomType.Normal, RoomType.Normal),
        (LevelRoomType.Water, RoomType.Water),
        (LevelRoomType.Quicksand, RoomType.Quicksand),
        (LevelRoomType.Rain, RoomType.Rain),
        (LevelRoomType.Snow, RoomType.Snow)
    ];

    private static readonly (LevelRoomEffect Value, RoomLightEffect Effect)[] s_effects =
    [
        (LevelRoomEffect.None, RoomLightEffect.None),
        (LevelRoomEffect.Default, RoomLightEffect.Default),
        (LevelRoomEffect.Reflection, RoomLightEffect.Reflection),
        (LevelRoomEffect.Glow, RoomLightEffect.Glow),
        (LevelRoomEffect.Movement, RoomLightEffect.Movement),
        (LevelRoomEffect.GlowAndMovement, RoomLightEffect.GlowAndMovement),
        (LevelRoomEffect.Mist, RoomLightEffect.Mist)
    ];

    private static readonly (LevelPortalShade Value, RoomLightInterpolationMode Mode)[] s_shades =
    [
        (LevelPortalShade.Default, RoomLightInterpolationMode.Default),
        (LevelPortalShade.Smooth, RoomLightInterpolationMode.Interpolate),
        (LevelPortalShade.Sharp, RoomLightInterpolationMode.NoInterpolate)
    ];

    /// <summary>Reads the settings of a room.</summary>
    /// <param name="properties">The properties of the room.</param>
    /// <param name="rules">What the rooms of the engine can have.</param>
    /// <returns>The settings.</returns>
    public static RoomSettings Read(RoomProperties properties, RoomRules rules) => new()
    {
        AmbientLight = properties.AmbientLight,
        Type = Array.Find(s_types, pair => pair.Type == properties.Type).Value,
        WeatherStrength = HasWeather(properties.Type) ? properties.TypeStrength + 1 : null,
        Effect = rules.HasLightEffect ? Array.Find(s_effects, pair => pair.Effect == properties.LightEffect).Value : null,
        EffectStrength = rules.HasLightEffect ? properties.LightEffectStrength : null,
        PortalShade = Array.Find(s_shades, pair => pair.Mode == properties.LightInterpolationMode).Value,
        Flags = s_flags.Where(flag => flag.Read(properties)).Aggregate(LevelRoomFlags.None, static (flags, flag) => flags | flag.Flag),
        Reverb = rules.HasReverb ? properties.Reverberation : null,
        IsHidden = properties.Hidden
    };

    /// <summary>Gets the type that an extension names.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The type of the room, or <see langword="null"/> when there is none.</returns>
    public static RoomType? FindType(LevelRoomType type)
        => s_types.Where(pair => pair.Value == type).Select(static pair => (RoomType?)pair.Type).FirstOrDefault();

    /// <summary>Tells whether a type has a strength.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> for rain and snow.</returns>
    public static bool HasWeather(RoomType type)
        => type is RoomType.Rain or RoomType.Snow;

    /// <summary>Writes the settings that a change gives and that were checked.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="properties">The properties of the room.</param>
    public static void Write(RoomSettings settings, RoomProperties properties)
    {
        properties.AmbientLight = settings.AmbientLight ?? properties.AmbientLight;

        if (settings.Type is { } type && FindType(type) is { } next && next != properties.Type)
        {
            if (!HasWeather(next) || !HasWeather(properties.Type))
                properties.TypeStrength = 0;

            properties.Type = next;
        }

        if (settings.WeatherStrength is { } weather)
            properties.TypeStrength = (byte)(weather - 1);

        if (settings.Effect is { } effect)
            properties.LightEffect = Array.Find(s_effects, pair => pair.Value == effect).Effect;

        properties.LightEffectStrength = (byte)(settings.EffectStrength ?? properties.LightEffectStrength);

        if (settings.PortalShade is { } shade)
            properties.LightInterpolationMode = Array.Find(s_shades, pair => pair.Value == shade).Mode;

        if (settings.Flags is { } flags)
        {
            foreach ((LevelRoomFlags Flag, Func<RoomProperties, bool> Read, Action<RoomProperties, bool> Write) entry in s_flags)
                entry.Write(properties, flags.HasFlag(entry.Flag));
        }

        properties.Reverberation = (byte)(settings.Reverb ?? properties.Reverberation);
        properties.Hidden = settings.IsHidden ?? properties.Hidden;
    }
}
