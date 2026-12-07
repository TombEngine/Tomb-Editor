using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Watches the shared file of the suite theme, so a running application follows a theme that another application of the suite stored.
/// </summary>
/// <remarks>
/// Several events in a row (a write and the move over the old file) make one call after the debounce. The call runs on the synchronization context of
/// <see cref="Start"/>, or on the dispatcher of the application when there was none, so it may apply a theme.
/// </remarks>
internal sealed class SuiteThemeWatcher : IDisposable
{
    private readonly object _gate = new();
    private readonly string _path;
    private readonly TimeSpan _debounce;
    private readonly ILogger _logger;
    private readonly Action _changed;

    private FileSystemWatcher? _watcher;
    private Timer? _timer;
    private SynchronizationContext? _context;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuiteThemeWatcher"/> class. Nothing is watched before <see cref="Start"/>.
    /// </summary>
    /// <param name="path">The shared file.</param>
    /// <param name="debounce">How long the file must be quiet before <paramref name="changed"/> runs.</param>
    /// <param name="logger">Receives the warnings.</param>
    /// <param name="changed">Runs after the file changed, on the UI thread.</param>
    public SuiteThemeWatcher(string path, TimeSpan debounce, ILogger logger, Action changed)
    {
        _path = Path.GetFullPath(path);
        _debounce = debounce;
        _logger = logger;
        _changed = changed;
    }

    /// <summary>
    /// Starts to watch the file, creating its folder when it does not exist.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_isDisposed || _watcher is not null)
                return;

            _context = SynchronizationContext.Current;

            string folder = Path.GetDirectoryName(_path) ?? ".";

            try
            {
                Directory.CreateDirectory(folder);

                _timer = new Timer(_ => Post(), null, Timeout.Infinite, Timeout.Infinite);
                _watcher = new FileSystemWatcher(folder)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                    IncludeSubdirectories = false
                };

                _watcher.Created += HandleChanged;
                _watcher.Changed += HandleChanged;
                _watcher.Deleted += HandleChanged;
                _watcher.Renamed += HandleChanged;
                _watcher.Error += HandleError;
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _logger.LogWarning(exception, "The suite theme file '{File}' cannot be watched; a theme that another application stores shows here after a restart.", _path);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;

            _isDisposed = true;

            _watcher?.Dispose();
            _timer?.Dispose();

            _watcher = null;
            _timer = null;
        }
    }

    // The folder holds the settings of the applications too: only the shared file counts, under its own name or as the target of the move that writes it.
    private void HandleChanged(object sender, FileSystemEventArgs e)
    {
        if (IsSharedFile(e.FullPath) || (e is RenamedEventArgs renamed && IsSharedFile(renamed.OldFullPath)))
            Rearm();
    }

    private void HandleError(object sender, ErrorEventArgs e)
    {
        _logger.LogWarning(e.GetException(), "The watcher of the suite theme file '{File}' lost events; the file is read again.", _path);

        Rearm();
    }

    private bool IsSharedFile(string path)
        => string.Equals(path, _path, StringComparison.OrdinalIgnoreCase);

    private void Rearm()
    {
        lock (_gate)
        {
            if (!_isDisposed)
                _timer?.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    // Runs on a thread of the pool: the call goes to the UI thread, and nothing escapes.
    private void Post()
    {
        SynchronizationContext? context;

        lock (_gate)
        {
            if (_isDisposed)
                return;

            context = _context;
        }

        if (context is not null)
            context.Post(_ => Run(), null);
        else if (Application.Current?.Dispatcher is { } dispatcher)
            _ = dispatcher.BeginInvoke(Run);
        else
            _logger.LogWarning("The suite theme file '{File}' changed, but there is no UI thread to apply it on.", _path);
    }

    private void Run()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;
        }

        try
        {
            _changed();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _logger.LogError(exception, "The change of the suite theme file '{File}' could not be applied.", _path);
        }
    }
}
