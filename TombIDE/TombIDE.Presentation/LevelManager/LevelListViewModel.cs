using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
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
using TombIDE.Core.LevelManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The list pane of the Level Manager: the levels of the project in the order of the project file, the search that narrows
/// them by name, the reorder (drag and drop, <c>Alt+Up</c> and <c>Alt+Down</c>, off while the search is active), the actions of the selected level, and the commands that change the list as
/// a whole (Create, Import, Refresh).
/// </summary>
/// <remarks>
/// <para>
/// The list works on the session and never on a project it was given once: every write goes through the project of the session as it is when the write has its turn, so a rename of the
/// project that runs meanwhile does not send the write to the old file. The rows are reconciled with the project, not replaced: a row that is still there stays the same object, which keeps
/// the selection, the keyboard focus and the build state of the level when the list changes under them.
/// </para>
/// <para>
/// Rename Level and Re-build Level are set by the page (<see cref="LevelRenameFlow"/> and the build output): their buttons stay disabled until it sets <see cref="RenameLevelAsync"/> and <see cref="RebuildLevelAsync"/>.
/// </para>
/// </remarks>
public sealed class LevelListViewModel : ObservableObject, IDisposable, IRecipient<SessionChangedMessage>
{
	private const int MaxNamedFailures = 10;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly Localizer _text;
	private readonly LevelErrorText _errors;
	private readonly ObservableCollection<LevelRowViewModel> _items = [];
	private readonly List<LevelRowViewModel> _all = [];

	// The rows that a build made for levels that the list has not read yet.
	private readonly List<LevelRowViewModel> _ahead = [];
	private readonly SemaphoreSlim _reloading = new(1, 1);

	private Func<LevelRowViewModel, Task>? _rename;
	private Func<LevelRowViewModel, Task>? _rebuild;
	private LevelRowViewModel? _selected;
	private string _searchText = string.Empty;
	private int _loads;
	private Project? _knownProject;
	private ProjectLevel? _selectRequested;
	private bool _scanRequested;
	private bool _reportRequested;
	private IReadOnlyList<Prj2Repair> _repairs = [];
	private IReadOnlyList<LevelEntry> _keptSettings = [];
	private IReadOnlyList<Prj2UpdateFailure> _failures = [];
	private int _running;
	private bool _isLoaded;
	private bool _isBuildRunning;

