#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Applies the edits of one extension to the open level.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="sessions">Gives the open level.</param>
/// <param name="level">Knows the revision of the level.</param>
/// <param name="ids">Numbers the objects.</param>
/// <param name="check">Checks an edit.</param>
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

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<LevelEditOutcome>(cancellationToken);

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        // What a cancelled stroke goes on with must not come after the cancel.
        if (run?.Owner is RunningStroke { IsCancelled: true } cancelled)
            return Task.FromCanceled<LevelEditOutcome>(cancelled.CancellationToken);

        return dispatcher is null ? Task.FromResult(Apply(edit, run)) : dispatcher.InvokeAsync(() => Apply(edit, run), cancellationToken);
    }

    private LevelEditOutcome Apply(LevelEdit edit, ExtensionRun? run)
    {
        // What a stroke has left behind when it ended is an edit like any other.
        RunningStroke? stroke = run?.Owner is RunningStroke { IsEnded: false } running ? running : null;

        stroke?.CancellationToken.ThrowIfCancellationRequested();

        if (GetRefusal(edit, run, stroke) is { } refusal)
            return CreateRefusal(refusal.Kind, refusal.Reason);

        try
        {
            LevelEditPlan plan = check.Value.Check(edit, extension);

            if (!notices.ChangeAs(extension.Id, () => Run(run?.Title ?? edit.Title, plan, stroke?.Step ?? (object?)run)))
                return new LevelEditOutcome(OutcomeKind.Unchanged, level.Revision) { MissingFaces = plan.MissingFaces };

            return new LevelEditOutcome(OutcomeKind.Done, level.Revision)
            {
                Added = [.. plan.Added.Values.Select(ids.GetId)],
                AddedRooms = [.. plan.AddedRooms.Values.Select(ids.GetId)],
                Copied = plan.Copied,
                AlsoDeleted = plan.AlsoDeleted,
                MissingFaces = plan.MissingFaces
            };
        }
        catch (LevelEditRefusedException exception)
        {
            return CreateRefusal(RefusalKind.NotPossible, exception.Message) with { RefusedChange = exception.Change };
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The edit '{0}' of an extension failed.", edit.Title);

            return CreateRefusal(RefusalKind.Failed, refusals.Describe("Failed", exception.Message));
        }
    }

    // The new rooms and objects have their ids while the steps run, and lose them when these fail.
    private bool Run(string title, LevelEditPlan plan, object? owner)
    {
        foreach ((object target, long number) in plan.NewNumbers)
            ids.Give(target, number);

        try
        {
            return steps.Value.Run(title, plan, owner);
        }
        catch
        {
            foreach ((object target, long number) in plan.NewNumbers)
                ids.TakeBack(target, number);

            throw;
        }
    }

    private (RefusalKind Kind, string Reason)? GetRefusal(LevelEdit edit, ExtensionRun? run, RunningStroke? stroke)
    {
        if (sessions.Current is null)
            return (RefusalKind.NothingOpen, refusals.Describe("NoLevel"));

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

        return edit.ExpectedRevision is { } expected && expected != level.Revision ? (RefusalKind.Changed, refusals.Describe("LevelChanged")) : null;
    }

    private LevelEditOutcome CreateRefusal(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused, level.Revision) { Refusal = kind, Reason = reason };
}
