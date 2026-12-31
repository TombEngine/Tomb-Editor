#nullable enable

using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Undo;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Keeps the undo steps of the editor in a history of the Toolkit, and plays them through it: the legacy undo manager (<see cref="EditorUndoManager"/>) is a front of this class, so
/// the commands, the dialogs, the gestures of the mouse and the host commands <c>edit.undo</c> and <c>edit.redo</c> all use one list of steps.
/// </summary>
/// <remarks>
/// <para>
/// <b>What a step is.</b> Every <c>Push</c> of the legacy manager arrives here as a list of undo instances. Outside a command run it becomes an entry of its own (a gesture, a dialog, a panel
/// push exactly as before). Inside a run (<see cref="BeginRun"/>, which the command host calls for every command of the editor) every push of the run joins one entry, so a command is one step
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
/// <b>UI thread only.</b> The bridge is not synchronized and does not marshal: the pushes, the runs, the undo and the redo all belong to the UI thread (as the legacy manager's did), because the
/// undo actions change the level and send messages, and the history has no dispatcher. A push from another thread is not collected by a run and becomes an entry of its own, which is a defense
/// and no supported use. A change that a background task finishes (a resource reload) posts its push to the UI thread, and it joins a run only when it began in that run (<see cref="CaptureRun"/>).
/// </para>
/// <para>
/// <b>While a run is open</b> (a command is between its start and its end, a modal dialog of it included) undo and redo are refused with a reason: the run holds steps that the history does
/// not know yet, and an undo of the older step underneath them would lose the redo entry of the one that the run records next.
/// </para>
/// <para>
/// <b>A held step.</b> Work that can still be given up as a whole keeps its changes in a step that the history does not know yet (<see cref="HeldUndoStep"/>). It is recorded when the work ends, or
/// before the step of anything else that changes the level meanwhile, so the order of the steps stays the one of the changes. It also ends before a save, whose file has its changes, and before an undo
/// block, whose owner counts on what it changed. Undo and redo are refused while it holds something.
/// </para>
/// <para>
/// <b>A failing undo.</b> An action that throws after the play changed something ends the history (the Toolkit records a barrier that empties both lists): the exception goes on and the user is told
/// that the history ended. A failure while the first step of a play is prepared happens before any change; the play is refused and the history stays.
/// </para>
/// </remarks>
public sealed class LegacyUndoBridge
{
    private const int MaxDepth = 1000;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly EditorUndoManager _owner;
    private readonly List<LegacyStepEntry> _undoEntries = [];
    private readonly List<LegacyStepEntry> _redoEntries = [];

    private readonly LevelHistoryLog _log;

    private LegacyRun? _run;
    private HeldUndoStep? _held;
    private int _depth;
    private int _playing;
    private int _quiet;
    private bool _endUndoListAfterPlay;
    private bool _changedWhileQuiet;

