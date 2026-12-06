using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The theme catalog of an application: the themes that it was given (the built-in ones), the bundled themes and the themes of the
/// user's folder, read when the catalog is first asked for and read again when the folder changes.
/// </summary>
/// <remarks>
/// <para>
/// The user drops a Visual Studio Code colour theme (<c>.json</c>) or an extension (<c>.vsix</c>) into the folder and it appears in
/// the catalog; a file that cannot be used appears in <see cref="ThemeCatalog.Issues"/> with its file, line and column, and never
/// fails the read. The bundled themes are read once; a change of the folder reads only the user's files.
/// </para>
/// <para>
/// Nothing is read before <see cref="Catalog"/> or <see cref="Reload"/> is used, so an application whose stored theme is a built-in one
/// starts without a file read. Reading takes tens of milliseconds. After <see cref="StartWatching"/> the folder is watched (the folder
/// only, not its subfolders), several events in a row make one read after the debounce, and <see cref="CatalogChanged"/> is raised on
/// the synchronization context that <see cref="StartWatching"/> was called on, so a handler on the UI thread may touch controls. A
/// watcher that was started without a synchronization context raises the event on the thread that read the folder (a thread of the
/// pool), so a handler there must not touch controls.
/// </para>
/// <para>
/// Reads never overlap: one at a time, in the order they start, so a slow read cannot publish an older catalog over a newer one
/// and two reads never unpack the same extension together. Nothing that runs in the background throws: a fault of a read or of a
/// handler of <see cref="CatalogChanged"/> is logged and the watcher carries on.
/// </para>
/// </remarks>
internal sealed class ThemeCatalogWatcher : IDisposable
{
    private readonly object _gate = new();
    private readonly object _readLock = new();
    private readonly ThemeFileLoader _loader;
    private readonly IReadOnlyList<ThemeCatalogEntry> _builtInEntries;
    private readonly string _bundledFolder;
    private readonly string _extractionFolder;
    private readonly ILogger _logger;
    private readonly TimeSpan _debounce;

    private ThemeFileLoader.BundledThemes? _bundled;
    private ThemeCatalog? _catalog;
    private FileSystemWatcher? _watcher;
    private Timer? _timer;
    private SynchronizationContext? _context;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemeCatalogWatcher"/> class. Nothing is read yet.
    /// </summary>
    /// <param name="options">
    /// The folders and the debounce. The extraction folder is owned by the watcher: it deletes what no file of the user's folder needs
    /// any more; <see langword="null"/> takes <c>Cache\ThemeExtensions</c> beside the user's folder (the user settings directory, not
    /// the temporary files, which a cleaner of the system may empty in part).
    /// </param>
    /// <param name="logger">Receives a warning for each file that cannot be used.</param>
    /// <param name="builtInEntries">The entries that come first in the catalog, or <see langword="null"/> for none.</param>
    /// <param name="loader">The loader of the files, or <see langword="null"/> for one that logs to <paramref name="logger"/>.</param>
    public ThemeCatalogWatcher(
        AppThemeOptions options,
        ILogger? logger = null,
        IReadOnlyList<ThemeCatalogEntry>? builtInEntries = null,
        ThemeFileLoader? loader = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        UserFolder = options.UserFolder;

        _logger = logger ?? NullLogger.Instance;
        _loader = loader ?? new ThemeFileLoader(_logger);
        _builtInEntries = builtInEntries ?? [];
        _bundledFolder = options.BundledFolder;
        _extractionFolder = options.ExtractionFolder ?? GetDefaultExtractionFolder(options.UserFolder);
        _debounce = options.Debounce;
    }

    /// <summary>
    /// Occurs after the folder changed and the catalog was read again; <see cref="Catalog"/> is the new one. A handler that throws is
    /// logged and does not reach the watcher or the other handlers.
    /// </summary>
    public event EventHandler? CatalogChanged;

    /// <summary>
    /// Gets the user's themes folder.
    /// </summary>
    public string UserFolder { get; }

    /// <summary>
    /// Gets the folder where the files of the extensions are unpacked.
    /// </summary>
    public string ExtractionFolder
        => _extractionFolder;

    /// <summary>
    /// Gets the current catalog: the given entries, then the bundled themes, then the user's. The first call reads the files.
    /// </summary>
    public ThemeCatalog Catalog
    {
        get
        {
            if (Volatile.Read(ref _catalog) is { } catalog)
                return catalog;

            lock (_readLock)
            {
                return _catalog ??= Build();
            }
        }
    }

