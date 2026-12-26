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
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.StartPage;

namespace TombIDE.Presentation.Shell.Switcher;

/// <summary>
/// The logo button of the title bar and the list that it opens: which project is in front, the open projects with their state and a close button, the recent projects, and the
/// commands that were in the File menu (create, open, import, close the project, exit). One button names the project in words, and the same list opens from the mouse, the keyboard
/// (Ctrl+Alt+P) and the Command Center.
/// </summary>
public sealed class SwitcherViewModel : ObservableObject
{
	/// <summary>The number of open projects above which the list has a filter box.</summary>
	public const int FilterThreshold = 5;

	/// <summary>The most recent projects that the list shows.</summary>
	public const int MaxRecentProjects = 6;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly Localizer _text;
	private readonly IRecentProjectsStore _recents;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly IShortcutTexts _shortcuts;
	private readonly IUiDispatcher _dispatcher;
	private readonly ObservableCollection<SwitcherEntry> _entries = [];
	private readonly List<SwitcherProjectViewModel> _allOpenProjects = [];
	private readonly List<SwitcherRecentViewModel> _allRecentProjects = [];
	private readonly SemaphoreSlim _recentTurn = new(1, 1);

	private ShellViewModel? _shell;
	private SwitcherEntry? _chosenEntry;
	private bool _isBuilding;
	private bool _isOpen;
	private string _filterText = string.Empty;

	/// <summary>
	/// Creates the switcher.
	/// </summary>
	/// <param name="text">The texts.</param>
	/// <param name="recents">The list of projects of the start page.</param>
	/// <param name="summaries">Reads the name and the engine of a recent project.</param>
	/// <param name="shortcuts">The shortcuts that the list names.</param>
	/// <param name="dispatcher">Brings a change of the list of projects, which can be made on any thread, to the UI thread.</param>
	public SwitcherViewModel(Localizer text, IRecentProjectsStore recents, IRecentProjectSummaryReader summaries, IShortcutTexts shortcuts, IUiDispatcher dispatcher)
	{
		_text = text;
		_dispatcher = dispatcher;
		_recents = recents;
		_summaries = summaries;
		_shortcuts = shortcuts;

		Entries = new ReadOnlyObservableCollection<SwitcherEntry>(_entries);
		OpenCommand = new RelayCommand(() => IsOpen = true);
		ClearFilterCommand = new RelayCommand(() => FilterText = string.Empty);

		shortcuts.Changed += (_, _) => OnShortcutsChanged();

		// A project that was renamed, added or removed changes the list while it is open: its rows are read again at once. A closed list reads them when it opens.
		recents.Changed += (_, _) => _dispatcher.Post(OnRecentsChanged);
	}

	/// <summary>Gets the rows of the list, in order.</summary>
	public ReadOnlyObservableCollection<SwitcherEntry> Entries { get; }

	/// <summary>
	/// Gets or sets the chosen row. It is <see langword="null"/> while the filter hides that row, and the row again once the list shows it.
	/// </summary>
	public SwitcherEntry? SelectedEntry
	{
		get => _chosenEntry is { } chosen ? _entries.FirstOrDefault(entry => IsSameRow(entry, chosen)) : null;
		set
		{
			// The list drops its selection while its rows are built again.
			if (_isBuilding)
				return;

			_chosenEntry = value;
			OnPropertyChanged();
		}
	}

	/// <summary>Gets the project in front, or <see langword="null"/> when the start page is shown.</summary>
	public ProjectSessionViewModel? ActiveSession => _shell?.ActiveSession;

	/// <summary>Gets a value indicating whether a project is in front.</summary>
	public bool HasActiveProject => ActiveSession is not null;

	/// <summary>Gets what the button reads: the name of the project in front, or "Start Page".</summary>
	public string Label => ActiveSession?.Name ?? _text["TombIDE.Shell.Switcher.StartPage"];

	/// <summary>Gets the name of the picture of the badge of the engine of the project in front, or <see langword="null"/> on the start page.</summary>
	public string? ActiveBadge => ActiveSession?.EngineBadge;

	/// <summary>Gets the display name of the engine of the project in front, which the badge shows as its tooltip.</summary>
	public string? ActiveEngineName => ActiveSession?.EngineName;

	/// <summary>Gets a value indicating whether the project in front has unsaved documents: the button shows the dot of the state legend.</summary>
	public bool ActiveHasUnsavedWork => ActiveSession?.HasUnsavedWork == true;

