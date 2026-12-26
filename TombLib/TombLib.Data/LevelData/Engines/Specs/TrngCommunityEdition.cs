#nullable enable

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TRNG Community Edition can do: the same as TRNG, and the difference here.</summary>
internal static class TrngCommunityEdition
{
    public static EngineSpec Spec { get; } = Trng.Spec with
    {
        Version = TRVersion.Game.TRNGCE,
        Name = "TRNG Community Edition",

        // The engine reads the settings of the script, but does nothing with the one that TRNG has for more texture infos.
        Textures = Trng.Spec.Textures with { MoreTextureInfosNote = null }
    };
}
