#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Finds the files of the samples for the extensions, in the folders of the reference project and in the order in which the preview looks for them, and loads that project for them.
/// </summary>
public sealed class SampleFiles : ISampleFiles
{
    private readonly MainViewModel _viewModel;
    private readonly SoundFileRuns _files;
    private readonly IUiDispatcher? _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="SampleFiles"/> class and starts listening.
    /// </summary>
    /// <param name="viewModel">Holds the reference project.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="files">Runs the work with files.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public SampleFiles(MainViewModel viewModel, ExtensionNotices notices, SoundFileRuns files, IUiDispatcher? dispatcher = null)
    {
        _viewModel = viewModel;
        _files = files;
        _dispatcher = dispatcher;

        // There is one kind of notice, so what it carries counts for nothing.
        var queue = new NoticeQueue<bool>(dispatcher, (_, _) => notices.Raise(ReferenceChanged, new ReferenceNotice(GetProject(viewModel.ReferenceLevel?.Settings))));

        viewModel.ReferenceLevelChanged += () => queue.Add(true);
    }

    /// <inheritdoc />
    public event Func<ReferenceNotice, Task>? ReferenceChanged;

    /// <inheritdoc />
    public async Task<SampleSearch?> FindAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(names);

        // The caller can change its list as soon as it has the task.
        string[] asked = [.. names.Distinct(StringComparer.Ordinal)];

        if (asked.Contains(null))
            throw new ArgumentException("A name is null.", nameof(names));

        LevelSettings? settings = await _dispatcher.RunOnUiThreadAsync(() => _viewModel.ReferenceLevel?.Settings, cancellationToken).ConfigureAwait(false);

        // Another project has settings of its own, and nothing changes the ones of a project that was read, so they can be used in the background.
        return settings is null ? null : await Task.Run(() => Find(settings, asked, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<SoundFileOutcome> LoadReferenceAsync(string file, CancellationToken cancellationToken = default)
    {
        SoundFileRuns.CheckPath(file);

        return _files.RunAsync(() => _files.GetOutcome(_viewModel.LoadReferenceQuietly(file)), cancellationToken);
    }

    /// <inheritdoc />
    public Task<SoundFileOutcome> UnloadReferenceAsync(CancellationToken cancellationToken = default)
        => _files.RunAsync(UnloadReference, cancellationToken);

    private SoundFileOutcome UnloadReference()
    {
        if (!_viewModel.HasReferenceLevel)
            return new SoundFileOutcome(OutcomeKind.Unchanged);

        _viewModel.UnloadReference();

        return new SoundFileOutcome(OutcomeKind.Done);
    }

    [return: NotNullIfNotNull(nameof(settings))]
    private static string? GetProject(LevelSettings? settings)
        => settings is null ? null : Path.GetFullPath(settings.LevelFilePath);

    private static SampleSearch Find(LevelSettings settings, string[] names, CancellationToken cancellationToken)
    {
        List<string> folders = settings.GetRecursiveListOfSoundPaths();
        var files = new Dictionary<string, string?>(names.Length, StringComparer.Ordinal);

        foreach (string name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            files.Add(name, WadSounds.TryGetSamplePath(folders, name) is { } file ? Path.GetFullPath(file) : null);
        }

        return new SampleSearch(GetProject(settings), [.. folders.Select(Path.GetFullPath)], files);
    }
}
