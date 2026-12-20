#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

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
/// <b>Batches.</b> A batch of command runs (<see cref="BeginBatch"/>, which the command host opens for the <c>run_batch</c> tool of the agent bridge) is one step as well: every run that
/// begins in the flow of the batch collects its pushes into the batch, and the batch records them as one entry when it is kept. A batch that is taken back undoes them newest first and
/// records nothing, so neither list changes. A push or a run outside the flow of the batch while it is open (the user between two of its runs) is a step of its own, and a batch whose
/// history moved that way is not taken back, because its undo would play over that step: it stays as one step to undo. Undo and redo are refused while a batch is open.
/// </para>
/// <para>
/// <b>Authors.</b> Every step records who made it (<see cref="IUndoEntry.Author"/>): a run takes the author that opens it, the user or an agent (<see cref="AgentRunOrigin"/>), and a push outside
/// a run takes the author of the flow that pushes it. <see cref="UndoIfAuthorAsync"/> undoes a step only when one author made it, so an agent can take back its own newest steps and never a
/// step of the user.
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
/// <b>UI thread only.</b> The bridge is not synchronized and does not marshal: the pushes, the runs, the undo and the redo all belong to the UI thread (as the legacy manager's did), because the
/// undo actions change the level and raise editor events, and the history has no dispatcher. A push from another thread is not collected by a run and becomes an entry of its own, which is a defense
/// and no supported use. A change that a background task finishes (a resource reload) posts its push to the UI thread, and it joins a run only when it began in that run (<see cref="CaptureRun"/>).
/// </para>
/// <para>
/// <b>While a run is open</b> (a command is between its start and its end, a modal dialog of it included) undo and redo are refused with a reason: the run holds steps that the history does
/// not know yet, and an undo of the older step underneath them would lose the redo entry of the one that the run records next.
/// </para>
/// <para>
/// <b>A failing undo.</b> An action that throws after the play changed something ends the history (the Toolkit records a barrier that empties both lists): the exception goes on and the user is told
/// that the history ended. A failure while the first step of a play is prepared happens before any change; the play is refused and the history stays.
/// </para>
/// </remarks>
public sealed class LegacyUndoBridge
{
    private const int MaxDepth = 1000;

    /// <summary>The command id that the step of a batch records: the tool of the agent bridge that runs batches, since the step holds the runs of several commands.</summary>
    public const string BatchCommandId = "run_batch";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly EditorUndoManager _owner;
    private readonly List<LegacyStepEntry> _undoEntries = [];
    private readonly List<LegacyStepEntry> _redoEntries = [];

    // The batch of the flow that runs it, so a run that begins in that flow joins the batch and a run of the user between two runs of the batch does not.
    private readonly AsyncLocal<LegacyBatch?> _flowBatch = new();

    private LegacyRun? _run;
    private LegacyBatch? _batch;
    private int _revision;
    private int _depth;
    private int _playing;
    private int _quiet;
    private bool _endUndoListAfterPlay;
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

    /// <summary>
    /// Raised for each step that is recorded, undone, redone or leaves the history, at once and on the thread of the change (the UI thread), so a listener follows each step by its
    /// <see cref="LegacyStepEventArgs.Step"/>. A step that a play drops from the history is first undone or redone and then removed. A listener must not change the history.
    /// </summary>
    public event EventHandler<LegacyStepEventArgs>? StepChanged;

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
    public bool UndoReversible => _undoEntries.Count > 0 && _undoEntries[^1].IsReversible;

    /// <summary>Gets a value indicating whether the next redo can be undone again.</summary>
    public bool RedoReversible => _redoEntries.Count > 0 && _redoEntries[^1].IsReversible;

    /// <summary>
    /// Opens the run of a command: every push of the calling thread until the returned group is disposed joins one step with the title of the command.
    /// </summary>
    /// <param name="title">The title of the command, which names the step; a trailing ellipsis is dropped.</param>
    /// <param name="author">Who runs the command, which the step records as its author: <see cref="AgentRunOrigin.UserAuthor"/> or <see cref="AgentRunOrigin.AgentAuthor"/>.</param>
    /// <param name="commandId">The id of the command, which the step records, or <see langword="null"/>.</param>
    /// <returns>The group, which records the step when it is disposed; or <see langword="null"/> while a step plays or when a run is open already (the pushes then join the open run).</returns>
    /// <exception cref="InvalidOperationException">The run begins in the flow of a batch while a run outside the batch is open, which the batch must not join.</exception>
    public IDisposable? BeginRun(string title, string author = AgentRunOrigin.UserAuthor, string? commandId = null)
    {
        if (_playing > 0)
            return null;

        LegacyBatch? batch = _flowBatch.Value is { } flow && ReferenceEquals(flow, _batch) ? flow : null;

        if (_run is not null)
        {
            if (batch is not null && !ReferenceEquals(_run.Batch, batch))
                throw new InvalidOperationException(Texts.Get("BatchRunOpen"));

            // A command that the host starts from inside another command joins the open run on the same thread. A run that another thread left open, or one that never ended (a handler that
            // awaits for ever), is a defect to find.
            if (_run.ThreadId == Environment.CurrentManagedThreadId)
                s_logger.Debug("The command '{0}' began inside the run of '{1}' and joins it.", title, _run.Title);
            else
                s_logger.Warn("The command '{0}' began while the run of '{1}' is still open on another thread; the run of '{1}' is open since its handler began.", title, _run.Title);

            return null;
        }

        _run = new LegacyRun(this, title, author, commandId, Environment.CurrentManagedThreadId, batch);

        return _run;
    }

