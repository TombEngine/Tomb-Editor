#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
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
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
/// <param name="runs">Knows the command that an edit comes from, or <see langword="null"/> when no edit comes from one.</param>
internal sealed class WadEdits(
    ExtensionManifest extension,
    IWadWorkspace workspace,
    IOpenWads wads,
    WadContentService content,
    ILocalizationService text,
    ExtensionNotices notices,
    IUiDispatcher? dispatcher = null,
    ExtensionRuns? runs = null) : IWadEdits
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public Task<WadEditOutcome> ApplyAsync(WadEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs?.Current;

        return dispatcher.RunOnUiThreadAsync(() => Apply(edit, run), cancellationToken);
    }

    private WadEditOutcome Apply(WadEdit edit, ExtensionRun? run)
    {
        if (workspace.Destination is not { } destination)
            return Refuse(RefusalKind.NothingOpen, "NoDestinationWad");

        WadHistory history = WadHistory.Of(destination);

        if (history.IsRecording)
            return Refuse(RefusalKind.Busy, "ExtensionEditRunning");

        // A window over the main window works with objects of the wad and puts them back when it closes.
        if (WadEditorSessions.Of(destination).Sessions.Count > 0 || ComponentDispatcher.IsThreadModal)
            return Refuse(RefusalKind.Busy, "ExtensionEditWindowOpen");

        if (edit.ExpectedRevision is { } expected && expected != GetRevision())
            return Refuse(RefusalKind.Changed, "ExtensionEditWadChanged");

        MainSelection? selection = workspace.MainSelection is { WadArea: WadArea.Destination } selected ? selected : null;

        try
        {
            if (edit.Changes.OfType<CopyObjects>().Any(change => !wads.IsOpen(change.From)))
                return Refuse(RefusalKind.NothingOpen, "ExtensionEditNoSource");

            var plan = new WadEditPlan(edit.Changes, extension, content, text);
            string title = run?.Title ?? extension.Name + ": " + edit.Title;
            bool isChanged = notices.ChangeAs(extension.Id, () => history.RunWhole(title, plan.Apply, () => Announce(plan), plan.Lit, WadMeshParts.Lighting, run));

            return new WadEditOutcome(isChanged ? OutcomeKind.Done : OutcomeKind.Unchanged, GetRevision()) { Copied = plan.Copied };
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

        void Announce(WadEditPlan plan)
        {
            if (selection?.Id is { } before)
                workspace.MainSelection = plan.Follow(before) is { } id && destination.Wad.Contains(id) ? new MainSelection { WadArea = WadArea.Destination, Id = id } : null;

            WadDocumentState.Of(destination).NotifyChanged();
        }
    }

    private long GetRevision()
        => wads.GetRevision(WadPlace.Destination);

    private WadEditOutcome Refuse(RefusalKind kind, string reason)
        => CreateRefused(kind, text["~WadToolCommands." + reason]);

    private WadEditOutcome CreateRefused(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused, GetRevision()) { Refusal = kind, Reason = reason };
}
