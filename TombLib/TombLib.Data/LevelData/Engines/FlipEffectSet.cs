#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Which flip effects a trigger can name.</summary>
public enum FlipEffectSet
{
    /// <summary>Any number, with any number as its timer. The editor has no list of the effects.</summary>
    AnyNumber,

    /// <summary>The effects of the last classic engine, which the catalog of the extended trigger set marks as old ones, with their timers.</summary>
    Tr4,

    /// <summary>All effects of the extended trigger set, with their timers, or those of a plugin.</summary>
    Extended
}
