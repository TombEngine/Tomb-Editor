using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading;

namespace TombLib.Theming.Wpf;

/// <summary>
/// Watches one folder (not its subfolders) and runs a call once the folder has been quiet for the debounce, however many events came before.
/// </summary>
/// <remarks>
/// <para>
/// The folder is created when it does not exist, and a folder that cannot be watched is logged and left alone: the owner then sees changes after a restart.
/// A loss of events counts as a change. The call runs on a thread of the pool, so it must not let an exception escape, and the owner decides which thread
/// the work continues on, with <see cref="Context"/>, the synchronization context of the thread that called <see cref="Start"/>.
/// </para>
/// <para>
/// Both warnings are message templates with one placeholder, which takes the subject of the watcher (the folder, or the one file in it
/// that the owner cares about).
/// </para>
/// </remarks>
internal sealed class DebouncedFolderWatcher : IDisposable
{
    private readonly object _gate = new();
    private readonly string _folder;
    private readonly string _subject;
    private readonly TimeSpan _debounce;
    private readonly ILogger _logger;
    private readonly Action _quiet;
    private readonly string _cannotWatchWarning;
    private readonly string _lostEventsWarning;
    private readonly Func<FileSystemEventArgs, bool>? _isRelevant;

    private FileSystemWatcher? _watcher;
    private Timer? _timer;
    private SynchronizationContext? _context;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DebouncedFolderWatcher"/> class. Nothing is watched before <see cref="Start"/>.
    /// </summary>
    /// <param name="folder">The folder to watch.</param>
    /// <param name="subject">What the warnings name: the folder, or the file in it that matters.</param>
    /// <param name="debounce">How long the folder must be quiet before <paramref name="quiet"/> runs.</param>
    /// <param name="logger">Receives the warnings.</param>
    /// <param name="quiet">Runs on a thread of the pool after the folder was quiet.</param>
    /// <param name="cannotWatchWarning">The warning for a folder that cannot be watched, with one placeholder for the subject.</param>
    /// <param name="lostEventsWarning">The warning for a watcher that lost events, with one placeholder for the subject.</param>
    /// <param name="isRelevant">Tells whether an event matters, or <see langword="null"/> when every event does.</param>
    public DebouncedFolderWatcher(
        string folder,
        string subject,
        TimeSpan debounce,
        ILogger logger,
        Action quiet,
        string cannotWatchWarning,
        string lostEventsWarning,
        Func<FileSystemEventArgs, bool>? isRelevant = null)
    {
        _folder = folder;
        _subject = subject;
        _debounce = debounce;
        _logger = logger;
        _quiet = quiet;
        _cannotWatchWarning = cannotWatchWarning;
        _lostEventsWarning = lostEventsWarning;
        _isRelevant = isRelevant;
    }

    /// <summary>
    /// Gets whether the watcher is disposed.
    /// </summary>
    public bool IsDisposed
    {
        get
        {
            lock (_gate)
            {
                return _isDisposed;
            }
        }
    }

    /// <summary>
    /// Gets the synchronization context of the thread that started the watcher, or <see langword="null"/> when there was none.
    /// </summary>
    public SynchronizationContext? Context
    {
        get
        {
            lock (_gate)
            {
                return _context;
            }
        }
    }

    /// <summary>
    /// Starts to watch the folder, creating it when it does not exist. Does nothing when the watcher runs or is disposed.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_isDisposed || _watcher is not null)
                return;

            _context = SynchronizationContext.Current;

            try
            {
                Directory.CreateDirectory(_folder);

                _timer = new Timer(_ => _quiet(), null, Timeout.Infinite, Timeout.Infinite);
                _watcher = new FileSystemWatcher(_folder)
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
                _logger.LogWarning(exception, _cannotWatchWarning, _subject);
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

    private void HandleChanged(object sender, FileSystemEventArgs e)
    {
        if (_isRelevant is null || _isRelevant(e))
            Rearm();
    }

    private void HandleError(object sender, ErrorEventArgs e)
    {
        _logger.LogWarning(e.GetException(), _lostEventsWarning, _subject);

        Rearm();
    }

    private void Rearm()
    {
        lock (_gate)
        {
            if (!_isDisposed)
                _timer?.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }
}
