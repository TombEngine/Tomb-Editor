#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Undo;

/// <summary>
/// Keeps the history of a level since it was opened, whoever changed it, so that an agent can tell the user what happened: every undo step with what became of it, the changes that no undo step
/// records, and each save.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps.</b> The undo history of the level reports each step (<see cref="HandleStep"/>). A step stays listed when it leaves the undo history.
/// </para>
/// <para>
/// <b>Saves.</b> A save is an entry of its own (<see cref="NoteSaved"/>), and every change remembers whether it was in the level then. So the log knows which changes the file lacks, and those that it
/// still holds although they were undone since.
/// </para>
/// <para>
/// <b>Changes without a step.</b> The level document reports each change (<see cref="Note"/>), nearly all of which belong to a step. The changes of one moment (until the UI thread is free again) are
/// looked at together: they belong to the step that was recorded, undone or redone in that moment. In a moment without one they go on with the newest step when it is of the same kind, such as the
/// drag of an object whose step was recorded when the drag began. What is left is listed as a change without a step. When a step of the same kind follows at once, it takes the place of that change,
/// because a command can record its step last.
/// </para>
/// <para>
/// <b>Bounded.</b> The log keeps at most <see cref="Capacity"/> entries, which is more than the undo history can hold, and counts those it dropped: the oldest first, but never a step that can still be
/// undone or redone. It holds rooms by name and slot, and the object of a step only while the step is in the undo history.
/// The members are safe to call from any thread.
/// </para>
/// </remarks>
public sealed class LevelChangeLog : ILevelChangeLog
{
    /// <summary>The most entries that the log keeps: twice the greatest depth of the undo history.</summary>
    public const int Capacity = 2000;

    private const string SaveTitle = "The level was saved";

    private readonly LevelSession _session;
    private readonly IUiDispatcher? _dispatcher;
    private readonly TimeProvider _time;

    private readonly object _gate = new();
    private readonly LinkedList<Change> _changes = [];
    private readonly Dictionary<object, Change> _byStep = new(ReferenceEqualityComparer.Instance);

    private Moment? _moment;
    private Change? _lastSave;
    private DateTimeOffset _start;
    private int _nextNumber = 1;
    private int _droppedCount;

    /// <summary>Initializes a new instance of the <see cref="LevelChangeLog"/> class, which is empty.</summary>
    /// <param name="session">The level session, whose level gives the slots of the rooms.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, which ends a moment; without one, a moment ends when the log is read.</param>
    /// <param name="time">The clock, or <see langword="null"/> for the one of the system.</param>
    public LevelChangeLog(LevelSession session, IUiDispatcher? dispatcher = null, TimeProvider? time = null)
    {
        _session = session;
        _dispatcher = dispatcher;
        _time = time ?? TimeProvider.System;
        _start = _time.GetLocalNow();
    }

    /// <inheritdoc/>
    public void Note(ILevelChange? change, string? what = null)
    {
        LevelChangeNotice notice = LevelChangeNotice.Of(change, what);

        lock (_gate)
            GetMoment().Notices.Add(notice);
    }

    /// <inheritdoc/>
    public void NoteSaved()
    {
        lock (_gate)
        {
            EndMoment();

            foreach (Change change in _changes)
            {
                change.SavedState = change.State;
                change.IsSinceSave = false;
            }

            _lastSave = new Change(_nextNumber++, _time.GetLocalNow(), SaveTitle, AgentRunOrigin.UndoAuthor) { Kind = LevelHistoryEntryKind.Save, IsSinceSave = false };
            Add(_lastSave);
        }
    }

    /// <inheritdoc/>
    public void Restart()
    {
        lock (_gate)
        {
            _moment = null;
            _changes.Clear();
            _byStep.Clear();
            _nextNumber = 1;
            _droppedCount = 0;
            _lastSave = null;
            _start = _time.GetLocalNow();
        }
    }

