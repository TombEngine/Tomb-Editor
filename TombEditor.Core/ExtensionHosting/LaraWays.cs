using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Workbench.Threading;
using LaraJump = TombEditor.Extensions.LaraJump;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells extensions how Lara gets on in the open level. One jump and the moves from one place are found on the UI thread, a way and the walk through the level in the background.
/// </summary>
/// <param name="sessions">Gives the current session.</param>
/// <param name="ground">Knows the movement rules over the open level.</param>
/// <param name="openLevel">Counts the revisions of the level.</param>
/// <param name="ids">Knows the rooms and the objects.</param>
/// <param name="describe">Gets the words for a reason to refuse a search, in the language of the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class LaraWays(ILevelSessionHost sessions, ICurrent<LevelGround> ground, IOpenLevel openLevel, LevelIds ids, Func<string, string> describe, IUiDispatcher? dispatcher = null) : ILaraWays
{
    private readonly LaraWayValues _values = new(ids);
    private readonly WalkthroughReader _walkthroughs = new(ids);

    /// <inheritdoc/>
    public Task<IReadOnlyList<LaraJumpLimit>?> ReadJumpLimitsAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session ? LaraWayValues.Read(MovementProfile.Of(session.Level.Settings)) : null, cancellationToken);

    /// <inheritdoc/>
    public Task<LaraJump?> ReadJumpAsync(LevelPlace from, LevelPlace to, CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() =>
        {
            if (FindRooms(from, to) is not { } rooms)
                return null;

            MovementRules rules = ground.Value.GetRules(LaraWayValues.FindFlipMaps(rooms.From, rooms.To));

            if (LaraWayValues.Find(rules.Space, rooms.From, from) is not { } start || LaraWayValues.Find(rules.Space, rooms.To, to) is not { } goal || start.WorldSector == goal.WorldSector)
                return null;

            // The sector can have several floors over each other.
            JumpResult jump = JumpReach.JudgeEach(rules, start, goal.WorldSector).FirstOrDefault(jump => jump.Target == goal) ?? JumpReach.Judge(rules, start, goal.WorldSector);

            return _values.Read(jump);
        }, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<LaraMove>?> ReadMovesAsync(LevelPlace from, CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync<IReadOnlyList<LaraMove>?>(() =>
        {
            if (FindRooms(from, from) is not { } rooms)
                return null;

            MovementRules rules = ground.Value.GetRules(LaraWayValues.FindFlipMaps(rooms.From));

            return LaraWayValues.Find(rules.Space, rooms.From, from) is { } start ? [.. new RouteFinder(rules).StepsFrom(start).Select(_values.Read)] : null;
        }, cancellationToken);

    /// <inheritdoc/>
    public async Task<LaraWayOutcome> FindWayAsync(LevelPlace from, LevelPlace to, CancellationToken cancellationToken = default)
        => await (await dispatcher.RunOnUiThreadAsync(() => SearchAsync(from, to, cancellationToken), cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<WalkthroughOutcome> WalkThroughAsync(WalkthroughOptions? options = null, CancellationToken cancellationToken = default)
    {
        WalkthroughOptions given = WalkthroughReader.Copy(options);

        return await (await dispatcher.RunOnUiThreadAsync(() => WalkAsync(given, cancellationToken), cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
    }

    // Stays on the UI thread, but for the walk itself.
    private async Task<WalkthroughOutcome> WalkAsync(WalkthroughOptions options, CancellationToken cancellationToken)
    {
        if (sessions.Current is null)
            return Refused(RefusalKind.NothingOpen, "NoLevel");

        WalkthroughAnswer? answer = await ground.Value.SearchAsync((level, stop) => _walkthroughs.Read(level, options, stop), cancellationToken);

        if (answer is null)
            return Refused(RefusalKind.Changed, "Changed");

        return answer.Walkthrough is { } walkthrough
            ? new WalkthroughOutcome(OutcomeKind.Done) { Walkthrough = walkthrough with { Revision = openLevel.Revision } }
            : Refused(RefusalKind.NotPossible, answer.Problem!);

        WalkthroughOutcome Refused(RefusalKind refusal, string reason)
            => new(OutcomeKind.Refused) { Refusal = refusal, Reason = describe(reason) };
    }

    // Stays on the UI thread, but for the search itself.
    private async Task<LaraWayOutcome> SearchAsync(LevelPlace from, LevelPlace to, CancellationToken cancellationToken)
    {
        if (sessions.Current is null)
            return Refuse(RefusalKind.NothingOpen, "NoLevel");

        if (FindRooms(from, to) is not { } rooms)
            return Refuse(RefusalKind.NotPossible, "NoPlace");

        IReadOnlySet<int> flipMaps = LaraWayValues.FindFlipMaps(rooms.From, rooms.To);
        LevelSpace space = ground.Value.GetRules(flipMaps).Space;

        if (LaraWayValues.Find(space, rooms.From, from) is null || LaraWayValues.Find(space, rooms.To, to) is null)
            return Refuse(RefusalKind.NotPossible, "InWall");

        // The places on bridges are only known in the space that they were found in.
        RouteResult? route = await ground.Value.SearchAsync(flipMaps, (rules, stop) => new RouteFinder(rules).Find(
            LaraWayValues.Find(rules.Space, rooms.From, from)!.Value, LaraWayValues.Find(rules.Space, rooms.To, to)!.Value, cancellation: stop), cancellationToken);

        return route is null ? Refuse(RefusalKind.Changed, "Changed") : new LaraWayOutcome(OutcomeKind.Done) { Way = _values.Read(route) };
    }

    private (Room From, Room To)? FindRooms(LevelPlace from, LevelPlace to)
        => sessions.Current is { } session && _values.FindRoom(session.Level, from) is { } first && _values.FindRoom(session.Level, to) is { } second ? (first, second) : null;

    private LaraWayOutcome Refuse(RefusalKind refusal, string reason)
        => new(OutcomeKind.Refused) { Refusal = refusal, Reason = describe(reason) };
}
