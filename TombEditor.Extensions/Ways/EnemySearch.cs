using System.Diagnostics.CodeAnalysis;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Whose way is looked for, and from where.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemySearch
{
    private EnemySearch()
    { }

    /// <summary>Gets the object, or <see langword="null"/> when the search is for a slot.</summary>
    public ObjectId? Enemy { get; private init; }

    /// <summary>Gets the slot, or <see langword="null"/> when the search is for an object.</summary>
    public WadSlot? Slot { get; private init; }

    /// <summary>Gets the sector to start at, or <see langword="null"/> for where the object is.</summary>
    public LevelPlace? Start { get; private init; }

    /// <summary>Gets whether the flip rooms are in place of their base rooms.</summary>
    public bool IsFlipped { get; init; }

    /// <summary>Gets how the enemy moves, to try other values, or <see langword="null"/> for what the program knows.</summary>
    public EnemyMovement? Movement { get; init; }

    /// <summary>Looks for the way of an object, from where it is.</summary>
    /// <param name="enemy">The object, a moveable.</param>
    /// <returns>The search.</returns>
    public static EnemySearch From(ObjectId enemy)
        => new() { Enemy = enemy };

    /// <summary>Looks for the way of an enemy that would be at a place, whether or not there is one.</summary>
    /// <param name="enemy">The slot of the enemy, a moveable.</param>
    /// <param name="start">The sector. Over an opening in the floor the enemy starts on the floor below.</param>
    /// <returns>The search.</returns>
    public static EnemySearch From(WadSlot enemy, LevelPlace start)
        => new() { Slot = enemy, Start = start };
}
