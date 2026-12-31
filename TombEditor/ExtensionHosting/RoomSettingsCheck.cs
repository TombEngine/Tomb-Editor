#nullable enable

using System;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the settings that a change gives a room. A value that the room has already is never refused.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class RoomSettingsCheck(LevelSession session, LevelEditRefusals refusals)
{
    /// <summary>Checks the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="room">The room.</param>
    /// <returns>The settings, or <see langword="null"/> when the room has all of them already.</returns>
    /// <exception cref="LevelEditRefusedException">The room cannot have one of them.</exception>
    public RoomSettings? Check(RoomSettings settings, Room room)
    {
        EngineSpec engine = session.Level.Settings.Engine;
        RoomRules rules = engine.Rooms;
        RoomSettings now = RoomSettingValues.Read(room.Properties, rules);

        if (settings.AmbientLight is { } light && light != now.AmbientLight)
            CheckLight(light, engine.Lights.HasColor);

        CheckType(settings, now, rules);

        if (settings.Effect is { } effect && effect != now.Effect && (!rules.HasLightEffect || !Enum.IsDefined(effect)))
            throw refusals.Create("NoRoomEffect");

        CheckNumber(settings.EffectStrength, now.EffectStrength, rules.HasLightEffect, "NoRoomEffect", 0, RoomRules.MaxEffectStrength, "RoomEffectRange");
        CheckNumber(settings.Reverb, now.Reverb, rules.HasReverb, "NoReverb", 0, rules.HasReverb ? rules.ReverbCount(session.Level.Settings) - 1 : 0, "ReverbRange");

        if (settings.PortalShade is { } shade && !Enum.IsDefined(shade))
            throw refusals.Create("NoPortalShade");

        if (settings.Flags is { } flags)
            CheckFlags(flags & ~(now.Flags ?? LevelRoomFlags.None), rules);

        RoomProperties next = room.Properties.Clone();

        RoomSettingValues.Write(settings, next);

        return RoomSettingValues.Read(next, rules) == now ? null : settings;
    }

    private void CheckLight(Vector3 light, bool hasColor)
    {
        const float highest = ObjectRules.MaxTint;

        if (!Enumerable.Range(0, 3).All(index => light[index] is >= 0 and <= highest))
            throw refusals.Create("ColorRange", highest);

        if (!hasColor && (light.X != light.Y || light.Y != light.Z || light.X > 1))
            throw refusals.Create("GrayLight");
    }

    private void CheckType(RoomSettings settings, RoomSettings now, RoomRules rules)
    {
        LevelRoomType type = settings.Type ?? now.Type ?? LevelRoomType.Normal;

        if (type != now.Type && (RoomSettingValues.FindType(type) is not { } known || !rules.Types.Contains(known)))
            throw refusals.Create("NoRoomType", type);

        if (settings.WeatherStrength is not { } strength || (type == now.Type && strength == now.WeatherStrength))
            return;

        if (type is not (LevelRoomType.Rain or LevelRoomType.Snow))
            throw refusals.Create("NoWeather");

        if (strength is < 1 or > RoomRules.MaxWeatherStrength + 1)
            throw refusals.Create("WeatherRange", RoomRules.MaxWeatherStrength + 1);
    }

    private void CheckNumber(int? number, int? present, bool isKnown, string unknown, int lowest, int highest, string range)
    {
        if (number is not { } given || given == present)
            return;

        if (!isKnown)
            throw refusals.Create(unknown);

        if (given < lowest || given > highest)
            throw refusals.Create(range, lowest, highest);
    }

    private void CheckFlags(LevelRoomFlags added, RoomRules rules)
    {
        (LevelRoomFlags Flags, bool IsKnown)[] known =
        [
            (LevelRoomFlags.NoPathfinding, true),
            (LevelRoomFlags.Sky | LevelRoomFlags.Wind, rules.HasSkyAndOutside),
            (LevelRoomFlags.Cold, rules.HasCold),
            (LevelRoomFlags.Damage, rules.HasDamage),
            (LevelRoomFlags.NoLensFlare, rules.HasLensFlareSwitch),
            (LevelRoomFlags.NoCaustics, rules.HasCausticsSwitch)
        ];

        LevelRoomFlags unknown = known.Where(static entry => entry.IsKnown).Aggregate(added, static (left, entry) => left & ~entry.Flags);

        if (unknown != LevelRoomFlags.None)
            throw refusals.Create("NoRoomFlag", unknown);
    }
}
