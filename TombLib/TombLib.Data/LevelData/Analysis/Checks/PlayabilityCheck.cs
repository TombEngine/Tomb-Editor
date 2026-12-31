#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the level can be played through from Lara's start (<see cref="PlayabilityAnalysis"/>): every door that a trigger opens and every key hole and puzzle hole has its switch,
/// trigger, key or puzzle item within her reach before it, she reaches a trigger that finishes the level when the level has one, and she gets every key, puzzle item and secret.
/// </summary>
/// <remarks>
/// <para>
/// Nothing that the check finds is an error, since a level can be right all the same. That goes also for a hole whose item the level does not have, and for holes that take more of an item than the level has: TR4, TR5 and
/// TombEngine keep the items from level to level, the script of TR2, TR3 and TRX gives her some, enemies drop some by the data of the game, and some objects make one, like the Midas hand of TR1 and the dragon of TR2. The other
/// warnings are a door or a hole that stays shut or unused, that no trigger opens or no key trigger names, finish triggers, keys, puzzle items and secrets that she does not get, and rooms that portals join to her room but
/// that she cannot get into (rooms that no portal joins are the finding of <see cref="ReachabilityCheck"/>). A pickup that she does not need, such as ammunition or a medipack, is only a note (<see cref="UnreachedPickups"/>),
/// and it is left out where one of the ways below may lead to it.
/// </para>
/// <para>
/// Lara's moves follow the reachability limits of the level. The ways that the check cannot judge are pushable blocks, moving platforms, lifts, vehicles, zip lines, bars, springboards, imported geometry,
/// teleports, falls that hurt her but do not kill her, and scripts and TRNG triggers that move her or an object, turn flip maps, open doors or show items.
/// It also cannot tell whether an object sets off a heavy trigger that Lara does not get to, whether she jumps over a plain one, or whether an enemy carries an item to her. When it has warnings and the level has any of
/// these, it plays the level a second time with all of them taken as working, and tells one note for the level instead of the warnings that are gone then. The second time she also uses the holes whose item the level does not
/// have, since she may get it in another way: the hole and the door that it opens stay told, what lies behind them does not. Without a placed Lara the check finds nothing;
/// <see cref="LaraCheck"/> reports that. A door, hole or item that no loaded wad has is the finding of <see cref="MissingObjectCheck"/>.
/// </para>
/// <para>
/// What the play does not judge is no finding: a hole that the catalogs pair with no item, and everything that the play depends on when it stopped at its limit of places. Then the check
/// says so once for the level and still reports what holds whatever Lara reaches: a door or hole that no trigger names, a hole whose item the level lacks, and shortages.
/// When only the second run stops there, every warning that depends on where Lara gets to goes into the note, which names the limit too.
/// </para>
/// </remarks>
public sealed class PlayabilityCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "playability";

    // How often a run tells how far it is.
    private static readonly TimeSpan s_progressInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Gets the number of places that a run reaches at most.</summary>
    internal int MaxPlaces { get; init; } = PlayabilityAnalysis.DefaultMaxPlaces;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Playability.Name", "Playability");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Playability.Description",
        "Looks for what keeps Lara from playing the level to its end: doors and holes whose switch, trigger, key or puzzle item she does not reach, and keys, puzzle items, secrets and rooms that she does not get to. Other pickups that she does not get to are told as a note. It cannot judge pushable blocks, vehicles, moving platforms and scripts that move her, and says so where they may be the way.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => Run(level, null, CancellationToken.None);

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level, IProgress<FindingText>? progress, CancellationToken cancellation)
        => LaraStart.Of(level) is null ? [] : Judge(level, PlayabilityAssumptions.None, progress, looksIntoWalledRooms: false, cancellation).Findings;

    /// <summary>Plays the level through and gives all that the check found out, of which <see cref="Run(Level, IProgress{FindingText}, CancellationToken)"/> gives the findings.</summary>
    /// <param name="level">The level, which the check reads and does not change.</param>
    /// <param name="assumptions">The ways, the open doors and the flip maps that the caller vouches for.</param>
    /// <param name="progress">Hears from time to time how far the check is, on any thread; <see langword="null"/> when nobody wants to know.</param>
    /// <param name="cancellation">Stops the check.</param>
    /// <exception cref="OperationCanceledException">The check was cancelled with <paramref name="cancellation"/>.</exception>
    /// <returns>The verdict.</returns>
    public PlayabilityVerdict Judge(Level level, PlayabilityAssumptions assumptions, IProgress<FindingText>? progress = null, CancellationToken cancellation = default)
        => Judge(level, assumptions, progress, looksIntoWalledRooms: true, cancellation);

    private PlayabilityVerdict Judge(Level level, PlayabilityAssumptions assumptions, IProgress<FindingText>? progress, bool looksIntoWalledRooms, CancellationToken cancellation)
    {
        var analysis = new PlayabilityAnalysis(level, assumptions, MaxPlaces, cancellation);

        // The clock asks, so that following a place costs nothing more.
        using Timer? clock = progress is null ? null : new Timer(_ => progress.Report(PlayabilityText.PlacesLookedAt(analysis.PlacesReached)), null, s_progressInterval, s_progressInterval);

        PlayabilityReport report = analysis.Play();
        PlayabilityVerdict verdict = Judge(analysis, report, level, out PlayabilityReport? generous);

        if (!looksIntoWalledRooms || report.Exhausted || WalledRooms(report, new LevelSpace(level, assumptions.FlipMapsOn)) is not { Length: > 0 } walled)
            return verdict;

        // The findings may have done without the second run.
        generous ??= analysis.PlayOn(LevelDoubts.Of(level));
        HashSet<Room> entered = [.. generous.Reached.Keys.Select(static place => LevelSpace.BaseOf(place.Room))];
        bool canBeAnywhere = generous.Exhausted || generous.LeftFlipMapsOut;

        return verdict with { Doubtful = new HashSet<object>(verdict.Doubtful.Concat(walled.Where(room => canBeAnywhere || entered.Contains(LevelSpace.BaseOf(room))))) };
    }

    // The rooms that portals join to Lara's room, that have no place at the start and that she does not get into. Only their flip map can give them one.
    private static Room[] WalledRooms(PlayabilityReport report, LevelSpace start)
    {
        if (report.Start is not { } lara)
            return [];

        HashSet<Room> joined = RoomConnections.JoinedTo(LevelSpace.BaseOf(lara.Room), passableOnly: true);
        joined.ExceptWith(report.Rooms.Select(static room => room.Room).Concat(report.Reached.Keys.Select(static place => place.Room)).Select(LevelSpace.BaseOf));

        return [.. start.Rooms.Where(room => LevelSpace.BaseOf(room) is { AlternateRoom: not null } home && joined.Contains(home))];
    }

    // Gives the report of the second run too, when it was made.
    private static PlayabilityVerdict Judge(PlayabilityAnalysis analysis, PlayabilityReport report, Level level, out PlayabilityReport? generous)
    {
        generous = null;
        List<Judged> found = [.. Judge(report, level)];

        if (report.Exhausted)
            return new PlayabilityVerdict(report, FindingsOf(found));

        // The second run can only take away what depends on where she gets to. It is not made for pickups alone.
        bool hasDoubtful = found.Any(static judged => !judged.IsCertain && judged.Finding.Severity == LevelFindingSeverity.Warning);
        IReadOnlyList<MoveableInstance> pickups = UnreachedPickups.Of(report, level);

        if (!hasDoubtful && pickups.Count == 0)
            return Conclude(report, FindingsOf(found), [], [], level);

        LevelDoubts doubts = LevelDoubts.Of(level);
        pickups = [.. pickups.Where(pickup => doubts.Names.PlaceOf(pickup, level.Settings.GameVersion) is null)];

        if (!hasDoubtful)
        {
            HashSet<Room> entered = [.. report.Reached.Keys.Select(static place => LevelSpace.BaseOf(place.Room))];
            bool mayLeadOn = report.HurtingFalls.Count > 0 || report.FarTriggers.Count > 0 || report.LeftFlipMapsOut || report.HolesOfMissingItems.Any() || doubts.NamesFor(entered.Contains).Any();

            return Conclude(report, FindingsOf(found), [], mayLeadOn ? [] : pickups, level);
        }

        // What would bring her the items that she does not get.
        FindingText[] bringers = [.. report.Items.Where(static item => item is { ReachedAt: null, Missing: false }).Select(item => doubts.WhatBrings(item.Item)).OfType<FindingText>()];

        if (doubts.All.Count == 0 && bringers.Length == 0 && report.HurtingFalls.Count == 0 && report.FarTriggers.Count == 0 && !report.LeftFlipMapsOut && !report.HolesOfMissingItems.Any())
            return Conclude(report, FindingsOf(found), [], pickups, level);

        generous = analysis.PlayOn(doubts);

        // A door that opened only with an item that the level does not have is told all the same when that was its problem.
        IEnumerable<object> waiting = report.Doors.Where(static door => door.Problem == PlayProblem.ItemMissing).Select(static door => door.Door).Intersect(generous.DoorsOfMissingItems);
        HashSet<object> remaining = [.. Judge(generous, level).Select(static judged => judged.Subject), .. waiting];
        ILookup<bool, Judged> byLeftOut = found.ToLookup(judged => judged.Finding.Severity == LevelFindingSeverity.Warning && !remaining.Contains(judged.Subject));
        Judged[] leftOut = [.. byLeftOut[true]];
        List<LevelFinding> kept = FindingsOf(byLeftOut[false]);

        if (leftOut.Length > 0)
        {
            PlayText text = PlayabilityText.LeftOut(leftOut.Length, bringers.Concat(WaysOf(report, generous, doubts, level.Settings.GameVersion)));
            kept.Add(new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null, text.Message, text.Suggestion));
        }

        return Conclude(report, kept, leftOut, generous.Exhausted ? [] : [.. pickups.Intersect(UnreachedPickups.Of(generous, level))], level);
    }

    private static List<LevelFinding> FindingsOf(IEnumerable<Judged> found)
        => [.. found.Select(static judged => judged.Finding)];

    // Tells the pickups last. Those that Lara does not get and that are not told are as doubtful as the problems that are left out.
    private static PlayabilityVerdict Conclude(PlayabilityReport report, List<LevelFinding> findings, IReadOnlyList<Judged> leftOut, IReadOnlyList<MoveableInstance> pickups, Level level)
    {
        IEnumerable<object> untold = report.Items.Where(static item => item is { Role: PlayRole.Pickup, ReachedAt: null, Missing: false, Place: not null }).Select(static item => item.Item).Except(pickups);

        return new PlayabilityVerdict(report, [.. findings, .. PickupFindings(pickups, level)]) { Doubtful = new HashSet<object>(leftOut.Select(static judged => judged.Subject).Concat(untold)) };
    }

    // One for each room, so that a room full of them is one line.
    private static IEnumerable<LevelFinding> PickupFindings(IReadOnlyList<MoveableInstance> pickups, Level level)
    {
        foreach (IGrouping<Room?, MoveableInstance> room in pickups.GroupBy(static pickup => pickup.Room))
        {
            MoveableInstance[] missed = [.. room];
            PlayText text = PlayabilityText.PickupsNotReached(missed, level.Settings.GameVersion);

            yield return new LevelFinding(CheckId, LevelFindingSeverity.Information, room.Key, missed[0].SectorPosition, text.Message, text.Suggestion) { Object = missed[0], Places = PlacedObjects.Places(missed) };
        }
    }

    // What the second run took as working, in words.
    private static IEnumerable<FindingText> WaysOf(PlayabilityReport report, PlayabilityReport generous, LevelDoubts doubts, TRVersion.Game game)
    {
        HashSet<Room> entered = [.. generous.Reached.Keys.Select(static place => LevelSpace.BaseOf(place.Room))];

        return
        [
            .. generous.HolesOfMissingItems.Where(static hole => hole.UsedAt is not null).Select(hole => PlayabilityText.HoleWithOtherItem(hole.Hole, game)),
            .. report.FarTriggers.Concat(generous.FarTriggers).Select(PlayabilityText.FarTriggerIn),
            .. doubts.NamesFor(entered.Contains),
            .. generous.HurtingFalls.Select(PlayabilityText.HurtingFallIn),
            .. generous.LeftFlipMapsOut ? [PlayabilityText.ManyFlipMaps] : Array.Empty<FindingText>(),

            // Stopped at its limit, it tells nothing about what it did not get to.
            .. generous.Exhausted ? [PlayabilityText.ManyPlaces] : Array.Empty<FindingText>()
        ];
    }

    /// <summary>Turns a report into findings.</summary>
    /// <param name="report">The report of the level.</param>
    /// <param name="level">The level.</param>
    /// <returns>The findings, those of the doors and holes first.</returns>
    public static IEnumerable<LevelFinding> Findings(PlayabilityReport report, Level level)
        => Judge(report, level).Select(static judged => judged.Finding);

    private static IEnumerable<Judged> Judge(PlayabilityReport report, Level level)
    {
        TRVersion.Game game = level.Settings.GameVersion;

        if (report.Start is null)
            yield break;

        foreach (LockReach hole in report.Locks)
        {
            if (hole.Problem is not (PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(hole, game) is { } text)
                yield return At(LevelFindingSeverity.Warning, hole.Hole, text) with { IsCertain = hole.Problem is PlayProblem.NoTrigger or PlayProblem.ItemMissing };
        }

        foreach (ItemShortage shortage in report.Shortages)
            yield return At(LevelFindingSeverity.Warning, shortage.FirstHole, PlayabilityText.Of(shortage)) with { Subject = shortage.Item, IsCertain = true };

        foreach (DoorReach door in report.Doors)
        {
            if (door.Problem is not (PlayProblem.None or PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(door, game) is { } text)
                yield return At(LevelFindingSeverity.Warning, door.Door, text) with { IsCertain = door.Problem == PlayProblem.NoTrigger };
        }

        DoorReach[] scripted = [.. report.Doors.Where(static door => door.ScriptedIn is not null)];

        // One line for all of them: it is a remark about what the check assumed, not a fault of each door.
        if (scripted.Length > 0)
            yield return ForTheLevel(PlayabilityText.Scripted(scripted, game));

        DoorReach[] assumed = [.. report.Doors.Where(static door => door.IsAssumed)];

        if (assumed.Length > 0)
            yield return ForTheLevel(PlayabilityText.Assumed(assumed, game));

        if (report.Exhausted)
        {
            yield return ForTheLevel(PlayabilityText.StoppedAfter(report.Reached.Count));

            yield break;
        }

        foreach (Judged judged in ReachFindings(report, game))
            yield return judged;
    }

    // What Lara does not get to: the finish, keys, puzzle items, secrets, and the rooms that portals join to her room (the rooms that no portal joins are left to the reachability
    // check).
    private static IEnumerable<Judged> ReachFindings(PlayabilityReport report, TRVersion.Game game)
    {
        if (report.Finishes.Count > 0 && report.Finishes.All(static finish => finish.FiredAt is null))
        {
            TriggerReach first = report.Finishes[0];
            yield return At(LevelFindingSeverity.Warning, first, PlayabilityText.TriggerNotReached(first));
        }

        foreach (ItemReach item in report.Items)
        {
            if (item.ReachedAt is null && !item.Missing && item.Role is PlayRole.KeyItem or PlayRole.PuzzleItem)
                yield return At(LevelFindingSeverity.Warning, item.Item, PlayabilityText.ItemNotReached(item, game));
        }

        foreach (TriggerReach secret in report.Secrets)
        {
            if (secret.FiredAt is null)
                yield return At(LevelFindingSeverity.Warning, secret, PlayabilityText.TriggerNotReached(secret));
        }

        foreach (RoomReach room in report.Rooms)
        {
            if (room.Reached > 0 || !room.JoinedByPortals)
                continue;

            PlayText text = PlayabilityText.RoomNotReached(room, joinedByPortals: true);
            yield return new Judged(room.Room, new LevelFinding(CheckId, LevelFindingSeverity.Warning, room.Room, null, text.Message, text.Suggestion));
        }
    }

    // A remark about what the check did.
    private static Judged ForTheLevel(PlayText text)
        => new(text, new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null, text.Message, text.Suggestion));

    private static Judged At(LevelFindingSeverity severity, MoveableInstance moveable, PlayText text)
        => new(moveable, new LevelFinding(CheckId, severity, moveable.Room, moveable.SectorPosition, text.Message, text.Suggestion));

    private static Judged At(LevelFindingSeverity severity, TriggerReach trigger, PlayText text)
        => new(trigger.Trigger, new LevelFinding(CheckId, severity, trigger.Trigger.Room, trigger.Sector, text.Message, text.Suggestion));

    // A finding and what it is about, by which the findings of two runs are compared.
    private sealed record Judged(object Subject, LevelFinding Finding)
    {
        // Whether it holds wherever Lara gets to.
        public bool IsCertain { get; init; }
    }
}