    /// <summary>
    /// Opens the step of a batch of command runs: every run that begins in the flow of the caller until the returned step is disposed collects its pushes into the batch, which records
    /// them as one step named by <paramref name="title"/> when it is disposed, or undoes them without a trace when it is taken back (<see cref="ICommandUndoHandle.RevertAsync"/>).
    /// </summary>
    /// <param name="title">The title of the batch, which names the step; a trailing ellipsis is dropped.</param>
    /// <param name="author">Who runs the batch, which the step records as its author: <see cref="AgentRunOrigin.UserAuthor"/> or <see cref="AgentRunOrigin.AgentAuthor"/>.</param>
    /// <returns>The step; or <see langword="null"/> while a step plays, a run is open or another batch is open, because the batch could not take back its part alone.</returns>
    /// <remarks>
    /// The step is opened, kept and taken back on the UI thread, in the flow that runs the batch, as the command runner of the Toolkit does. Taking it back refuses
    /// (<see cref="CommandUndoRefusedException"/>, nothing changes and the step is kept on its disposal) while the editor holds an undo block, while a run is open, when the newest step of
    /// the batch no longer fits the level, and when the undo list changed since the batch began. A later step that no longer fits ends the revert with
    /// <see cref="CommandUndoIncompleteException"/>: the older steps stay in the level with no step to undo. An undo action that throws ends the history, as a failing undo does.
    /// </remarks>
    public ICommandUndoHandle? BeginBatch(string title, string author = AgentRunOrigin.UserAuthor)
    {
        if (_playing > 0 || _run is not null || _batch is not null)
            return null;

        var batch = new LegacyBatch(this, title, author, _revision);

        _batch = batch;
        _flowBatch.Value = batch;

        return batch;
    }

    /// <summary>
    /// Undoes the newest step. A refusal (a block, a step that the level no longer fits) is shown to the user as a warning and answered as the result.
    /// </summary>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> UndoAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: false, author: null, cancellationToken);

    /// <summary>
    /// Does the newest undone step again, as <see cref="UndoAsync"/> undoes.
    /// </summary>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> RedoAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: true, author: null, cancellationToken);

    /// <summary>
    /// Undoes the newest step only when one author made it, as <see cref="UndoAsync"/> undoes; a step of another author is not touched and the result says so
    /// (<see cref="UndoOutcome.NotByAuthor"/>, which is not shown to the user).
    /// </summary>
    /// <param name="author">The author that the newest step must have.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> UndoIfAuthorAsync(string author, CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: false, author, cancellationToken);

    /// <summary>Gets the author of the step that an undo would revert, or <see langword="null"/> when none waits.</summary>
    public string? NextUndoAuthor => History.NextUndoAuthor;

    /// <summary>
    /// Counts the newest steps of the undo list, in a row, that one author made.
    /// </summary>
    /// <param name="author">The author.</param>
    /// <returns>The number of steps from the newest down to the first one of another author; <c>0</c> when the newest step is not by <paramref name="author"/> or there is none.</returns>
    public int CountNewestUndoStepsBy(string author)
        => History.CountNewestUndoStepsBy(author);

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

    /// <summary>
    /// Takes note of the run that is open now, so that a change which ends later (a background reload that posts its push) joins that run and no other.
    /// </summary>
    /// <returns>The mark, which <c>PushLevelSettingsChanged</c> of the manager takes.</returns>
    public LegacyRunMark CaptureRun()
        => new(_run);

