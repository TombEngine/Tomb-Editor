using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The pathfinding boxes of the open level, and where enemies get to on them. The program makes the boxes as the level compiler does, without a build. What scripts change in the game is not in them.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The first question after an edit takes up to a few seconds in a large level, because the boxes are made anew; the user goes on meanwhile. An answer always belongs to the level as it is at the end, so a question waits as
/// long as the level keeps changing.
/// </remarks>
/// <example>
/// Colors the sectors that the selected enemy gets to:
/// <code>
/// if (await ways.FindReachAsync(EnemySearch.From(enemy), run.CancellationToken) is not { Reach: { } reach } outcome)
///     return;
///
/// marks.ShowSectors([.. reach.Free
///     .SelectMany(number => reach.Boxes.Items[number].Parts)
///     .Select(part => new SectorMark(part.Room, part.Sectors, new Vector3(0, 1, 0)))]);
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Ways)]
public interface IEnemyWays
{
    /// <summary>Reads the boxes.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The boxes, or <see langword="null"/> when no level is open or it was closed meanwhile.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<EnemyBoxes?> ReadBoxesAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads how an object moves as an enemy.</summary>
    /// <param name="enemy">The object.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>How it moves, or <see langword="null"/> when it is no enemy, does not use the boxes, the program does not know it, or it is gone.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<EnemyMovement?> ReadMovementAsync(ObjectId enemy, CancellationToken cancellationToken = default);

    /// <summary>Reads how the enemies of a slot move in the engine of the open level.</summary>
    /// <param name="enemy">The slot of a moveable.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>How they move, or <see langword="null"/> when they are no enemies, do not use the boxes, the program does not know them, or no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<EnemyMovement?> ReadMovementAsync(WadSlot enemy, CancellationToken cancellationToken = default);

    /// <summary>Finds the way of an enemy to a sector.</summary>
    /// <param name="search">The enemy, and where it starts.</param>
    /// <param name="goal">The sector. Over an opening in the floor it is the floor below.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>
    /// The way, or why there is none (<see cref="EnemyWay.End"/>). The search is refused with <see cref="RefusalKind.NotPossible"/> when the program does not know how the enemy moves, when an object or a room is gone, and when
    /// the level has more boxes than its engine takes; and with <see cref="RefusalKind.NothingOpen"/> when no level is open or it was closed meanwhile.
    /// </returns>
    /// <exception cref="OperationCanceledException">The search was canceled, or the editor has ended.</exception>
    Task<EnemyWayOutcome> FindWayAsync(EnemySearch search, LevelPlace goal, CancellationToken cancellationToken = default);

    /// <summary>Finds all boxes that an enemy gets to.</summary>
    /// <param name="search">The enemy, and where it starts.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The boxes. The search is refused as in <see cref="FindWayAsync"/>, and also when the enemy starts where no enemy can be.</returns>
    /// <exception cref="OperationCanceledException">The search was canceled, or the editor has ended.</exception>
    Task<EnemyReachOutcome> FindReachAsync(EnemySearch search, CancellationToken cancellationToken = default);
}
