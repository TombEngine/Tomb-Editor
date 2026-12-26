#nullable enable

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>
/// The ids of the Queries that read the enemy pathfinding data of the level, built on demand as the compiler would build it. Each one reads the level and
/// changes nothing.
/// </summary>
public static class PathfindingCommandIds
{
    /// <summary>Sums up the pathfinding data and the zones of each kind of enemy across the level (<see cref="PathfindingSummaryArguments"/>, answering <see cref="PathfindingSummaryResult"/>).</summary>
    public const string Summary = "pathfinding.summary";

    /// <summary>Draws where each kind of enemy can walk in a room as grids of the text map (<see cref="PathfindingMapArguments"/>, answering <see cref="PathfindingMapResult"/>).</summary>
    public const string Map = "pathfinding.map";

    /// <summary>Reads the box of a sector, its zones and the boxes it leads to (<see cref="PathfindingSectorArguments"/>, answering <see cref="PathfindingSectorResult"/>).</summary>
    public const string Sector = "pathfinding.sector";

    /// <summary>Tells whether an enemy at one place can reach Lara or another place (<see cref="PathfindingReachArguments"/>, answering <see cref="PathfindingReachResult"/>).</summary>
    public const string Reach = "pathfinding.reach";
}
