#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Playability;

/// <summary>
/// The Query of the Playability group (<see cref="IPlayabilityServices"/>): a thin page over <see cref="PlayabilityAnalysis"/>, which turns its report into entries with room slots,
/// object addresses and the sentences of <see cref="PlayabilityText"/>, and filters and pages them. The service holds no state: it reads the level of the editor when the query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the query reads.</param>
/// <param name="objects">Finds the doors that the arguments name.</param>
public sealed class PlayabilityServices(EditorAccessor editor, IObjectServices objects) : IPlayabilityServices
{
    private const int MaxOpeners = 10;
    private const int MaxShortages = 50;
    private const int MaxUnfollowed = 50;

    private static readonly PlayEntryKind[] s_defaultKinds = [.. Enum.GetValues<PlayEntryKind>().Where(static kind => kind != PlayEntryKind.Sector)];

    /// <inheritdoc />
    public PlayabilityResult Check(PlayabilityArguments arguments)
    {
        Level level = editor.Current.Level;

        // The page is checked before the level is analyzed, so a refused call does not pay for the analysis.
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        HashSet<int> flipMapsOn = [.. arguments.FlipMaps ?? []];
        var space = new LevelSpace(level, flipMapsOn);
        Room? room = arguments.Room is { } slot ? RoomLookup.GetIn(space, slot, "The playability check reads") : null;
        IReadOnlyCollection<PlayEntryKind> kinds = arguments.Kinds is { Count: > 0 } asked ? [.. asked.Distinct()] : s_defaultKinds;

        PlayabilityReport report = PlayabilityAnalysis.Run(level, new PlayabilityAssumptions
        {
            Links = [.. (arguments.Links ?? []).Select(link => new PlayLink(SectorCells.Get(space, link.From, "The playability check reads"), SectorCells.Get(space, link.To, "The playability check reads")))],
            OpenDoors = [.. (arguments.OpenDoors ?? []).Select(ResolveDoor)],
            FlipMapsOn = flipMapsOn
        });

        var reader = new EntryReader(level, report);

        PlayEntry[] matches = [.. reader.Entries(kinds)
            .Where(entry => (room is null || entry.Room == arguments.Room) && (arguments.Reached is not { } reached || entry.Reached == reached))
            .OrderBy(static entry => entry.Kind)
            .ThenBy(static entry => entry.Reached)
            .ThenBy(static entry => entry.Room)
            .ThenBy(static entry => entry.X)
            .ThenBy(static entry => entry.Z)];

        (IReadOnlyList<PlayEntry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        PlayText? finishHint = report.Finishes.Count == 0 ? PlayabilityText.NoFinish(level.Settings.GameVersion) : null;

        PlayText? finishDoubt = PlayabilityText.FinishDoubt(report, level.Settings.GameVersion);

        var result = new PlayabilityResult(
            report.Start is { } start ? PlaceInfo.Of(start, reader.Slots) : null,
            report.Doors.All(static door => door.OpenedAt is not null) && report.Locks.All(static hole => hole.UsedAt is not null || hole.Problem == PlayProblem.NoTrigger),
            report.Finishes.Count == 0 ? null : report.Finishes.Any(static finish => finish.FiredAt is not null),
            finishDoubt is null ? null : finishDoubt.Message + " " + finishDoubt.Suggestion,
            finishHint is null ? null : finishHint.Message + " " + finishHint.Suggestion,
            report.Steps,
            reader.Counts(),
            [.. report.Shortages.Take(MaxShortages).Select(Shortage)],
            page,
            matches.Length,
            arguments.Offset,
            remaining,
            report.Exhausted,
            [.. report.Unfollowed.Take(MaxUnfollowed).Select(way => new PlayUnfollowed(way.Kind, reader.Slots[way.Place.Room], way.Place.X, way.Place.Z, way.Sectors))],
            MovementLimits.Of(report.Profile),
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private MoveableInstance ResolveDoor(ObjectTarget target)
    {
        ObjectInstance instance = objects.Resolve(target);

        return instance is MoveableInstance door && PlayRoles.Of(door.Room.Level.Settings.GameVersion, door.WadObjectId.TypeId) is PlayRole.Door or PlayRole.InteractiveDoor
            ? door
            : throw new CommandInvalidArgumentsException($"The object '{instance}' is no door that closes a doorway. Pass doors in openDoors, and a way past another object in links.");
    }

    private static PlayShortage Shortage(ItemShortage shortage)
    {
        PlayText text = PlayabilityText.Of(shortage);

        return new PlayShortage(shortage.Item.ToString(), shortage.Holes, shortage.Count, text.Message, text.Suggestion ?? string.Empty);
    }

    // Turns the parts of a report into entries, with the slots of the rooms and the addresses of the objects read once for the answer.
    private sealed class EntryReader(Level level, PlayabilityReport report)
    {
        private readonly TRVersion.Game _game = level.Settings.GameVersion;
        private readonly ObjectAddressBook _book = new(level);

        public RoomSlots Slots { get; } = new(level);

        public IEnumerable<PlayEntry> Entries(IReadOnlyCollection<PlayEntryKind> kinds)
        {
            IEnumerable<PlayEntry> entries = [];

            if (kinds.Contains(PlayEntryKind.Lock))
                entries = entries.Concat(report.Locks.Select(Lock));

            if (kinds.Contains(PlayEntryKind.Door))
                entries = entries.Concat(report.Doors.Select(Door));

            if (kinds.Contains(PlayEntryKind.Finish))
                entries = entries.Concat(report.Finishes.Select(finish => Trigger(PlayEntryKind.Finish, finish)));

            if (kinds.Contains(PlayEntryKind.Secret))
                entries = entries.Concat(report.Secrets.Select(secret => Trigger(PlayEntryKind.Secret, secret)));

            entries = entries.Concat(report.Items.Where(item => kinds.Contains(KindOf(item))).Select(Item));

            if (kinds.Contains(PlayEntryKind.Room))
                entries = entries.Concat(report.Rooms.Select(Room));

            if (kinds.Contains(PlayEntryKind.Sector))
                entries = entries.Concat(report.Places.Select(Sector));

            return entries;
        }

        public IReadOnlyList<PlayCount> Counts()
        {
            return
            [
                new(PlayEntryKind.Lock, report.Locks.Count, report.Locks.Count(static hole => hole.UsedAt is not null)),
                new(PlayEntryKind.Door, report.Doors.Count, report.Doors.Count(static door => door.OpenedAt is not null)),
                new(PlayEntryKind.Finish, report.Finishes.Count, report.Finishes.Count(static finish => finish.FiredAt is not null)),
                ItemCount(PlayEntryKind.KeyItem),
                ItemCount(PlayEntryKind.PuzzleItem),
                ItemCount(PlayEntryKind.Pickup),
                new(PlayEntryKind.Secret, report.Secrets.Count, report.Secrets.Count(static secret => secret.FiredAt is not null)),
                new(PlayEntryKind.Room, report.Rooms.Count, report.Rooms.Count(static room => room.Reached > 0)),
                new(PlayEntryKind.Sector, report.Places.Count, report.Reached.Count)
            ];
        }

        private PlayCount ItemCount(PlayEntryKind kind)
        {
            ItemReach[] items = [.. report.Items.Where(item => KindOf(item) == kind)];

            return new PlayCount(kind, items.Length, items.Count(static item => item.ReachedAt is not null));
        }

        // Without a start nothing is reached, and that is the one reason to give.
        private PlayText? Why(Func<PlayText?> text)
            => report.Start is null ? PlayabilityText.NoStart : text();

        // Why Lara does not reach something: when the check stopped at its limit of places, it cannot tell.
        private (PlayProblem Problem, PlayText? Text) Unreached(Func<PlayText> text)
        {
            if (report.Exhausted)
                return (PlayProblem.NotJudged, PlayabilityText.Stopped);

            return (PlayProblem.NotReached, Why(text));
        }

        private PlayEntry Lock(LockReach hole)
        {
            PlayText? text = Why(() => PlayabilityText.Of(hole, _game));

            return Object(PlayEntryKind.Lock, hole.Hole, hole.UsedAt, hole.Problem, text) with
            {
                Item = hole.Takes?.ToString(),
                Openers = [.. hole.Openers.Take(MaxOpeners).Select(Opener)]
            };
        }

        private PlayEntry Door(DoorReach door)
        {
            PlayText? text = door.OpenedAt is null ? Why(() => PlayabilityText.Of(door, _game)) : PlayabilityText.Of(door, _game);

            return Object(PlayEntryKind.Door, door.Door, door.OpenedAt, door.Problem, text) with
            {
                Item = door.Takes?.ToString(),
                Openers = [.. door.Openers.Take(MaxOpeners).Select(Opener)]
            };
        }

        private PlayEntry Item(ItemReach item)
        {
            (PlayProblem problem, PlayText? text) = item switch
            {
                { ReachedAt: not null } => (PlayProblem.None, null),
                { Missing: true } => (PlayProblem.Missing, PlayabilityText.Missing(item.Item, _game)),
                _ => Unreached(() => PlayabilityText.ItemNotReached(item, _game))
            };

            return Object(KindOf(item), item.Item, item.ReachedAt, problem, text) with { Item = item.Quest?.ToString() };
        }

        private PlayEntry Trigger(PlayEntryKind kind, TriggerReach trigger)
        {
            Room room = trigger.Trigger.Room;
            (PlayProblem problem, PlayText? text) = trigger.FiredAt is null ? Unreached(() => PlayabilityText.TriggerNotReached(trigger)) : (PlayProblem.None, null);
            string name = trigger.Number is { } number ? "secret " + number : "finish";

            return new PlayEntry(
                kind, Slots[room], room.Name, trigger.Sector.X, trigger.Sector.Y, name, null, null,
                trigger.FiredAt is not null, trigger.FiredAt, problem, null, null, null, null,
                text?.Message, text?.Suggestion);
        }

        private PlayEntry Room(RoomReach room)
        {
            (PlayProblem problem, PlayText? text) = room.Reached == 0 ? Unreached(() => PlayabilityText.RoomNotReached(room, room.JoinedByPortals)) : (PlayProblem.None, null);

            return new PlayEntry(
                PlayEntryKind.Room, Slots[room.Room], room.Room.Name, null, null, room.Room.Name, null, null,
                room.Reached > 0, room.FirstReachedAt, problem, null, room.Places, room.Reached, null,
                text?.Message, text?.Suggestion);
        }

        private PlayEntry Sector(RoomCell place)
        {
            bool reached = report.Reached.TryGetValue(place, out int step);

            return new PlayEntry(
                PlayEntryKind.Sector, Slots[place.Room], place.Room.Name, place.X, place.Z, "sector", null, null,
                reached, reached ? step : null, reached ? PlayProblem.None : report.Exhausted ? PlayProblem.NotJudged : PlayProblem.NotReached, null, null, null, null, null, null);
        }

        private PlayEntry Object(PlayEntryKind kind, MoveableInstance moveable, int? step, PlayProblem problem, PlayText? text)
        {
            ObjectAddressBook.Entry? address = _book.Find(moveable);
            Room room = moveable.Room;

            return new PlayEntry(
                kind, Slots[room], room.Name, moveable.SectorPosition.X, moveable.SectorPosition.Y, PlayabilityText.NameOf(moveable, _game), address?.Summary, address?.Fingerprint,
                step is not null, step, problem, null, null, null, null,
                text?.Message, text?.Suggestion);
        }

        private PlayOpener Opener(OpenerReach opener)
        {
            TriggerInstance trigger = opener.Trigger;
            return new PlayOpener(
                Slots[trigger.Room],
                SectorRect.From(trigger.Area),
                opener.Type,
                opener.Device is { } device ? PlayabilityText.NameOf(device, _game) : null,
                opener.ReachedSectors,
                opener.FiredAt,
                opener.IsAssumed);
        }

        private static PlayEntryKind KindOf(ItemReach item) => item.Role switch
        {
            PlayRole.KeyItem => PlayEntryKind.KeyItem,
            PlayRole.PuzzleItem => PlayEntryKind.PuzzleItem,
            _ => PlayEntryKind.Pickup
        };
    }
}
