#nullable enable

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TRNG Community Edition can do: the same as TRNG.</summary>
internal static class TrngCommunityEdition
{
    public static EngineSpec Spec { get; } = Trng.Spec with
    {
        Version = TRVersion.Game.TRNGCE,
        Name = "TRNG Community Edition"
    };
}