    internal LegacyUndoBridge(EditorUndoManager owner, int undoDepth, LegacyUndoTexts texts, LevelHistoryLog log)
    {
        _owner = owner;
        _log = log;
        _depth = Math.Clamp(undoDepth, 1, MaxDepth);
        Texts = texts;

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
    public LegacyUndoTexts Texts { get; }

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
    /// <returns>The group, which records the step when it is disposed; or <see langword="null"/> while a step plays or when a run is open already (the pushes then join the open run).</returns>
    public IDisposable? BeginRun(string title)
        => BeginRun(title, work: null);

    /// <inheritdoc cref="BeginRun(string)"/>
    /// <param name="work">The work of an extension that runs the command, or <see langword="null"/> for a command of the user.</param>
    internal IDisposable? BeginRun(string title, UndoWork? work)
    {
        if (_playing > 0)
            return null;

        if (_run is not null)
        {
            // A command that the host starts from inside another command joins the open run on the same thread. A run that another thread left open, or one that never ended (a handler that
            // awaits for ever), is a defect to find.
            if (_run.ThreadId == Environment.CurrentManagedThreadId)
                s_logger.Debug("The command '{0}' began inside the run of '{1}' and joins it.", title, _run.Title);
            else
                s_logger.Warn("The command '{0}' began while the run of '{1}' is still open on another thread; the run of '{1}' is open since its handler began.", title, _run.Title);

            return null;
        }

        _run = new LegacyRun(this, title, Environment.CurrentManagedThreadId) { Work = work };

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
    /// Undoes the newest step for the extension that made it, and no other step. A refusal is only answered, because the user has not asked for the undo.
    /// </summary>
    /// <param name="author">The id of the extension.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    internal ValueTask<UndoResult> UndoOwnAsync(string author, CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: false, cancellationToken, author);

    /// <summary>
    /// Does the newest undone step again, as <see cref="UndoAsync"/> undoes.
    /// </summary>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public ValueTask<UndoResult> RedoAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(redo: true, cancellationToken);

    /// <summary>
    /// Gets the instances of the step that the next undo plays first, or <see langword="null"/> when there is no step to undo; for a panel that asks whether its last step is still the newest one, and for tests.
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

    /// <summary>Gets the title of the command whose run is open, or <see langword="null"/> when none is.</summary>
    internal string? OpenRunTitle => _run?.Title;

    /// <summary>Gets a value indicating whether a step is being undone or redone.</summary>
    internal bool IsPlaying => _playing > 0;

    /// <summary>
    /// Runs a change as one step: all of it, or nothing when it throws.
    /// </summary>
    /// <param name="title">The title of the step. A step that joins an open run has the title of that run.</param>
    /// <param name="change">The change, on the thread of the caller. No step may be playing.</param>
    /// <param name="owner">
    /// What the change is a part of, such as one run of a command that goes on while the user works, or <see langword="null"/>. The change joins the newest step when that has the same owner and
    /// nothing else came after it: no other step, no undo or redo, and no save. The changes of a <see cref="HeldUndoStep"/> stay in that step, which has to be open.
    /// </param>
    /// <param name="author">The id of the extension that makes the change, or <see langword="null"/> for the user. Changes of two authors do not become one step, except in an open run or a held step, which then has no author.</param>
    /// <returns><see langword="true"/> when the change pushed a step.</returns>
    internal bool RunWhole(string title, Action change, object? owner = null, string? author = null)
    {
        LegacyRun? outer = _run;
        var held = owner as HeldUndoStep;
        var run = new LegacyRun(this, title, Environment.CurrentManagedThreadId, held) { Work = author is null ? null : new UndoWork(author) };

        if (held is { IsOpen: false })
            throw new InvalidOperationException("The step takes no more changes.");

        _run = run;

        try
        {
            change();
        }
        catch
        {
            _run = outer;
            TakeBack(run.Steps);
            throw;
        }

        _run = outer;

        if (held is not null)
            Hold(held, run.Steps, author);
        else if (outer?.ThreadId == run.ThreadId)
            outer.TakeIn(run);
        else
            RecordRun(run, owner);

        return run.Steps.Count > 0;
    }

    /// <summary>Gets a value indicating whether a command is between its start and its end.</summary>
    internal bool IsRunOpen => _run is not null;

    /// <summary>Ends a held step: what it holds becomes the newest step of the history. A step that has ended already stays as it is.</summary>
    /// <param name="step">The step.</param>
    internal void Release(HeldUndoStep step)
    {
        if (End(step) is { Count: > 0 } steps)
            Record(new LegacyStepEntry(this, CreateName(step.Title), steps, author: step.Author));
    }

    /// <summary>
    /// Ends the step that is held, if there is one, because what follows depends on what it changed: a step of something else, a save, or a window that blocks undo. A change of the step itself does not
    /// end it.
    /// </summary>
    internal void ReleaseHeld()
    {
        if (_held is { } held && _run?.Held != held)
            Release(held);
    }

    /// <summary>Ends a held step and takes back what it holds, so the level and the history are as before it.</summary>
    /// <param name="step">The step.</param>
    /// <returns><see langword="false"/> when the step has ended already, so its changes stay.</returns>
    internal bool TakeBack(HeldUndoStep step)
    {
        if (End(step) is not { } steps)
            return false;

        TakeBack(steps);

        return true;
    }

    private List<List<UndoRedoInstance>>? End(HeldUndoStep step)
    {
        if (_held == step)
            _held = null;

        return step.End();
    }

    internal string? GetBlockReason()
    {
        string? reason = _owner.CurrentBlockReason;

        return reason is null ? null : string.IsNullOrWhiteSpace(reason) ? Texts.Get("Blocked") : reason;
    }

    /// <summary>Tells why nothing can be undone while a step is made or played.</summary>
    /// <returns>The reason for the user, or <see langword="null"/>.</returns>
    internal string? GetOpenReason()
    {
        if (_run is not null || _playing > 0)
            return Texts.Get("RunOpen");

        return _held is { } held ? Texts.Format("StepHeld", CreateName(held.Title)) : null;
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

        // The step of something else comes after what is held. The changes of the held step itself are in a run of their own.
        ReleaseHeld();

        // A change that began outside the run that is open now (or in no run) is a step of its own: it is not part of that command.
        if (_run is { } run && run.ThreadId == Environment.CurrentManagedThreadId && (mark is not { } begun || ReferenceEquals(begun.Run, run)))
        {
            run.Steps.Add(instances);
            return;
        }

        // What a command of an extension goes on with in the background is its work too.
        if (mark?.Run is LegacyRun { Work: not null } ended)
        {
            RecordRun(new LegacyRun(this, ended.Title, ended.ThreadId) { Work = ended.Work, Steps = { instances } });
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
        // What a run or a held step has collected so far belongs to the level that goes away.
        _run?.Steps.Clear();

        if (_held is { } held)
            End(held);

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
    // leave the half-redone entry on the undo list; the program has no such caller, and the flag is reset before every play of this bridge, so it never goes stale.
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
        _log.Add(toRedoList ? LevelHistoryKind.Undone : LevelHistoryKind.Redone, entry.Description, entry.FindRooms());
    }

    internal void ForgetEntry(LegacyStepEntry entry)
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
            _log.Add(LevelHistoryKind.Changed, entry.Description, entry.FindRooms());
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
    }

    private void Hold(HeldUndoStep held, List<List<UndoRedoInstance>> steps, string? author)
    {
        if (steps.Count == 0)
            return;

        if (_held is { } other && other != held)
            Release(other);

        held.Add(steps, author);
        _held = held;
    }

    private void EndRun(LegacyRun run)
    {
        // Only the run that is open ends it: a second disposal of an ended run does nothing. (A clear of the editor does not end the run; it only drops what the run collected.)
        if (!ReferenceEquals(_run, run))
            return;

        _run = null;
        RecordRun(run);
    }

    // The history refuses when something waits to be redone. It does not know the saves of the editor: a change that joined a saved step would be missing in the notes since the save.
    private bool TryJoinNewest(List<List<UndoRedoInstance>> steps, object owner, string? author)
    {
        if (steps.Count == 0 || _undoEntries is not [.., var newest] || newest.Owner != owner || newest.Author != author || _log.EndsWithSave)
            return false;

        BeginQuiet();

        try
        {
            if (!History.TryAmendNewest(newest))
                return false;

            newest.Extend(steps);
            _log.AddRooms(LegacyStepEntry.FindRooms(steps));
            _changedWhileQuiet = true;

            return true;
        }
        finally
        {
            EndQuiet();
        }
    }

    private void RecordRun(LegacyRun run, object? owner = null)
    {
        owner ??= run.Work?.Owner;

        if (run.Steps.Count > 0 && (owner is null || !TryJoinNewest(run.Steps, owner, run.Author)))
            Record(new LegacyStepEntry(this, CreateName(run.Work?.Title ?? run.Title), run.Steps, owner, run.Author));
    }

    // The dots of a title announce a window, which is nothing for a list of steps.
    private string CreateName(string title)
    {
        string name = title.TrimEnd('.', '\u2026').Trim();

        return name.Length == 0 ? Texts.Get("StepEdit") : name;
    }

    // One action that throws does not keep the others from running, but what it was to restore is lost: the older steps of the history may not fit the level any more.
    private void TakeBack(List<List<UndoRedoInstance>> steps)
    {
        Exception? failure = null;

        BeginPlayback();

        try
        {
            foreach (UndoRedoInstance instance in steps.AsEnumerable().Reverse().SelectMany(static step => step))
            {
                try
                {
                    instance.UndoAction?.Invoke();
                }
                catch (Exception exception)
                {
                    s_logger.Error(exception, "A part of a change that failed could not be taken back.");
                    failure ??= exception;
                }
            }
        }
        finally
        {
            EndPlayback();
        }

        if (failure is null)
            return;

        ClearAll();
        _owner.ShowWarning(Texts.Format("HistoryEnded", failure.Message));
    }

    private async ValueTask<UndoResult> ExecuteAsync(bool redo, CancellationToken cancellationToken, string? author = null)
    {
        if (GetBlockReason() is { } reason)
        {
            if (author is null)
                _owner.ShowWarning(reason);

            return new UndoResult(UndoOutcome.Refused, null, reason);
        }

        // The run holds steps that the history does not know yet; an undo now would take a step from underneath them (and the record of the run would end the redo list). A play that is
        // running must not be entered again either: an undo action that pumps messages could deliver a second undo, which would wait for the first one to finish on the thread that holds it.
        if (GetOpenReason() is { } openReason)
        {
            if (author is null)
                _owner.ShowWarning(openReason);

            return new UndoResult(UndoOutcome.Refused, null, openReason);
        }

        UndoResult result;

        BeginQuiet();

        try
        {
            // The history has no dispatcher and the steps complete at once, so the await does not leave the thread, and the synchronous members below do not block. The only way for the task
            // to be incomplete is a second undo inside a play, which is refused above.
            _endUndoListAfterPlay = false;

            result = redo ? await History.RedoAsync(cancellationToken)
                : author is null ? await History.UndoAsync(cancellationToken)
                : await History.UndoIfAuthorAsync(author, cancellationToken);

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

        if (author is null && result.Outcome is UndoOutcome.Refused && result.Message is { Length: > 0 } message)
            Warn(message);

        // The Toolkit has ended the history with a barrier (both lists are empty): the user learns it from the editor, and the exception goes on to the caller.
        if (result.Outcome is UndoOutcome.Failed)
            _owner.ShowWarning(Texts.Format("HistoryEnded", result.Exception?.Message ?? string.Empty));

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
        _owner.RaiseStackChanged();
        StackChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class LegacyRun(LegacyUndoBridge bridge, string title, int threadId, HeldUndoStep? held = null) : IDisposable
    {
        private bool _hasOthers;

        public HeldUndoStep? Held { get; } = held;

        public string Title { get; } = title;

        public int ThreadId { get; } = threadId;

        public List<List<UndoRedoInstance>> Steps { get; } = [];

        /// <summary>Gets the work of an extension that the run is a part of, or <see langword="null"/>.</summary>
        public UndoWork? Work { get; init; }

        /// <summary>Gets the id of the extension that made all the changes, or <see langword="null"/> when there is no such one.</summary>
        public string? Author => _hasOthers ? null : Work?.Author;

        public void TakeIn(LegacyRun inner)
        {
            Steps.AddRange(inner.Steps);
            _hasOthers |= inner.Steps.Count > 0 && inner.Author != Author;
        }

        public void Dispose()
            => bridge.EndRun(this);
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
