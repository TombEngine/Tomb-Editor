#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Playability;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that the level can be played through from Lara's start (<see cref="PlayabilityAnalysis"/>): every door that a trigger opens and every key hole and puzzle hole has its switch,
/// trigger, key or puzzle item within her reach before it, she reaches a trigger that finishes the level when the level has one, and she gets every key, puzzle item and secret.
/// </summary>
/// <remarks>
/// <para>
/// Errors: a door or hole that stays shut or unused, holes that take more of an item than the level has, and finish triggers that she reaches none of. Warnings: a door that no trigger
/// opens and a hole that no key trigger names (a script or a volume can still open them in Tomb Engine), one for all doors that only a script or an event set names, keys, puzzle items and
/// secrets she does not get, and rooms that portals join to her room but that she cannot get into (rooms that no portal joins are the finding of <see cref="ReachabilityCheck"/>). Pickups
/// that she does not get are listed by the playability query of the editor, not here.
/// </para>
/// <para>
/// Lara's moves follow the movement setting of the level and leave monkey swings, ropes, poles, pushable blocks and flip maps out, so a finding can be wrong where the way depends on
/// them. Without a placed Lara the check finds nothing; <see cref="LaraCheck"/> reports that. A door, hole or item that no loaded wad has is the finding of
/// <see cref="MissingObjectCheck"/>.
/// </para>
/// <para>
/// What the play does not judge is no finding: a hole that the catalogs pair with no item, and everything that the play depends on when it stopped at its limit of places. Then the check
/// warns once for the level and still reports what holds whatever Lara reaches: a door or hole that no trigger names, a hole whose item the level lacks, and shortages.
/// </para>
/// </remarks>
public sealed class PlayabilityCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "playability";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name => "Playability";

    /// <inheritdoc />
    public FindingText Description
        => "Playability: from Lara's start, by her moves (walking, climbing, jumping, swimming, by the reachability limits of the level), whether every door that a trigger opens and every "
            + "key hole and puzzle hole has its switch, trigger, key or puzzle item within her reach before it, whether she reaches a trigger that finishes the level, and whether she gets every key, "
            + "puzzle item and secret and gets into every room that portals join to hers. A door that no trigger names but the level script or an event set does counts as open. "
            + "Monkey swings, ropes, poles, pushable blocks and flip maps are not followed. Without a placed Lara it finds nothing.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        if (LaraStart.Of(level) is null)
            return [];

        return Findings(PlayabilityAnalysis.Run(level), level);
    }

    /// <summary>Turns a report into findings.</summary>
    /// <param name="report">The report of the level.</param>
    /// <param name="level">The level.</param>
    /// <returns>The findings, the errors of the doors and holes first.</returns>
    public static IEnumerable<LevelFinding> Findings(PlayabilityReport report, Level level)
    {
        TRVersion.Game game = level.Settings.GameVersion;

        if (report.Start is null)
            yield break;

        foreach (LockReach hole in report.Locks)
        {
            if (hole.Problem is not (PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(hole, game) is { } text)
                yield return At(hole.Problem == PlayProblem.NoTrigger ? LevelFindingSeverity.Warning : LevelFindingSeverity.Error, hole.Hole, text);
        }

        foreach (ItemShortage shortage in report.Shortages)
            yield return At(LevelFindingSeverity.Error, shortage.FirstHole, PlayabilityText.Of(shortage));

        foreach (DoorReach door in report.Doors)
        {
            if (door.Problem is not (PlayProblem.None or PlayProblem.NotJudged or PlayProblem.Missing) && PlayabilityText.Of(door, game) is { } text)
                yield return At(door.Problem == PlayProblem.NoTrigger ? LevelFindingSeverity.Warning : LevelFindingSeverity.Error, door.Door, text);
        }

        DoorReach[] scripted = [.. report.Doors.Where(static door => door.ScriptedIn is not null)];

        // One line for all of them: it is a remark about what the check assumed, not a fault of each door.
        if (scripted.Length > 0)
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, PlayabilityText.Scripted(scripted, game).Message, null);

        DoorReach[] assumed = [.. report.Doors.Where(static door => door.IsAssumed)];

        if (assumed.Length > 0)
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null, PlayabilityText.Assumed(assumed, game).Message, null);

        if (report.Exhausted)
        {
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, null, null,
                $"The check stopped after {report.Reached.Count} places, so it did not follow the whole level and did not judge what Lara reaches beyond them.",
                null);

            yield break;
        }

        foreach (LevelFinding finding in ReachFindings(report, game))
            yield return finding;
    }

    // What Lara does not get to: the finish, keys, puzzle items, secrets, and the rooms that portals join to her room (the rooms that no portal joins are left to the reachability
    // check).
    private static IEnumerable<LevelFinding> ReachFindings(PlayabilityReport report, TRVersion.Game game)
    {
        if (report.Finishes.Count > 0 && report.Finishes.All(static finish => finish.FiredAt is null))
        {
            TriggerReach first = report.Finishes[0];
            yield return At(LevelFindingSeverity.Error, first, PlayabilityText.TriggerNotReached(first));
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
            yield return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room.Room, null, text.Message, text.Suggestion);
        }
    }

    private static LevelFinding At(LevelFindingSeverity severity, MoveableInstance moveable, PlayText text)
        => new(CheckId, severity, moveable.Room, moveable.SectorPosition, text.Message, text.Suggestion);

    private static LevelFinding At(LevelFindingSeverity severity, TriggerReach trigger, PlayText text)
        => new(CheckId, severity, trigger.Trigger.Room, trigger.Sector, text.Message, text.Suggestion);
}
