#nullable enable

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TR3X can do: everything of Tomb Raider III, and the differences here.</summary>
internal static class Tr3X
{
    public static EngineSpec Spec { get; } = Tr3.Spec with
    {
        Version = TRVersion.Game.TR3X,

        Rooms = Tr3.Spec.Rooms with
        {
            MaxFlipGroup = static settings => settings.TrxUseAlternateGroups ? 9 : 14,
            HasColdAndDamage = true
        }
    };
}