    /// <summary>Follows a step of the history of the level (<see cref="LegacyUndoBridge.StepChanged"/>).</summary>
    /// <param name="sender">The history.</param>
    /// <param name="e">What happened to the step.</param>
    public void HandleStep(object? sender, LegacyStepEventArgs e)
    {
        lock (_gate)
        {
            if (e.Change is LegacyStepChange.Removed)
            {
                if (_byStep.Remove(e.Step, out Change? left))
                    left.Step = null;

                return;
            }

            GetMoment().HasStep = true;

            if (e.Change is LegacyStepChange.Recorded)
                Record(e);
            else
                Play(e);
        }
    }

    /// <summary>Reads the log.</summary>
    /// <returns>The history of the level since it was opened.</returns>
    public LevelChangeLogSnapshot Read()
    {
        lock (_gate)
        {
            EndMoment();

            return new LevelChangeLogSnapshot(_start, _lastSave?.ToRecord(), [.. _changes.Select(static change => change.ToRecord())], _droppedCount);
        }
    }

    private void Record(LegacyStepEventArgs e)
    {
        UndoStepChanges changes = UndoStepChanges.Of(e.Instances, _session.Level);
        string author = e.Author ?? e.Actor;

        // What a command announced before it recorded its step was listed by itself when a moment ended in between.
        if (_changes.Last is { Value: { Kind: LevelHistoryEntryKind.Change } last } node && last.Author == author && last.Notices.All(notice => IsOf(notice, changes.Counts)))
            _changes.Remove(node);

        Add(new Change(_nextNumber++, _time.GetLocalNow(), e.Description, author) 
        {
            Kind = LevelHistoryEntryKind.Step,
            CommandId = e.CommandId,
            Step = e.Step,
            Rooms = changes.Rooms,
            Counts = changes.Counts
        });
    }

    private void Play(LegacyStepEventArgs e)
    {
        DateTimeOffset now = _time.GetLocalNow();
        AgentStepState state = e.Change is LegacyStepChange.Undone ? AgentStepState.Undone : AgentStepState.Applied;

        // Only a step from before the log started is not listed.
        if (!_byStep.TryGetValue(e.Step, out Change? change))
        {
            UndoStepChanges changes = UndoStepChanges.Of(e.Instances, _session.Level);

            change = new Change(_nextNumber++, now, e.Description, e.Author ?? e.Actor)
            {
                Kind = LevelHistoryEntryKind.Step,
                CommandId = e.CommandId,
                Step = e.Step,
                SavedState = state is AgentStepState.Undone ? AgentStepState.Applied : AgentStepState.Undone,
                Rooms = changes.Rooms,
                Counts = changes.Counts
            };

            Add(change);
        }

        change.State = state;
        change.LastPlayedBy = e.Actor;
        change.LastTime = now;
        change.IsSinceSave = true;
    }

    private void Add(Change change)
    {
        _changes.AddLast(change);

        if (change.Step is { } added)
            _byStep[added] = change;

        if (_changes.Count <= Capacity)
            return;

        LinkedListNode<Change> dropped = _changes.First!;

        while (dropped.Value.Step is not null && dropped.Next is { } next)
            dropped = next;

        if (dropped.Value.Step is { } step)
            _byStep.Remove(step);

        _changes.Remove(dropped);
        _droppedCount++;
    }

    private Moment GetMoment()
    {
        if (_moment is { } moment)
            return moment;

        _moment = moment = new Moment(AgentRunOrigin.UndoAuthor);
        _dispatcher?.Post(() => End(moment));

        return moment;
    }

    // A save or a read may have ended the moment before its turn came.
    private void End(Moment moment)
    {
        lock (_gate)
        {
            if (ReferenceEquals(moment, _moment))
                EndMoment();
        }
    }

