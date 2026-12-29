#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>
/// What the engine lets an enemy do on its way over the pathfinding boxes: the zone that it searches and the steps that it takes from one box to the next. These are the tests of the engine and
/// not those of the level compilers, which build the zones; an enemy has to pass both.
/// </summary>
public sealed record EnemyLimits
{
    /// <summary>
    /// Gets where the enemy lives. The search of the engines does not test it, but they hold an enemy that lives in <see cref="EnemyHabitat.Water"/> under the surface, so it does not enter a box on
    /// dry land.
    /// </summary>
    public required EnemyHabitat Habitat { get; init; }

    /// <summary>Gets the zone that the enemy searches. A box with another number in this zone is out of its reach, unless it <see cref="SearchesEveryBox"/>.</summary>
    public required EnemyZone Zone { get; init; }

    /// <summary>Gets a value indicating whether the engine skips the test of the zone, so that the enemy searches all boxes of the level.</summary>
    public bool SearchesEveryBox { get; init; }

    /// <summary>Gets the highest step up from one box to the next, in world units.</summary>
    public required int StepUp { get; init; }

    /// <summary>Gets the deepest step down from one box to the next, in world units, as a positive number.</summary>
    public required int Drop { get; init; }

    /// <summary>Gets a value indicating whether the enemy jumps over the gap between two boxes that are joined by a jump.</summary>
    public bool Jumps { get; init; }

    /// <summary>Gets a value indicating whether the enemy crosses between two boxes that are joined by a monkey swing, whatever the step between them is.</summary>
    public bool UsesMonkeySwings { get; init; }

    /// <summary>
    /// Gets a value indicating whether the enemy never enters a sector with the Box flag. Every other enemy enters such a sector as long as nothing blocks it, a door or a pushable block for
    /// example.
    /// </summary>
    public bool AvoidsBoxFlag { get; init; }

    /// <summary>Gets the limits while the enemy is in water, or <see langword="null"/> when they are the same there.</summary>
    public EnemyLimits? InWater { get; init; }
}
