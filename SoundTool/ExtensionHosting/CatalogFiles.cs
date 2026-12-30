#nullable enable

using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Opens and saves the catalog for the extensions, through the operations of the main window.
/// </summary>
/// <param name="viewModel">Holds the open catalog.</param>
/// <param name="catalog">Knows the revision of the catalog.</param>
/// <param name="files">Runs the operations and says how they ended.</param>
/// <param name="runs">Knows the group of edits that a call comes from.</param>
public sealed class CatalogFiles(MainViewModel viewModel, IOpenCatalog catalog, SoundFileRuns files, ExtensionRuns runs) : ICatalogFiles
{
    /// <inheritdoc />
    public Task<SoundFileOutcome> OpenAsync(string file, CancellationToken cancellationToken = default)
    {
        SoundFileRuns.CheckPath(file);

        return files.RunAsync(() => files.GetOutcome(viewModel.OpenQuietly(file)), cancellationToken);
    }

    /// <inheritdoc />
    public Task<SoundFileOutcome> CreateAsync(CancellationToken cancellationToken = default)
        => files.RunAsync(() => files.GetOutcome(viewModel.New()), cancellationToken);

    /// <inheritdoc />
    public Task<SoundFileOutcome> SaveAsync(string? file = null, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        if (file is not null)
        {
            SoundFileRuns.CheckPath(file);

            if (!Path.GetExtension(file).Equals(".xml", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"\"{file}\" does not end with .xml.", nameof(file));
        }

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;

        return files.RunAsync(() => Save(file, expectedRevision, run), cancellationToken);
    }

    private SoundFileOutcome Save(string? file, long? expectedRevision, ExtensionRun? run)
    {
        if (run?.CanChange(viewModel.OpenCatalog) == false)
            return files.Refuse(RefusalKind.NothingOpen, "SoundEdits.OtherCatalog");

        // The user sees the number that is still being typed, so it belongs to the file.
        viewModel.CommitFinishedInput?.Invoke();

        if (expectedRevision is { } expected && expected != catalog.Revision)
            return files.Refuse(RefusalKind.Changed, "SoundEdits.CatalogChanged");

        if ((file ?? viewModel.CurrentArchive) is not { } target)
            return files.Refuse(RefusalKind.NotPossible, "SoundFiles.NoName");

        return file is null && !viewModel.CanSave ? new SoundFileOutcome(OutcomeKind.Unchanged) : files.GetOutcome(viewModel.SaveQuietly(target));
    }
}
