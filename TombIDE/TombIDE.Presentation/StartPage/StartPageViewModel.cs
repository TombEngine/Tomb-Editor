using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.StartPage;

/// <summary>
/// The start page: the projects that are open and the recent projects in groups by the time of their last opening, a search box over their names
/// and folders, the inline actions and the context menu of a row, missing projects that are marked and can be found again or removed, the three tiles (New, Open, Import) and, when no
/// project was ever opened, the first-run empty state.
/// </summary>
/// <remarks>
/// <para>
/// The list is one flat sequence of <see cref="StartPageListItem"/> rows (headings and projects) that is
/// built again from the list of projects and the open sessions whenever one of them changes; the selected project stays selected across it.
/// </para>
/// <para>
/// The projects of the last run are not listed as a session here: the project that was in front opens at the start when the user asked for it (<see cref="LastProjectTracker"/>).
/// </para>
/// </remarks>
public sealed class StartPageViewModel : ObservableObject
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IRecentProjectsStore _recents;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IProgramStarter _starter;
	private readonly IShellStatus _status;
	private readonly IShellPrompts _prompts;
	private readonly Localizer _text;
	private readonly IUiDispatcher _dispatcher;
	private readonly TimeProvider _clock;
	private readonly ObservableCollection<StartPageListItem> _items = [];

	private ShellViewModel? _shell;
	private IReadOnlyList<ShellTileViewModel> _tiles = [];
	private StartPageProjectRow? _selected;

	// The project that the user chose, also while the search hides it.
	private string _chosenFile = string.Empty;
	private bool _isApplying;
	private string _searchText = string.Empty;
	private int _refreshes;
	private string[] _snapshot = [];
	private bool _hasProjects;
	private int _openCount;
	private int _totalCount;

	/// <summary>
	/// Creates the start page.
	/// </summary>
	/// <param name="recents">The list of projects.</param>
	/// <param name="summaries">Reads the name and the engine of a project that is not open.</param>
	/// <param name="starter">Shows a folder in the file explorer.</param>
	/// <param name="status">Where the page tells what it did (and offers Undo).</param>
	/// <param name="prompts">Tells the user what could not be done.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">Brings the changes of the list, which can be made on any thread, to the UI thread.</param>
	/// <param name="clock">The clock that the groups of the list count days with.</param>
	public StartPageViewModel(
		IRecentProjectsStore recents,
		IRecentProjectSummaryReader summaries,
		IProgramStarter starter,
		IShellStatus status,
		IShellPrompts prompts,
		Localizer text,
		IUiDispatcher dispatcher,
		TimeProvider clock)
	{
		_recents = recents;
		_summaries = summaries;
		_starter = starter;
		_status = status;
		_prompts = prompts;
		_text = text;
		_dispatcher = dispatcher;
		_clock = clock;

		Items = new ReadOnlyObservableCollection<StartPageListItem>(_items);
		OpenSelectedCommand = new AsyncRelayCommand(() => _selected is { } row ? OpenAsync(row) : Task.CompletedTask, () => _selected is not null);
		RenameSelectedCommand = new AsyncRelayCommand(() => _selected is { IsMissing: false } row ? RenameAsync(row) : Task.CompletedTask, () => _selected is { IsMissing: false });
		RemoveSelectedCommand = new AsyncRelayCommand(() => _selected is { } row ? RemoveAsync(row) : Task.CompletedTask, () => _selected is not null);
		ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);

		recents.Changed += (_, _) => _dispatcher.Post(() => _ = RefreshAsync());
	}

	/// <summary>Gets the rows of the list, in order: the groups with their headings.</summary>
	public ReadOnlyObservableCollection<StartPageListItem> Items { get; }

	/// <summary>
	/// Gets or sets the selected project; a heading cannot be selected. It is <see langword="null"/> while a search hides the project that was chosen, and that project again once the list shows it.
	/// </summary>
	public StartPageProjectRow? SelectedProject
	{
		get => _selected;
		set
		{
			// The list drops its selection while its rows are built again.
			if (!_isApplying)
				_chosenFile = value?.ProjectFile ?? string.Empty;

			if (!SetProperty(ref _selected, value))
				return;

			OnPropertyChanged(nameof(PrimaryActionText));
			OpenSelectedCommand.NotifyCanExecuteChanged();
			RenameSelectedCommand.NotifyCanExecuteChanged();
			RemoveSelectedCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Gets or sets the text of the search box; it narrows the list by name or path.</summary>
	public string SearchText
	{
		get => _searchText;
		set
		{
			if (!SetProperty(ref _searchText, value))
				return;

			_ = RefreshAsync();
		}
	}

	/// <summary>Gets a value indicating whether the list is empty and nothing was ever opened: the page shows the first-run empty state, with no list and no search box.</summary>
	public bool IsFirstRun => !_hasProjects;

	/// <summary>Gets a value indicating whether the page shows the list (some project is known).</summary>
	public bool HasProjects => _hasProjects;

	/// <summary>Gets a value indicating whether a search matches no project.</summary>
	public bool HasNoMatches => _hasProjects && _items.Count == 0;

	/// <summary>Gets the muted context after the heading: "7 projects", or "3 open, 6 projects" while projects are open.</summary>
	public string HeadingContext
	{
		get
		{
			if (!_hasProjects)
				return string.Empty;

			string total = _totalCount == 1 ? _text["TombIDE.Shell.StartPage.OneProject"] : _text.Format("TombIDE.Shell.StartPage.ProjectCount", _totalCount);

			return _openCount > 0 ? _text.Format("TombIDE.Shell.StartPage.OpenAndTotal", _openCount, total) : total;
		}
	}

	/// <summary>Gets the text of the button under the list: "Switch to Selected Project" when the selected project is open, otherwise "Open Selected Project".</summary>
	public string PrimaryActionText
		=> _text[_selected is { IsOpen: true } ? "TombIDE.Shell.StartPage.SwitchSelected" : "TombIDE.Shell.StartPage.OpenSelected"];

	/// <summary>Opens the selected project, or switches to it when it is open; for a missing project it asks for its new folder.</summary>
	public IAsyncRelayCommand OpenSelectedCommand { get; }

	/// <summary>Opens the rename dialog for the selected project (F2).</summary>
	public IAsyncRelayCommand RenameSelectedCommand { get; }

	/// <summary>Removes the selected project from the list (Del).</summary>
	public IAsyncRelayCommand RemoveSelectedCommand { get; }

	/// <summary>Empties the search box.</summary>
	public ICommand ClearSearchCommand { get; }

	/// <summary>Gets the three tiles: create a new project, open a project file, import a game folder. They are the call to action beside the list and, with no project, the first-run page.</summary>
	public IReadOnlyList<ShellTileViewModel> Tiles => _tiles;

	private ShellViewModel Shell => _shell ?? throw new InvalidOperationException("The start page is not attached to the shell.");

	/// <summary>
	/// Connects the page to the shell whose projects it lists.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;
		_tiles =
		[
			new ShellTileViewModel(_text["TombIDE.Shell.StartPage.Tile.New.Title"], _text["TombIDE.Shell.StartPage.Tile.New.Text"], "General/plus_math", shell.NewProjectCommand, "TileNewProject"),
			new ShellTileViewModel(_text["TombIDE.Shell.StartPage.Tile.Open.Title"], _text["TombIDE.Shell.StartPage.Tile.Open.Text"], "General/folder", shell.OpenProjectFileCommand, "TileOpenProject"),
			new ShellTileViewModel(_text["TombIDE.Shell.StartPage.Tile.Import.Title"], _text["TombIDE.Shell.StartPage.Tile.Import.Text"], "General/Import", shell.ImportProjectCommand, "TileImportProject")
		];

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += OnSessionsChanged;
		shell.PropertyChanged += OnShellPropertyChanged;

		foreach (ProjectSessionViewModel session in shell.Sessions)
			session.ListedDetailsChanged += OnListedDetailsChanged;

		_ = RefreshAsync();
	}

	/// <summary>
	/// Reads the list of projects, and builds the rows again only when it is not what the rows were made from (an entry came, went, was opened or is missing now). The window calls it each time it
	/// comes to the front, so that a list that another TombIDE changed shows; with no change the rows, their selection and the keyboard focus in the list stay as they are.
	/// </summary>
	/// <returns>A task that ends when the rows are up to date.</returns>
	public async Task RefreshIfListChangedAsync()
	{
		if (_shell is null)
			return;

		IReadOnlyList<RecentProject> recents;

		try
		{
			recents = await _recents.LoadAsync();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The recent projects could not be read for the start page.");

			return;
		}

		if (!SnapshotOf(recents).SequenceEqual(_snapshot))
			await RefreshAsync();
	}

	// What the rows of the closed projects are made from: the file, the time of the last opening, and whether the file is there.
	private static string[] SnapshotOf(IReadOnlyList<RecentProject> recents)
		=> [.. recents.Select(static project => project.ProjectFile + "|" + project.LastOpenedUtc?.Ticks + "|" + project.IsMissing())];

	/// <summary>Gets the newest read of the list of projects: a task that ends when the rows that it made are shown, or when a newer read took its place.</summary>
	public Task Refreshed { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Reads the list of projects again and builds the rows. The newest call wins: an older one that finishes later changes nothing.
	/// </summary>
	/// <returns>A task that ends when the rows are up to date.</returns>
	public Task RefreshAsync()
		=> Refreshed = RefreshCoreAsync();

	private async Task RefreshCoreAsync()
	{
		if (_shell is null)
			return;

		int version = ++_refreshes;
		IReadOnlyList<RecentProject> recents;

		try
		{
			recents = await _recents.LoadAsync();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The recent projects could not be read for the start page.");

			return;
		}

		_snapshot = SnapshotOf(recents);

		HashSet<string> openFiles = [.. _shell.Sessions.Select(static session => Path.GetFullPath(session.ProjectFile))];
		RecentProject[] closed = [.. recents.Where(project => !openFiles.Contains(Path.GetFullPath(project.ProjectFile)))];
		string filter = _searchText.Trim();

		// The project files are read on a pool thread: a list of fifty projects must not stop the window.
		List<StartPageProjectRow> rows = await Task.Run(() => closed.Select(CreateRecentRow).ToList());

		if (version != _refreshes)
			return;

		StartPageProjectRow[] open = [.. _shell.Sessions.Select(CreateOpenRow)];

		Apply(open, rows, filter);
	}

	/// <summary>
	/// Opens what was dropped on the page: a project file opens, a game executable starts an import (a <c>.trproj</c> file or a game <c>.exe</c> dropped on the list).
	/// </summary>
	/// <param name="files">The paths that were dropped.</param>
	/// <returns>A task that ends when the dropped file was handled.</returns>
	public async Task HandleDropAsync(IReadOnlyList<string> files)
	{
		if (files.FirstOrDefault(ShellViewModel.IsProjectFile) is { } project)
		{
			_ = await Shell.OpenProjectAsync(project);

			return;
		}

		if (files.FirstOrDefault(static file => string.Equals(Path.GetExtension(file), ".exe", StringComparison.OrdinalIgnoreCase)) is { } executable)
			Shell.ShowImportProject(executable);
	}

	// A project that is open is listed by what its session says (name, file, folder, launcher), so its rows follow the session: a rename of the project or of its launcher raises the event.
	private void OnSessionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		foreach (ProjectSessionViewModel session in e.OldItems?.OfType<ProjectSessionViewModel>() ?? [])
			session.ListedDetailsChanged -= OnListedDetailsChanged;

		foreach (ProjectSessionViewModel session in e.NewItems?.OfType<ProjectSessionViewModel>() ?? [])
			session.ListedDetailsChanged += OnListedDetailsChanged;

		_ = RefreshAsync();
	}

	private void OnListedDetailsChanged(object? sender, EventArgs e)
		=> _ = RefreshAsync();

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		// A project that came to the front changes its row.
		if (e.PropertyName is nameof(ShellViewModel.ActiveSession))
			_ = RefreshAsync();
	}

	private void Apply(StartPageProjectRow[] open, List<StartPageProjectRow> recent, string filter)
	{
		DateTimeOffset now = _clock.GetLocalNow();

		_totalCount = open.Length + recent.Count;
		_openCount = open.Length;
		_hasProjects = _totalCount > 0;

		StartPageProjectRow[] shownOpen = [.. open.Where(row => Matches(row, filter))];
		StartPageProjectRow[] shownRecent = [.. recent.Where(row => Matches(row, filter))];
		var items = new List<StartPageListItem>();

		if (shownOpen.Length > 0)
		{
			items.Add(new StartPageGroupHeading(_text["TombIDE.Shell.StartPage.Group.Open"]));
			items.AddRange(shownOpen);
		}

		// The list is ordered by the time of the last opening (there is no Move up or Move down); entries without a time keep the order of the list.
		foreach (IGrouping<StartPageGroup, StartPageProjectRow> group in shownRecent
			.Select((row, index) => (row, index))
			.OrderByDescending(static pair => pair.row.LastOpenedUtc ?? DateTime.MinValue)
			.ThenBy(static pair => pair.index)
			.Select(static pair => pair.row)
			.GroupBy(row => StartPageGrouping.GroupOf(row.LastOpenedUtc, now, _clock.LocalTimeZone))
			.OrderBy(static group => group.Key))
		{
			items.Add(new StartPageGroupHeading(_text["TombIDE.Shell.StartPage.Group." + group.Key]));
			items.AddRange(group);
		}

		_isApplying = true;
		_items.Clear();

		foreach (StartPageListItem item in items)
			_items.Add(item);

		SelectedProject = items.OfType<StartPageProjectRow>().FirstOrDefault(row => string.Equals(row.ProjectFile, _chosenFile, StringComparison.OrdinalIgnoreCase));
		_isApplying = false;

		// A search chooses nothing by itself: Open Selected Project would open a project that the user did not choose.
		if (SelectedProject is null && filter.Length == 0)
			SelectedProject = items.OfType<StartPageProjectRow>().FirstOrDefault();

		OnPropertyChanged(nameof(HeadingContext));
		OnPropertyChanged(nameof(HasProjects));
		OnPropertyChanged(nameof(IsFirstRun));
		OnPropertyChanged(nameof(HasNoMatches));
	}

	private static bool Matches(StartPageProjectRow row, string filter)
		=> RecentProjectFilter.Matches(row.Name, row.Folder, filter);

	private StartPageProjectRow CreateRecentRow(RecentProject project)
	{
		RecentProjectSummary summary = _summaries.Read(project.ProjectFile);
		bool missing = project.IsMissing();

		return new StartPageProjectRow(project.ProjectFile, summary.Name, project.Folder, project.LastOpenedUtc)
		{
			EngineName = summary.EngineName,
			EngineBadge = summary.LevelBadge,
			LauncherPath = missing ? null : summary.LauncherPath,
			IsMissing = missing,
			IsLegacyStructure = !missing && summary.IsLegacyStructure,
			Detail = missing ? _text.Format("TombIDE.Shell.StartPage.MissingDetail", project.Folder) : project.Folder,
			ChipText = missing ? _text["TombIDE.Shell.StartPage.Missing"] : summary.IsLegacyStructure ? _text["TombIDE.Shell.StartPage.Legacy"] : string.Empty,
			ChipTooltip = missing ? _text["TombIDE.Shell.StartPage.MissingTooltip"] : summary.IsLegacyStructure ? _text["TombIDE.Shell.StartPage.LegacyTooltip"] : string.Empty,
			OpenMenuText = _text[missing ? "TombIDE.Shell.StartPage.Menu.Browse" : "TombIDE.Shell.StartPage.Menu.Open"],
			OpenCommand = new AsyncRelayCommand(() => OpenFromRowAsync(project.ProjectFile)),
			RenameCommand = new AsyncRelayCommand(() => RenameFromRowAsync(project.ProjectFile), () => !missing),
			OpenFolderCommand = new RelayCommand(() => OpenFolder(project.Folder)),
			RemoveCommand = new AsyncRelayCommand(() => RemoveFromRowAsync(project.ProjectFile)),
			BrowseCommand = new AsyncRelayCommand(() => BrowseAsync(project.ProjectFile)),
			RenameTooltip = _text["TombIDE.Shell.StartPage.RenameTooltip"],
			OpenFolderTooltip = missing ? _text["TombIDE.Shell.StartPage.OpenFolderMissingTooltip"] : _text["TombIDE.Shell.StartPage.OpenFolder"],
			RemoveTooltip = _text["TombIDE.Shell.StartPage.RemoveTooltip"],
			RemoveMenuText = _text["TombIDE.Shell.StartPage.Menu.Remove"],
			BrowseTooltip = _text["TombIDE.Shell.StartPage.BrowseTooltip"]
		};
	}

	private StartPageProjectRow CreateOpenRow(ProjectSessionViewModel session)
	{
		string state = session.HasUnsavedWork ? _text["TombIDE.Shell.StartPage.UnsavedWork"] + " - " : string.Empty;
		string file = session.ProjectFile;

		return new StartPageProjectRow(file, session.Name, session.Root, null)
		{
			EngineName = session.EngineName,
			EngineBadge = session.EngineBadge,
			LauncherPath = session.LauncherPath,
			LauncherIconVersion = session.LauncherIconVersion,
			IsOpen = true,
			IsActive = session.IsActive,
			HasUnsavedWork = session.HasUnsavedWork,
			ActiveText = session.IsActive ? _text["TombIDE.Shell.StartPage.Active"] : string.Empty,
			Detail = state + session.Root,
			OpenMenuText = _text["TombIDE.Shell.StartPage.Menu.Switch"],
			OpenCommand = new RelayCommand(() => Shell.SwitchTo(session)),
			RenameCommand = new AsyncRelayCommand(() => RenameFromRowAsync(file)),
			OpenFolderCommand = new RelayCommand(() => OpenFolder(session.Root)),
			RemoveCommand = new AsyncRelayCommand(() => Shell.CloseSessionAsync(session)),
			RenameTooltip = _text["TombIDE.Shell.StartPage.RenameTooltip"],
			OpenFolderTooltip = _text["TombIDE.Shell.StartPage.OpenFolder"],
			RemoveTooltip = _text["TombIDE.Shell.StartPage.CloseTooltip"],
			RemoveMenuText = _text["TombIDE.Shell.StartPage.Menu.Close"],
			RemoveIconKey = StartPageProjectRow.CloseProjectIconKey
		};
	}

	private Task OpenAsync(StartPageProjectRow row)
		=> OpenFromRowAsync(row.ProjectFile);

	private async Task OpenFromRowAsync(string projectFile)
	{
		string file = projectFile;

		// A file that is not there may be one that the conversion renamed (a row that was made before, or marked missing since): it is looked for where it went, once, and the path that was found
		// is the one that opens. The user is asked for the folder only when nothing is found.
		if (!File.Exists(file))
		{
			if (await Shell.FindConvertedProjectFileAsync(projectFile) is not { } converted)
			{
				await BrowseAsync(projectFile);

				return;
			}

			file = converted;
		}

		_ = await Shell.OpenProjectAsync(file);
	}

	private async Task BrowseAsync(string projectFile)
		=> _ = await Shell.BrowseForMissingProjectAsync(projectFile);

	private Task RenameAsync(StartPageProjectRow row)
		=> RenameFromRowAsync(row.ProjectFile);

	private Task RenameFromRowAsync(string projectFile)
		=> Shell.RenameProjectAsync(projectFile);

	// The project that is open is not on the list to remove: its row closes it, like Close Project of the shell.
	private Task RemoveAsync(StartPageProjectRow row)
		=> row.IsOpen ? CloseFromRowAsync(row.ProjectFile) : RemoveFromRowAsync(row.ProjectFile);

	private async Task CloseFromRowAsync(string projectFile)
	{
		ProjectSessionViewModel? session = Shell.Sessions.FirstOrDefault(candidate => string.Equals(candidate.ProjectFile, projectFile, StringComparison.OrdinalIgnoreCase));

		if (session is not null)
			_ = await Shell.CloseSessionAsync(session);
	}

	// Remove from List asks nothing: the status bar offers Undo instead of an "Are you sure?" box.
	private async Task RemoveFromRowAsync(string projectFile)
	{
		IReadOnlyList<RecentProject> before = await _recents.LoadAsync();
		int index = before.ToList().FindIndex(project => string.Equals(project.ProjectFile, projectFile, StringComparison.OrdinalIgnoreCase));

		try
		{
			if (index < 0 || !await _recents.RemoveAsync(projectFile))
				return;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The other TombIDE holds the list for longer than a change waits, or the file cannot be written: the entry stays.
			s_logger.Warn(exception, "The project {0} could not be removed from the list.", projectFile);
			_status.Report(_text.Format("TombIDE.Shell.StartPage.ListUnavailable", exception.Message));

			return;
		}

		RecentProject entry = before[index];
		string name = _summaries.Read(projectFile).Name;

		_status.Report(_text.Format("TombIDE.Shell.StartPage.Removed", name), _text["TombIDE.Shell.StartPage.Undo"], () => _ = RestoreAsync(entry, index));
	}

	private async Task RestoreAsync(RecentProject entry, int index)
	{
		try
		{
			_ = await _recents.RestoreAsync(entry, index);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The project {0} could not be put back on the list.", entry.ProjectFile);
			_status.Report(_text.Format("TombIDE.Shell.StartPage.ListUnavailable", exception.Message));
		}
	}

	private void OpenFolder(string folder)
	{
		string? target = Directory.Exists(folder) ? folder : ProjectRelocation.FindNearestExistingFolder(folder);

		if (target is null)
		{
			_status.Report(_text.Format("TombIDE.Shell.StartPage.NoFolder", folder));

			return;
		}

		try
		{
			_starter.OpenFolder(target);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder {0} could not be shown.", target);

			_ = _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.StartPage.OpenFolderFailed", target, exception.Message));
		}
	}
}
