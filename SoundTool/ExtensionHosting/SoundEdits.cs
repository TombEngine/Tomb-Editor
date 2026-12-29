#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Undo;
using NLog;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Applies the edits of one extension to the open catalog.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="viewModel">Holds the open catalog.</param>
/// <param name="catalog">Knows the revision of the catalog.</param>
/// <param name="check">Checks an edit.</param>
/// <param name="activity">Tells whether SoundTool waits for the user in a window.</param>
/// <param name="runs">Knows the command that an edit comes from.</param>
/// <param name="notices">Tells the extensions of the change, and this one that it is its own.</param>
/// <param name="text">The texts of SoundTool.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class SoundEdits(
    ExtensionManifest extension, MainViewModel viewModel, IOpenCatalog catalog, SoundEditCheck check, IProgramActivity activity, ExtensionRuns runs, ExtensionNotices notices, ILocalizationService text,
    IUiDispatcher? dispatcher = null) : ISoundEdits
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public Task<SoundEditOutcome> ApplyAsync(SoundEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync(
            run => Try(edit, plan => notices.ChangeAs(extension.Id, () => viewModel.ApplyChange(run?.Title ?? edit.Title, plan.Kept, plan.Added, run, run?.ExtensionId ?? extension.Id))),
            edit.ExpectedRevision, isTrial: false, cancellationToken);
    }

    /// <inheritdoc />
    public Task<SoundEditOutcome> CheckAsync(SoundEdit edit, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edit.Title);

        return CallAsync(_ => Try(edit, plan => viewModel.IsChange(plan.Kept, plan.Added)), edit.ExpectedRevision, isTrial: true, cancellationToken);
    }

    /// <inheritdoc />
    public Task RunGroupAsync(string title, Func<Task> work)
        => runs.RunGroupAsync(title, extension.Id, viewModel.OpenCatalog, work);

    /// <inheritdoc />
    public Task<IReadOnlyList<UndoStep>> ReadUndoStepsAsync(CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => OwnUndoSteps.Read(viewModel.History, extension.Id), cancellationToken);

    /// <inheritdoc />
    public Task<SoundEditOutcome> UndoOwnAsync(long? expectedRevision = null, CancellationToken cancellationToken = default)
        => CallAsync(_ => UndoOwn(), expectedRevision, isTrial: false, cancellationToken);

    private Task<SoundEditOutcome> CallAsync(Func<ExtensionRun?, SoundEditOutcome> call, long? expectedRevision, bool isTrial, CancellationToken cancellationToken)
    {
        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        return dispatcher.RunOnUiThreadAsync(Call, cancellationToken);

        SoundEditOutcome Call()
        {
            if (run?.CanChange(viewModel.OpenCatalog) == false)
                return Refuse(RefusalKind.NothingOpen, text["~SoundTool.SoundEdits.OtherCatalog"]);

            if (activity.GetBusyReason() is { } reason)
                return Refuse(RefusalKind.Busy, reason);

            // A number that is still being typed is a step of the user, and it comes before this one.
            if (!isTrial)
                viewModel.CommitFinishedInput?.Invoke();

            return expectedRevision is { } expected && expected != catalog.Revision ? Refuse(RefusalKind.Changed, text["~SoundTool.SoundEdits.CatalogChanged"]) : call(run);
        }
    }

    private SoundEditOutcome UndoOwn()
    {
        // The history has no dispatcher and its steps complete at once.
        UndoResult result = notices.ChangeAs(extension.Id, () => viewModel.History.UndoIfAuthorAsync(extension.Id).AsTask()).GetAwaiter().GetResult();

        return OwnUndoSteps.GetRefusal(result, text["~SoundTool.SoundEdits.NotOwnStep"], message => text.Format("~SoundTool.SoundEdits.Failed", message)) is { } refused
            ? Refuse(refused.Kind, refused.Reason)
            : new SoundEditOutcome(OutcomeKind.Done, catalog.Revision);
    }

    private SoundEditOutcome Try(SoundEdit edit, Func<SoundEditPlan, bool> use)
    {
        try
        {
            bool isChanged = use(check.Check(edit, [.. viewModel.Sounds.Select(static sound => sound.ToState())]));

            return new SoundEditOutcome(isChanged ? OutcomeKind.Done : OutcomeKind.Unchanged, catalog.Revision);
        }
        catch (SoundEditRefusedException exception)
        {
            return Refuse(RefusalKind.NotPossible, exception.Message) with { RefusedChange = exception.Change };
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The edit '{0}' of an extension failed.", edit.Title);

            return Refuse(RefusalKind.Failed, text.Format("~SoundTool.SoundEdits.Failed", exception.Message));
        }
    }

    private SoundEditOutcome Refuse(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused, catalog.Revision) { Refusal = kind, Reason = reason };
}
