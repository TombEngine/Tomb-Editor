#nullable enable

namespace TombLib.LevelData.Engines.Specs;

/// <summary>What Tomb Engine can do.</summary>
internal static class TombEngine
{
    public static EngineSpec Spec { get; } = new()
    {
        Version = TRVersion.Game.TombEngine,

        Rooms = new()
        {
            Types = [RoomType.Normal, RoomType.Water, RoomType.Quicksand],
            HasLightEffect = true,
            HasReverb = true,
            ReverbCount = static _ => StringEnums.ReverberationTypes.Count,
            MaxFlipGroup = static _ => 254,
            MaxFlipGroupInRoomPanel = 254,
            HasSkyAndOutsideInRoomPanel = true,
            HasLensFlareSwitch = true,
            HasColdAndDamage = true,
            HasCausticsSwitch = true
        },

        Sectors = new()
        {
            HasClimbing = true,
            HasMonkeySwing = true,
            HasBeetleAndTriggerTriggerer = true,
            HasCrawling = true,
            HasTriangles = true,
            HeightGrain = 1
        }
    };
}
