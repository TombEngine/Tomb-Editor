#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Engines;

/// <summary>What the sectors of an engine can have, and how its collision holds them.</summary>
public sealed record SectorRules
{
    /// <summary>Gets a value indicating whether walls can be made climbable.</summary>
    public required bool HasClimbing { get; init; }

    /// <summary>Gets a value indicating whether a ceiling can be a monkey swing.</summary>
    public required bool HasMonkeySwing { get; init; }

    /// <summary>
    /// Gets a value indicating whether a sector has the flags <see cref="SectorFlags.Beetle"/> and <see cref="SectorFlags.TriggerTriggerer"/>, which steer the minecart in TR3 and mark the
    /// checkpoints of the mechanical beetle and the trigger triggerers from TR4 on.
    /// </summary>
    public required bool HasBeetleAndTriggerTriggerer { get; init; }

    /// <summary>Gets a value indicating whether Lara can crawl through a low passage.</summary>
    public required bool HasCrawling { get; init; }

    /// <summary>Gets a value indicating whether the floor data can hold a floor or a ceiling as two triangles. An engine without them gets one slope for the whole surface.</summary>
    public required bool HasTriangles { get; init; }

    /// <summary>
    /// Gets the unit, in world units, that the heights of floors and ceilings are whole multiples of in the collision: a click where the floor data holds heights in clicks (the level compiler
    /// rounds every height to one), and 1 where any height counts.
    /// </summary>
    public required int HeightGrain { get; init; }
}
