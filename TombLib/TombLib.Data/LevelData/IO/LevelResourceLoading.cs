#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Utils;

namespace TombLib.LevelData.IO;

/// <summary>
/// Reads the wads, sound catalogs, textures and imported geometry of a level at the same time, while the loader reads the rooms. A file that cannot be read is not an error here: its resource keeps the
/// reason and the level opens without it.
/// </summary>
/// <remarks>The rooms only refer to the resources. Whatever looks into one while the level is read has to call <see cref="Wait"/> before.</remarks>
internal sealed class LevelResourceLoading : IDisposable
{
    private readonly LevelSettings _settings;
    private readonly CancellationToken _cancelToken;
    private readonly List<(long FileSize, Action Load)> _files = [];
    private Task _loading = Task.CompletedTask;

    /// <summary>Prepares the loading for the resources of a level.</summary>
    /// <param name="settings">The settings of the level, which say where its folders are.</param>
    /// <param name="cancelToken">Ends the loading before the next file.</param>
    public LevelResourceLoading(LevelSettings settings, CancellationToken cancelToken)
    {
        _settings = settings;
        _cancelToken = cancelToken;
    }

    /// <summary>Adds resources that are read independently of each other.</summary>
    /// <param name="resources">The resources and their paths.</param>
    public void Add(IEnumerable<KeyValuePair<ReferencedWad, string>> resources)
        => Add(resources, (wad, path) => wad.SetPath(_settings, path));

    /// <inheritdoc cref="Add(IEnumerable{KeyValuePair{ReferencedWad, string}})"/>
    public void Add(IEnumerable<KeyValuePair<ReferencedSoundCatalog, string>> resources)
        => Add(resources, (catalog, path) => catalog.SetPath(_settings, path));

    /// <inheritdoc cref="Add(IEnumerable{KeyValuePair{ReferencedWad, string}})"/>
    public void Add(IEnumerable<KeyValuePair<LevelTexture, string>> resources)
        => Add(resources, (texture, path) => texture.SetPath(_settings, path));

    /// <summary>Adds imported geometry, which is read one after another because the models share their textures.</summary>
    /// <param name="geometries">The geometries and what to read.</param>
    public void Add(IReadOnlyCollection<KeyValuePair<ImportedGeometry, ImportedGeometryInfo>> geometries)
    {
        if (geometries.Count > 0)
            _files.Add((geometries.Sum(geometry => GetFileSize(geometry.Value.Path)), () => _settings.ImportedGeometryUpdate(geometries)));
    }

    /// <summary>Starts to read what was added, the largest files first, so that none of them is left over at the end.</summary>
    public void Start()
    {
        var files = _files.OrderByDescending(file => file.FileSize).Select(file => file.Load).ToList();
        var options = new ParallelOptions { CancellationToken = _cancelToken };

        _loading = Task.Run(() => Parallel.ForEach(Partitioner.Create(files, EnumerablePartitionerOptions.NoBuffering), options, load => load()));
    }

    /// <summary>Waits until everything is read.</summary>
    /// <param name="progressReporter">Is told when there is something to wait for.</param>
    /// <exception cref="OperationCanceledException">The loading was cancelled.</exception>
    public void Wait(IProgressReporter? progressReporter = null)
    {
        if (!_loading.IsCompleted)
            progressReporter?.ReportInfo("Waiting for wads, textures and imported geometry");

        try
        {
            _loading.GetAwaiter().GetResult();
        }
        catch (AggregateException exception)
        {
            ExceptionDispatchInfo.Throw(exception.GetBaseException());
        }
    }

    /// <summary>Waits until no file is open any more, also after an error or a cancellation, which <see cref="Wait"/> tells.</summary>
    public void Dispose()
    {
        ((IAsyncResult)_loading).AsyncWaitHandle.WaitOne();

        // An opening that ended early never calls Wait. An error that nobody has read would be reported as a forgotten one later.
        _ = _loading.Exception;
    }

    private void Add<TResource>(IEnumerable<KeyValuePair<TResource, string>> resources, Action<TResource, string> load)
    {
        foreach ((TResource resource, string path) in resources)
            _files.Add((GetFileSize(path), () => load(resource, path)));
    }

    private long GetFileSize(string path)
    {
        try
        {
            string? file = _settings.MakeAbsolute(path);
            return File.Exists(file) ? new FileInfo(file).Length : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
        {
            return 0;
        }
    }
}
