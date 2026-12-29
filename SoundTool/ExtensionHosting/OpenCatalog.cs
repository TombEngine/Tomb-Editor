#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Tells the extensions about the catalog of the main window, and reads it for them.
/// </summary>
public sealed class OpenCatalog : IOpenCatalog
{
    private readonly MainViewModel _viewModel;
    private readonly ExtensionRuns _runs;
    private readonly IUiDispatcher? _dispatcher;

    private long _revision;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenCatalog"/> class and starts listening.
    /// </summary>
    /// <param name="viewModel">Holds the open catalog.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="runs">Knows whether a command of an extension reads.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public OpenCatalog(MainViewModel viewModel, ExtensionNotices notices, ExtensionRuns runs, IUiDispatcher? dispatcher = null)
    {
        _viewModel = viewModel;
        _runs = runs;
        _dispatcher = dispatcher;

        var queue = new NoticeQueue<Notice>(dispatcher, Raise, notices);

        viewModel.CatalogOpened += () => AddRevision(Notice.Opened);
        viewModel.CatalogChanged += () => AddRevision(Notice.Changed);
        viewModel.CatalogSaved += () => queue.Add(Notice.Saved);

        void AddRevision(Notice notice)
        {
            Interlocked.Increment(ref _revision);
            queue.Add(notice);
        }

        void Raise(Notice notice, string? author)
            => _ = notices.RaiseAsync(GetHandlers(notice), extension => new CatalogNotice(Revision) { IsOwn = author is not null && author == extension });
    }

    /// <inheritdoc />
    public event Func<CatalogNotice, Task>? Opened;

    /// <inheritdoc />
    public event Func<CatalogNotice, Task>? Changed;

    /// <inheritdoc />
    public event Func<CatalogNotice, Task>? Saved;

    // In the order in which they are told.
    private enum Notice
    {
        Opened,
        Changed,
        Saved
    }

    /// <inheritdoc />
    public string? FileName => _viewModel.CurrentArchive;

    /// <inheritdoc />
    public long Revision => Interlocked.Read(ref _revision);

    /// <inheritdoc />
    public Task<SoundCatalog> ReadAsync(CancellationToken cancellationToken = default)
    {
        // The UI thread need not know who asked it.
        bool isCommand = _runs.Current is not null;

        return _dispatcher.RunOnUiThreadAsync(() => Read(isCommand), cancellationToken);
    }

    private SoundCatalog Read(bool isCommand)
    {
        // A key can start a command while a number is typed, and the user means the number that the box shows. What reads by itself meanwhile does not cut into the typing.
        if (isCommand)
            _viewModel.CommitFinishedInput?.Invoke();

        return new SoundCatalog([.. _viewModel.Sounds.OrderBy(static sound => sound.Id).Select(static sound => sound.ToState().ToCatalogSound())], Revision)
        {
            FileName = _viewModel.CurrentArchive,
            HasUnsavedChanges = _viewModel.IsDirty
        };
    }

    private Func<CatalogNotice, Task>? GetHandlers(Notice notice) => notice switch
    {
        Notice.Opened => Opened,
        Notice.Changed => Changed,
        _ => Saved
    };
}
