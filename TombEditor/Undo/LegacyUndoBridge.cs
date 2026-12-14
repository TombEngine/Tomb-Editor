#nullable enable

using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Keeps the undo steps of the editor in a history of the Toolkit, and plays them through it: the legacy undo manager (<see cref="EditorUndoManager"/>) is a front of this class, so
/// the commands, the dialogs, the gestures of the mouse and the host commands <c>edit.undo</c> and <c>edit.redo</c> all use one list of steps.
/// </summary>
/// <remarks>
/// <para>
/// <b>What a step is.</b> Every <c>Push</c> of the legacy manager arrives here as a list of undo instances. Outside a command run it becomes an entry of its own (a gesture, a dialog, a panel
/// push exactly as before). Inside a run (<see cref="BeginRun"/>, which the command host calls for every command) every push of the run joins one entry, so a command is one step
/// whatever number of pushes it makes. The run collects the pushes of its thread between its start and its end, and does not depend on the ambient group of the Toolkit: a push from the
/// OK handler of a modal dialog that the command opened runs in a nested dispatcher frame, whose async context is not the one of the command.
/// </para>
/// <para>
/// <b>Never push inside an undo.</b> A push while a step plays would end the redo list that the play is building (the legacy manager corrupted its stacks this way, silently). The push is
/// not recorded and a warning goes to the log; <see cref="RejectedPushCount"/> counts them.
/// </para>
/// <para>
/// <b>Blocks.</b> While the editor holds an undo block (<see cref="EditorUndoManager.BlockUndo"/>) every entry answers that it is blocked: the history keeps it, the run is refused, and
/// the reason reaches the user as a warning.
/// </para>
/// <para>
/// <b>Depth.</b> The history takes its depth when it is created, so a change of the depth makes a new history and moves the undo entries into it (the newest that fit). The redo entries
/// are dropped by that move.
/// </para>
/// <para>
/// The steps are played on the thread of the caller (the history has no dispatcher), which is the UI thread: the undo actions change the level and raise editor events.
/// </para>
/// </remarks>
public sealed class LegacyUndoBridge
{
    private const int MaxDepth = 1000;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly EditorUndoManager _owner;
    private readonly List<LegacyStepEntry> _undoEntries = [];
    private readonly List<LegacyStepEntry> _redoEntries = [];

    private LegacyRun? _run;
    private int _depth;
    private int _playing;
    private int _quiet;
    private bool _changedWhileQuiet;

    internal LegacyUndoBridge(EditorUndoManager owner, int undoDepth)
    {
        _owner = owner;
        _depth = Math.Clamp(undoDepth, 1, MaxDepth);

        Tracker = new UndoTracker(reportFault: static exception => s_logger.Error(exception, "An undo step failed."));
        History = CreateHistory();
        History.Changed += HandleHistoryChanged;
    }

    /// <summary>
    /// Raised once after every change of the lists of steps (a push, an undo, a redo, a clear, a new depth), after the lists have their final state.
    /// </summary>
    public event EventHandler? StackChanged;

    /// <summary>Gets the tracker that holds the history, and the history that has the focus.</summary>
    public UndoTracker Tracker { get; }

    /// <summary>Gets the history that holds the steps; it is replaced by a new one when the depth changes.</summary>
    public UndoHistory History { get; private set; }

    /// <summary>Gets the words of the bridge, which the program replaces with the words of the language of the user.</summary>
    public LegacyUndoTexts Texts { get; } = new();

    /// <summary>Gets the number of pushes that were refused because they came while a step was playing.</summary>
    public int RejectedPushCount { get; private set; }

    /// <summary>Gets a value indicating whether the history holds a step to undo (the blocks of the editor are not considered).</summary>
    public bool CanUndo => History.CanUndo;

    /// <summary>Gets a value indicating whether the history holds a step to redo (the blocks of the editor are not considered).</summary>
    public bool CanRedo => History.CanRedo;

    /// <summary>Gets a value indicating whether the next undo can be redone; <see langword="false"/> for a step that has no way back (the icon of an irreversible undo).</summary>
    public bool UndoReversible => _undoEntries.Count > 0 && _undoEntries[^1].CanRedo;

    /// <summary>Gets a value indicating whether the next redo can be undone again.</summary>
    public bool RedoReversible => _redoEntries.Count > 0 && _redoEntries[^1].CanRedo;

