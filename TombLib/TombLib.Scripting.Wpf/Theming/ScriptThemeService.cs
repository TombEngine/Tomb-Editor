using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using System.Threading;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// The theme catalog of the application: the bundled themes and the themes of the user's folder, read on start and read again when
/// the folder changes.
/// </summary>
/// <remarks>
/// <para>
/// The user drops a Visual Studio Code colour theme (<c>.json</c>) or an extension (<c>.vsix</c>) into the folder and it appears in
/// the list; a file that cannot be used appears in <see cref="ScriptThemeCatalog.Issues"/> with its file, line and column, and
/// never fails the read. The bundled themes are read once; a change of the folder reads only the user's files.
/// </para>
/// <para>
/// Reading takes tens of milliseconds, so the application creates the service off the UI thread. After <see cref="StartWatching"/>
/// the folder is watched (the folder only, not its subfolders), several events in a row make one read after the debounce, and
/// <see cref="CatalogChanged"/> is raised on the synchronization context that <see cref="StartWatching"/> was called on, so a
/// handler on the UI thread may touch controls. A service that was started without a synchronization context raises the event on the
/// thread that read the folder (a thread of the pool), so a handler there must not touch controls.
/// </para>
/// <para>
/// Reads never overlap: one at a time, in the order they start, so a slow read cannot publish an older catalog over a newer one
/// and two reads never unpack the same extension together. Nothing that runs in the background throws: a fault of a read or of a
/// handler of <see cref="CatalogChanged"/> is logged and the service carries on.
/// </para>
/// </remarks>
public sealed class ScriptThemeService : IDisposable
{
	private static readonly TimeSpan s_defaultDebounce = TimeSpan.FromMilliseconds(400);

	private readonly object _gate = new();
	private readonly object _readLock = new();
	private readonly ScriptThemeLoader.BundledThemes _bundled;
	private readonly string _extractionFolder;
	private readonly ILogger _logger;
	private readonly TimeSpan _debounce;

	private ScriptThemeCatalog _catalog;
	private FileSystemWatcher? _watcher;
	private Timer? _timer;
	private SynchronizationContext? _context;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptThemeService"/> class and reads the bundled themes and the user's.
	/// </summary>
	/// <param name="resources">Locates the bundled themes (<c>Configs/Themes</c>).</param>
	/// <param name="userFolder">The user's themes folder, below the user settings directory; it need not exist yet.</param>
	/// <param name="extractionFolder">
	/// Where the files of a <c>.vsix</c> are unpacked, or <see langword="null"/> for the <c>Cache\ThemeExtensions</c> folder beside the
	/// user's themes folder (the user settings directory, not the temporary files, which a cleaner of the system may empty in part). The
	/// service owns the folder: it deletes what no file of <paramref name="userFolder"/> needs any more.
	/// </param>
	/// <param name="logger">Receives a warning for each file that cannot be used.</param>
	/// <param name="debounce">How long the folder must be quiet before it is read again, 400 ms by default.</param>
	public ScriptThemeService(IScriptResourceLocator resources, string userFolder, string? extractionFolder = null, ILogger? logger = null, TimeSpan? debounce = null)
	{
		UserFolder = userFolder;

		_logger = logger ?? NullLogger.Instance;
		_extractionFolder = extractionFolder ?? GetDefaultExtractionFolder(userFolder);
		_debounce = debounce ?? s_defaultDebounce;
		_bundled = ScriptThemeLoader.ReadBundled(resources.GetPath(ScriptResourceArea.Configs, "Themes"), _logger);
		_catalog = Build();
	}

	/// <summary>
	/// Occurs after the folder changed and the catalog was read again; <see cref="Catalog"/> is the new one. A handler that throws is
	/// logged and does not reach the service or the other handlers.
	/// </summary>
	public event EventHandler? CatalogChanged;

	/// <summary>
	/// Gets the user's themes folder.
	/// </summary>
	public string UserFolder { get; }

	/// <summary>
	/// Gets the folder where the files of the extensions are unpacked.
	/// </summary>
	public string ExtractionFolder => _extractionFolder;

	/// <summary>
	/// Gets the current catalog: the bundled themes, then the user's.
	/// </summary>
	public ScriptThemeCatalog Catalog => Volatile.Read(ref _catalog);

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
	/// <exception cref="ObjectDisposedException">The service is disposed.</exception>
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

	private ScriptThemeCatalog Build()
	{
		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(UserFolder, _extractionFolder, _logger);

		return new ScriptThemeCatalog(
			[.. _bundled.Themes, .. user.Themes],
			[.. _bundled.Issues, .. user.Issues],
			_bundled.DarkDefaultId,
			_bundled.LightDefaultId);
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
