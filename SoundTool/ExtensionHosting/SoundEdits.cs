#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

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

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<SoundEditOutcome>(cancellationToken);

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        return dispatcher is null ? Task.FromResult(Apply(edit, run)) : dispatcher.InvokeAsync(() => Apply(edit, run), cancellationToken);
    }

    private SoundEditOutcome Apply(SoundEdit edit, ExtensionRun? run)
    {
        if (activity.GetBusyReason() is { } reason)
            return Refuse(RefusalKind.Busy, reason);

        // A number that is still being typed is a step of the user, and it comes before this one.
        viewModel.CommitFinishedInput?.Invoke();

        if (edit.ExpectedRevision is { } expected && expected != catalog.Revision)
            return Refuse(RefusalKind.Changed, text["~SoundTool.SoundEdits.CatalogChanged"]);

        try
        {
            SoundEditPlan plan = check.Check(edit, [.. viewModel.Sounds.Select(static sound => sound.ToState())]);
            bool isChanged = notices.ChangeAs(extension.Id, () => viewModel.ApplyChange(run?.Title ?? edit.Title, plan.Kept, plan.Added, run));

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
