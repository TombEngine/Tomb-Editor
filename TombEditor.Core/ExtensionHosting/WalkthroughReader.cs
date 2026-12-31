using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.ExtensionHosting;

/// <summary>What a walk through the level gives.</summary>
/// <param name="Walkthrough">What was found, or <see langword="null"/>.</param>
/// <param name="Problem">The key of the reason why there is nothing, or <see langword="null"/>.</param>
internal sealed record WalkthroughAnswer(Walkthrough? Walkthrough, string? Problem);

/// <summary>
/// Plays a level through like <see cref="PlayabilityCheck"/> and copies what it finds out into the records of the extensions. It can work on any thread.
/// </summary>
/// <param name="ids">Numbers the rooms and the objects.</param>
internal sealed class WalkthroughReader(LevelIds ids)
{
    private readonly LaraWayValues _places = new(ids);

    /// <summary>Copies what an extension vouches for, so that it can change its lists afterwards.</summary>
    /// <param name="options">The options, or <see langword="null"/> for none.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">A list is missing.</exception>
    public static WalkthroughOptions Copy(WalkthroughOptions? options)
    {
        if (options is null)
            return new WalkthroughOptions();

        return new WalkthroughOptions
        {
            OpenDoors = CopyList(options.OpenDoors, nameof(options.OpenDoors)),
            Links = CopyList(options.Links, nameof(options.Links)),
            FlipMapsOn = CopyList(options.FlipMapsOn, nameof(options.FlipMapsOn))
        };

        static T[] CopyList<T>(IReadOnlyList<T>? list, string name)
            => list is null ? throw new ArgumentException($"The list {name} is missing. It is empty when there is nothing to say.", nameof(options)) : [.. list];
    }

    /// <summary>Plays a level through.</summary>
    /// <param name="level">The level, which is only read.</param>
    /// <param name="options">What the extension vouches for.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>What was found, without the revision of the level.</returns>
    /// <exception cref="OperationCanceledException">It was canceled.</exception>
    public WalkthroughAnswer Read(Level level, WalkthroughOptions options, CancellationToken cancellationToken)
    {
        if (LaraStart.Of(level) is null)
            return new WalkthroughAnswer(null, "NoStart");

        var space = new LevelSpace(level, FindFlipMaps(level, options.FlipMapsOn));
        (PlayabilityAssumptions? assumptions, string? problem) = ReadOptions(space, options);

        if (assumptions is null)
            return new WalkthroughAnswer(null, problem);

        PlayabilityVerdict verdict = new PlayabilityCheck().Judge(level, assumptions, cancellation: cancellationToken);

        return verdict.Report.Start is { } start ? new WalkthroughAnswer(Read(verdict, space, start), null) : new WalkthroughAnswer(null, "NoStart");
    }

    // The flip maps of the rooms that are named. Where the game turns all rooms at once, one stands for all.
    private static HashSet<int> FindFlipMaps(Level level, IReadOnlyList<int> named)
    {
        HashSet<int> flipMaps = [.. level.ExistingRooms.Where(static room => room.AlternateBaseRoom is not null).Select(static room => (int)room.AlternateGroup)];

        if (!level.Settings.Engine.Rooms.FlipsAllRooms(level.Settings) || !flipMaps.Overlaps(named))
            flipMaps.IntersectWith(named);

        return flipMaps;
    }

    private (PlayabilityAssumptions? Assumptions, string? Problem) ReadOptions(LevelSpace space, WalkthroughOptions options)
    {
        Level level = space.Level;
        HashSet<ObjectId> open = [.. options.OpenDoors];
        MoveableInstance[] doors = open.Count == 0 ? [] : [.. level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>().Where(moveable => open.Contains(ids.GetId(moveable)))];

        if (doors.Length < open.Count)
            return (null, "NoObject");

        var links = new List<PlayLink>();

        foreach (WalkthroughLink link in options.Links)
        {
            if (_places.FindRoom(level, link.From) is not { } from || _places.FindRoom(level, link.To) is not { } to)
                return (null, "NoPlace");

            if (FindCell(space, from, link.From) is not { } start || FindCell(space, to, link.To) is not { } end)
                return (null, "InWall");

            links.Add(new PlayLink(start, end));
        }

        return (new PlayabilityAssumptions { OpenDoors = doors, Links = links, FlipMapsOn = space.FlipMapsOn }, null);
    }

    // A link can name either version of a room, and it is enough when the sector is open in that one or in the one that is there.
    private static RoomCell? FindCell(LevelSpace space, Room room, LevelPlace place)
        => space.CellOf(room, place.X, place.Z) ?? space.CellOf(space.VersionOf(room), place.X, place.Z);

