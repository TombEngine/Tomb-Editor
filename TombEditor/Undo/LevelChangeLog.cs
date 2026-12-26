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
/// Keeps what changed in a level since it was saved or opened, whoever changed it, so that an agent can tell the user why the level is unsaved: every undo step with what became of it, and the
/// changes that no undo step records.
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps.</b> The history of the level reports each step (<see cref="HandleStep"/>). A step from before the save is listed once it is undone or redone, because the level then differs from its file.
/// </para>
/// <para>
/// <b>Changes without a step.</b> The level document reports each change (<see cref="Note"/>), nearly all of which belong to a step. The changes of one moment (until the UI thread is free again) are
/// looked at together: they belong to the step that was recorded, undone or redone in that moment. In a moment without one they go on with the newest step when it is of the same kind, such as the
/// drag of an object whose step was recorded when the drag began. What is left is listed as a change without a step. When a step of the same kind follows at once, it takes the place of that change,
/// because a command can record its step last.
/// </para>
/// <para>
/// <b>Bounded.</b> The log keeps the newest <see cref="Capacity"/> changes and counts the older ones. It holds rooms by name and slot, and the object of a step only while the step is in the history.
/// The members are safe to call from any thread.
/// </para>
/// </remarks>
public sealed class LevelChangeLog : ILevelChangeLog
{
    /// <summary>The number of changes that the log keeps.</summary>
    public const int Capacity = 1000;

    private readonly LevelSession _session;
    private readonly IUiDispatcher? _dispatcher;
    private readonly TimeProvider _time;

    private readonly object _gate = new();
    private readonly LinkedList<Change> _changes = [];
    private readonly Dictionary<object, Change> _byStep = new(ReferenceEqualityComparer.Instance);

    private Moment? _moment;
    private DateTimeOffset _since;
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
        _since = _time.GetLocalNow();
    }

    /// <inheritdoc/>
    public void Note(ILevelChange? change, string? what = null)
    {
        LevelChangeNotice notice = LevelChangeNotice.Of(change, what);

        lock (_gate)
            GetMoment().Notices.Add(notice);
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
            _since = _time.GetLocalNow();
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
    /// <returns>The changes since the level was saved or opened.</returns>
    public LevelChangeLogSnapshot Read()
    {
        lock (_gate)
        {
            EndMoment();

            return new LevelChangeLogSnapshot(_since, [.. _changes.Select(static change => change.ToRecord())], _droppedCount);
        }
    }

    private void Record(LegacyStepEventArgs e)
    {
        UndoStepChanges changes = UndoStepChanges.Of(e.Instances, _session.Level);
        string author = e.Author ?? e.Actor;

        // What a command announced before it recorded its step was listed by itself when a moment ended in between.
        if (_changes.Last is { Value: { IsStep: false } last } node && last.Author == author && last.Notices.All(notice => IsOf(notice, changes.Counts)))
            _changes.Remove(node);

        Add(new Change(_nextNumber++, _time.GetLocalNow(), e.Description, author) { CommandId = e.CommandId, Step = e.Step, IsStep = true, Rooms = changes.Rooms, Counts = changes.Counts });
    }

    private void Play(LegacyStepEventArgs e)
    {
        DateTimeOffset now = _time.GetLocalNow();

        if (!_byStep.TryGetValue(e.Step, out Change? change))
        {
            UndoStepChanges changes = UndoStepChanges.Of(e.Instances, _session.Level);

            change = new Change(_nextNumber++, now, e.Description, e.Author ?? e.Actor)
            {
                CommandId = e.CommandId,
                Step = e.Step,
                IsStep = true,
                IsFromBefore = true,
                Rooms = changes.Rooms,
                Counts = changes.Counts
            };

            Add(change);
        }

        change.State = e.Change is LegacyStepChange.Undone ? AgentStepState.Undone : AgentStepState.Applied;
        change.LastPlayedBy = e.Actor;
        change.LastTime = now;
    }

    private void Add(Change change)
    {
        _changes.AddLast(change);

        if (change.Step is { } step)
            _byStep[step] = change;

        if (_changes.Count <= Capacity)
            return;

        if (_changes.First!.Value.Step is { } oldest)
            _byStep.Remove(oldest);

        _changes.RemoveFirst();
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
        LevelChangeNotice[] left = last is { IsStep: true } ? [.. moment.Notices.Where(notice => !IsOf(notice, last.Counts))] : [.. moment.Notices];

        if (left.Length > 0)
            AddWithoutStep(left, moment.Author, last);
    }

    private void AddWithoutStep(LevelChangeNotice[] notices, string author, Change? last)
    {
        DateTimeOffset now = _time.GetLocalNow();
        string title = string.Join("; ", notices.Select(static notice => notice.Title).Distinct());
        UndoStepRoom[] rooms = ListRooms(notices);

        // The same change again, such as a value that is dragged, goes on with its entry.
        if (last is { IsStep: false } && last.Author == author && last.Title == title && last.Rooms.SequenceEqual(rooms))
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

        Add(new Change(_nextNumber++, now, title, author) { Notices = kept, Rooms = rooms, Counts = counts });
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

        public bool IsStep { get; init; }

        public bool IsFromBefore { get; init; }

        public IReadOnlyList<LevelChangeNotice> Notices { get; init; } = [];

        public IReadOnlyList<UndoStepRoom> Rooms { get; init; } = [];

        public IReadOnlyList<UndoChangeCount> Counts { get; init; } = [];

        // The object that stands for the step while it is in the history.
        public object? Step { get; set; }

        public AgentStepState State { get; set; } = AgentStepState.Applied;

        public string? LastPlayedBy { get; set; }

        public DateTimeOffset LastTime { get; set; } = time;

        public LevelChangeRecord ToRecord()
            => new(number, time, LastTime, Title, Author, CommandId, IsStep, State, IsFromBefore, Step is not null, LastPlayedBy, Rooms, Counts);
    }
}
