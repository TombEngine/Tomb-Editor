using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.Docking;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Settings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The named layouts of the studio (plan T15, 2.6): the built-in "Default" and "Classic", made again at every start and guarded against delete
/// and overwrite, and the layouts the user saved, kept globally next to the settings of the user.
/// </summary>
/// <remarks>
/// <para>
/// The layouts are the CodeKit <see cref="DockingLayoutStore"/>; this class adds the guard, the seeding and the file. A file that cannot be
/// read, that another version wrote or whose text is damaged is never overwritten (the layouts of the user stay on disk until the file is
/// fixed), and the built-in layouts stay available meanwhile. The per-project arrangement and the name in force for a project belong to the
/// project (<c>.tide\state\layout.json</c>), not to this file.
/// </para>
/// <para>
/// A singleton that belongs to the UI thread (a layout is made from a layout model, which is a WPF object). A change starts a write of the file at once, on the thread
/// of the change, which carries on off that thread at its first real wait; one write follows another, and <see cref="DisposeAsync"/> waits for the last of them.
/// </para>
/// <para>
/// The store is disposable both ways, as the agent bridge host is, because a container refuses to dispose a service that is only <see cref="IAsyncDisposable"/> when the provider
/// is disposed synchronously. Prefer <see cref="DisposeAsync"/>, which is what the exit of TombIDE runs: <see cref="Dispose"/> only refuses the writes that come after it.
/// </para>
/// </remarks>
internal sealed class NamedLayoutStore : IAsyncDisposable, IDisposable
{
	private static readonly JsonSerializerOptions s_options = new() { WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

	private readonly JsonDocumentStore<LayoutsDocument> _file;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;

	// The last of the writes that were asked for; each one waits for the one before it, and none of them faults.
	private Task _writes = Task.CompletedTask;

	private DockingLayoutStore _store = new();
	private bool _isLoaded;
	private bool _isSeeding;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="NamedLayoutStore"/> class.
	/// </summary>
	/// <param name="options">Names the file.</param>
	/// <param name="dispatcher">The UI dispatcher, which the dock that makes the built-in layouts needs.</param>
	/// <param name="localization">The titles of the panes that a built-in layout carries.</param>
	/// <param name="logger">The logger.</param>
	public NamedLayoutStore(StudioWorkbenchOptions options, IUiDispatcher dispatcher, ILocalizationService localization, ILogger<NamedLayoutStore> logger)
	{
		_dispatcher = dispatcher;
		_localization = localization;
		_logger = logger;

		_file = new JsonDocumentStore<LayoutsDocument>(
			options.LayoutsFile,
			(JsonTypeInfo<LayoutsDocument>)s_options.GetTypeInfo(typeof(LayoutsDocument)),
			createDefaults: static () => new LayoutsDocument(),
			options: new JsonDocumentStoreOptions { Upgrades = [static _ => { }] });
	}

	/// <summary>
	/// Occurs when a layout was saved, deleted or switched to.
	/// </summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets the name of the layout in force, which is always the name of a layout of <see cref="Names"/>.
	/// </summary>
	public string ActiveName => _store.ActiveName ?? StudioLayoutPresets.DefaultName;

	/// <summary>
	/// Gets the names of the layouts: the built-in ones first, then the saved ones in the order they were saved.
	/// </summary>
	public IReadOnlyList<string> Names => [.. StudioLayoutPresets.BuiltInNames, .. UserNames];

	/// <summary>
	/// Gets the names of the layouts the user saved.
	/// </summary>
	public IReadOnlyList<string> UserNames => [.. _store.Layouts.Select(static layout => layout.Name).Where(static name => !StudioLayoutPresets.IsBuiltIn(name))];

	/// <summary>
	/// Reads the file and makes the built-in layouts. Call it on the UI thread before the first switch.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>A task that completes when the layouts are ready.</returns>
	public async Task LoadAsync(CancellationToken cancellationToken = default)
	{
		if (_isLoaded)
			return;

		JsonDocumentLoadResult<LayoutsDocument> load = await _file.LoadAsync(cancellationToken).ConfigureAwait(true);

		if (load.Outcome == JsonDocumentLoadOutcome.Rejected)
			_logger.LogWarning(load.Exception, "The layouts file {File} is ignored and left as it is until it is fixed: {Reason}", _file.FilePath, load.RejectionReason);

		DockingLayoutStoreState? saved = _file.RejectionReason is null ? _file.Current.Store : null;

		_isSeeding = true;

		try
		{
			_store = new DockingLayoutStore(saved);

			// A saved layout never takes the name of a built-in one: the built-in layout is the one the studio makes now.
			foreach (string builtIn in StudioLayoutPresets.BuiltInNames)
				_ = _store.Delete(builtIn);

			string wanted = saved?.ActiveName ?? StudioLayoutPresets.DefaultName;
			IReadOnlyDictionary<string, string> titles = CreateTitles();

			foreach (string name in StudioLayoutPresets.BuiltInNames)
				_ = _store.Save(name, new EditorLayoutState(), await StudioLayoutPresets.CreatePanelsAsync(name, titles, _dispatcher).ConfigureAwait(true));

			if (!_store.TrySwitch(wanted, out _))
				_ = _store.TrySwitch(StudioLayoutPresets.DefaultName, out _);
		}
		finally
		{
			_isSeeding = false;
		}

		_isLoaded = true;
	}

	/// <summary>
	/// Finds a layout.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The layout, or <see langword="null"/> when there is none of that name.</returns>
	public DockingNamedLayout? Find(string name)
		=> _store.Find(name);

	/// <summary>
	/// Makes a layout the one in force.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The layout, or <see langword="null"/> when there is none of that name (the layout in force stays).</returns>
	public DockingNamedLayout? Switch(string name)
	{
		if (!_store.TrySwitch(name, out DockingNamedLayout? layout) || layout is null)
			return null;

		RaiseChanged();

		return layout;
	}

	/// <summary>
	/// Saves the arrangement of the layout in force back into it, when it is a layout of the user. A built-in layout keeps what the studio made.
	/// </summary>
	/// <param name="editors">The editor arrangement.</param>
	/// <param name="panels">The panel text.</param>
	public void KeepActive(EditorLayoutState editors, string panels)
	{
		if (StudioLayoutPresets.IsBuiltIn(ActiveName))
			return;

		_store.SaveActive(editors, panels);
		RaiseChanged();
	}

	/// <summary>
	/// Saves an arrangement under a name and makes it the layout in force.
	/// </summary>
	/// <param name="name">The name; a saved layout of the same name is replaced.</param>
	/// <param name="editors">The editor arrangement.</param>
	/// <param name="panels">The panel text.</param>
	/// <returns><see langword="false"/> when the name is blank or belongs to a built-in layout, which are never overwritten.</returns>
	public bool Save(string name, EditorLayoutState editors, string panels)
	{
		if (string.IsNullOrWhiteSpace(name) || StudioLayoutPresets.IsBuiltIn(name))
			return false;

		_ = _store.Save(name, editors, panels);
		RaiseChanged();

		return true;
	}

	/// <summary>
	/// Deletes a layout of the user; when it was in force, the default layout takes its place.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns><see langword="false"/> when there is no such layout or it is built in, which is never deleted.</returns>
	public bool Delete(string name)
	{
		if (StudioLayoutPresets.IsBuiltIn(name) || !_store.Delete(name))
			return false;

		if (_store.ActiveName is null)
			_ = _store.TrySwitch(StudioLayoutPresets.DefaultName, out _);

		RaiseChanged();

		return true;
	}

	/// <summary>
	/// Waits until the writes that were asked for are on disk, and refuses the writes that are asked for after that, so the file is not written behind the disposal (a test deletes
	/// the folder that holds it).
	/// </summary>
	/// <returns>A task that completes when the last write has ended.</returns>
	public async ValueTask DisposeAsync()
	{
		_isDisposed = true;

		// A container that is disposed from the UI thread resumes there, so the services after this one see their own thread. At exit it does not: StudioRootExit takes the UI context
		// away first (its message loop has ended), so when a write is still under way the rest of the disposal continues on a pool thread. The root services that follow must end on any
		// thread (the palette controller does: off its thread it posts its teardown to the context of the UI, which drops it when that thread is gone).
		await _writes.ConfigureAwait(true);
	}

	/// <summary>
	/// Refuses the writes that are asked for after this call, for a container that is disposed synchronously. It does not wait for a write that is under way; prefer
	/// <see cref="DisposeAsync"/>.
	/// </summary>
	public void Dispose()
		=> _isDisposed = true;

	private IReadOnlyDictionary<string, string> CreateTitles()
		=> StudioPaneIds.All.ToDictionary(static id => id, id => _localization["~TombIDE.Panes." + id + ".Title"]);

	private void RaiseChanged()
	{
		if (_isSeeding)
			return;

		Changed?.Invoke(this, EventArgs.Empty);

		if (_isDisposed)
		{
			_logger.LogDebug("A change of the layouts after the store was disposed is not written to {File}.", _file.FilePath);

			return;
		}

		_writes = WriteAsync(_writes, Capture());
	}

	private LayoutsDocument Capture()
	{
		DockingLayoutStoreState state = _store.Capture();

		return new LayoutsDocument
		{
			Store = new DockingLayoutStoreState
			{
				Layouts = [.. state.Layouts.Where(static layout => !StudioLayoutPresets.IsBuiltIn(layout.Name))],
				ActiveName = state.ActiveName
			}
		};
	}

	// One write follows another, in the order the changes were made, and a failure is logged and never reaches the action of the user.
	private async Task WriteAsync(Task previous, LayoutsDocument document)
	{
		await previous.ConfigureAwait(false);

		try
		{
			JsonDocumentSaveResult result = await _file.SaveAsync(document).ConfigureAwait(false);

			if (result.Outcome != JsonDocumentSaveOutcome.Saved)
				_logger.LogWarning(result.Exception, "The layouts file {File} was not written: {Outcome} {Reason}", _file.FilePath, result.Outcome, result.RejectionReason);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The layouts file {File} was not written.", _file.FilePath);
		}
	}
}
