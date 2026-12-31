using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// Something that is wrong with the pathfinding boxes of a level.
/// </summary>
/// <param name="Kind">What it is.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record EnemyBoxWarning(EnemyBoxWarningKind Kind)
{
    /// <summary>Gets the room, with its sector when that is known, or <see langword="null"/> when it concerns the level as a whole.</summary>
    public FindingPlace? Place { get; init; }
}

/// <summary>
/// What can be wrong with the pathfinding boxes. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum EnemyBoxWarningKind
{
    /// <summary>The portals of a room lead in a circle, so the sectors behind them are out of reach. Only a damaged level has such portals.</summary>
    PortalLoop,

    /// <summary>A room lies outside the map, where enemies do not find their way.</summary>
    RoomOutsideMap,

    /// <summary>The level has so few boxes that the game may crash.</summary>
    TooFewBoxes,

    /// <summary>The level has more boxes than its engine takes (<see cref="EnemyBoxes.IsBoxLimitReached"/>).</summary>
    TooManyBoxes,

    /// <summary>The level has more links between boxes than its engine takes (<see cref="EnemyBoxes.IsLinkLimitReached"/>).</summary>
    TooManyLinks
}