    internal void Push(List<UndoRedoInstance> instances, LegacyRunMark? mark = null)
    {
        if (_playing > 0)
        {
            RejectedPushCount++;
            s_logger.Warn(
                "A step of {0} instance(s) was pushed while an undo or a redo was playing. It is not recorded: the push would end the redo list that the play is building.",
                instances.Count);

            return;
        }

        // A change that began outside the run that is open now (or in no run) is a step of its own: it is not part of that command.
        if (_run is { } run && run.ThreadId == Environment.CurrentManagedThreadId && (mark is not { } begun || ReferenceEquals(begun.Run, run)))
        {
            run.Steps.Add(instances);
            return;
        }

        Record(new LegacyStepEntry(this, Texts.Describe(instances), [instances], AgentRunOrigin.UndoAuthor));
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
        // What a run or a batch has collected so far belongs to the level that goes away.
        _run?.Steps.Clear();
        _batch?.Steps.Clear();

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

    // Only ExecuteAsync acts on this flag, so it is the one path that keeps the legacy rule. A play that something else starts (a direct History.RedoAsync, a palette of the Toolkit) would
    // leave the half-redone entry on the undo list; the editor registers no such caller, and the flag is reset before every play of this bridge, so it never goes stale.
    internal void EndUndoListAfterPlay()
        => _endUndoListAfterPlay = true;

    internal void BeginPlayback()
        => _playing++;

    internal void EndPlayback()
        => _playing--;

    // The message of a step that the level does not fit goes through the message event of the manager, as it did (a listener of the editor shows it as a warning).
    internal void Warn(string message)
        => _owner.RaiseWarning(message);

    internal void MoveEntry(LegacyStepEntry entry, bool toRedoList)
    {
        _undoEntries.Remove(entry);
        _redoEntries.Remove(entry);
        (toRedoList ? _redoEntries : _undoEntries).Add(entry);

        RaiseStepChanged(entry, toRedoList ? LegacyStepChange.Undone : LegacyStepChange.Redone);
    }

    internal void ForgetEntry(LegacyStepEntry entry)
    {
        _undoEntries.Remove(entry);
        _redoEntries.Remove(entry);

        RaiseStepChanged(entry, LegacyStepChange.Removed);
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
            ForgetEntry(entry);
            throw;
        }
        finally
        {
            EndQuiet();
        }

        RaiseStepChanged(entry, LegacyStepChange.Recorded);
    }

    private void RaiseStepChanged(LegacyStepEntry entry, LegacyStepChange change)
        => StepChanged?.Invoke(this, new LegacyStepEventArgs(entry, change, entry.Description, entry.Author, entry.CommandId, entry.Steps, AgentRunOrigin.UndoAuthor));

    private void EndRun(LegacyRun run)
    {
        // Only the run that is open ends it: a second disposal of an ended run does nothing. (A clear of the editor does not end the run; it only drops what the run collected.)
        if (!ReferenceEquals(_run, run))
            return;

        _run = null;

        if (run.Steps.Count == 0)
            return;

        // A run of a batch gives its pushes to the batch, which records them all as one step when it is kept.
        if (run.Batch is { } batch && ReferenceEquals(batch, _batch))
        {
            batch.Steps.AddRange(run.Steps);
            return;
        }

        RecordStep(run.Title, run.Steps, run.Author, run.CommandId);
    }

    private void RecordStep(string title, List<List<UndoRedoInstance>> steps, string author, string? commandId)
    {
        string trimmed = title.TrimEnd('.', '\u2026').Trim();

        Record(new LegacyStepEntry(this, trimmed.Length == 0 ? Texts.Get("StepEdit") : trimmed, steps, author, commandId));
    }

    // Only the batch that is open ends it, and a batch that was taken back records nothing.
    private void EndBatch(LegacyBatch batch)
    {
        if (!ReferenceEquals(_batch, batch))
            return;

        _batch = null;
        _flowBatch.Value = null;

        if (!batch.IsReverted && batch.Steps.Count > 0)
            RecordStep(batch.Title, batch.Steps, batch.Author, BatchCommandId);
    }

