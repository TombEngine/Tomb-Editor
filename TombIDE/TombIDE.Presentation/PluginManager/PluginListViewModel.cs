using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The list pane of the Plugin Manager (plan step 7.1, design V17, V17b; [PLUGIN-MANAGER]): the plugins of the project in alphabetical order of their names, the search that narrows them, the
/// commands that work on the list as a whole (install from a zip file or a folder, refresh) and on the selected plugin (open its folder, remove it, deploy it), and the install that runs in
/// the row of the plugin that is being installed.
/// </summary>
/// <remarks>
/// <para>
/// The list works on the session and never on a project it was given once: every call of a plugin service gets the project of the session as it is when the work starts, so a rename of the
/// project that runs meanwhile is followed. The rows are reconciled with the plugins folder, not replaced: a row that is still there stays the same object, which keeps the selection and the
/// keyboard focus when the list is read again.
/// </para>
/// <para>
/// One operation runs at a time (<see cref="IsBusy"/>): the commands that change the project wait, and the page cannot be left (<see cref="PluginManagerPageViewModel.CanLeave"/>), so that the
/// operation is never left without its page and the project is never closed over it.
/// </para>
/// </remarks>
public sealed class PluginListViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly PluginManagerServices _services;
	private readonly Localizer _text;
	private readonly PluginErrorText _errors;
	private readonly ObservableCollection<PluginRowViewModel> _items = [];
	private readonly List<PluginRowViewModel> _all = [];
	private readonly SemaphoreSlim _reloading = new(1, 1);

	private PluginRowViewModel? _selected;
	private PluginRowViewModel? _installing;
	private CancellationTokenSource? _operation;
	private string _searchText = string.Empty;
	private string? _selectRequested;
	private int _loads;
	private bool _isLoaded;
	private bool _isSupported = true;
	private bool _isBusy;

	/// <summary>
	/// Creates the list.
	/// </summary>
	/// <param name="session">The project whose plugins the list shows.</param>
	/// <param name="services">What the list needs from the application.</param>
	public PluginListViewModel(ProjectSessionViewModel session, PluginManagerServices services)
	{
		_session = session;
		_services = services;
		_text = services.Text;
		_errors = new PluginErrorText(_text);

		Items = new ReadOnlyObservableCollection<PluginRowViewModel>(_items);

		InstallArchiveCommand = new AsyncRelayCommand(InstallFromArchiveAsync, CanChangeProject);
		InstallFolderCommand = new AsyncRelayCommand(InstallFromFolderAsync, CanChangeProject);
		RefreshCommand = new AsyncRelayCommand(() => RunRefreshAsync(initialize: false, report: true), CanChangeProject);
		OpenFolderCommand = new RelayCommand(OpenFolder, () => _selected is { Plugin: not null });
		RemoveCommand = new AsyncRelayCommand(RemoveSelectedAsync, () => CanChangeProject() && _selected is { Plugin: not null });
		DeployCommand = new AsyncRelayCommand(DeploySelectedAsync, () => CanChangeProject() && _selected is { NeedsDeploy: true });
		CancelInstallCommand = new RelayCommand(CancelInstall, () => _installing is { CanCancelInstall: true });
		ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);

		Tiles =
		[
			new ShellTileViewModel(_text["TombIDE.Shell.PluginManager.Tile.Archive.Title"], _text["TombIDE.Shell.PluginManager.Tile.Archive.Text"], "General/Import", InstallArchiveCommand, "TileInstallPluginArchive", IsOnLowPane: true),
			new ShellTileViewModel(_text["TombIDE.Shell.PluginManager.Tile.Folder.Title"], _text["TombIDE.Shell.PluginManager.Tile.Folder.Text"], "General/folder", InstallFolderCommand, "TileInstallPluginFolder", IsOnLowPane: true)
		];

		session.Session.Changed += OnSessionChanged;
	}

	/// <summary>Gets the two tiles of the empty list: Install Plugin from .zip Archive and Install Plugin from Folder (design R6).</summary>
	public IReadOnlyList<ShellTileViewModel> Tiles { get; }

	/// <summary>Gets the rows that the list shows, in order; the search narrows them, and the plugin that is installed has its row among them.</summary>
	public ReadOnlyObservableCollection<PluginRowViewModel> Items { get; }

	/// <summary>Raised when the selected plugin, or what is known about it, changed.</summary>
	public event EventHandler? SelectionChanged;

	/// <summary>Raised when the plugins of the list changed: one was added, removed or updated, or the list was read.</summary>
	public event EventHandler? PluginsChanged;

	/// <summary>Raised when an operation starts or ends.</summary>
	public event EventHandler? BusyChanged;

	/// <summary>Gets every plugin of the list, in order, whether the search shows it or not.</summary>
	public IReadOnlyList<PluginRowViewModel> AllRows => _all;

	/// <summary>Gets or sets the selected row, or <see langword="null"/> when none is selected.</summary>
	public PluginRowViewModel? SelectedRow
	{
		get => _selected;
		set
		{
			PluginRowViewModel? previous = _selected;

			if (!SetProperty(ref _selected, value))
				return;

			if (previous is not null)
				previous.PropertyChanged -= OnSelectedRowChanged;

			if (value is not null)
				value.PropertyChanged += OnSelectedRowChanged;

			OnPropertyChanged(nameof(HasSelection));
			NotifyCommands();

			SelectionChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether a plugin that is in the project is selected.</summary>
	public bool HasSelection => _selected is { Plugin: not null };

	/// <summary>Gets or sets the text of the search box; it narrows the list by the name of the plugin.</summary>
	public string SearchText
	{
		get => _searchText;
		set
		{
			if (!SetProperty(ref _searchText, value))
				return;

			OnPropertyChanged(nameof(HasSearchText));
			OnPropertyChanged(nameof(IsFiltered));

			Apply();
		}
	}

	/// <summary>Gets a value indicating whether the search box holds text.</summary>
	public bool HasSearchText => _searchText.Length > 0;

	/// <summary>Gets a value indicating whether the search narrows the list.</summary>
	public bool IsFiltered => _searchText.Trim().Length > 0;

	/// <summary>Gets a value indicating whether an operation runs: an install, a removal, a deployment or a refresh.</summary>
	public bool IsBusy => _isBusy;

	/// <summary>Gets a value indicating whether the engine of the project has plugins; the Plugin Manager is offered for such engines only, so this is <see langword="false"/> only for a page that is shown by mistake.</summary>
	public bool IsSupported => _isSupported;

	/// <summary>Gets a value indicating whether the page is shown for an engine that has no plugins.</summary>
	public bool IsUnsupported => !_isSupported;

	/// <summary>Gets a value indicating whether the project has no plugin and none is being installed: the list shows its empty state with the two tiles.</summary>
	public bool IsEmpty => _isSupported && _isLoaded && _all.Count == 0 && _installing is null;

	/// <summary>Gets a value indicating whether the list shows its rows (it has plugins, or it was not read yet).</summary>
	public bool HasPlugins => !IsEmpty;

	/// <summary>Gets a value indicating whether the search matches no plugin of a list that has plugins.</summary>
	public bool HasNoMatches => IsFiltered && _all.Count > 0 && _items.All(static row => row.IsInstalling);

	/// <summary>Gets the number of plugins that the project has.</summary>
	public int PluginCount => _all.Count;

	/// <summary>Gets the text in the search box while a search is active: "1 of 4".</summary>
	public string SearchCountText => IsFiltered ? _text.Format("TombIDE.Shell.PluginManager.SearchCount", _items.Count(static row => !row.IsInstalling), _all.Count) : string.Empty;

	/// <summary>Gets the tooltip of the Open Plugin Folder button of a row.</summary>
	public string OpenFolderTooltip => WithShortcut("TombIDE.Shell.PluginManager.Tooltip.OpenFolder", ShellCommandIds.PluginOpenFolder);

	/// <summary>Gets the tooltip of the Remove from Project button of a row.</summary>
	public string RemoveTooltip => WithShortcut("TombIDE.Shell.PluginManager.Tooltip.Remove", ShellCommandIds.PluginRemove);

	/// <summary>Gets the shortcut of Remove from Project, which the menu shows; empty when the command has none.</summary>
	public string RemoveShortcut => ShellPageCommands.GetShortcut(_services.Shortcuts, ShellCommandIds.PluginRemove);

	/// <summary>Gets the tooltip of the Install button of a row whose plugin is not deployed to the engine.</summary>
	public string DeployTooltip => _text["TombIDE.Shell.PluginManager.Tooltip.Deploy"];

	/// <summary>Gets the tooltip of the Cancel Install button of the row that is installed.</summary>
	public string CancelInstallTooltip => _text["TombIDE.Shell.PluginManager.Tooltip.CancelInstall"];

	/// <summary>Asks for a zip file and installs the plugin in it.</summary>
	public IAsyncRelayCommand InstallArchiveCommand { get; }

	/// <summary>Asks for a folder and installs the plugin in it.</summary>
	public IAsyncRelayCommand InstallFolderCommand { get; }

	/// <summary>Deploys the plugins to the engine and reads the list again (Refresh Plugin List).</summary>
	public IAsyncRelayCommand RefreshCommand { get; }

	/// <summary>Shows the folder of the selected plugin in the file explorer.</summary>
	public IRelayCommand OpenFolderCommand { get; }

	/// <summary>Removes the selected plugin from the project, after the user confirmed it.</summary>
	public IAsyncRelayCommand RemoveCommand { get; }

	/// <summary>Deploys the plugins to the engine folder, for a plugin that shows Install in its row.</summary>
	public IAsyncRelayCommand DeployCommand { get; }

	/// <summary>Cancels the install that runs.</summary>
	public IRelayCommand CancelInstallCommand { get; }

	/// <summary>Empties the search box.</summary>
	public ICommand ClearSearchCommand { get; }

	private string WithShortcut(string key, string commandId)
	{
		string shortcut = ShellPageCommands.GetShortcut(_services.Shortcuts, commandId);

		return shortcut.Length == 0 ? _text[key] : _text[key] + " (" + shortcut + ")";
	}

	private Project CurrentProject()
		=> _session.Session.Project;

	private bool CanChangeProject()
		=> !_isBusy && _isSupported;

	/// <summary>
	/// Makes the plugins folder and takes the plugins of an older install (the first time the Plugin Manager of the project is shown), then does what Refresh Plugin List does: the plugins are
	/// deployed, the list is read, and the studio is told.
	/// </summary>
	/// <returns>A task that ends when the list was read for the first time.</returns>
	public Task LoadAsync()
		=> RunRefreshAsync(initialize: true, report: false);

	/// <summary>
	/// Reads the list of the plugins again; a plugin that is still there keeps its row, and the selected plugin stays selected.
	/// </summary>
	/// <param name="select">The folder of the plugin to select, or <see langword="null"/> to keep the selection.</param>
	/// <returns>A task that ends when the rows are up to date. The newest call wins: an older one that finishes later changes nothing.</returns>
	public async Task ReloadAsync(string? select = null)
	{
		int load = Interlocked.Increment(ref _loads);

		if (select is not null)
			_selectRequested = select;

		await _reloading.WaitAsync();

		try
		{
			await ReloadCoreAsync(load);
		}
		finally
		{
			_ = _reloading.Release();
		}
	}

	/// <summary>
	/// Installs plugins from what the user dropped on the list: a zip file or a folder each, one after the other.
	/// </summary>
	/// <param name="paths">The dropped paths.</param>
	/// <returns>A task that ends when the installs are done.</returns>
	public async Task InstallDroppedAsync(IEnumerable<string> paths)
	{
		PluginSource[] sources = [.. paths.Select(static path => PluginSource.FromDroppedPath(path)).OfType<PluginSource>()];

		if (!CanChangeProject())
			return;

		if (sources.Length == 0)
		{
			_services.Status.Report(_text["TombIDE.Shell.PluginManager.Drop.Nothing"]);

			return;
		}

		foreach (PluginSource source in sources)
		{
			if (!await InstallAsync(source))
				break;
		}
	}

	private async Task RunRefreshAsync(bool initialize, bool report)
	{
		if (!CanChangeProject())
			return;

		SetBusy(true);

		try
		{
			if (initialize)
				await InitializeFolderAsync();

			string? warning = null;

			try
			{
				_ = await _services.Plugins.DeployAsync(CurrentProject);
			}
			catch (PluginException exception) when (exception.Problem == PluginProblem.DeployFailed)
			{
				s_logger.Warn(exception, "The plugins of {0} could not be deployed.", _session.Name);

				warning = _errors.Describe(exception);
			}

			await ReloadAsync();
			await NotifyStudioAsync();

			if (warning is not null)
				_services.Status.Report(_text.Format("TombIDE.Shell.PluginManager.Refresh.NotDeployed", warning));
			else if (report)
				_services.Status.Report(_text["TombIDE.Shell.PluginManager.Refresh.Done"]);
		}
		catch (PluginException exception) when (exception.Problem == PluginProblem.NotSupported)
		{
			s_logger.Warn(exception, "The engine of {0} has no plugins.", _session.Name);

			MarkUnsupported();
		}
		catch (Exception exception) when (exception is PluginException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The plugins of {0} could not be refreshed.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));
		}
		finally
		{
			SetBusy(false);
		}
	}

	private async Task InitializeFolderAsync()
	{
		try
		{
			PluginMigrationResult migrated = await _services.Plugins.InitializeAsync(CurrentProject);

			int count = migrated.FromArchive.Count + migrated.FromIde.Count;

			if (count > 0)
				_services.Status.Report(_text.Format(count == 1 ? "TombIDE.Shell.PluginManager.Migration.One" : "TombIDE.Shell.PluginManager.Migration.Many", count));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
		{
			// The plugins of an older install are a convenience: the list is shown all the same.
			s_logger.Warn(exception, "The plugins of an older install could not be taken for {0}.", _session.Name);

			_services.Status.ReportFailure(_text.Format("TombIDE.Shell.PluginManager.Migration.Failed", exception.Message));
		}
	}

	private async Task ReloadCoreAsync(int load)
	{
		if (load != Volatile.Read(ref _loads))
			return;

		string? keep = _selectRequested ?? _selected?.Plugin?.FolderPath;

		_selectRequested = null;

		IReadOnlyList<PluginInfo> plugins;

		try
		{
			plugins = await _services.Plugins.ListAsync(CurrentProject);
		}
		catch (PluginException exception) when (exception.Problem == PluginProblem.NotSupported)
		{
			MarkUnsupported();

			return;
		}

		if (load != Volatile.Read(ref _loads))
			return;

		Reconcile(plugins);

		_isLoaded = true;

		_ = SelectFolder(keep);

		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(HasPlugins));
		OnPropertyChanged(nameof(PluginCount));
		OnPropertyChanged(nameof(HasNoMatches));
		OnPropertyChanged(nameof(SearchCountText));
		NotifyCommands();

		PluginsChanged?.Invoke(this, EventArgs.Empty);
	}

	private bool SelectFolder(string? folder)
	{
		PluginRowViewModel? row = folder is null ? null : _all.FirstOrDefault(candidate => string.Equals(candidate.Plugin?.FolderPath, folder, StringComparison.OrdinalIgnoreCase));

		SelectedRow = row;

		return row is not null;
	}

	private void MarkUnsupported()
	{
		_isSupported = false;

		_all.Clear();
		Apply();

		OnPropertyChanged(nameof(IsSupported));
		OnPropertyChanged(nameof(IsUnsupported));
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(HasPlugins));
		NotifyCommands();
	}

	// The rows that are still there stay the same objects (the selection and the keyboard focus survive a read), and a row takes what the newer read says.
	private void Reconcile(IReadOnlyList<PluginInfo> fresh)
	{
		var current = _all.ToDictionary(static row => row.Plugin?.FolderPath ?? string.Empty, StringComparer.OrdinalIgnoreCase);
		var wanted = new List<PluginRowViewModel>(fresh.Count);

		foreach (PluginInfo plugin in fresh)
		{
			if (current.TryGetValue(plugin.FolderPath, out PluginRowViewModel? existing))
			{
				if (existing.Plugin != plugin)
					existing.Update(plugin);

				wanted.Add(existing);
			}
			else
			{
				wanted.Add(PluginRowViewModel.For(plugin, _text));
			}
		}

		_all.Clear();
		_all.AddRange(wanted);

		Apply();
	}

	private void Apply()
	{
		string filter = _searchText.Trim();
		var shown = new List<PluginRowViewModel>(_all.Count + 1);

		shown.AddRange(filter.Length == 0 ? _all : _all.Where(row => row.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || row.DllText.Contains(filter, StringComparison.CurrentCultureIgnoreCase)));

		// The plugin that is installed always has its row, in the place that its name takes, so that the search never hides the bar and the Cancel button of a running install.
		if (_installing is not null)
		{
			int index = shown.FindIndex(row => StringComparer.CurrentCultureIgnoreCase.Compare(row.Name, _installing.Name) > 0);

			shown.Insert(index < 0 ? shown.Count : index, _installing);
		}

		for (int index = 0; index < shown.Count; index++)
		{
			if (index < _items.Count && ReferenceEquals(_items[index], shown[index]))
				continue;

			int existing = _items.IndexOf(shown[index]);

			if (existing > index)
				_items.Move(existing, index);
			else
				_items.Insert(index, shown[index]);
		}

		while (_items.Count > shown.Count)
			_items.RemoveAt(_items.Count - 1);

		OnPropertyChanged(nameof(HasNoMatches));
		OnPropertyChanged(nameof(SearchCountText));
	}

	private void SetBusy(bool busy)
	{
		if (_isBusy == busy)
			return;

		_isBusy = busy;

		OnPropertyChanged(nameof(IsBusy));
		NotifyCommands();

		BusyChanged?.Invoke(this, EventArgs.Empty);
	}

	private void NotifyCommands()
	{
		InstallArchiveCommand.NotifyCanExecuteChanged();
		InstallFolderCommand.NotifyCanExecuteChanged();
		RefreshCommand.NotifyCanExecuteChanged();
		OpenFolderCommand.NotifyCanExecuteChanged();
		RemoveCommand.NotifyCanExecuteChanged();
		DeployCommand.NotifyCanExecuteChanged();
		CancelInstallCommand.NotifyCanExecuteChanged();
	}

	// The project of the session changes on whichever thread wrote the project file; an operation reads the list again when it ends.
	private void OnSessionChanged(object? sender, EventArgs e)
		=> _services.Dispatcher.Post(() =>
		{
			if (!_isBusy)
				_ = ReloadAsync();
		});

	private void OnSelectedRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(PluginRowViewModel.NeedsDeploy) or nameof(PluginRowViewModel.Plugin))
			NotifyCommands();
	}

	private async Task InstallFromArchiveAsync()
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.PluginManager.Install.ArchiveTitle"],
			InitialFolderPath = Directory.Exists(_session.Root) ? _session.Root : null,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.PluginManager.Install.ArchiveFilter"], ["*.zip"])]
		};

		PickerResult picked = await _services.Dialogs.PickOpenFilesAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } file)
			_ = await InstallAsync(new PluginSource(Path.GetFullPath(file), PluginSourceKind.Archive));
	}

	private async Task InstallFromFolderAsync()
	{
		FolderPickerOptions options = FolderPickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.PluginManager.Install.FolderTitle"],
			InitialFolderPath = Directory.Exists(_session.Root) ? _session.Root : null
		};

		PickerResult picked = await _services.Dialogs.PickFolderAsync(_session.DialogOwner, options);

		if (picked.FirstPath is { } folder)
			_ = await InstallAsync(new PluginSource(Path.GetFullPath(folder), PluginSourceKind.Folder));
	}

	/// <summary>
	/// Installs a plugin and deploys it, with the progress in its row and in the status bar, then adds its references to the scripts through the studio of the session.
	/// </summary>
	/// <returns><see langword="true"/> when the plugin was installed; <see langword="false"/> when the install was refused, canceled or failed.</returns>
	private async Task<bool> InstallAsync(PluginSource source)
	{
		if (!CanChangeProject())
			return false;

		string name = Path.GetFileNameWithoutExtension(source.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		PluginRowViewModel row = PluginRowViewModel.ForInstall(name, _text);

		_installing = row;

		Apply();
		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(HasPlugins));

		SetBusy(true);

		using var operation = new CancellationTokenSource();

		_operation = operation;

		_services.Status.Report(_text.Format("TombIDE.Shell.PluginManager.Install.Status.Installing", name));
		ReportStatusProgress(0.0);

		PluginInstallResult? result = null;

		// Whatever the install ends with, the row of the install goes and the page is free again: a flag that stayed set would hold the project on this page for good.
		try
		{
			try
			{
				result = await _services.Plugins.InstallAsync(CurrentProject, source, new DispatchedProgress<PluginProgress>(_services.Dispatcher, progress => ReportInstall(row, progress)), operation.Token);
			}
			catch (OperationCanceledException)
			{
				_services.Status.Report(_text.Format("TombIDE.Shell.PluginManager.Install.Status.Canceled", name));
			}
			catch (Exception exception) when (exception is PluginException or IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The plugin {0} could not be installed.", source.Path);

				_services.Status.ReportFailure(_text.Format("TombIDE.Shell.PluginManager.Install.Status.Failed", name));

				await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));
			}
			finally
			{
				_operation = null;
				_installing = null;
			}

			if (result is not null)
				await FinishInstallAsync(result);
			else
				await ReloadAsync();
		}
		finally
		{
			Apply();
			OnPropertyChanged(nameof(IsEmpty));
			OnPropertyChanged(nameof(HasPlugins));

			ReportStatusProgress(null);
			SetBusy(false);
		}

		return result is not null;
	}

	private async Task FinishInstallAsync(PluginInstallResult result)
	{
		await ReloadAsync(select: result.Plugin.FolderPath);

		_services.Status.Report(result.DeployWarning is { } warning
			? _text.Format("TombIDE.Shell.PluginManager.Install.Status.InstalledNotDeployed", result.Plugin.Name, warning)
			: _text.Format("TombIDE.Shell.PluginManager.Install.Status.Installed", result.Plugin.Name));

		// The plugin is named in the script (Plugin=) and has its string in the language file, as the old Plugin Manager asked for both; the studio then reads the plugin mnemonics again.
		try
		{
			await _session.ScriptRequests.AddPluginAsync(result.Script);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The scripts of {0} did not take the plugin {1}.", _session.Name, result.Plugin.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.PluginManager.Install.RegisterFailed", result.Plugin.Name, exception.Message));
		}

		await NotifyStudioAsync();
	}

	private void ReportInstall(PluginRowViewModel row, PluginProgress progress)
	{
		row.ReportInstall(progress);

		CancelInstallCommand.NotifyCanExecuteChanged();
		ReportStatusProgress(progress.Fraction);
	}

	private void ReportStatusProgress(double? fraction)
	{
		if (_session.IsActive)
			_services.Status.ReportProgress(fraction, null);
	}

	private void CancelInstall()
	{
		if (_installing is { CanCancelInstall: true })
			_operation?.Cancel();
	}

	// The studio reads the plugin mnemonics again; the list does not wait for it to be useful, and a studio that cannot follow is told to the user, as the old Plugin Manager did.
	private async Task NotifyStudioAsync()
	{
		try
		{
			await _session.ScriptRequests.PluginsChangedAsync();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio of {0} could not follow the change of the plugins.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.PluginManager.Studio.Failed", exception.Message));
		}
	}

	private async Task RemoveSelectedAsync()
	{
		if (_selected?.Plugin is not { } plugin || !CanChangeProject())
			return;

		// A plugin whose files are gone is not removed: the list is read again, as the old list did.
		if (!File.Exists(plugin.DllPath))
		{
			await ReloadAsync();

			return;
		}

		if (!await _services.Prompts.ConfirmAsync(
			_text["TombIDE.Shell.PluginManager.Remove.Title"],
			_text.Format("TombIDE.Shell.PluginManager.Remove.Message", plugin.Name),
			_text["TombIDE.Shell.PluginManager.Remove.ConfirmButton"],
			_text["TombIDE.Shell.PluginManager.Remove.Cancel"]))
		{
			return;
		}

		int index = _all.FindIndex(row => ReferenceEquals(row.Plugin, plugin));
		string? next = _all.Count > 1 && index >= 0 ? _all[index + 1 < _all.Count ? index + 1 : index - 1].Plugin?.FolderPath : null;

		SetBusy(true);

		try
		{
			PluginRemoveResult removed = await _services.Plugins.RemoveAsync(CurrentProject, plugin);

			_services.Status.Report(removed.DeployWarning is { } warning
				? _text.Format("TombIDE.Shell.PluginManager.Remove.StatusNotDeployed", removed.RemovedName, warning)
				: _text.Format("TombIDE.Shell.PluginManager.Remove.Status", removed.RemovedName));

			await ReloadAsync(next);
			await NotifyStudioAsync();
		}
		catch (Exception exception) when (exception is PluginException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The plugin {0} could not be removed.", plugin.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));

			await ReloadAsync();
		}
		finally
		{
			SetBusy(false);
		}
	}

	private async Task DeploySelectedAsync()
	{
		if (_selected?.Plugin is not { } plugin || !CanChangeProject())
			return;

		SetBusy(true);

		try
		{
			_ = await _services.Plugins.DeployAsync(CurrentProject);

			_services.Status.Report(_text.Format("TombIDE.Shell.PluginManager.Deploy.Status", plugin.Name));

			await ReloadAsync();
			await NotifyStudioAsync();
		}
		catch (Exception exception) when (exception is PluginException or IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The plugins of {0} could not be deployed.", _session.Name);

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));
		}
		finally
		{
			SetBusy(false);
		}
	}

	private void OpenFolder()
	{
		if (_selected?.Plugin is not { } plugin)
			return;

		if (!Directory.Exists(plugin.FolderPath))
		{
			_services.Status.Report(_text.Format("TombIDE.Shell.PluginManager.Status.OpenFolderMissing", plugin.FolderPath));

			if (!_isBusy)
				_ = ReloadAsync();

			return;
		}

		try
		{
			_services.Starter.OpenFolder(plugin.FolderPath);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder {0} could not be shown.", plugin.FolderPath);

			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.StartPage.OpenFolderFailed", plugin.FolderPath, exception.Message));
		}
	}
}
