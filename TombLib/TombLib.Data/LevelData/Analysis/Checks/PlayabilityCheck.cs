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
/// Errors are only what holds whatever way Lara takes: a hole whose item the level does not have, and holes that take more of an item than the level has. A script or a TRNG trigger that can give her the item makes a
/// warning of them. Everything that depends on where she gets is a warning: a door or a hole that stays shut or unused, finish triggers, keys, puzzle items and secrets that she does not get, and rooms that portals join to
/// her room but that she cannot get into (rooms that no portal joins are the finding of <see cref="ReachabilityCheck"/>). So are a door that no trigger opens and a hole that no key trigger names. Pickups that she does not
/// get are not told.
/// </para>
/// <para>
/// Lara's moves follow the reachability limits of the level. The ways that the check cannot judge are pushable blocks, moving platforms, lifts, vehicles, zip lines, bars, imported geometry, teleports, and scripts and TRNG
/// triggers that move her, turn flip maps, open doors or show items. When it has warnings and the level has any of these, it plays the level a second time with all of them taken as working, and tells one note for
/// the level instead of the warnings that are gone then. Without a placed Lara the check finds nothing; <see cref="LaraCheck"/> reports that. A door, hole or item that no loaded wad has is the finding of
/// <see cref="MissingObjectCheck"/>.
/// </para>
/// <para>
/// What the play does not judge is no finding: a hole that the catalogs pair with no item, and everything that the play depends on when it stopped at its limit of places. Then the check
/// says so once for the level and still reports what holds whatever Lara reaches: a door or hole that no trigger names, a hole whose item the level lacks, and shortages.
/// </para>
/// </remarks>
public sealed class PlayabilityCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "playability";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Playability.Name", "Playability");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Playability.Description",
        "Looks for what keeps Lara from playing the level to its end: doors and holes whose switch, trigger, key or puzzle item she does not reach, and keys, puzzle items, secrets and rooms that she does not get to. It cannot judge pushable blocks, vehicles, moving platforms and scripts that move her, and says so where they may be the way.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
        => Run(level, CancellationToken.None);

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level, CancellationToken cancellation)
    {
        if (LaraStart.Of(level) is null)
            return [];

        StepMemory? memory = null;
        PlayabilityReport report = PlayabilityAnalysis.Run(level, doubts: null, ref memory, cancellation);
        List<Judged> found = [.. Judge(report, level)];

        if (report.Exhausted || found.All(static judged => judged.Finding.Severity != LevelFindingSeverity.Warning))
            return found.Select(static judged => judged.Finding);

        LevelDoubts doubts = LevelDoubts.Of(level, report.LeftFlipMapsOut);

        if (doubts.All.Count == 0)
            return found.Select(static judged => judged.Finding);

        PlayabilityReport generous = PlayabilityAnalysis.Run(level, doubts, ref memory, cancellation);
        HashSet<object> remaining = [.. Judge(generous, level).Select(static judged => judged.Subject)];
        List<LevelFinding> kept = [.. found.Where(judged => judged.Finding.Severity != LevelFindingSeverity.Warning || remaining.Contains(judged.Subject)).Select(static judged => judged.Finding)];
        int leftOut = found.Count - kept.Count;

        if (leftOut > 0)
        {
            HashSet<Room> entered = [.. generous.Reached.Keys.Select(static place => LevelSpace.BaseOf(place.Room))];
            PlayText text = PlayabilityText.LeftOut(leftOut, doubts.NamesFor(entered.Contains));
            kept.Add(new LevelFinding(CheckId, LevelFindingSeverity.Information, null, null, text.Message, text.Suggestion));
        }

        return kept;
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

        var givenItems = new Lazy<Func<QuestItem, bool>>(() => GivenItemsOf(level));

        foreach (LockReach hole in report.Locks)
        {
            if (hole.Problem is not (PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(hole, game) is { } text)
                yield return At(hole.Problem == PlayProblem.ItemMissing && hole.Takes is { } item ? SeverityOf(item) : LevelFindingSeverity.Warning, hole.Hole, text);
        }

        foreach (ItemShortage shortage in report.Shortages)
            yield return At(SeverityOf(shortage.Item), shortage.FirstHole, PlayabilityText.Of(shortage)) with { Subject = shortage.Item };

        foreach (DoorReach door in report.Doors)
        {
            if (door.Problem is not (PlayProblem.None or PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(door, game) is { } text)
                yield return At(LevelFindingSeverity.Warning, door.Door, text);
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

        LevelFindingSeverity SeverityOf(QuestItem item)
            => givenItems.Value(item) ? LevelFindingSeverity.Warning : LevelFindingSeverity.Error;
    }

    // The items that Lara can have without finding them: a script names the slot, or a flip effect of TRNG adds to an item of the inventory, of which the number is not read.
    private static Func<QuestItem, bool> GivenItemsOf(Level level)
    {
        if (level.Settings.Engine.Triggers.HasExtraValue && level.ExistingRooms.SelectMany(static room => room.Triggers).Any(static trigger => trigger is { TargetType: TriggerTargetType.FlipEffect, Target: TriggerParameterUshort { Key: 48 or 50 } }))
            return static _ => true;

        var names = new ScriptedNames(level.Settings);

        return item => names.PlaceOfSlot(item.ToString()) is not null;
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
    private sealed record Judged(object Subject, LevelFinding Finding);
}