    private Walkthrough Read(PlayabilityVerdict verdict, LevelSpace space, RoomCell start)
    {
        PlayabilityReport report = verdict.Report;
        IReadOnlySet<object> doubtful = verdict.Doubtful;

        // A later step is one that she makes only on a way that cannot be judged. The play has the same bridge once for each set of flip maps.
        ReachedPlace[] places = [.. report.Reached.Where(at => report.Exhausted || at.Value <= report.Steps).GroupBy(at => _places.Read(at.Key), static at => at.Value)
            .Select(static at => new ReachedPlace(at.Key, at.Min()))];

        // A door that opens in the last step is open in the next one, though it leads to nothing new.
        IEnumerable<int> steps = places.Select(static place => place.Step).Concat(report.Doors.Select(static door => door.OpenedAt ?? 0)).Append(report.Steps);

        // The check tells of the finish once, by its first trigger.
        bool isFinishDoubtful = report.Finishes.Count > 0 && doubtful.Contains(report.Finishes[0].Trigger);

        return new Walkthrough(0, _places.Read(start))
        {
            LastStep = steps.Max(),
            Places = places,
            Rooms = new WalkthroughRooms(ids, _places).Count(space, verdict, places),
            Doors = [.. report.Doors.Select(door => Read(door, doubtful))],
            Locks = [.. report.Locks.Select(hole => Read(hole, doubtful))],
            Items = [.. report.Items.Select(item => Read(item, doubtful))],
            Secrets = [.. report.Secrets.Select(secret => Read(secret, doubtful.Contains(secret.Trigger)))],
            Finishes = [.. report.Finishes.Select(finish => Read(finish, isFinishDoubtful))],
            Shortages = [.. report.Shortages.Select(static shortage => new WalkthroughShortage(shortage.Item.ToString(), shortage.Holes, shortage.Count))],
            IsCutShort = report.Exhausted,
            MissesFlipMaps = report.LeftFlipMapsOut
        };
    }

    private WalkthroughDoor Read(DoorReach door, IReadOnlySet<object> doubtful)
        => new(ids.GetId(door.Door), PlaceOf(door.Door))
        {
            Step = door.OpenedAt,
            Problem = ReadProblem(door.Problem),
            Openers = [.. door.Openers.Select(Read)],
            Needs = door.Takes?.ToString(),
            StartsOpen = door.StartsOpen,
            OpensByHand = door.Role == PlayRole.InteractiveDoor,
            IsAssumed = door.IsAssumed || door.ScriptedIn is not null,
            IsDoubtful = doubtful.Contains(door.Door)
        };

    private WalkthroughLock Read(LockReach hole, IReadOnlySet<object> doubtful)
        => new(ids.GetId(hole.Hole), PlaceOf(hole.Hole))
        {
            Takes = hole.Takes?.ToString(),
            Items = [.. hole.Items.Select(item => ids.GetId(item.Item))],
            Triggers = [.. hole.Openers.Select(Read)],
            Step = hole.UsedAt,
            Problem = ReadProblem(hole.Problem),
            IsDoubtful = doubtful.Contains(hole.Hole)
        };

    private WalkthroughOpener Read(OpenerReach opener)
        => new(ids.GetId(opener.Trigger))
        {
            Device = opener.Device is null ? null : ids.GetId(opener.Device),
            SectorCount = opener.Sectors,
            ReachedCount = opener.ReachedSectors,
            Step = opener.FiredAt,
            IsAssumed = opener.IsAssumed
        };

    private WalkthroughItem Read(ItemReach item, IReadOnlySet<object> doubtful)
        => new(ids.GetId(item.Item), PlaceOf(item.Item) with { Height = item.Place is { } place ? _places.Read(place).Height : null }, ReadKind(item.Role))
        {
            Name = item.Quest?.ToString(),
            Step = item.ReachedAt,
            StartsHidden = item.StartsHidden,
            IsInWads = !item.Missing,
            IsDoubtful = doubtful.Contains(item.Item)
        };

    private WalkthroughTrigger Read(TriggerReach trigger, bool isDoubtful)
        => new(ids.GetId(trigger.Trigger), new LevelPlace(ids.GetId(trigger.Trigger.Room), trigger.Sector.X, trigger.Sector.Y)) { Number = trigger.Number, Step = trigger.FiredAt, IsDoubtful = isDoubtful };

    private LevelPlace PlaceOf(MoveableInstance moveable)
        => new(ids.GetId(moveable.Room), moveable.SectorPosition.X, moveable.SectorPosition.Y);

    private static WalkthroughItemKind ReadKind(PlayRole role) => role switch
    {
        PlayRole.KeyItem => WalkthroughItemKind.Key,
        PlayRole.PuzzleItem => WalkthroughItemKind.PuzzleItem,
        _ => WalkthroughItemKind.Pickup
    };

    private static WalkthroughProblem ReadProblem(PlayProblem problem) => problem switch
    {
        PlayProblem.None => WalkthroughProblem.None,
        PlayProblem.NoTrigger => WalkthroughProblem.NoTrigger,
        PlayProblem.NotReached or PlayProblem.TriggerNotReached => WalkthroughProblem.TriggerNotReached,
        PlayProblem.ItemMissing => WalkthroughProblem.ItemNotInLevel,
        PlayProblem.ItemNotReached => WalkthroughProblem.ItemNotReached,
        PlayProblem.CodeBitsMissing => WalkthroughProblem.CodeBitsMissing,
        PlayProblem.Missing => WalkthroughProblem.NotInWads,
        PlayProblem.DeviceMissing => WalkthroughProblem.DeviceNotInWads,
        PlayProblem.NotJudged => WalkthroughProblem.NotJudged,
        _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "The problem has no name for extensions.")
    };
}
