#nullable enable

using TombLib.LevelData.Engines;

namespace TombLib.LevelData.LevelOptions;

/// <summary>The options of the level settings whose use depends on the engine (<see cref="OptionRules"/>).</summary>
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

    /// <summary>The font, sky and TR5 extra sprite textures, which the commands name and refuse together. <see cref="TextureRules"/> answers for each of them.</summary>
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