    /// <summary>
    /// Opens the run of a command: every push of the calling thread until the returned group is disposed joins one step with the title of the command.
    /// </summary>
    /// <param name="title">The title of the command, which names the step; a trailing ellipsis is dropped.</param>
    /// <returns>The group, which records the step when it is disposed; or <see langword="null"/> while a step plays or when a run is open already (the pushes then join the open run).</returns>
    public IDisposable? BeginRun(string title)
    {
        if (_playing > 0 || _run is not null)
            return null;

        _run = new LegacyRun(this, title, Environment.CurrentManagedThreadId);

        return _run;
    }

    /// <summary>
    /// Undoes the newest step. A refusal (a block, a step that the level no longer fits) is shown to the user as a warning and answered as the result.
    /// </summary>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> UndoAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: false, cancellationToken);

    /// <summary>
    /// Does the newest undone step again, as <see cref="UndoAsync"/> undoes.
    /// </summary>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> RedoAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: true, cancellationToken);

    /// <summary>
    /// Gets the instances of the step that the next undo plays first, or <see langword="null"/> when there is no step to undo; for a test that looks into the history.
    /// </summary>
    public IReadOnlyList<UndoRedoInstance>? NewestUndoStep
        => _undoEntries.Count == 0 ? null : _undoEntries[^1].NewestStep;

    /// <summary>
    /// Gets the text of the step that an undo would revert, or <see langword="null"/> when none waits.
    /// </summary>
    public string? NextUndoDescription => History.NextUndoDescription;

    /// <summary>
    /// Gets the text of the step that a redo would do again, or <see langword="null"/> when none waits.
    /// </summary>
    public string? NextRedoDescription => History.NextRedoDescription;

    internal string? GetBlockReason()
    {
        string? reason = _owner.CurrentBlockReason;

        return reason is null ? null : string.IsNullOrWhiteSpace(reason) ? Texts.Get("Blocked") : reason;
    }

    internal void Push(List<UndoRedoInstance> instances)
    {
        if (_playing > 0)
        {
            RejectedPushCount++;
            s_logger.Warn(
                "A step of {0} instance(s) was pushed while an undo or a redo was playing. It is not recorded: the push would end the redo list that the play is building.",
                instances.Count);

            return;
        }

        if (_run is { } run && run.ThreadId == Environment.CurrentManagedThreadId)
        {
            run.Steps.Add(instances);
            return;
        }

        Record(new LegacyStepEntry(this, Texts.Describe(instances), [instances]));
    }

    internal void Undo()
        => Finish(UndoAsync());

    internal void Redo()
        => Finish(RedoAsync());

    internal void Resize(int newDepth)
    {
        newDepth = Math.Clamp(newDepth, 1, MaxDepth);

        if (newDepth == _depth)
            return;

        _depth = newDepth;
        MoveUndoEntriesToNewHistory();
    }

    // The undo list is emptied and the redo list stays, as the legacy manager did. The history has no call that drops only the oldest part: dropping the newest entry clears the older ones with it.
    internal void ClearUndo()
    {
        BeginQuiet();

        try
        {
            if (History.CanUndo)
                History.DiscardNewest(Texts.Get("Cleared"));

            _undoEntries.Clear();
            _changedWhileQuiet = true;
        }
        finally
        {
            EndQuiet();
        }
    }

    // The history has no call that drops only the redo list, so the undo entries move to a new history, which has an empty redo list.
    internal void ClearRedo()
    {
        if (_redoEntries.Count > 0)
        {
            MoveUndoEntriesToNewHistory();
            return;
        }

        BeginQuiet();
        _changedWhileQuiet = true;
        EndQuiet();
    }

    private void MoveUndoEntriesToNewHistory()
    {
        BeginQuiet();

        try
        {
            UndoHistory oldHistory = History;
            List<LegacyStepEntry> keep = [.. _undoEntries.Skip(Math.Max(0, _undoEntries.Count - _depth))];
            UndoHistory newHistory = CreateHistory();

            oldHistory.Changed -= HandleHistoryChanged;
            newHistory.Changed += HandleHistoryChanged;
            History = newHistory;

            // The removal of the old history disposes every entry that it holds, and the entries that move are held by the new one as well.
            foreach (LegacyStepEntry entry in keep)
            {
                entry.SkipNextDisposal();
                newHistory.Record(entry);
            }

            Tracker.RemoveHistory(oldHistory.Key);
            _changedWhileQuiet = true;
        }
        finally
        {
            EndQuiet();
        }
    }

