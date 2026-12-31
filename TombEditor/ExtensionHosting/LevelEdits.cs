#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Applies the edits of one extension to the open level.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="sessions">Gives the open level.</param>
/// <param name="level">Knows the revision of the level.</param>
/// <param name="ids">Numbers the objects.</param>
/// <param name="check">Checks an edit.</param>
/// <param name="preview">Tells whether an edit would change something.</param>
/// <param name="steps">Makes the changes.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="user">Tells what the user is in the middle of.</param>
/// <param name="refusals">Says why an edit is refused.</param>
/// <param name="runs">Knows the command that an edit comes from.</param>
/// <param name="strokes">Knows whether the user is drawing with a tool of an extension.</param>
/// <param name="notices">Tells the extensions of the change, and this one that it is its own.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class LevelEdits(
    ExtensionManifest extension,
    ILevelSessionHost sessions,
    IOpenLevel level,
    LevelIds ids,
    ICurrent<LevelEditCheck> check,
    ICurrent<LevelEditPreview> preview,
    ICurrent<LevelEditSteps> steps,
    ICurrent<EditorUndoManager> history,
    IUserActivity user,
    LevelEditRefusals refusals,
    ExtensionRuns runs,
    ToolStrokes strokes,
    ExtensionNotices notices,
    IUiDispatcher? dispatcher = null) : ILevelEdits
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public Task<LevelEditOutcome> ApplyAsync(LevelEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync(edit, (run, stroke, loads) => Apply(edit, run, stroke, loads), cancellationToken);
    }

    /// <inheritdoc />
    public Task<LevelEditOutcome> CheckAsync(LevelEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync(edit, (run, stroke, loads) => Check(edit, run, stroke, loads), cancellationToken);
    }

    /// <inheritdoc />
    public Task RunGroupAsync(string title, Func<Task> work)
        => runs.RunGroupAsync(title, extension.Id, sessions.Current, work);

    /// <inheritdoc />
    public Task<IReadOnlyList<UndoStep>> ReadUndoStepsAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is null ? [] : OwnUndoSteps.Read(history.Value.Bridge.History, extension.Id), cancellationToken);

    /// <inheritdoc />
    public Task<LevelEditOutcome> UndoOwnAsync(long? expectedRevision = null, CancellationToken cancellationToken = default)
        => CallAsync((run, stroke) => UndoOwn(expectedRevision, run, stroke), cancellationToken);

    // An edit without files of its own is made at once. The others read them first, unless the edit is refused already. The user works on while they are read, so the edit is made only with files that are
    // still the right ones for the level as it is then; the others are read again.
    private async Task<LevelEditOutcome> CallAsync(LevelEdit edit, Func<ExtensionRun?, RunningStroke?, LevelFileLoads?, LevelEditOutcome> call, CancellationToken cancellationToken)
    {
        LevelFileLoads? loads = null;

        while (true)
        {
            LevelFileLoads? missing = null;

            LevelEditOutcome outcome = await CallAsync((run, stroke) =>
            {
                if (GetRefusal(edit.ExpectedRevision, run, stroke) is { } refusal)
                    return CreateRefusal(refusal.Kind, refusal.Reason);

                Level current = sessions.Current!.Level;

                if (loads?.IsFor(current) == false)
                    return CreateRefusal(RefusalKind.NothingOpen, refusals.Describe("GroupOfOtherLevel"));

                LevelFileLoads? needed;

                try
                {
                    needed = LevelFileLoads.Find(edit, current, loads);
                }
                catch (Exception exception)
                {
                    return CreateFailure(edit, exception);
                }

                if (needed is null || needed == loads)
                    return call(run, stroke, needed);

                missing = needed;

                return new LevelEditOutcome(OutcomeKind.Unchanged, level.Revision);
            }, cancellationToken).ConfigureAwait(false);

            if (missing is null)
                return outcome;

            if (dispatcher is null)
                missing.Load();
            else
                await Task.Run(missing.Load, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);

            loads = missing;
        }
    }

    private Task<LevelEditOutcome> CallAsync(Func<ExtensionRun?, RunningStroke?, LevelEditOutcome> call, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<LevelEditOutcome>(cancellationToken);

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        // What a cancelled stroke goes on with must not come after the cancel.
        if (run?.Owner is RunningStroke { IsCancelled: true } cancelled)
            return Task.FromCanceled<LevelEditOutcome>(cancelled.CancellationToken);

        return dispatcher is null ? Task.FromResult(CallNow()) : dispatcher.InvokeAsync(CallNow, cancellationToken);

        LevelEditOutcome CallNow()
        {
            // What a stroke has left behind when it ended is an edit like any other.
            RunningStroke? stroke = run?.Owner is RunningStroke { IsEnded: false } running ? running : null;

            stroke?.CancellationToken.ThrowIfCancellationRequested();

            return call(run, stroke);
        }
    }

    private LevelEditOutcome Apply(LevelEdit edit, ExtensionRun? run, RunningStroke? stroke, LevelFileLoads? loads)
        => Try(edit, run, stroke, loads, plan =>
        {
            if (!notices.ChangeAs(extension.Id, () => Run(run?.Title ?? edit.Title, plan, stroke?.Step ?? (object?)run, run?.ExtensionId ?? extension.Id)))
                return new LevelEditOutcome(OutcomeKind.Unchanged, level.Revision) { MissingFaces = plan.MissingFaces };

            return new LevelEditOutcome(OutcomeKind.Done, level.Revision)
            {
                Added = [.. plan.Added.Values.Concat(plan.Piece?.Added ?? []).Select(ids.GetId)],
                AddedRooms = [.. plan.AddedRooms.Values.Select(ids.GetId)],
                Copied = plan.Copied,
                AlsoDeleted = plan.AlsoDeleted,
                MissingFaces = plan.MissingFaces
            };
        });

    private LevelEditOutcome Check(LevelEdit edit, ExtensionRun? run, RunningStroke? stroke, LevelFileLoads? loads)
        => Try(edit, run, stroke, loads, plan => new LevelEditOutcome(preview.Value.IsChange(plan) ? OutcomeKind.Done : OutcomeKind.Unchanged, level.Revision));

    private LevelEditOutcome UndoOwn(long? expectedRevision, ExtensionRun? run, RunningStroke? stroke)
    {
        if (GetRefusal(expectedRevision, run, stroke) is { } refusal)
            return CreateRefusal(refusal.Kind, refusal.Reason);

        LegacyUndoBridge bridge = history.Value.Bridge;

        if (bridge.GetOpenReason() is { } reason)
            return CreateRefusal(RefusalKind.Busy, reason);

        // The history has no dispatcher and its steps complete at once.
        UndoResult result = notices.ChangeAs(extension.Id, () => bridge.UndoOwnAsync(extension.Id).AsTask()).GetAwaiter().GetResult();

        return OwnUndoSteps.GetRefusal(result, refusals.Describe("NotOwnStep"), message => refusals.Describe("Failed", message)) is { } refused
            ? CreateRefusal(refused.Kind, refused.Reason)
            : new LevelEditOutcome(OutcomeKind.Done, level.Revision);
    }

    private LevelEditOutcome Try(LevelEdit edit, ExtensionRun? run, RunningStroke? stroke, LevelFileLoads? loads, Func<LevelEditPlan, LevelEditOutcome> use)
    {
        if (GetRefusal(edit.ExpectedRevision, run, stroke) is { } refusal)
            return CreateRefusal(refusal.Kind, refusal.Reason);

        try
        {
            return use(check.Value.Check(edit, extension, loads));
        }
        catch (LevelEditRefusedException exception)
        {
            return CreateRefusal(RefusalKind.NotPossible, exception.Message) with { RefusedChange = exception.Change };
        }
        catch (Exception exception)
        {
            return CreateFailure(edit, exception);
        }
    }

    private LevelEditOutcome CreateFailure(LevelEdit edit, Exception exception)
    {
        s_logger.Error(exception, "The edit '{0}' of an extension failed.", edit.Title);

        return CreateRefusal(RefusalKind.Failed, refusals.Describe("Failed", exception.Message));
    }

    // The new rooms and objects have their ids while the steps run, and lose them when these fail.
    private bool Run(string title, LevelEditPlan plan, object? owner, string author)
    {
        foreach ((object target, long number) in plan.NewNumbers)
            ids.Give(target, number);

        try
        {
            return steps.Value.Run(title, plan, owner, author);
        }
        catch
        {
            foreach ((object target, long number) in plan.NewNumbers)
                ids.TakeBack(target, number);

            throw;
        }
    }

    private (RefusalKind Kind, string Reason)? GetRefusal(long? expectedRevision, ExtensionRun? run, RunningStroke? stroke)
    {
        if (sessions.Current is not { } session)
            return (RefusalKind.NothingOpen, refusals.Describe("NoLevel"));

        if (run?.CanChange(session) == false)
            return (RefusalKind.NothingOpen, refusals.Describe("GroupOfOtherLevel"));

        if (run is { IsReadOnly: true })
            return (RefusalKind.NotPossible, refusals.Describe("BeforeBuild"));

        if (user.IsWindowOpen)
            return (RefusalKind.Busy, refusals.Describe("WindowOpen"));

        // A stroke changes the level while its tool is held. The work that is left after the release may go on while the user moves the camera.
        if (stroke is null ? user.IsDragging : user.IsDraggingWithLeftButton && !strokes.IsHeld)
            return (RefusalKind.Busy, refusals.Describe("Dragging"));

        LegacyUndoBridge bridge = history.Value.Bridge;

        if (bridge.IsPlaying)
            return (RefusalKind.Busy, refusals.Describe("UndoPlaying"));

        if (bridge.GetBlockReason() is { } reason)
            return (RefusalKind.Busy, reason);

        // A step cannot take in what the user or a command has done after it began.
        if (stroke is { Step.IsOpen: false })
            return (RefusalKind.NotPossible, refusals.Describe("StrokeOverlaid"));

        if (stroke is not null && bridge.OpenRunTitle is { } title)
            return (RefusalKind.Busy, refusals.Describe("CommandRunning", title));

        return expectedRevision is { } expected && expected != level.Revision ? (RefusalKind.Changed, refusals.Describe("LevelChanged")) : null;
    }

    private LevelEditOutcome CreateRefusal(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused, level.Revision) { Refusal = kind, Reason = reason };
}
