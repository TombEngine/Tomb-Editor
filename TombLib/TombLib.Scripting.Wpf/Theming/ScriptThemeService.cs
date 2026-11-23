using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// handler on the UI thread may touch controls.
/// </para>
/// </remarks>
public sealed class ScriptThemeService : IDisposable
{
	private static readonly TimeSpan s_defaultDebounce = TimeSpan.FromMilliseconds(400);

	private readonly object _gate = new();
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
	/// <param name="extractionFolder">Where the files of a <c>.vsix</c> are unpacked, or <see langword="null"/> for a folder in the temporary directory.</param>
	/// <param name="logger">Receives a warning for each file that cannot be used.</param>
	/// <param name="debounce">How long the folder must be quiet before it is read again, 400 ms by default.</param>
	public ScriptThemeService(IScriptResourceLocator resources, string userFolder, string? extractionFolder = null, ILogger? logger = null, TimeSpan? debounce = null)
	{
		UserFolder = userFolder;

		_logger = logger ?? NullLogger.Instance;
		_extractionFolder = extractionFolder ?? Path.Combine(Path.GetTempPath(), "TombIDE", "ThemeExtensions");
		_debounce = debounce ?? s_defaultDebounce;
		_bundled = ScriptThemeLoader.ReadBundled(resources.GetPath(ScriptResourceArea.Configs, "Themes"), _logger);
		_catalog = Build();
	}

	/// <summary>
	/// Occurs after the folder changed and the catalog was read again; <see cref="Catalog"/> is the new one.
	/// </summary>
	public event EventHandler? CatalogChanged;

	/// <summary>
	/// Gets the user's themes folder.
	/// </summary>
	public string UserFolder { get; }

	/// <summary>
	/// Gets the current catalog: the bundled themes, then the user's.
	/// </summary>
	public ScriptThemeCatalog Catalog => Volatile.Read(ref _catalog);

	/// <summary>
	/// Reads the user's folder again now and raises <see cref="CatalogChanged"/>.
	/// </summary>
	public void Reload()
	{
		ScriptThemeCatalog catalog = Build();

		Volatile.Write(ref _catalog, catalog);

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

				_timer = new Timer(static state => ((ScriptThemeService)state!).ReloadAfterQuiet(), this, Timeout.Infinite, Timeout.Infinite);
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
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.LogWarning(exception, "The themes folder '{Folder}' could not be read again.", UserFolder);
		}
	}

	private void Raise()
	{
		EventHandler? handler = CatalogChanged;

		if (handler is null)
			return;

		if (_context is { } context)
			context.Post(_ => handler(this, EventArgs.Empty), null);
		else
			handler(this, EventArgs.Empty);
	}
}
