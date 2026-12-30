using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// How a kind of enemy moves over the pathfinding boxes in the engine of the level.
/// </summary>
/// <param name="Zone">The kind of movement. The engine joins the boxes into zones for each kind, and an enemy does not leave its zone.</param>
/// <param name="StepUp">The highest step up from one box to the next, in units.</param>
/// <param name="Drop">The deepest step down from one box to the next, in units, as a positive number.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyMovement(EnemyZone Zone, int StepUp, int Drop)
{
    /// <summary>Gets where the enemy lives.</summary>
    public EnemyHabitat Habitat { get; init; }

    /// <summary>Gets whether it jumps over the gap between two boxes that a jump joins.</summary>
    public bool Jumps { get; init; }

    /// <summary>Gets whether it uses monkey swings.</summary>
    public bool UsesMonkeySwings { get; init; }

    /// <summary>Gets whether it never enters a sector with the Box flag.</summary>
    public bool AvoidsBoxFlag { get; init; }

    /// <summary>Gets whether the engine does not ask for the zone, so that all boxes count.</summary>
    public bool IgnoresZones { get; init; }

    /// <summary>Gets how it moves in water, or <see langword="null"/> when that is the same.</summary>
    public EnemyMovement? InWater { get; init; }

    /// <summary>Gets whether the movement changes with the OCB of the enemy or during the game, so that this is only the usual one.</summary>
    public bool Varies { get; init; }
}

/// <summary>
/// Where an enemy lives.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum EnemyHabitat
{
    /// <summary>It walks, and does not go into deep water.</summary>
    Land,

    /// <summary>It walks on land and swims in water.</summary>
    LandAndWater,

    /// <summary>It swims and stays in the water.</summary>
    Water,

    /// <summary>It flies.</summary>
    Air
}

/// <summary>
/// The kinds of movement for which an engine joins the boxes into zones. Each engine has only some of them.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum EnemyZone
{
    /// <summary>The first kind on the ground: enemies that step one click, and skeletons from TR4 on.</summary>
    Skeleton,

    /// <summary>The second kind on the ground: enemies that step two clicks, and small ones such as dogs from TR4 on.</summary>
    Basic,

    /// <summary>Crocodiles in TR4 and TR5, which walk and go into water.</summary>
    Crocodile,

    /// <summary>Enemies of TombEngine that swim and never leave the water.</summary>
    Water,

    /// <summary>Enemies of TombEngine that walk and swim.</summary>
    Amphibious,

    /// <summary>Enemies that climb.</summary>
    Human,

    /// <summary>Enemies that fly, and those that swim in the engines before TombEngine.</summary>
    Flyer
}