    private void EndMoment()
    {
        if (_moment is not { } moment)
            return;

        _moment = null;

        if (moment.HasStep)
            return;

        Change? last = _changes.Last?.Value;
        LevelChangeNotice[] left = last is { Kind: LevelHistoryEntryKind.Step } ? [.. moment.Notices.Where(notice => !IsOf(notice, last.Counts))] : [.. moment.Notices];

        if (left.Length > 0)
            AddWithoutStep(left, moment.Author, last);
    }

    private void AddWithoutStep(LevelChangeNotice[] notices, string author, Change? last)
    {
        DateTimeOffset now = _time.GetLocalNow();
        string title = string.Join("; ", notices.Select(static notice => notice.Title).Distinct());
        UndoStepRoom[] rooms = ListRooms(notices);

        // The same change again, such as a value that is dragged, goes on with its entry.
        if (last is { Kind: LevelHistoryEntryKind.Change } && last.Author == author && last.Title == title && last.Rooms.SequenceEqual(rooms))
        {
            last.LastTime = now;
            return;
        }

        UndoChangeCount[] counts =
        [
            .. notices.GroupBy(static notice => notice.Kinds[0]).OrderBy(static group => group.Key)
                .Select(static group => new UndoChangeCount(group.Key, group.Select(static notice => notice.Thing).Distinct(ReferenceEqualityComparer.Instance).Count()))
        ];

        // Without the rooms and objects, which the entry must not keep alive.
        LevelChangeNotice[] kept = [.. notices.DistinctBy(static notice => notice.Title).Select(static notice => notice with { Room = null, Thing = null })];

        Add(new Change(_nextNumber++, now, title, author) { Kind = LevelHistoryEntryKind.Change, Notices = kept, Rooms = rooms, Counts = counts });
    }

    private UndoStepRoom[] ListRooms(LevelChangeNotice[] notices)
    {
        Room[] rooms = _session.Level.Rooms;

        return
        [
            .. notices.Select(static notice => notice.Room).OfType<Room>().Distinct()
                .Select(room => (Slot: Array.IndexOf(rooms, room), room.Name))
                .OrderBy(static room => room.Slot < 0 ? int.MaxValue : room.Slot)
                .Select(static room => new UndoStepRoom(room.Slot < 0 ? null : room.Slot, room.Name ?? string.Empty))
        ];
    }

    private static bool IsOf(LevelChangeNotice notice, IReadOnlyList<UndoChangeCount> step)
        => step.Any(count => notice.Kinds.Contains(count.Kind));

    // What was announced until the UI thread was free again.
    private sealed class Moment(string author)
    {
        public string Author { get; } = author;

        public HashSet<LevelChangeNotice> Notices { get; } = [];

        public bool HasStep { get; set; }
    }

    private sealed class Change(int number, DateTimeOffset time, string title, string author)
    {
        public string Title { get; } = title;

        public string Author { get; } = author;

        public string? CommandId { get; init; }

        public required LevelHistoryEntryKind Kind { get; init; }

        public IReadOnlyList<LevelChangeNotice> Notices { get; init; } = [];

        public IReadOnlyList<UndoStepRoom> Rooms { get; init; } = [];

        public IReadOnlyList<UndoChangeCount> Counts { get; init; } = [];

        // The object that stands for the step while it is in the history.
        public object? Step { get; set; }

        public AgentStepState State { get; set; } = AgentStepState.Applied;

        // Whether the file has the change: a change that was made since the save is missing there, like one that was undone before it.
        public AgentStepState SavedState { get; set; } = AgentStepState.Undone;

        public bool IsSinceSave { get; set; } = true;

        public string? LastPlayedBy { get; set; }

        public DateTimeOffset LastTime { get; set; } = time;

        public LevelChangeRecord ToRecord()
            => new(number, time, LastTime, Title, Author, CommandId, Kind, State, Kind is not LevelHistoryEntryKind.Save && State != SavedState, IsSinceSave, Step is not null, LastPlayedBy, Rooms, Counts);
    }
}
