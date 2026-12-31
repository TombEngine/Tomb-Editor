#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Threading;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Applies the edits of one extension to the destination wad.
/// </summary>
/// <param name="extension">The extension, whose name the undo list shows.</param>
/// <param name="workspace">The open wads.</param>
/// <param name="wads">Knows the revision of the wad.</param>
/// <param name="content">Finds and copies objects.</param>
/// <param name="text">The texts of WadTool.</param>
/// <param name="notices">Tells the extensions of the change, and this one that it is its own.</param>
/// <param name="runs">Knows the command that an edit comes from.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class WadEdits(
    ExtensionManifest extension,
    IWadWorkspace workspace,
    IOpenWads wads,
    WadContentService content,
    ILocalizationService text,
    ExtensionNotices notices,
    ExtensionRuns runs,
    IUiDispatcher? dispatcher = null) : IWadEdits
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public Task<WadEditOutcome> ApplyAsync(WadEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync((destination, run) => Apply(edit, destination, run), edit.ExpectedRevision, cancellationToken);
    }

    /// <inheritdoc />
    public Task<WadEditOutcome> CheckAsync(WadEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync((_, _) => Try(edit, plan => new WadEditOutcome(plan.IsChange() ? OutcomeKind.Done : OutcomeKind.Unchanged, GetRevision()) { Copied = plan.Copied, Warnings = plan.Warnings }), edit.ExpectedRevision, cancellationToken);
    }

    /// <inheritdoc />
    public Task RunGroupAsync(string title, Func<Task> work)
        => runs.RunGroupAsync(title, extension.Id, workspace.Destination, work);

    /// <inheritdoc />
    public Task<IReadOnlyList<UndoStep>> ReadUndoStepsAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => workspace.Destination is { } destination ? OwnUndoSteps.Read(WadHistory.Of(destination).History, extension.Id) : [], cancellationToken);

    /// <inheritdoc />
    public Task<WadEditOutcome> UndoOwnAsync(long? expectedRevision = null, CancellationToken cancellationToken = default)
        => CallAsync((destination, _) => UndoOwn(destination), expectedRevision, cancellationToken);

    private Task<WadEditOutcome> CallAsync(Func<WadSession, ExtensionRun?, WadEditOutcome> call, long? expectedRevision, CancellationToken cancellationToken)
    {
        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        return dispatcher.RunOnUiThreadAsync(() => Call(call, expectedRevision, run), cancellationToken);
    }

    private WadEditOutcome Call(Func<WadSession, ExtensionRun?, WadEditOutcome> call, long? expectedRevision, ExtensionRun? run)
    {
        if (workspace.Destination is not { } destination)
            return Refuse(RefusalKind.NothingOpen, "NoDestinationWad");

        if (run?.CanChange(destination) == false)
            return Refuse(RefusalKind.NothingOpen, "ExtensionEditOtherWad");

        if (WadHistory.Of(destination).IsRecording)
            return Refuse(RefusalKind.Busy, "ExtensionEditRunning");

        // A window over the main window works with objects of the wad and puts them back when it closes.
        if (WadEditorSessions.Of(destination).Sessions.Count > 0 || ComponentDispatcher.IsThreadModal)
            return Refuse(RefusalKind.Busy, "ExtensionEditWindowOpen");

        if (expectedRevision is { } expected && expected != GetRevision())
            return Refuse(RefusalKind.Changed, "ExtensionEditWadChanged");

        return call(destination, run);
    }

    private WadEditOutcome UndoOwn(WadSession destination)
    {
        // The history has no dispatcher and its steps complete at once.
        UndoResult result = notices.ChangeAs(extension.Id, () => WadHistory.Of(destination).UndoOwnAsync(extension.Id).AsTask()).GetAwaiter().GetResult();

        return OwnUndoSteps.GetRefusal(result, text["~WadToolCommands.ExtensionEditNotOwnStep"], message => text.Format("~WadToolCommands.ExtensionEditFailed", message)) is { } refused
            ? CreateRefused(refused.Kind, refused.Reason)
            : new WadEditOutcome(OutcomeKind.Done, GetRevision());
    }

    private WadEditOutcome Apply(WadEdit edit, WadSession destination, ExtensionRun? run)
    {
        MainSelection? selection = workspace.MainSelection is { WadArea: WadArea.Destination } selected ? selected : null;

        return Try(edit, plan =>
        {
            // The title of a command is one that the user knows. Any other one needs the name of the extension.
            string title = run is { IsGroup: false } ? run.Title : extension.Name + ": " + (run?.Title ?? edit.Title);
            bool isChanged = notices.ChangeAs(extension.Id, () => WadHistory.Of(destination).RunWhole(title, plan.Apply, () => Announce(plan), plan.ChangedMeshes, plan.ChangedParts, run, run?.ExtensionId ?? extension.Id));

            return new WadEditOutcome(isChanged ? OutcomeKind.Done : OutcomeKind.Unchanged, GetRevision()) { Copied = plan.Copied, Warnings = plan.Warnings };
        });

        void Announce(WadEditPlan plan)
        {
            if (selection?.Id is { } before)
                workspace.MainSelection = plan.Follow(before) is { } id && destination.Wad.Contains(id) ? new MainSelection { WadArea = WadArea.Destination, Id = id } : null;

            WadDocumentState.Of(destination).NotifyChanged();
        }
    }

    private WadEditOutcome Try(WadEdit edit, Func<WadEditPlan, WadEditOutcome> use)
    {
        try
        {
            if (edit.Changes.OfType<CopyObjects>().Any(change => !wads.IsOpen(change.From)))
                return Refuse(RefusalKind.NothingOpen, "ExtensionEditNoSource");

            return use(new WadEditPlan(edit.Changes, extension, content, text));
        }
        catch (WadEditRefusedException exception)
        {
            return CreateRefused(RefusalKind.NotPossible, exception.Message) with { RefusedChange = exception.Change };
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The edit '{0}' of an extension failed.", edit.Title);

            return CreateRefused(RefusalKind.Failed, text.Format("~WadToolCommands.ExtensionEditFailed", exception.Message));
        }
    }

    private long GetRevision()
        => wads.GetRevision(WadPlace.Destination);

    private WadEditOutcome Refuse(RefusalKind kind, string reason)
        => CreateRefused(kind, text["~WadToolCommands." + reason]);

    private WadEditOutcome CreateRefused(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused, GetRevision()) { Refusal = kind, Reason = reason };
}