    internal void ClearAll()
    {
        // What a run has collected so far belongs to the level that goes away.
        _run?.Steps.Clear();

        BeginQuiet();

        try
        {
            History.Clear();
            _undoEntries.Clear();
            _redoEntries.Clear();
            _changedWhileQuiet = true;
        }
        finally
        {
            EndQuiet();
        }
    }

    internal void BeginPlayback()
        => _playing++;

    internal void EndPlayback()
        => _playing--;

    // The message of a step that the level does not fit goes through the message event of the manager, as it did (a listener of the editor shows it as a warning).
    internal void Warn(string message)
        => _owner.SendMessage(message);

    internal void Moved(LegacyStepEntry entry, bool toRedoList)
    {
        _undoEntries.Remove(entry);
        _redoEntries.Remove(entry);
        (toRedoList ? _redoEntries : _undoEntries).Add(entry);
    }

    internal void Left(LegacyStepEntry entry)
    {
        _undoEntries.Remove(entry);
        _redoEntries.Remove(entry);
    }

    private UndoHistory CreateHistory()
    {
        UndoHistory history = Tracker.CreateHistory(new object(), UndoHistoryOptions.Default with { MaxDepth = _depth });

        Tracker.ActiveHistory = history;

        return history;
    }

    private void Record(LegacyStepEntry entry)
    {
        BeginQuiet();

        try
        {
            _undoEntries.Add(entry);
            History.Record(entry);
        }
        catch
        {
            Left(entry);
            throw;
        }
        finally
        {
            EndQuiet();
        }
    }

    private void EndRun(LegacyRun run)
    {
        // A clear of the editor ended the run already (the level was replaced).
        if (!ReferenceEquals(_run, run))
            return;

        _run = null;

        if (run.Steps.Count == 0)
            return;

        string title = run.Title.TrimEnd('.', '\u2026').Trim();

        Record(new LegacyStepEntry(this, title.Length == 0 ? Texts.Get("StepEdit") : title, run.Steps));
    }

    private async ValueTask<UndoResult> ExecuteAsync(bool redo, CancellationToken cancellationToken)
    {
        if (GetBlockReason() is { } reason)
        {
            _owner.Editor.SendMessage(reason, PopupType.Warning);

            return new UndoResult(UndoOutcome.Refused, null, reason);
        }

        UndoResult result;

        BeginQuiet();

        try
        {
            result = redo ? await History.RedoAsync(cancellationToken) : await History.UndoAsync(cancellationToken);
        }
        finally
        {
            EndQuiet();
        }

        if (result.Outcome is UndoOutcome.Refused && result.Message is { Length: > 0 } message)
            Warn(message);

        return result;
    }

    // The members of the legacy manager that return nothing are synchronous: the history has no dispatcher and the steps complete at once, so the wait never blocks.
    private static void Finish(ValueTask<UndoResult> task)
    {
        UndoResult result = task.IsCompleted ? task.GetAwaiter().GetResult() : task.AsTask().GetAwaiter().GetResult();

        if (result.Outcome is UndoOutcome.Failed && result.Exception is { } exception)
            ExceptionDispatchInfo.Capture(exception).Throw();
    }

    // A change of the history raises the event of the legacy manager once, after the operation that caused it (the legacy manager raised one event for every push, undo, redo and clear).
    private void BeginQuiet()
        => _quiet++;

    private void EndQuiet()
    {
        if (--_quiet > 0 || !_changedWhileQuiet)
            return;

        _changedWhileQuiet = false;
        RaiseChanged();
    }

    private void HandleHistoryChanged(object? sender, EventArgs e)
    {
        if (_quiet > 0)
            _changedWhileQuiet = true;
        else
            RaiseChanged();
    }

    private void RaiseChanged()
    {
        _owner.RaiseStackChanged();
        StackChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class LegacyRun(LegacyUndoBridge bridge, string title, int threadId) : IDisposable
    {
        public string Title { get; } = title;

        public int ThreadId { get; } = threadId;

        public List<List<UndoRedoInstance>> Steps { get; } = [];

        public void Dispose()
            => bridge.EndRun(this);
    }
}
