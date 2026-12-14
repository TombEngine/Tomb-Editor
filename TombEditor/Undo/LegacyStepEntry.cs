#nullable enable

using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// One entry of the history that holds what the legacy undo manager held: the steps (lists of <see cref="UndoRedoInstance"/>) that one command run or one gesture pushed.
/// </summary>
/// <remarks>
/// <para>
/// The entry plays its steps exactly as the legacy manager played one step: the validity of a step is asked before the step changes anything, the redo instances are built before the
/// undo actions run (so a redo captures the state before the undo), and the undo actions run in the order of the list. A run that pushed several steps keeps them apart, because the
/// legacy manager undid them one at a time, newest first: an undo plays the steps from the newest to the oldest, and a redo from the oldest to the newest.
/// </para>
/// <para>
/// After a play the entry holds the steps of the opposite direction (the legacy manager moved them to the other stack), so the same object serves undo and redo again and again. A step
/// that is not valid any more when its turn comes ends the play: the older steps of the run are dropped with the message of the legacy manager, as it dropped the step that was invalid.
/// </para>
/// </remarks>
internal sealed class LegacyStepEntry : IUndoEntry, IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly LegacyUndoBridge _bridge;
    private List<List<UndoRedoInstance>> _steps;
    private int _skippedDisposals;

    // The answer of the last undo: whether a step that played had no instance to build its redo from. The history reads CanRedo after the undo has returned, so it has to know.
    private bool? _lostCounterOnUndo;

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyStepEntry"/> class.
    /// </summary>
    /// <param name="bridge">The bridge that holds the history of the entry.</param>
    /// <param name="description">The text of the step, which the menu shows as "Undo" and this text.</param>
    /// <param name="steps">The steps, oldest first.</param>
    public LegacyStepEntry(LegacyUndoBridge bridge, string description, List<List<UndoRedoInstance>> steps)
    {
        _bridge = bridge;
        Description = description;
        _steps = steps;
    }

    /// <inheritdoc />
    public string Description { get; }

    /// <inheritdoc />
    public long EstimatedBytes => 0;

    /// <summary>
    /// Gets the instances of the step that plays first on an undo (the newest one), or <see langword="null"/> when the entry holds none.
    /// </summary>
    public IReadOnlyList<UndoRedoInstance>? NewestStep
        => _steps.Count == 0 ? null : _steps[^1];

    /// <summary>
    /// Gets a value indicating whether the steps that the entry holds can be played and then played back: every step has an instance that knows how to go back. It is the rule of the icon
    /// of an irreversible undo (the step that an undo would take has no way back), asked before the play.
    /// </summary>
    public bool IsReversible
        => _steps.Count > 0 && _steps.All(static step => step.Any(static item => item.RedoInstance is not null));

    /// <summary>
    /// Gets a value indicating whether the entry can be done again. The history asks it for an undo, before and after the play: before, it is <see cref="IsReversible"/>; after, it is
    /// whether the play built a redo step for every step that it played, because a step with none ended the redo list of the legacy manager, and the history does the same with an entry
    /// that answers <see langword="false"/> (it drops the entry and the redo list).
    /// </summary>
    public bool CanRedo
        => _lostCounterOnUndo is { } lost ? !lost && _steps.Count > 0 : IsReversible;

    /// <inheritdoc />
    public ValueTask<UndoReadiness> CheckUndoAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Check(undo: true));

    /// <inheritdoc />
    public ValueTask<UndoReadiness> CheckRedoAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Check(undo: false));

    /// <inheritdoc />
    public ValueTask UndoAsync(CancellationToken cancellationToken)
    {
        Play(undo: true);

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask RedoAsync(CancellationToken cancellationToken)
    {
        Play(undo: false);

        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Tells the bridge that the entry left the history, unless the bridge itself moved it to another history.
    /// </summary>
    public void Dispose()
    {
        if (_skippedDisposals > 0)
        {
            _skippedDisposals--;
            return;
        }

        _bridge.ForgetEntry(this);
    }

    /// <summary>
    /// Makes the next disposal of the entry do nothing, for the move of the entry to another history, whose removal of the old history disposes it.
    /// </summary>
    public void SkipNextDisposal()
        => _skippedDisposals++;

    // An undo asks the newest step, a redo the oldest: the step that plays first. The older steps of a run are asked when their turn comes, because their validity may depend on
    // the steps that played before them (a room that an earlier undo brings back).
    private UndoReadiness Check(bool undo)
    {
        if (_bridge.GetBlockReason() is { } reason)
            return UndoReadiness.Blocked(reason);

        // A play that built no step (every step had no way back) leaves nothing to play, which is the end of the entry.
        if (_steps.Count == 0)
            return UndoReadiness.Obsolete(_bridge.Texts.Get(undo ? "UndoIgnored" : "RedoIgnored"));

        var first = undo ? _steps[^1] : _steps[0];

        return IsValid(first) ? UndoReadiness.Ready : UndoReadiness.Obsolete(_bridge.Texts.Get(undo ? "UndoIgnored" : "RedoIgnored"));
    }

    private void Play(bool undo)
    {
        List<List<UndoRedoInstance>> order = undo ? [.. _steps.AsEnumerable().Reverse()] : [.. _steps];
        List<List<UndoRedoInstance>> produced = [];
        bool lostCounter = false;

        _bridge.BeginPlayback();

        try
        {
            for (int i = 0; i < order.Count; i++)
            {
                var step = order[i];

                if (i > 0 && !IsValid(step))
                {
                    _bridge.Warn(_bridge.Texts.Get(undo ? "UndoIgnored" : "RedoIgnored"));
                    break;
                }

                // The instances of the other direction are built before any action of the step runs, so they capture the state that the action is about to change.
                var counter = BuildCounter(step, isFirst: i == 0);

                if (counter.Count > 0)
                    produced.Add(counter);
                else
                    lostCounter = true;

                step.ForEach(static item => item.UndoAction?.Invoke());
            }
        }
        finally
        {
            _bridge.EndPlayback();
        }

        if (undo)
            produced.Reverse();

        _steps = produced;
        _lostCounterOnUndo = undo ? lostCounter : null;
        _bridge.MoveEntry(this, toRedoList: undo);
    }

    // The first step is built before anything has changed, so a failure there refuses the play and the history stays as it was (the history keeps an entry that refuses before its first
    // change). A failure in a later step comes after the changes of the earlier ones, and the history ends: the exception goes on.
    private List<UndoRedoInstance> BuildCounter(List<UndoRedoInstance> step, bool isFirst)
    {
        try
        {
            return step.Where(static item => item.RedoInstance is not null).Select(static item => item.RedoInstance()).ToList();
        }
        catch (Exception exception) when (isFirst && exception is not OperationCanceledException)
        {
            s_logger.Error(exception, "The step could not be prepared for the other direction, so it was not played.");

            throw new UndoRefusedException(UndoReadiness.Blocked(_bridge.Texts.Format("CounterFailed", exception.Message)));
        }
    }

    private static bool IsValid(List<UndoRedoInstance> step)
        => step.All(static item => item.Valid is null || item.Valid());
}