	/// <summary>
	/// Creates the list.
	/// </summary>
	/// <param name="session">The project whose levels the list shows.</param>
	/// <param name="services">What the list needs from the application.</param>
	public LevelListViewModel(ProjectSessionViewModel session, LevelManagerServices services)
	{
		_session = session;
		_services = services;
		_text = services.Text;
		_errors = new LevelErrorText(_text);

		Items = new ReadOnlyObservableCollection<LevelRowViewModel>(_items);

		CreateCommand = new RelayCommand(() => _ = _session.NavigateTo(ShellPageIds.NewLevel), () => !IsBusy && !IsBuildRunning);
		ImportCommand = new AsyncRelayCommand(ImportAsync, () => !IsBusy && !IsBuildRunning);
		RefreshCommand = new AsyncRelayCommand(() => ReloadAsync(scan: true, reportScan: true), () => !IsBusy);
		OpenInEditorCommand = new RelayCommand(OpenInEditor, () => _selected is not null);
		OpenFolderCommand = new RelayCommand(OpenFolder, () => _selected is not null);
		DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => _selected is { IsBuilding: false } && !IsBusy);
		MoveUpCommand = new AsyncRelayCommand(() => MoveSelectedAsync(-1), () => CanMove(-1));
		MoveDownCommand = new AsyncRelayCommand(() => MoveSelectedAsync(1), () => CanMove(1));
		RenameCommand = new AsyncRelayCommand(RenameSelectedAsync, () => _selected is { IsBuilding: false } && RenameLevelAsync is not null && !IsBusy);
		RebuildCommand = new AsyncRelayCommand(RebuildSelectedAsync, () => _selected is { IsBuilding: false } && RebuildLevelAsync is not null);
		ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);

		Tiles =
		[
			new ShellTileViewModel(_text["TombIDE.Shell.LevelManager.Tile.New.Title"], _text["TombIDE.Shell.LevelManager.Tile.New.Text"], "General/plus_math", CreateCommand, "TileCreateLevel", IsOnLowPane: true),
			new ShellTileViewModel(_text["TombIDE.Shell.LevelManager.Tile.Import.Title"], _text["TombIDE.Shell.LevelManager.Tile.Import.Text"], "General/Import", ImportCommand, "TileImportLevel", IsOnLowPane: true)
		];
	}

	/// <summary>Gets the two tiles of the empty list: Create a New Level and Import an Existing Level. They run the commands of the toolbar band.</summary>
	public IReadOnlyList<ShellTileViewModel> Tiles { get; }

	/// <summary>Gets the rows that the list shows, in order; the search narrows them.</summary>
	public ReadOnlyObservableCollection<LevelRowViewModel> Items { get; }

	/// <summary>Raised when the selected level, or what is known about it, changed.</summary>
	public event EventHandler? SelectionChanged;

	/// <summary>Raised when the levels of the list changed: one was added, removed or moved, or the list was read.</summary>
	public event EventHandler? LevelsChanged;

	/// <summary>
	/// Gets or sets what Rename Level does with the selected level. While it is <see langword="null"/> the button and the menu item are disabled.
	/// </summary>
	public Func<LevelRowViewModel, Task>? RenameLevelAsync
	{
		get => _rename;
		set
		{
			if (SetProperty(ref _rename, value))
				RenameCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Gets or sets what Re-build Level does with the selected level. While it is <see langword="null"/> the button and the menu item are disabled.
	/// </summary>
	public Func<LevelRowViewModel, Task>? RebuildLevelAsync
	{
		get => _rebuild;
		set
		{
			if (SetProperty(ref _rebuild, value))
				RebuildCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Gets every level of the list, in order, whether the search shows it or not.</summary>
	public IReadOnlyList<LevelRowViewModel> AllRows => _all;

	/// <summary>
	/// Finds the row of a level. Two levels can be in one folder, so a row is known by the folder and the name together.
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The row, or <see langword="null"/> when the list does not show the level.</returns>
	public LevelRowViewModel? FindRow(ProjectLevel level)
		=> _all.FirstOrDefault(row => IsSame(row.Level, level));

	/// <summary>
	/// Finds the rows of the levels of a project that can be ahead of the list, which reads the project a moment later. A level that got another name is still in its folder. It comes after the levels that
	/// kept theirs, because two levels can be in one folder.
	/// </summary>
	/// <param name="levels">All levels of the project.</param>
	/// <returns>The row of each level, also one that <see cref="AddAhead"/> made, or <see langword="null"/> for a level that has none.</returns>
	public IReadOnlyList<LevelRowViewModel?> FindRows(IReadOnlyList<ProjectLevel> levels)
	{
		List<LevelRowViewModel> left = [.. _all, .. _ahead];
		var found = new LevelRowViewModel?[levels.Count];

		foreach (Func<ProjectLevel, ProjectLevel, bool> isSame in new Func<ProjectLevel, ProjectLevel, bool>[] { IsSame, IsSameFolder })
		{
			for (int index = 0; index < levels.Count; index++)
			{
				if (found[index] is not null || left.Find(row => isSame(row.Level, levels[index])) is not { } row)
					continue;

				_ = left.Remove(row);
				found[index] = row;
			}
		}

		return found;
	}

	/// <summary>
	/// Makes the row of a level that the list has not read yet. The list takes it over when it reads the level, so that a level that is being built is marked, and keeps its folder and its files.
	/// </summary>
	/// <param name="level">The level, which has no row (<see cref="FindRows"/>).</param>
	/// <returns>The row.</returns>
	internal LevelRowViewModel AddAhead(ProjectLevel level)
	{
		var row = LevelRowViewModel.Describe(level, _text);

		_ahead.Add(row);

		return row;
	}

	private static bool IsSame(ProjectLevel one, ProjectLevel other)
		=> IsSameFolder(one, other) && one.Name == other.Name;

	private static bool IsSameFolder(ProjectLevel one, ProjectLevel other)
		=> string.Equals(one.Directory, other.Directory, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Gets or sets a value indicating whether a build runs. Create a New Level and Import an Existing Level are disabled while it does; the page sets it from the build output.
	/// </summary>
	public bool IsBuildRunning
	{
		get => _isBuildRunning;
		set
		{
			if (!SetProperty(ref _isBuildRunning, value))
				return;

			NotifyCommands();
		}
	}

	/// <summary>Gets or sets the selected level, or <see langword="null"/> when none is selected.</summary>
	public LevelRowViewModel? SelectedRow
	{
		get => _selected;
		set
		{
			LevelRowViewModel? previous = _selected;

			if (!SetProperty(ref _selected, value))
				return;

			// Re-build Level follows the build state of the selected level.
			if (previous is not null)
				previous.PropertyChanged -= OnSelectedRowChanged;

			if (value is not null)
				value.PropertyChanged += OnSelectedRowChanged;

			OnPropertyChanged(nameof(HasSelection));
			NotifyCommands();

			SelectionChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether a level is selected.</summary>
	public bool HasSelection => _selected is not null;

	/// <summary>Gets or sets the text of the search box; it narrows the list by the name of the level.</summary>
	public string SearchText
	{
		get => _searchText;
		set
		{
			if (!SetProperty(ref _searchText, value))
				return;

			OnPropertyChanged(nameof(HasSearchText));
			OnPropertyChanged(nameof(IsFiltered));
			OnPropertyChanged(nameof(CanReorder));
			OnPropertyChanged(nameof(ReorderHint));

			Apply();
			NotifyCommands();
		}
	}

	/// <summary>Gets a value indicating whether the search box holds text.</summary>
	public bool HasSearchText => _searchText.Length > 0;

	/// <summary>Gets a value indicating whether the search narrows the list: the order cannot be changed then.</summary>
	public bool IsFiltered => _searchText.Trim().Length > 0;

	/// <summary>Gets a value indicating whether the order of the levels can be changed now: no search is active, and no change runs.</summary>
	public bool CanReorder => !IsFiltered && !IsBusy;

	/// <summary>Gets a value indicating whether a change of the list is being written.</summary>
	public bool IsBusy => _running > 0;

	/// <summary>Gets a value indicating whether the project lists no level: the list shows its empty state with the two tiles.</summary>
	public bool IsEmpty => _isLoaded && _all.Count == 0;

	/// <summary>Gets a value indicating whether the project lists levels (or the list was not read yet).</summary>
	public bool HasLevels => !IsEmpty;

	/// <summary>Gets a value indicating whether the search matches no level of a list that has levels.</summary>
	public bool HasNoMatches => IsFiltered && _all.Count > 0 && _items.Count == 0;

	/// <summary>Gets the number of levels that the project lists.</summary>
	public int LevelCount => _isLoaded ? _all.Count : CurrentProject().Document.Levels.Count;

	/// <summary>Gets the text in the search box while a search is active: "1 of 4".</summary>
	public string SearchCountText => IsFiltered ? _text.Format("TombIDE.Shell.LevelManager.SearchCount", _items.Count, _all.Count) : string.Empty;

	/// <summary>Gets the hint at the left of the action row: how to reorder, or why the order cannot be changed.</summary>
	public string ReorderHint => IsFiltered
		? _text["TombIDE.Shell.LevelManager.Hint.Filtered"]
		: _text.Format("TombIDE.Shell.LevelManager.Hint.Reorder", KeepTogether(MoveUpShortcut), KeepTogether(MoveDownShortcut));

	// A word joiner around each plus sign, so that a hint that wraps does not break inside a key combination ("Alt" at the end of a line and "+Down" at the start of the next).
	private static string KeepTogether(string shortcut)
		=> shortcut.Replace("+", "\u2060+\u2060", StringComparison.Ordinal);

	/// <summary>Gets the tooltip of the Rename Level button of a row.</summary>
	public string RenameTooltip => WithShortcut("TombIDE.Shell.LevelManager.Tooltip.Rename", ShellCommandIds.LevelRename);

	/// <summary>Gets the tooltip of the Open Level Folder button of a row.</summary>
	public string OpenFolderTooltip => _text["TombIDE.Shell.LevelManager.Tooltip.OpenFolder"];

	/// <summary>Gets the tooltip of the Delete Level button of a row.</summary>
	public string DeleteTooltip => WithShortcut("TombIDE.Shell.LevelManager.Tooltip.Delete", ShellCommandIds.LevelDelete);

	/// <summary>Gets the shortcut of Open in Tomb Editor, which the menu shows.</summary>
	public string OpenInEditorShortcut => _services.Shortcuts.Get(ShellCommandIds.LevelOpenInEditor);

	/// <summary>Gets the shortcut of Rename Level, which the menu shows.</summary>
	public string RenameShortcut => _services.Shortcuts.Get(ShellCommandIds.LevelRename);

	/// <summary>Gets the shortcut of Delete Level, which the menu shows.</summary>
	public string DeleteShortcut => ShellPageCommands.GetShortcut(_services.Shortcuts, ShellCommandIds.LevelDelete);

	/// <summary>Gets the shortcut of Move Up, which the menu shows.</summary>
	public string MoveUpShortcut => _services.Shortcuts.Get(ShellCommandIds.LevelMoveUp);

	/// <summary>Gets the shortcut of Move Down, which the menu shows.</summary>
	public string MoveDownShortcut => _services.Shortcuts.Get(ShellCommandIds.LevelMoveDown);

	/// <summary>Opens the New Level page.</summary>
	public IRelayCommand CreateCommand { get; }

	/// <summary>Asks for a <c>.prj2</c> file and opens the Import Level page for it.</summary>
	public IAsyncRelayCommand ImportCommand { get; }

	/// <summary>Scans the levels folder for levels that the project does not list, and reads the list again.</summary>
	public IAsyncRelayCommand RefreshCommand { get; }

	/// <summary>Opens the selected level in the level editor.</summary>
	public IRelayCommand OpenInEditorCommand { get; }

	/// <summary>Shows the folder of the selected level in the file explorer.</summary>
	public IRelayCommand OpenFolderCommand { get; }

	/// <summary>Removes the selected level from the list, after the user confirmed it.</summary>
	public IAsyncRelayCommand DeleteCommand { get; }

	/// <summary>Moves the selected level up the list (<c>Alt+Up</c>).</summary>
	public IAsyncRelayCommand MoveUpCommand { get; }

	/// <summary>Moves the selected level down the list (<c>Alt+Down</c>).</summary>
	public IAsyncRelayCommand MoveDownCommand { get; }

	/// <summary>Renames the selected level.</summary>
	public IAsyncRelayCommand RenameCommand { get; }

	/// <summary>Builds the selected level again.</summary>
	public IAsyncRelayCommand RebuildCommand { get; }

	/// <summary>Empties the search box.</summary>
	public ICommand ClearSearchCommand { get; }

	private Project CurrentProject()
		=> _session.Session.Project;

	private void OnSelectedRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		// A level that is built or waits for its build keeps its folder and its files: Tomb Editor reads them, and the queued request names them.
		if (e.PropertyName == nameof(LevelRowViewModel.IsBuilding))
		{
			RebuildCommand.NotifyCanExecuteChanged();
			RenameCommand.NotifyCanExecuteChanged();
			DeleteCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Reads the list of the project again. A level that is still there keeps its row, and the selected level stays selected.
	/// </summary>
	/// <param name="scan">Whether the levels folder is scanned first for levels that the project does not list (the start-up scan and Refresh List).</param>
	/// <param name="select">The level to select, or <see langword="null"/> to keep the selection.</param>
	/// <param name="reportScan">Whether a scan that finds nothing says so in the status bar.</param>
	/// <returns>A task that ends when the rows are up to date. The newest call wins: an older one that finishes later changes nothing.</returns>
	public async Task ReloadAsync(bool scan = false, ProjectLevel? select = null, bool reportScan = false)
		=> await ReloadAsync(scan, select, reportScan, from: null);

	/// <summary>
	/// Reads the list again after a change that gave the project back: the rows follow that project, which is the newest that the caller knows (the session takes the same change on its own,
	/// which can come a moment later).
	/// </summary>
	/// <param name="known">The project that the change gave back.</param>
	/// <param name="select">The level to select, or <see langword="null"/> to keep the selection.</param>
	/// <returns>A task that ends when the rows are up to date.</returns>
	public Task ReloadFromAsync(Project known, ProjectLevel? select = null)
		=> ReloadAsync(scan: false, select, reportScan: false, from: known);

	private Task ReloadAsync(bool scan, ProjectLevel? select, bool reportScan, Project? from)
		=> Reloaded = ReadAsync(scan, select, reportScan, from);

	private async Task ReadAsync(bool scan, ProjectLevel? select, bool reportScan, Project? from)
	{
		int load = Interlocked.Increment(ref _loads);

		// A scan or a selection that a newer read supersedes is not lost: the read that runs does it.
		if (select is not null)
			_selectRequested = select;

		_knownProject = from ?? _knownProject;

		if (scan)
		{
			_scanRequested = true;
			_reportRequested |= reportScan;
		}

		// The reads run one after the other: the one that is not the newest any more is dropped before it touches the rows.
		await _reloading.WaitAsync();

		try
		{
			await ReloadCoreAsync(load);
		}
		finally
		{
			_ = _reloading.Release();
		}

		// A read that a newer one superseded ends when the newer one has put its rows in, so that a caller that waits for it sees the list as the newest read left it.
		if (load != Volatile.Read(ref _loads))
		{
			await _reloading.WaitAsync();

			_ = _reloading.Release();
		}

		// The list does not wait for the user to close the boxes.
		(IReadOnlyList<Prj2Repair> repairs, string settings) = (_repairs, DescribeSettingsNotSet());
		(_repairs, _keptSettings, _failures) = ([], [], []);
		_ = ShowScanNoticesAsync(repairs, settings);
	}

	private async Task ShowScanNoticesAsync(IReadOnlyList<Prj2Repair> repairs, string settings)
	{
		await Prj2RepairNotice.ShowAsync(_services.Prompts, _text["TombIDE.Shell.Title"], repairs);

		if (settings.Length > 0)
			await _services.Prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], settings);
	}

	// The new levels that a build could make for another game, or an empty text when there is none.
	private string DescribeSettingsNotSet()
	{
		List<string> parts = [];

		if (_keptSettings.Count > 0)
			parts.Add(_text.Format("TombIDE.Shell.LevelManager.Scan.KeptSettings", string.Join(", ", _keptSettings.Select(static level => level.Name))));

		if (_failures.Count > 0)
		{
			string levelsFolder = CurrentProject().LevelsDirectory;

			List<string> files = [.. _failures.Take(MaxNamedFailures).Select(failure => Path.GetRelativePath(levelsFolder, failure.FilePath) + ": " + failure.Message)];

			if (_failures.Count > MaxNamedFailures)
				files.Add(_text.Format("TombIDE.Shell.LevelManager.Scan.SettingsFailedMore", _failures.Count - MaxNamedFailures));

			parts.Add(_text.Format(_failures.Count == 1 ? "TombIDE.Shell.LevelManager.Scan.SettingsFailedOne" : "TombIDE.Shell.LevelManager.Scan.SettingsFailed", _failures.Count, string.Join(Environment.NewLine, files)));
		}

		if (parts.Count > 0)
			parts.Add(_text["TombIDE.Shell.LevelManager.Scan.CheckSettings"]);

		return string.Join(Environment.NewLine + Environment.NewLine, parts);
	}

	private async Task ReloadCoreAsync(int load)
	{
		if (load != Volatile.Read(ref _loads))
			return;

		ProjectLevel? select = _selectRequested;
		bool scan = _scanRequested;
		bool report = _reportRequested;

		Project? known = _knownProject;

		_selectRequested = null;
		_scanRequested = false;
		_reportRequested = false;
		_knownProject = null;

		Project? scanned = scan ? await ScanAsync(report) : null;

		// The project that a write gave back is the newest that the caller knows; the session takes the same change on its own, which can come a moment later.
		Project project = scanned ?? known ?? CurrentProject();
		LevelRowViewModel[] rows = await Task.Run(() => project.ListLevels().Select(level => LevelRowViewModel.Describe(level, _text)).ToArray());

		if (load != Volatile.Read(ref _loads))
			return;

		// A level that got another name keeps its row, so the selection goes by the row.
		LevelRowViewModel? selected = _selected;

		Reconcile(rows);

		_isLoaded = true;
		SelectedRow = select is not null ? FindRow(select) : selected is not null && _all.Contains(selected) ? selected : null;

		OnPropertyChanged(nameof(IsEmpty));
		OnPropertyChanged(nameof(HasLevels));
		OnPropertyChanged(nameof(LevelCount));
		OnPropertyChanged(nameof(HasNoMatches));
		OnPropertyChanged(nameof(SearchCountText));
		NotifyCommands();

		LevelsChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// Moves a level to another place of the list: the drop of a drag.
	/// </summary>
	/// <param name="row">The level that was dragged.</param>
	/// <param name="insertionIndex">The place that the level was dropped at, in the list as it is now: <c>0</c> is above the first level, and the number of levels is below the last. The place
	/// right above or right below the level itself changes nothing.</param>
	/// <returns>A task that ends when the order is written.</returns>
	public async Task MoveRowAsync(LevelRowViewModel row, int insertionIndex)
	{
		if (!CanReorder)
			return;

		int from = _all.IndexOf(row);

		if (from < 0)
			return;

		int target = Math.Clamp(insertionIndex > from ? insertionIndex - 1 : insertionIndex, 0, _all.Count - 1);

		if (target != from)
			await ChangeAsync(() => _services.Levels.MoveAsync(CurrentProject, row.Level, target), row.Level);
	}

	private bool CanMove(int offset)
		=> CanReorder && _selected is not null && _all.IndexOf(_selected) is var index && index >= 0 && index + offset >= 0 && index + offset < _all.Count;

	private Task MoveSelectedAsync(int offset)
		=> _selected is { } row && CanMove(offset) ? ChangeAsync(() => _services.Levels.MoveByAsync(CurrentProject, row.Level, offset), row.Level) : Task.CompletedTask;

	private Task RenameSelectedAsync()
		=> _selected is { IsBuilding: false } row && RenameLevelAsync is { } rename ? rename(row) : Task.CompletedTask;

	private Task RebuildSelectedAsync()
		=> _selected is { IsBuilding: false } row && RebuildLevelAsync is { } rebuild ? rebuild(row) : Task.CompletedTask;

	// A change of the list is written one at a time: the buttons wait, so that a second Alt+Up does not start before the first has its turn.
	private async Task ChangeAsync(Func<Task<Project>> change, ProjectLevel? select)
	{
		if (RefuseWhileBusy())
			return;

		SetRunning(+1);

		try
		{
			Project changed = await change();

			await ReloadAsync(scan: false, select, reportScan: false, from: changed);
		}
		catch (LevelOperationException exception)
		{
			s_logger.Warn(exception, "The list of levels could not be changed.");

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			s_logger.Warn(exception, "The project file could not be written.");

			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));
		}
		finally
		{
			SetRunning(-1);
		}
	}

	// An operation without a page (an engine update of an agent) works in the folders that this changes too.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _text);

	private void SetRunning(int delta)
	{
		_running += delta;

		OnPropertyChanged(nameof(IsBusy));
		OnPropertyChanged(nameof(CanReorder));
		NotifyCommands();
	}

	private async Task<Project?> ScanAsync(bool report)
	{
		try
		{
			LevelScanResult result = await _services.Scanner.ScanAsync(CurrentProject);

			_repairs = [.. _repairs, .. result.Repairs];
			_keptSettings = [.. _keptSettings, .. result.KeptSettings];
			_failures = [.. _failures, .. result.Failures];

			if (result.AddedLevels.Count > 0)
				_services.Status.Report(_text.Format(result.AddedLevels.Count == 1 ? "TombIDE.Shell.LevelManager.Scan.AddedOne" : "TombIDE.Shell.LevelManager.Scan.Added", result.AddedLevels.Count));
			else if (report)
				_services.Status.Report(_text["TombIDE.Shell.LevelManager.Scan.None"]);

			if (result.StrayPrj2Files.Count > 0)
				_services.Status.Report(_text.Format("TombIDE.Shell.LevelManager.Scan.Stray", result.StrayPrj2Files.Count));

			return result.Project;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ProjectFileException)
		{
			// The levels that the project lists are shown all the same.
			s_logger.Warn(exception, "The levels folder of {0} could not be scanned.", _session.Name);

			_services.Status.ReportFailure(_text.Format("TombIDE.Shell.LevelManager.Scan.Failed", exception.Message));

			return null;
		}
	}

	// The rows that are still there stay the same objects (the selection, the keyboard focus and the build state of a level survive a change of the list), and the collections are brought to the
	// new order by moves, so that a list box keeps the container of a row that only changed its place.
	private void Reconcile(LevelRowViewModel[] fresh)
	{
		IReadOnlyList<LevelRowViewModel?> wanted = FindRows([.. fresh.Select(static row => row.Level)]);

		_all.Clear();
		_ = _ahead.RemoveAll(row => wanted.Contains(row));

		for (int index = 0; index < fresh.Length; index++)
		{
			LevelRowViewModel row = fresh[index];

			if (wanted[index] is not { } existing)
			{
				_all.Add(row);

				continue;
			}

			if (existing.Level != row.Level || existing.FileText != row.FileText || existing.Health != row.Health)
				existing.Update(row.Level, row.FileText, row.Health);

			_all.Add(existing);
		}

		Apply();
	}

	private void Apply()
	{
		string filter = _searchText.Trim();
		LevelRowViewModel[] shown = filter.Length == 0 ? [.. _all] : [.. _all.Where(row => row.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))];

		for (int index = 0; index < shown.Length; index++)
		{
			if (index < _items.Count && ReferenceEquals(_items[index], shown[index]))
				continue;

			int existing = _items.IndexOf(shown[index]);

			if (existing > index)
				_items.Move(existing, index);
			else
				_items.Insert(index, shown[index]);
		}

		while (_items.Count > shown.Length)
			_items.RemoveAt(_items.Count - 1);

		OnPropertyChanged(nameof(HasNoMatches));
		OnPropertyChanged(nameof(SearchCountText));
	}

	private void NotifyCommands()
	{
		CreateCommand.NotifyCanExecuteChanged();
		ImportCommand.NotifyCanExecuteChanged();
		RefreshCommand.NotifyCanExecuteChanged();
		OpenInEditorCommand.NotifyCanExecuteChanged();
		OpenFolderCommand.NotifyCanExecuteChanged();
		DeleteCommand.NotifyCanExecuteChanged();
		MoveUpCommand.NotifyCanExecuteChanged();
		MoveDownCommand.NotifyCanExecuteChanged();
		RenameCommand.NotifyCanExecuteChanged();
		RebuildCommand.NotifyCanExecuteChanged();
	}

	private string WithShortcut(string key, string commandId)
	{
		string shortcut = ShellPageCommands.GetShortcut(_services.Shortcuts, commandId);

		return shortcut.Length == 0 ? _text[key] : _text[key] + " (" + shortcut + ")";
	}

	/// <summary>
	/// Gets the task of the newest read of the list, for a test that waits for the work of the list, or that sees that no read was started. It is complete before the first read.
	/// </summary>
	internal Task Reloaded { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Lets go of the messenger of the session; the Level Manager page calls it when the session ends.
	/// </summary>
	public void Dispose()
		=> _session.Messenger.UnregisterAll(this);

	/// <inheritdoc/>
	// The project of the session changed: the levels are read again.
	public void Receive(SessionChangedMessage message)
	{
		if (ReferenceEquals(message.Session, _session.Session))
			_ = ReloadAsync();
	}

	private async Task ImportAsync()
	{
		Project project = CurrentProject();

		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.LevelManager.Import.PickerTitle"],
			InitialFolderPath = project.Root,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.LevelManager.Import.PickerFilter"], ["*.prj2"])]
		};

		PickerResult picked = await _services.Dialogs.PickOpenFilesAsync(_session.DialogOwner, options);

		if (picked.FirstPath is not { } file)
			return;

		// A file that cannot be imported never gets a page: the reason is said at once.
		try
		{
			LevelImporter.CheckSource(project, Path.GetFullPath(file));
		}
		catch (LevelOperationException exception)
		{
			await _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _errors.Describe(exception));

			return;
		}

		_ = _session.NavigateTo(ShellPageIds.ImportLevel, Path.GetFullPath(file));
	}

	private void OpenInEditor()
	{
		if (_selected is not { } row)
			return;

		var launcher = new LevelEditorLauncher(_services.Tools, _services.Starter);
		LevelEditorStart start = launcher.Prepare(row.Level);

		if (!start.IsReady)
		{
			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], start.Program is null ? _text["TombIDE.Shell.LevelManager.Open.NoEditor"] : _text.Format("TombIDE.Shell.LevelManager.Open.Invalid", row.Name, _text["TombIDE.Shell.LevelManager.Health." + start.Health]));

			return;
		}

		try
		{
			_ = launcher.Start(start);

			_services.Status.Report(_text.Format("TombIDE.Shell.LevelManager.Open.Status", row.Name));
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The level editor could not open {0}.", start.File);

			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.LevelManager.Open.Failed", row.Name, exception.Message));
		}
	}

	private void OpenFolder()
	{
		if (_selected is not { } row)
			return;

		if (!Directory.Exists(row.Level.Directory))
		{
			_services.Status.Report(_text.Format("TombIDE.Shell.LevelManager.Status.OpenFolderMissing", row.Level.Directory));

			return;
		}

		try
		{
			_services.Starter.OpenFolder(row.Level.Directory);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder {0} could not be shown.", row.Level.Directory);

			_ = _services.Prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.StartPage.OpenFolderFailed", row.Level.Directory, exception.Message));
		}
	}

	// Delete Level...: an internal level sends its folder to the recycle bin (the legacy question), an external level, or one whose folder is gone, or that is a link or of another level too, only leaves the list and its files are never touched.
	private async Task DeleteAsync()
	{
		if (_selected is not { IsBuilding: false } row || RefuseWhileBusy())
			return;

		// The level that the question names is the one that goes, whatever the row shows by then.
		ProjectLevel level = row.Level;
		LevelRemovalPlan plan = LevelRemovalPlan.For(CurrentProject(), level);

		if (!await LevelQuestions.ConfirmDeleteAsync(_services.Prompts, _text, level.Name, plan))
			return;

		int index = _all.IndexOf(row);
		ProjectLevel? next = index >= 0 && _all.Count > 1 ? _all[index + 1 < _all.Count ? index + 1 : index - 1].Level : null;

		await ChangeAsync(
			async () =>
			{
				LevelRemovalResult removed = await _services.Levels.RemoveAsync(CurrentProject, level, plan.RecyclesFolder);

				_services.Status.Report(_text.Format("TombIDE.Shell.LevelManager.Delete.Status", level.Name));

				return removed.Project;
			},
			next);
	}
}