    // The steps of the batch are undone newest first, as an undo of its entry would play them, but no redo is built and no list changes. Nothing is undone over a step that
    // reached the undo list after the batch began.
    private void RevertBatch(LegacyBatch batch)
    {
        if (!ReferenceEquals(_batch, batch) || batch.IsReverted)
            throw new InvalidOperationException("The batch is not open, so it cannot be taken back.");

        if (GetBlockReason() is { } reason)
            throw new CommandUndoRefusedException(reason);

        if (_run is not null || _playing > 0)
            throw new CommandUndoRefusedException(Texts.Get("RunOpen"));

        if (_revision != batch.StartRevision)
            throw new CommandUndoRefusedException(Texts.Format("BatchHistoryMoved", batch.Title));

        List<List<UndoRedoInstance>> steps = batch.Steps;

        if (steps.Count > 0 && !LegacyStepEntry.IsStillValid(steps[^1]))
            throw new CommandUndoRefusedException(Texts.Format("BatchObsolete", batch.Title));

        BeginPlayback();

        try
        {
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                if (i < steps.Count - 1 && !LegacyStepEntry.IsStillValid(steps[i]))
                {
                    batch.IsReverted = true;

                    throw new CommandUndoIncompleteException(Texts.Format("BatchPartlyTakenBack", batch.Title));
                }

                steps[i].ForEach(static item => item.UndoAction?.Invoke());
            }

            batch.IsReverted = true;
        }
        catch (Exception exception) when (exception is not CommandUndoIncompleteException)
        {
            // The level is half way between the states, so no step of the history fits it with certainty: the history ends, as it does when an undo fails.
            batch.IsReverted = true;
            ClearAll();

            string ended = Texts.Format("HistoryEnded", exception.Message);

            _owner.Editor.SendMessage(ended, PopupType.Warning);

            throw new InvalidOperationException(ended, exception);
        }
        finally
        {
            EndPlayback();
        }
    }

    // An undo with an author checks the author of the newest step under the lock of the history, so it never plays a step of another author.
    private async ValueTask<UndoResult> ExecuteAsync(bool redo, string? author, CancellationToken cancellationToken)
    {
        if (GetBlockReason() is { } reason)
        {
            _owner.Editor.SendMessage(reason, PopupType.Warning);

            return new UndoResult(UndoOutcome.Refused, null, reason);
        }

        // The run holds steps that the history does not know yet; an undo now would take a step from underneath them (and the record of the run would end the redo list). A play that is
        // running must not be entered again either: an undo action that pumps messages could deliver a second undo, which would wait for the first one to finish on the thread that holds it.
        if (_run is not null || _batch is not null || _playing > 0)
        {
            string openReason = Texts.Get("RunOpen");

            _owner.Editor.SendMessage(openReason, PopupType.Warning);

            return new UndoResult(UndoOutcome.Refused, null, openReason);
        }

        UndoResult result;

        BeginQuiet();

        try
        {
            // The history has no dispatcher and the steps complete at once, so the await does not leave the thread, and the synchronous members below do not block. The only way for the task
            // to be incomplete is a second undo inside a play, which is refused above.
            _endUndoListAfterPlay = false;

            if (redo)
                result = await History.RedoAsync(cancellationToken);
            else if (author is not null)
                result = await History.UndoIfAuthorAsync(author, cancellationToken);
            else
                result = await History.UndoAsync(cancellationToken);

            if (_endUndoListAfterPlay)
            {
                _endUndoListAfterPlay = false;
                ClearUndo();
            }
        }
        finally
        {
            EndQuiet();
        }

        if (result.Outcome is UndoOutcome.Refused && result.Message is { Length: > 0 } message)
            Warn(message);

        // The Toolkit has ended the history with a barrier (both lists are empty): the user learns it from the editor, and the exception goes on to the caller.
        if (result.Outcome is UndoOutcome.Failed)
            _owner.Editor.SendMessage(Texts.Format("HistoryEnded", result.Exception?.Message ?? string.Empty), PopupType.Warning);

        return result;
    }

    // The members of the legacy manager that return nothing are synchronous: the history has no dispatcher and the steps complete at once, so the wait does not block.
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
        _revision++;
        _owner.RaiseStackChanged();
        StackChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class LegacyRun(LegacyUndoBridge bridge, string title, string author, string? commandId, int threadId, LegacyBatch? batch) : IDisposable
    {
        public string Title { get; } = title;

        public string Author { get; } = author;

        public string? CommandId { get; } = commandId;

        public int ThreadId { get; } = threadId;

        public LegacyBatch? Batch { get; } = batch;

        public List<List<UndoRedoInstance>> Steps { get; } = [];

        public void Dispose()
            => bridge.EndRun(this);
    }

    // The runner of the Toolkit calls both members on the UI thread, in the flow of the batch.
    private sealed class LegacyBatch(LegacyUndoBridge bridge, string title, string author, int startRevision) : ICommandUndoHandle
    {
        public string Title { get; } = title;

        public string Author { get; } = author;

        // The revision of the lists when the batch began; a change since then is a step that the revert would play under.
        public int StartRevision { get; } = startRevision;

        public List<List<UndoRedoInstance>> Steps { get; } = [];

        public bool IsReverted { get; set; }

        public ValueTask RevertAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return ValueTask.FromCanceled(cancellationToken);

            try
            {
                bridge.RevertBatch(this);
            }
            catch (Exception exception)
            {
                return ValueTask.FromException(exception);
            }

            return ValueTask.CompletedTask;
        }

        public void Dispose()
            => bridge.EndBatch(this);
    }
}

/// <summary>
/// Names the run that was open when a change began (<see cref="LegacyUndoBridge.CaptureRun"/>), so that the push of the change joins that run and no other.
/// </summary>
public readonly struct LegacyRunMark
{
    internal LegacyRunMark(object? run)
        => Run = run;

    internal object? Run { get; }
}
