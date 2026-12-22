#nullable enable

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What TR1X can do: everything of Tomb Raider, and the differences here.</summary>
internal static class Tr1X
{
    public static EngineSpec Spec { get; } = Tr1.Spec with
    {
        Version = TRVersion.Game.TR1X,

        Rooms = Tr1.Spec.Rooms with
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasReverb = true,
            MaxFlipGroup = static settings => settings.TrxUseAlternateGroups ? 9 : 14,
            HasSkyAndOutsideInRoomPanel = true,
            HasColdAndDamage = true
        },

        Sectors = Tr1.Spec.Sectors with
        {
            HasClimbing = true,
            HasMonkeySwing = true,
            HasBeetleAndTriggerTriggerer = true,
            HasTriangles = true
        }
    };
}
