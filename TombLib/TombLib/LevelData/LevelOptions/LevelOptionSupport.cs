#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.LevelOptions;

/// <summary>The options of the level settings whose use depends on the game version.</summary>
public enum LevelOption
{
    /// <summary>The quick start of the game (<see cref="LevelSettings.GameEnableQuickStartFeature"/>).</summary>
    QuickStart,

    /// <summary>The extra blending modes (<see cref="LevelSettings.GameEnableExtraBlendingModes"/>).</summary>
    ExtraBlendingModes,

    /// <summary>The extra reverb presets (<see cref="LevelSettings.GameEnableExtraReverbPresets"/>).</summary>
    ExtraReverbPresets,

    /// <summary>The aggressive packing of the textures (<see cref="LevelSettings.AgressiveTexturePacking"/>).</summary>
    AggressiveTexturePacking,

    /// <summary>The aggressive packing of the floor data (<see cref="LevelSettings.AgressiveFloordataPacking"/>).</summary>
    AggressiveFloordataPacking,

    /// <summary>The 32-bit lighting of the rooms (<see cref="LevelSettings.Room32BitLighting"/>).</summary>
    Room32BitLighting,

    /// <summary>The dithering of 16-bit textures (<see cref="LevelSettings.Dither16BitTextures"/>).</summary>
    Dither16BitTextures,

    /// <summary>The compression of the textures (<see cref="LevelSettings.CompressTextures"/>).</summary>
    CompressTextures,

    /// <summary>The remapping of the animated textures (<see cref="LevelSettings.RemapAnimatedTextures"/>).</summary>
    RemapAnimatedTextures,

    /// <summary>The rearrangement of rooms above each other (<see cref="LevelSettings.RearrangeVerticalRooms"/>).</summary>
    RearrangeVerticalRooms,

    /// <summary>The font, sky and TR5 extra sprite textures.</summary>
    FontAndSky,

    /// <summary>The outfit of Lara in TR5 (<see cref="LevelSettings.Tr5LaraType"/>).</summary>
    Tr5LaraType,

    /// <summary>The weather of TR5 (<see cref="LevelSettings.Tr5WeatherType"/>).</summary>
    Tr5WeatherType,

    /// <summary>The bit depth of the textures of TRX (<see cref="LevelSettings.TrxTextureBitDepth"/>).</summary>
    TrxTextureBitDepth,

    /// <summary>The conversion of flyby cameras to cinematic frames in TRX (<see cref="LevelSettings.TrxConvertFlybysToCinematicFrames"/>).</summary>
    TrxConvertFlybysToCinematicFrames,

    /// <summary>The flip groups of TRX (<see cref="LevelSettings.TrxUseAlternateGroups"/>).</summary>
    TrxUseAlternateGroups
}

/// <summary>
/// Tells which options of the level settings a game version uses. The rules are those of the level settings window of the editor, which turns an option off or hides it for the versions that do not
/// use it (<c>TombEditor/Features/Dialogs/LevelSettings/LevelSettingsWindow.xaml</c> with the properties <c>IsTR4Native</c>, <c>IsNotTombEngine</c>, <c>IsTRNG</c>, <c>CanDither16BitTextures</c>,
/// <c>IsTombEngine</c>, <c>SupportsFontAndSky</c>, <c>IsTR5</c> and <c>IsTRX</c> of <c>LevelSettingsWindowViewModel</c>).
/// </summary>
public static class LevelOptionSupport
{
    /// <summary>The sample rates that the level settings window offers for a custom sample rate.</summary>
    public static IReadOnlyList<int> SampleRates { get; } = [11025, 22050, 44100, 48000];

    /// <summary>The highest padding of the textures that the level settings window takes, in pixels.</summary>
    public const int MaxTexturePadding = 128;

    /// <summary>Tells whether a game version uses an option.</summary>
    /// <param name="option">The option.</param>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="true"/> when the option counts in the version.</returns>
    public static bool IsUsed(LevelOption option, TRVersion.Game version)
        => option switch
        {
            LevelOption.QuickStart or LevelOption.ExtraBlendingModes or LevelOption.ExtraReverbPresets => version.Native() == TRVersion.Game.TR4,
            LevelOption.AggressiveTexturePacking or LevelOption.AggressiveFloordataPacking or LevelOption.RemapAnimatedTextures or LevelOption.RearrangeVerticalRooms => version != TRVersion.Game.TombEngine,
            LevelOption.Room32BitLighting => version == TRVersion.Game.TRNG,
            LevelOption.Dither16BitTextures => version.Supports16BitDithering() || version.IsTRX(),
            LevelOption.CompressTextures => version == TRVersion.Game.TombEngine,
            LevelOption.FontAndSky => version.SupportsFontAndSkySettings(),
            LevelOption.Tr5LaraType or LevelOption.Tr5WeatherType => version == TRVersion.Game.TR5,
            _ => version.IsTRX()
        };

    /// <summary>Lists the options that a game version does not use.</summary>
    /// <param name="version">The game version.</param>
    /// <returns>The options, in the order of the enumeration.</returns>
    public static IReadOnlyList<LevelOption> UnusedIn(TRVersion.Game version)
        => [.. Enum.GetValues<LevelOption>().Where(option => !IsUsed(option, version))];
}
