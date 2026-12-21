using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// The parts of the settings of a level that differ between two settings objects, as the views that show those parts must follow an apply of the new ones.
/// </summary>
/// <param name="ImportedGeometries">The list of imported geometry differs.</param>
/// <param name="Textures">The list of textures differs.</param>
/// <param name="Wads">The list of wads differs.</param>
/// <param name="SoundCatalogs">The list of sound catalogs differs.</param>
/// <param name="AnimatedTextures">The animated texture sets differ.</param>
/// <param name="MergedStatics">The list of static meshes that are merged into rooms differs.</param>
/// <param name="LevelFile">The level file, made absolute, differs.</param>
/// <param name="GameVersion">The game version, or the extra blending modes or reverb presets of the game, differ.</param>
/// <param name="LightQuality">The default light quality, or whether it overrides the quality of each light, differs.</param>
public sealed record LevelSettingsChanges(
    bool ImportedGeometries,
    bool Textures,
    bool Wads,
    bool SoundCatalogs,
    bool AnimatedTextures,
    bool MergedStatics,
    bool LevelFile,
    bool GameVersion,
    bool LightQuality)
{
    /// <summary>
    /// Compares the settings that a level has with the settings that are about to be applied to it. Compare before the apply: the apply takes over the entries of the lists
    /// that both share, which makes the lists of the two objects equal.
    /// </summary>
    /// <param name="previous">The settings that the level has.</param>
    /// <param name="next">The settings that are applied.</param>
    /// <returns>The parts that differ.</returns>
    public static LevelSettingsChanges Between(LevelSettings previous, LevelSettings next) => new(
        ImportedGeometries: !next.ImportedGeometries.SequenceEqual(previous.ImportedGeometries),
        Textures: !next.Textures.SequenceEqual(previous.Textures),
        Wads: !next.Wads.SequenceEqual(previous.Wads),
        SoundCatalogs: !next.SoundCatalogs.SequenceEqual(previous.SoundCatalogs),
        AnimatedTextures: !next.AnimatedTextureSets.SequenceEqual(previous.AnimatedTextureSets),
        MergedStatics: !next.AutoStaticMeshMerges.SequenceEqual(previous.AutoStaticMeshMerges),
        LevelFile: next.MakeAbsolute(next.LevelFilePath) != previous.MakeAbsolute(previous.LevelFilePath),
        GameVersion: next.GameVersion != previous.GameVersion
            || next.GameEnableExtraBlendingModes != previous.GameEnableExtraBlendingModes
            || next.GameEnableExtraReverbPresets != previous.GameEnableExtraReverbPresets,
        LightQuality: next.DefaultLightQuality != previous.DefaultLightQuality
            || next.OverrideIndividualLightQualitySettings != previous.OverrideIndividualLightQualitySettings);
}
