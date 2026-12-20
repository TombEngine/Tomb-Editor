#nullable enable

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>
/// The Queries that read the enemy pathfinding data of the level (boxes, overlaps and the zones of each kind of enemy) without a compile: the generator of the
/// compiler runs on demand, and its data is kept until the level changes. Each one changes nothing and answers a fingerprint of its values.
/// </summary>
/// <remarks>
/// A slot that names no room, a sector or an area outside its room, a kind of enemy that the engine of the level has no zone for, flip maps off for a flip room,
/// or a reach to Lara in a level without her throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.
/// </remarks>
public interface IPathfindingServices
{
    /// <summary>Sums up the pathfinding data and the zones of each kind of enemy across the level.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The summary.</returns>
    PathfindingSummaryResult Summary(PathfindingSummaryArguments arguments);

    /// <summary>Draws where each kind of enemy can walk in a room, as grids of the text map.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The grids.</returns>
    PathfindingMapResult Map(PathfindingMapArguments arguments);

    /// <summary>Reads the box of a sector, its zones and the boxes it leads to.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The box.</returns>
    PathfindingSectorResult Sector(PathfindingSectorArguments arguments);

    /// <summary>Tells whether an enemy at one place can reach Lara or another place.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The answer, with a path of boxes when it can.</returns>
    PathfindingReachResult Reach(PathfindingReachArguments arguments);
}