    /// <summary>
    /// Reads the user's folder again now and raises <see cref="CatalogChanged"/>.
    /// </summary>
    public void Reload()
    {
        lock (_readLock)
        {
            Volatile.Write(ref _catalog, Build());
        }

        Raise();
    }

    /// <summary>
    /// Starts to watch the user's folder, creating it when it does not exist, so a file dropped there appears in the catalog.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The watcher is disposed.</exception>
    public void StartWatching()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            if (_watcher is not null)
                return;

            _context = SynchronizationContext.Current;

            try
            {
                Directory.CreateDirectory(UserFolder);

                _timer = new Timer(_ => ReloadAfterQuiet(), null, Timeout.Infinite, Timeout.Infinite);
                _watcher = new FileSystemWatcher(UserFolder)
                {
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                    IncludeSubdirectories = false
                };

                _watcher.Created += HandleFolderChanged;
                _watcher.Changed += HandleFolderChanged;
                _watcher.Deleted += HandleFolderChanged;
                _watcher.Renamed += HandleFolderChanged;
                _watcher.Error += HandleWatcherError;
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // The themes that are there stay; the user can still restart to pick up a new file.
                _logger.LogWarning(exception, "The themes folder '{Folder}' cannot be watched; a theme dropped there appears after a restart.", UserFolder);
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

    private static string GetDefaultExtractionFolder(string userFolder)
    {
        string folder = Path.GetFullPath(userFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string parent = Path.GetDirectoryName(folder) ?? folder;

        return Path.Combine(parent, "Cache", "ThemeExtensions");
    }

    // The caller holds the read lock. The bundled themes are read on the first build only.
    private ThemeCatalog Build()
    {
        _bundled ??= _loader.ReadBundled(_bundledFolder);

        ThemeFileLoader.UserThemes user = _loader.ReadUser(UserFolder, _extractionFolder);
        List<ThemeFileIssue> issues = [.. _bundled.Issues, .. user.Issues];
        List<ThemeCatalogEntry> entries = [];
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);

        // The loader checks the ids of its own folder; the three sources can still meet.
        List<ThemeCatalogEntry> candidates = [.. _builtInEntries, .. _bundled.Entries, .. user.Entries];

        foreach (ThemeCatalogEntry entry in candidates)
        {
            if (ids.Add(entry.Id))
            {
                entries.Add(entry);

                continue;
            }

            ThemeFileIssue issue = new(entry.FilePath ?? entry.Id, $"The theme id '{entry.Id}' is used twice, so the theme '{entry.Label}' cannot be selected.");

            _logger.LogWarning("A colour theme was skipped: {Issue}", issue);
            issues.Add(issue);
        }

        return new ThemeCatalog(entries, issues);
    }

    private void HandleFolderChanged(object sender, FileSystemEventArgs e)
        => Rearm();

    private void HandleWatcherError(object sender, ErrorEventArgs e)
    {
        _logger.LogWarning(e.GetException(), "The watcher of the themes folder '{Folder}' lost events; the folder is read again.", UserFolder);

        Rearm();
    }

    // Several events (a copy raises a created and some changed events) make one read once the folder is quiet.
    private void Rearm()
    {
        lock (_gate)
        {
            if (!_isDisposed)
                _timer?.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    // This runs on a thread of the pool, where an exception that escapes ends the process, so nothing escapes.
    private void ReloadAfterQuiet()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;
        }

        try
        {
            Reload();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _logger.LogWarning(exception, "The themes folder '{Folder}' could not be read again.", UserFolder);
        }
    }

    private void Raise()
    {
        lock (_gate)
        {
            if (_isDisposed)
                return;
        }

        EventHandler? handler = CatalogChanged;

        if (handler is null)
            return;

        if (_context is { } context)
            context.Post(_ => InvokeHandlers(handler), null);
        else
            InvokeHandlers(handler);
    }

    // A handler that throws is the handler's fault: it is logged, and the others still run.
    private void InvokeHandlers(EventHandler handler)
    {
        foreach (Delegate target in handler.GetInvocationList())
        {
            try
            {
                ((EventHandler)target)(this, EventArgs.Empty);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _logger.LogError(exception, "A handler of the catalog change of the themes folder '{Folder}' threw.", UserFolder);
            }
        }
    }
}
