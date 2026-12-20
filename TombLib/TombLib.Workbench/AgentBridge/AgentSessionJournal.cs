using System;
using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Keeps the undo steps that an agent made in its session, in order, and follows what happens to each of them afterwards: an undo or a redo (by the user or by the agent), and when the
/// step leaves the undo history. A tool answers it to an agent so the user can review what the agent changed, step by step.
/// </summary>
/// <typeparam name="TChanges">What a tool records about the changes of one step, such as the rooms and the counts of the changes.</typeparam>
/// <remarks>
/// <para>
/// <b>Steps.</b> The history of the tool tells the journal of each step by an object that stands for the step (its undo entry): <see cref="Record"/> when an agent step is recorded,
/// <see cref="Played"/> when any step is undone or redone and <see cref="Left"/> when any step leaves the history. A step that the journal did not record (a step of the user, or one of
/// an earlier session) is ignored. The journal keeps the object of a step only while the step is in the history, so a step that left it holds no reference to the editor data.
/// </para>
/// <para>
/// <b>The session.</b> A session opens at <see cref="Begin"/> or at the first step recorded after <see cref="End"/>, whichever comes first, and the steps of the session before are dropped
/// then: a tool that learns of a new agent connection later than the first edit of the agent (a notice posted to the UI thread) still keeps that edit. After <see cref="End"/> the steps stay
/// readable until the next session opens.
/// </para>
/// <para>
/// <b>Bounded.</b> The journal keeps the newest <see cref="Capacity"/> steps; the older ones are dropped and counted (<see cref="AgentSessionJournalSnapshot{TChanges}.DroppedCount"/>). The
/// members are safe to call from any thread.
/// </para>
/// </remarks>
public sealed class AgentSessionJournal<TChanges>
{
    /// <summary>The number of steps that a journal keeps when the caller gives none.</summary>
    public const int DefaultCapacity = 1000;

    private readonly object _gate = new();
    private readonly LinkedList<Step> _steps = [];
    private readonly Dictionary<object, Step> _byEntry = new(ReferenceEqualityComparer.Instance);

    private bool _isOpen;
    private int _nextNumber = 1;
    private int _droppedCount;

    /// <summary>Initializes a new instance of the <see cref="AgentSessionJournal{TChanges}"/> class.</summary>
    /// <param name="capacity">The most steps that the journal keeps, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 1.</exception>
    public AgentSessionJournal(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        Capacity = capacity;
    }

    /// <summary>Gets the most steps that the journal keeps.</summary>
    public int Capacity { get; }

    /// <summary>Opens a session unless one is open: the steps of the previous session are dropped.</summary>
    public void Begin()
    {
        lock (_gate)
            Open();
    }

    /// <summary>Ends the session. Its steps stay readable, and their undo and redo are still followed, until the next session opens.</summary>
    public void End()
    {
        lock (_gate)
            _isOpen = false;
    }

    /// <summary>Records a step that an agent made, as the newest step of the session; it opens a session when none is open.</summary>
    /// <param name="entry">The object that stands for the step in the history, which the later calls name.</param>
    /// <param name="title">The name of the step, as the Edit menu shows it.</param>
    /// <param name="commandId">The id of the command whose run made the step, or <see langword="null"/> when it is not known.</param>
    /// <param name="changes">What the step changed.</param>
    public void Record(object entry, string title, string? commandId, TChanges changes)
    {
        lock (_gate)
        {
            Open();

            var step = new Step(_nextNumber++, title, commandId, changes, entry);

            _steps.AddLast(step);
            _byEntry[entry] = step;

            if (_steps.Count > Capacity)
                DropOldest();
        }
    }

    /// <summary>Notes that a step was undone or redone; a step that the journal did not record is ignored.</summary>
    /// <param name="entry">The object that stands for the step.</param>
    /// <param name="undo"><see langword="true"/> for an undo, <see langword="false"/> for a redo.</param>
    /// <param name="by">Who played the step, such as <see cref="AgentRunOrigin.UserAuthor"/> or <see cref="AgentRunOrigin.AgentAuthor"/>.</param>
    public void Played(object entry, bool undo, string by)
    {
        lock (_gate)
        {
            if (!_byEntry.TryGetValue(entry, out Step? step))
                return;

            step.State = undo ? AgentStepState.Undone : AgentStepState.Applied;
            step.LastPlayedBy = by;

            if (undo)
                step.UndoCount++;
            else
                step.RedoCount++;
        }
    }

    /// <summary>Notes that a step left the undo history, so it can no longer be undone or redone; a step that the journal did not record is ignored.</summary>
    /// <param name="entry">The object that stands for the step.</param>
    public void Left(object entry)
    {
        lock (_gate)
        {
            if (!_byEntry.Remove(entry, out Step? step))
                return;

            step.Entry = null;
        }
    }

    /// <summary>Reads the steps of the session.</summary>
    /// <returns>The steps, oldest first, with the number of older steps that were dropped and whether the session is open.</returns>
    public AgentSessionJournalSnapshot<TChanges> Read()
    {
        lock (_gate)
        {
            var steps = new List<AgentSessionStep<TChanges>>(_steps.Count);

            foreach (Step step in _steps)
                steps.Add(step.ToSnapshot());

            return new AgentSessionJournalSnapshot<TChanges>(steps, _droppedCount, _isOpen);
        }
    }

    private void Open()
    {
        if (_isOpen)
            return;

        _isOpen = true;
        _steps.Clear();
        _byEntry.Clear();
        _nextNumber = 1;
        _droppedCount = 0;
    }

    private void DropOldest()
    {
        if (_steps.First is not { } first)
            return;

        if (first.Value.Entry is { } entry)
            _byEntry.Remove(entry);

        _steps.RemoveFirst();
        _droppedCount++;
    }

    // A step of the session. Its entry is the object that stands for it while it is in the history, and null once it left.
    private sealed class Step(int number, string title, string? commandId, TChanges changes, object entry)
    {
        public object? Entry { get; set; } = entry;

        public AgentStepState State { get; set; } = AgentStepState.Applied;

        public int UndoCount { get; set; }

        public int RedoCount { get; set; }

        public string? LastPlayedBy { get; set; }

        public AgentSessionStep<TChanges> ToSnapshot()
            => new(number, title, commandId, changes, State, UndoCount, RedoCount, LastPlayedBy, Entry is not null);
    }
}
