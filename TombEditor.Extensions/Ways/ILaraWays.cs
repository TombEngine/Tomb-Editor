using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Where Lara gets to in the open level by what she can walk, climb, jump and swim, with the movement limits of the level (<see cref="LevelSetup.Movement"/>). Only Tomb Editor implements it, and a later version can add
/// members.
/// </summary>
/// <remarks>
/// <para>
/// Jumps, moves and ways take the level as it is when it begins: bridges, shut trapdoors and floors that break are floors, and doors, blocks and enemies are not in the way. The flip maps are off, but a place in a flip room turns that of the
/// room on. A place over an opening in the floor means where she falls to.
/// </para>
/// <para>The limits are rules of thumb. What scripts change in the game is not known.</para>
/// </remarks>
/// <example>
/// Tells about each jump of a new parkour that she does not make:
/// <code>
/// foreach ((LevelPlace from, LevelPlace to) in jumps)
/// {
///     if (await lara.ReadJumpAsync(from, to, run.CancellationToken) is { End: LaraJumpEnd.Misses } jump)
///         messages.Show($"The jump to ({to.X}, {to.Z}) fails: {jump.Obstacle}.", MessageKind.Warning);
/// }
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Ways)]
public interface ILaraWays
{
    /// <summary>Reads how far she jumps with a run-up.</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The longest gaps for each height of the far side in steps of 256 units, the lowest first, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<IReadOnlyList<LaraJumpLimit>?> ReadJumpLimitsAsync(CancellationToken cancellationToken = default);

    /// <summary>Judges the jump with a run-up from one sector to another. They can be in different rooms.</summary>
    /// <param name="from">The sector that she jumps from.</param>
    /// <param name="to">The sector that she jumps to.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>How the jump ends, or <see langword="null"/> when no level is open, a room is gone, a place is in a wall, or both are over the same sector.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<LaraJump?> ReadJumpAsync(LevelPlace from, LevelPlace to, CancellationToken cancellationToken = default);

    /// <summary>Reads what she can do from a sector in one move, without harm.</summary>
    /// <param name="from">The sector.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The moves, the jumps last, or <see langword="null"/> when no level is open, the room is gone or the place is in a wall.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<IReadOnlyList<LaraMove>?> ReadMovesAsync(LevelPlace from, CancellationToken cancellationToken = default);

    /// <summary>Finds the easiest way between two sectors, without doors, keys and triggers. It takes up to a few seconds in a large level; the user goes on meanwhile.</summary>
    /// <param name="from">The sector that she starts at.</param>
    /// <param name="to">The sector that she should get to.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>
    /// The way, or that there is none (<see cref="LaraWay.IsFound"/>). The search is refused with <see cref="RefusalKind.Changed"/> when the level was changed or closed meanwhile, with <see cref="RefusalKind.NotPossible"/> when
    /// a room is gone or a place is in a wall, and with <see cref="RefusalKind.NothingOpen"/> when no level is open.
    /// </returns>
    /// <exception cref="OperationCanceledException">The search was canceled, or the editor has ended.</exception>
    Task<LaraWayOutcome> FindWayAsync(LevelPlace from, LevelPlace to, CancellationToken cancellationToken = default);

    /// <summary>
    /// Plays the level through from the start of Lara, with its doors, keys, triggers and flip maps, as the check "Playability" of "Check level" does. It takes up to some seconds in a large level; the user goes on
    /// meanwhile.
    /// </summary>
    /// <param name="options">What to take for granted, or <see langword="null"/> for the level as it is, of which the check tells too.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>
    /// What was found. It is refused with <see cref="RefusalKind.Changed"/> when the level was changed or closed meanwhile, with <see cref="RefusalKind.NotPossible"/> when the level has no Lara, she starts in a wall, or a door or a
    /// place of the options is not there, and with <see cref="RefusalKind.NothingOpen"/> when no level is open.
    /// </returns>
    /// <exception cref="ArgumentException">A list of the options is missing.</exception>
    /// <exception cref="OperationCanceledException">It was canceled, or the editor has ended.</exception>
    /// <example>
    /// Lists the keys and where they lie, in the order in which the player gets them:
    /// <code>
    /// if ((await lara.WalkThroughAsync()).Walkthrough is { } found)
    /// {
    ///     foreach (WalkthroughItem key in found.Items.Where(item => item.Kind == WalkthroughItemKind.Key).OrderBy(key => key.Step ?? int.MaxValue))
    ///         help.AppendLine($"{key.Name}: {roomNames[key.Place.Room]} ({key.Place.X}, {key.Place.Z})");
    /// }
    /// </code>
    /// </example>
    Task<WalkthroughOutcome> WalkThroughAsync(WalkthroughOptions? options = null, CancellationToken cancellationToken = default);
}