	/// <summary>Gets the tooltip of the button.</summary>
	public string Tooltip => _text.Format("TombIDE.Shell.Switcher.Tooltip", _shortcuts.Get(ShellCommandIds.SwitchProject));

	/// <summary>Gets or sets a value indicating whether the list is open.</summary>
	public bool IsOpen
	{
		get => _isOpen;
		set
		{
			if (!SetProperty(ref _isOpen, value))
				return;

			if (value)
				_ = OnOpenedAsync();
			else
				FilterText = string.Empty;
		}
	}

	/// <summary>Gets or sets the text of the filter box of the list.</summary>
	public string FilterText
	{
		get => _filterText;
		set
		{
			if (!SetProperty(ref _filterText, value))
				return;

			BuildEntries();
			OnPropertyChanged(nameof(HasFilterText));
		}
	}

	/// <summary>Gets a value indicating whether the filter box holds text.</summary>
	public bool HasFilterText => _filterText.Length > 0;

	/// <summary>Gets a value indicating whether the list has a filter box: more projects are open than fit.</summary>
	public bool HasFilter => _allOpenProjects.Count > FilterThreshold;

	/// <summary>Gets the hint of the filter box.</summary>
	public string FilterHint => _text["TombIDE.Shell.Switcher.FilterHint"];

	/// <summary>Opens the list.</summary>
	public ICommand OpenCommand { get; }

	/// <summary>Empties the filter box.</summary>
	public ICommand ClearFilterCommand { get; }

	private ShellViewModel Shell => _shell ?? throw new InvalidOperationException("The switcher is not attached to the shell.");

	/// <summary>
	/// Connects the switcher to the shell that it shows the projects of.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
	{
		_shell = shell;

		((INotifyCollectionChanged)shell.Sessions).CollectionChanged += (_, _) => RebuildOpenProjects();
		shell.PropertyChanged += OnShellPropertyChanged;

		RebuildOpenProjects();
	}

	/// <summary>Gets the newest read of the recent projects: a task that ends when the rows that it made are shown.</summary>
	public Task RecentsRefreshed { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Reads the recent projects again and shows the list that the filter lets through.
	/// </summary>
	/// <returns>A task that ends when the list is up to date.</returns>
	public Task RefreshRecentsAsync()
		=> RecentsRefreshed = RefreshRecentsCoreAsync();

	private async Task RefreshRecentsCoreAsync()
	{
		// One read at a time, in the order they were asked for: the one that finishes last is the newest, so the rows are never replaced by older ones.
		await _recentTurn.WaitAsync();

		try
		{
			await ReadRecentsAsync();
		}
		finally
		{
			_ = _recentTurn.Release();
		}
	}

	private async Task ReadRecentsAsync()
	{
		IReadOnlyList<RecentProject> recents;

		try
		{
			recents = await _recents.LoadAsync();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The recent projects could not be read for the list of the logo button.");

			return;
		}

		HashSet<string> open = [.. Shell.Sessions.Select(static session => Path.GetFullPath(session.ProjectFile))];
		RecentProject[] wanted =
		[
			.. recents
				.Where(project => !project.IsMissing() && !open.Contains(Path.GetFullPath(project.ProjectFile)))
				.OrderByDescending(static project => project.LastOpenedUtc ?? DateTime.MinValue)
				.Take(MaxRecentProjects)
		];

		List<SwitcherRecentViewModel> rows = await Task.Run(() => wanted.Select(project => new SwitcherRecentViewModel(project, _summaries.Read(project.ProjectFile), Shell)).ToList());

		// The rows are shown on the UI thread: the list is bound to the view.
		await _dispatcher.InvokeAsync(() =>
		{
			_allRecentProjects.Clear();
			_allRecentProjects.AddRange(rows);

			BuildEntries();
		});
	}

	private void OnRecentsChanged()
	{
		if (_isOpen && _shell is not null)
			_ = RefreshRecentsAsync();
	}

	private async Task OnOpenedAsync()
	{
		foreach (SwitcherProjectViewModel row in _allOpenProjects)
			row.Refresh();

		OnPropertyChanged(nameof(ActiveHasUnsavedWork));

		await RefreshRecentsAsync();
	}

	private void OnShortcutsChanged()
	{
		OnPropertyChanged(nameof(Tooltip));

		BuildEntries();
	}

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		// The title changes when the project in front is renamed or reloaded from its file.
		if (e.PropertyName == nameof(ShellViewModel.WindowTitle))
		{
			OnPropertyChanged(nameof(Label));

			return;
		}

		if (e.PropertyName != nameof(ShellViewModel.ActiveSession))
			return;

		OnPropertyChanged(nameof(ActiveSession));
		OnPropertyChanged(nameof(HasActiveProject));
		OnPropertyChanged(nameof(Label));
		OnPropertyChanged(nameof(ActiveBadge));
		OnPropertyChanged(nameof(ActiveEngineName));
		OnPropertyChanged(nameof(ActiveHasUnsavedWork));

		BuildEntries();

		// A project that came to the front closes the list: the choice is made.
		IsOpen = false;
	}

