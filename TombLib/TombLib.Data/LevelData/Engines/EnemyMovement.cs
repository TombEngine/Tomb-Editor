#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>How an enemy of an engine moves.</summary>
/// <param name="Limits">
/// The limits of its way over the pathfinding boxes, or <see langword="null"/> when it does not search the boxes: it stands still, follows objects that the builder places, goes straight at Lara or
/// belongs to a swarm.
/// </param>
public sealed record EnemyMovement(EnemyLimits? Limits)
{
    /// <summary>
    /// Gets a value indicating whether the movement changes in a way that the limits do not tell: with the OCB of the enemy, with what it does or with an object that belongs to it. The limits are then
    /// those of the enemy with OCB 0; when it changes by itself, between walking and flying for example, they are those that take it the furthest. An enemy whose way out of the water is not certain
    /// counts too.
    /// </summary>
    public bool Varies { get; init; }
}
