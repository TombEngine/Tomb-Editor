#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.RoomEnvironment;

/// <summary>
/// What the environment of a room can hold in a game version: the room types and the strength of rain and snow, the light effect and its strength, and the reverb presets. The rules are
/// those of the room options panel of the editor, which offers only what the game version has.
/// </summary>
public static class RoomEnvironmentSupport
{
    /// <summary>The highest strength of the light effect of a room; the room options panel offers 0 to 4.</summary>
    public const int MaxEffectStrength = 4;

    /// <summary>The highest strength of a rain or snow room as it is stored; the room options panel shows it plus one, from 1 to 4.</summary>
    public const int MaxWeatherStrength = 3;

    private static readonly RoomType[] s_baseTypes = [RoomType.Normal, RoomType.Water];
    private static readonly RoomType[] s_quicksandTypes = [RoomType.Normal, RoomType.Water, RoomType.Quicksand];
    private static readonly RoomType[] s_weatherTypes = [RoomType.Normal, RoomType.Water, RoomType.Quicksand, RoomType.Rain, RoomType.Snow];

    /// <summary>Lists the room types that a game version has.</summary>
    /// <param name="version">The game version.</param>
    /// <returns>
    /// Normal and water always; quicksand in TR3, the TRX engines, TRNG and Tomb Engine; rain and snow in TRNG only (Tomb Engine sets rain and snow by triggers or the script, not by the room).
    /// </returns>
    public static IReadOnlyList<RoomType> TypesOf(TRVersion.Game version)
    {
        if (version.IsNG())
            return s_weatherTypes;

        if (version is TRVersion.Game.TR3 or TRVersion.Game.TombEngine || version.IsTRX())
            return s_quicksandTypes;

        return s_baseTypes;
    }

    /// <summary>Gets the highest strength that a room type takes in a game version.</summary>
    /// <param name="type">The room type.</param>
    /// <param name="version">The game version.</param>
    /// <returns><see cref="MaxWeatherStrength"/> for rain and snow where the game version has them; 0 for every other type.</returns>
    public static int MaxTypeStrength(RoomType type, TRVersion.Game version)
        => type is RoomType.Rain or RoomType.Snow && version.IsNG() ? MaxWeatherStrength : 0;

    /// <summary>Tells whether the rooms of a game version have a light effect and its strength: every version but TR1 and TR1X.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the light effect counts.</returns>
    public static bool HasLightEffect(TRVersion.Game version)
        => version.Native() != TRVersion.Game.TR1;

    /// <summary>Tells whether the rooms of a game version have a reverb preset.</summary>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> from TR3 on, TRX included.</returns>
    public static bool HasReverb(TRVersion.Game version)
        => version.SupportsReverberation();

    /// <summary>
    /// Gets the number of reverb presets that a room of a level can have: the five classic presets (none, small, medium, large, pipe), or, in a TR4 level with the extra reverb presets of FLEP on,
    /// none and the presets of <see cref="StringEnums.ExtraReverberationTypes"/>.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The number of presets; a reverb is a number from 0 to one less.</returns>
    public static int ReverbCount(LevelSettings settings)
    {
        if (settings.GameVersion.Native() == TRVersion.Game.TR4 && settings.GameEnableExtraReverbPresets)
            return StringEnums.ExtraReverberationTypes.Count;

        return StringEnums.ReverberationTypes.Count;
    }
}