	private void RebuildOpenProjects()
	{
		// The rows that are replaced stop following their sessions.
		foreach (SwitcherProjectViewModel row in _allOpenProjects)
			row.Dispose();

		_allOpenProjects.Clear();
		_allOpenProjects.AddRange(Shell.Sessions.Select(session => new SwitcherProjectViewModel(session, Shell, _text)));

		OnPropertyChanged(nameof(HasFilter));
		OnPropertyChanged(nameof(Label));

		BuildEntries();
	}

	private void BuildEntries()
	{
		if (_shell is null)
			return;

		string filter = _filterText.Trim();
		SwitcherProjectViewModel[] open = [.. _allOpenProjects.Where(row => RecentProjectFilter.Matches(row.Name, row.Detail, filter))];
		HashSet<string> openFiles = [.. Shell.Sessions.Select(static session => Path.GetFullPath(session.ProjectFile))];
		SwitcherRecentViewModel[] recent = [.. _allRecentProjects.Where(row => !openFiles.Contains(Path.GetFullPath(row.ProjectFile)) && RecentProjectFilter.Matches(row.Name, row.Folder, filter))];
		var entries = new List<SwitcherEntry>
		{
			new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.StartPage"], "ide.logo", Shell.ShowStartPageCommand),
			new SwitcherSeparatorEntry()
		};

		if (_allOpenProjects.Count > 0 && open.Length > 0)
		{
			entries.Add(new SwitcherHeadingEntry(_text.Format("TombIDE.Shell.Switcher.OpenProjects", _allOpenProjects.Count)));
			entries.AddRange(open);
		}

		if (recent.Length > 0)
		{
			if (entries.Count > 2)
				entries.Add(new SwitcherSeparatorEntry());

			entries.Add(new SwitcherHeadingEntry(_text["TombIDE.Shell.Switcher.RecentProjects"]));
			entries.AddRange(recent);
		}

		if (filter.Length > 0 && open.Length == 0 && recent.Length == 0)
			entries.Add(new SwitcherHintEntry(_text["TombIDE.Shell.Switcher.NoMatch"]));

		entries.Add(new SwitcherSeparatorEntry());
		entries.Add(new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.NewProject"], "General/plus_math", Shell.NewProjectCommand));
		entries.Add(new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.OpenProjectFile"], "General/folder", Shell.OpenProjectFileCommand, _shortcuts.Get(ShellCommandIds.OpenProjectFile)));
		entries.Add(new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.ImportProject"], "General/Import", Shell.ImportProjectCommand));
		entries.Add(new SwitcherSeparatorEntry());

		if (ActiveSession is { } active)
			entries.Add(new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.CloseProject"], "General/close", Shell.CloseActiveSessionCommand, detail: active.Name));

		entries.Add(new SwitcherCommandEntry(_text["TombIDE.Shell.Switcher.Exit"], "Misc/exit", Shell.ExitCommand, _text["TombIDE.Shell.Switcher.ExitShortcut"]));
		entries.Add(new SwitcherSeparatorEntry());
		entries.Add(new SwitcherHintEntry(_text.Format("TombIDE.Shell.Switcher.Hint", _shortcuts.Get(ShellCommandIds.SwitchProject), CommandCenterModes.Projects, CommandCenterModes.Commands)));

		_isBuilding = true;
		_entries.Clear();

		foreach (SwitcherEntry entry in entries)
			_entries.Add(entry);

		OnPropertyChanged(nameof(SelectedEntry));
		_isBuilding = false;
	}

	// The rows of the commands are new objects each time that the list is built, with the commands that they had.
	private static bool IsSameRow(SwitcherEntry entry, SwitcherEntry chosen)
		=> ReferenceEquals(entry, chosen) || (entry.Command is { } command && ReferenceEquals(command, chosen.Command));
}
