using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Reload;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The shell of TombIDE: the open projects, the one in front, and what the window shows for them. It is the only place that knows which session is in
/// front; the services of Core and the slices below take the session or the project as input.
/// </summary>
/// <remarks>
/// <para>
/// The regions of the window are properties: <see cref="TitleBar"/>, <see cref="Sidebar"/>, <see cref="StatusBar"/> and, for the main region, <see cref="ActiveSession"/> (its
/// <see cref="ProjectSessionViewModel.CurrentPage"/>) or the start page when no session is in front. The steps that build the title bar, the sidebar and the status bar fill the
/// region view models in; the pages of the main region come from <see cref="Pages.ISessionPageFactory"/> registrations.
/// </para>
/// <para>
/// The methods are meant for the UI thread. Opening a project asks Core to read and lock it on a pool thread and continues here.
/// </para>
/// </remarks>
public sealed class ShellViewModel : ObservableObject
{
	private const string ProjectExtension = ".trproj";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectSessionManager _manager;
	private readonly IRecentProjectsStore _recents;
	private readonly IProjectSessionViewModelFactory _sessionFactory;
	private readonly IDialogService _dialogs;
	private readonly IShellPrompts _prompts;
	private readonly Localizer _text;
	private readonly IApplicationHost _host;
	private readonly IShortcutEditor _shortcuts;
	private readonly IExtensionsEditor _extensions;
	private readonly ExternalChangeReview _externalChanges;
	private readonly ProjectRenameFlow _renameFlow;
	private readonly ObservableCollection<ProjectSessionViewModel> _sessions = [];
	private readonly ObservableCollection<ProjectSessionViewModel> _background = [];
	private readonly List<ProjectSessionViewModel> _recentlyActive = [];
	private readonly List<Func<Task>> _endingWork = [];

	private readonly Dictionary<string, PageCommandRelay> _pageCommands = new(StringComparer.Ordinal);

	private ProjectSessionViewModel? _activeSession;

	/// <summary>
	/// Creates the shell.
	/// </summary>
	/// <param name="manager">The open projects.</param>
	/// <param name="recents">The list of projects of the start page.</param>
	/// <param name="sessionFactory">Makes the view model of a session.</param>
	/// <param name="dialogs">Shows the dialogs of the shell.</param>
	/// <param name="prompts">Tells the user what went wrong.</param>
	/// <param name="text">The texts of the shell.</param>
	/// <param name="host">The application that hosts the shell: it ends, and starts again.</param>
	/// <param name="titleBar">The region of the title bar.</param>
	/// <param name="sidebar">The region of the sidebar.</param>
	/// <param name="statusBar">The region of the status bar.</param>
	/// <param name="shortcuts">Opens the table of the keyboard shortcuts.</param>
	/// <param name="extensions">Opens the dialog of the extensions.</param>
	/// <param name="externalChanges">Looks for projects that changed on the disk, when the window comes to the front.</param>
	/// <param name="renameFlow">Renames a project through the Rename Project dialog.</param>
	/// <param name="startPage">The host of the start pages.</param>
	public ShellViewModel(
		IProjectSessionManager manager,
		IRecentProjectsStore recents,
		IProjectSessionViewModelFactory sessionFactory,
		IDialogService dialogs,
		IShellPrompts prompts,
		Localizer text,
		IApplicationHost host,
		TitleBarViewModel titleBar,
		SidebarViewModel sidebar,
		StatusBarViewModel statusBar,
		IShortcutEditor shortcuts,
		IExtensionsEditor extensions,
		ExternalChangeReview externalChanges,
		ProjectRenameFlow renameFlow,
		StartPageHostViewModel startPage)
	{
		_shortcuts = shortcuts;
		_extensions = extensions;
		_externalChanges = externalChanges;
		_renameFlow = renameFlow;

		StartPage = startPage;
		_manager = manager;
		_recents = recents;
		_sessionFactory = sessionFactory;
		_dialogs = dialogs;
		_prompts = prompts;
		_text = text;
		_host = host;

		Sessions = new ReadOnlyObservableCollection<ProjectSessionViewModel>(_sessions);
		BackgroundSessions = new ReadOnlyObservableCollection<ProjectSessionViewModel>(_background);
		TitleBar = titleBar;
		Notices = new NoticeRegionViewModel(titleBar);
		Sidebar = sidebar;
		StatusBar = statusBar;

		OpenProjectCommand = new AsyncRelayCommand<string>(path => path is null ? Task.CompletedTask : OpenProjectAsync(path));
		SwitchToCommand = new RelayCommand<ProjectSessionViewModel>(session =>
		{
			if (session is not null)
				SwitchTo(session);
		});
		ShowStartPageCommand = new RelayCommand(ShowStartPage);
		CloseSessionCommand = new AsyncRelayCommand<ProjectSessionViewModel>(session => session is null ? Task.CompletedTask : CloseSessionAsync(session));
		CloseActiveSessionCommand = new AsyncRelayCommand(() => ActiveSession is { } active ? CloseSessionAsync(active) : Task.CompletedTask);
		ExitCommand = new RelayCommand(_host.Exit);
		LaunchGameCommand = new AsyncRelayCommand(LaunchGameAsync, CanRunProjectActions);
		OpenProjectFolderCommand = new AsyncRelayCommand(OpenProjectFolderAsync, CanRunProjectActions);
		NewProjectCommand = new RelayCommand(ShowNewProject);
		ImportProjectCommand = new AsyncRelayCommand(ImportProjectAsync);
		OpenProjectFileCommand = new AsyncRelayCommand(OpenProjectFileAsync);
		NavigateBackCommand = new RelayCommand(GoBack, CanGoBack);
		ShowShortcutsCommand = new AsyncRelayCommand(ShowShortcutsAsync);
		ShowExtensionsCommand = new AsyncRelayCommand(() => _extensions.ShowAsync(this));
		RenameProjectCommand = new AsyncRelayCommand(() => _activeSession is { } active ? RenameProjectAsync(active.ProjectFile) : Task.CompletedTask, () => CanRunProjectActions() && _activeSession is { CanLeaveCurrentPage: true });
		UpdateEngineCommand = new RelayCommand(() => _ = _activeSession?.NavigateTo(ShellPageIds.UpdateEngine), () => CanRunProjectActions() && _activeSession is { CanLeaveCurrentPage: true } && _activeSession.Session.Project.Engine.Update is not null);
		NavigateForwardCommand = new RelayCommand(() => _ = _activeSession?.GoForward(), () => _activeSession is { Navigation.CanGoForward: true, CanLeaveCurrentPage: true });

		// The regions read the shell, so they are given the shell once it exists.
		titleBar.Attach(this);
		sidebar.Attach(this);
		statusBar.Attach(this);
		startPage.Attach(this);
		startPage.PropertyChanged += (_, _) => OnActiveNavigationChanged(this, EventArgs.Empty);

		foreach (string commandId in ShellPageCommands.Ids)
			_pageCommands[commandId] = new PageCommandRelay(commandId, () => FindPageOf(commandId));

		Commands = new ShellCommandCatalog(this, text);
	}

	/// <summary>Gets the open projects, in the order they were opened.</summary>
	public ReadOnlyObservableCollection<ProjectSessionViewModel> Sessions { get; }

	/// <summary>Gets the open projects that are not in front: the background projects.</summary>
	public ReadOnlyObservableCollection<ProjectSessionViewModel> BackgroundSessions { get; }

	/// <summary>Gets the host of the start pages, which the main region shows while no project is in front.</summary>
	public StartPageHostViewModel StartPage { get; }

	/// <summary>
	/// Gets what the main region shows: the current page of the session in front, or the host of the start pages when none is in front. The view maps the type of each page to a
	/// view with a data template.
	/// </summary>
	public object MainContent => _activeSession is { IsStarting: true } starting ? starting.Loading : (object?)_activeSession?.CurrentPage ?? StartPage;

	/// <summary>Gets the commands of the shell in one list: what the Command Center lists and the key bindings bind.</summary>
	public ShellCommandCatalog Commands { get; }

	/// <summary>Gets the region of the title bar: the logo button with the list of projects, the Command Center, Back and Forward, and the project actions.</summary>
	public TitleBarViewModel TitleBar { get; }

	/// <summary>Gets the region of the notices: the update notice of the suite and the notices of the page in front, under the title bar.</summary>
	public NoticeRegionViewModel Notices { get; }

	/// <summary>Gets the region of the sidebar: the modes of the project in front, and the shortcuts.</summary>
	public SidebarViewModel Sidebar { get; }

	/// <summary>Gets the region of the status bar: the message, and the engine of the project in front.</summary>
	public StatusBarViewModel StatusBar { get; }

	/// <summary>Gets the session in front, or <see langword="null"/> when the start page is shown. This is the only pointer to the front session in the application.</summary>
	public ProjectSessionViewModel? ActiveSession
	{
		get => _activeSession;
		private set
		{
			ProjectSessionViewModel? previous = _activeSession;

			if (!SetProperty(ref _activeSession, value))
				return;

			if (previous is not null)
			{
				previous.PropertyChanged -= OnActiveSessionPropertyChanged;
				previous.Navigation.Changed -= OnActiveNavigationChanged;
			}

			if (value is not null)
			{
				value.PropertyChanged += OnActiveSessionPropertyChanged;
				value.Navigation.Changed += OnActiveNavigationChanged;
			}

			OnPropertyChanged(nameof(IsStartPageShown));
			OnPropertyChanged(nameof(WindowTitle));
			OnPropertyChanged(nameof(MainContent));
			NotifyProjectActionsChanged();
			OnActiveNavigationChanged(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether the start page is shown: no project is in front.</summary>
	public bool IsStartPageShown => _activeSession is null;

	/// <summary>Gets the title of the window: the name of the project in front and the name of the application, or the name of the application alone.</summary>
	public string WindowTitle => _activeSession is null ? _text["TombIDE.Shell.Title"] : _activeSession.Name + " - " + _text["TombIDE.Shell.Title"];

	/// <summary>Opens the project file that the parameter names.</summary>
	public ICommand OpenProjectCommand { get; }

	/// <summary>Brings the session that the parameter is to the front.</summary>
	public ICommand SwitchToCommand { get; }

	/// <summary>Shows the start page and leaves every project open in the background.</summary>
	public ICommand ShowStartPageCommand { get; }

	/// <summary>Closes the session that the parameter is.</summary>
	public ICommand CloseSessionCommand { get; }

	/// <summary>Closes the session in front.</summary>
	public ICommand CloseActiveSessionCommand { get; }

	/// <summary>Closes the window, which asks the shell to close every project first and ends the application when they all close.</summary>
	public ICommand ExitCommand { get; }

	/// <summary>Launches the game of the project in front, as the launch gate allows.</summary>
	public IAsyncRelayCommand LaunchGameCommand { get; }

	/// <summary>Shows the folder of the project in front in the file explorer.</summary>
	public IAsyncRelayCommand OpenProjectFolderCommand { get; }

	/// <summary>Opens the Rename Project dialog for the project in front.</summary>
	public IAsyncRelayCommand RenameProjectCommand { get; }

	/// <summary>Opens the Update Engine page of the project in front, for an engine that the IDE can update.</summary>
	public ICommand UpdateEngineCommand { get; }

	/// <summary>Shows the page that creates a new project; every project stays open in the background.</summary>
	public ICommand NewProjectCommand { get; }

	/// <summary>Asks for the executable of a game and shows the page that imports its folder as a project; every project stays open in the background.</summary>
	public IAsyncRelayCommand ImportProjectCommand { get; }

	/// <summary>Asks for a project file and opens it.</summary>
	public IAsyncRelayCommand OpenProjectFileCommand { get; }

	/// <summary>Shows the list of keyboard shortcuts, where the user changes them.</summary>
	public IAsyncRelayCommand ShowShortcutsCommand { get; }

	/// <summary>Shows the extensions of TombIDE, where the user turns them on.</summary>
	public IAsyncRelayCommand ShowExtensionsCommand { get; }

	/// <summary>Goes back in the navigation history of the project in front. It cannot run without a place to go back to.</summary>
	public IRelayCommand NavigateBackCommand { get; }

	/// <summary>Goes forward in the navigation history of the project in front.</summary>
	public IRelayCommand NavigateForwardCommand { get; }

	/// <summary>Raised when the navigation history that Back and Forward work on changed: the project in front is another one, or it went somewhere.</summary>
	public event EventHandler? NavigationChanged;

	/// <summary>
	/// Tells whether a path is a project file: the IDE opens <c>.trproj</c> files only.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns><see langword="true"/> for a path with the extension of a project file.</returns>
	public static bool IsProjectFile(string path)
		=> string.Equals(Path.GetExtension(path), ProjectExtension, StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// Opens a project and brings it to the front. A project that is open already is only brought to the front; the project is noted in the list of the start page.
	/// </summary>
	/// <param name="projectFile">The path of the project file.</param>
	/// <param name="reportProblems">Whether a project that cannot be opened is explained to the user in a box. The start page, which has its own way to show a missing project, passes <see langword="false"/>.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new project file is written.</param>
	/// <returns>How opening ended.</returns>
	public async Task<ShellOpenOutcome> OpenProjectAsync(string projectFile, bool reportProblems = true, CancellationToken cancellationToken = default)
	{
		if (!IsProjectFile(projectFile))
		{
			if (reportProblems)
				await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Open.InvalidFileType"]);

			return new ShellOpenOutcome(ShellOpenStatus.InvalidFileType, null, null);
		}

		if (IsEnding)
			return await RefuseToOpenAtEndAsync(reportProblems);

		// A project file that the conversion renamed (TombEngine.trproj is Verdant Temple.trproj now) is found where it went, so that a shortcut, a row or a command line that still has the old name opens it.
		string file = await FindConvertedProjectFileAsync(projectFile) ?? projectFile;
		SessionOpenResult result = await _manager.OpenAsync(file, cancellationToken);

		return await CompleteOpenAsync(result, reportProblems);
	}

	/// <summary>
	/// Finds the project file that a project file that is not there became. Opening a project of TombIDE 1.x converts it and names the new file after the project, so what still has the old path
	/// (a row of the start page that was made before, a shortcut, a command line, another TombIDE that converted the project) finds the file where it went: the entry that the list of projects has
	/// for the folder now, or else the only project file of the folder. Both need the evidence that the old file was converted: its backup (<c>TombEngine.trproj.v1.bak</c>) is beside it. A project
	/// file that was deleted, with no backup, is missing, and no other project of the folder is opened for it.
	/// </summary>
	/// <param name="projectFile">The path of the project file.</param>
	/// <returns>The path of the project file that exists now, or <see langword="null"/> when the file is there, or nothing can be told.</returns>
	public async Task<string?> FindConvertedProjectFileAsync(string projectFile)
	{
		string full = Path.GetFullPath(projectFile);
		string folder = Path.GetDirectoryName(full) ?? string.Empty;

		if (File.Exists(full) || !Directory.Exists(folder))
			return null;

		string[] projectFiles;

		try
		{
			// The conversion keeps the old file beside the new one as a backup; without it nothing says that this file was converted, and nothing is guessed.
			if (!Directory.EnumerateFiles(folder, Path.GetFileName(full) + ".v1*.bak").Any())
				return null;

			projectFiles = [.. Directory.EnumerateFiles(folder, "*" + ProjectExtension).Take(2)];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The folder {0} could not be read to look for the converted file of {1}.", folder, full);

			return null;
		}

		try
		{
			IReadOnlyList<RecentProject> recents = await _recents.LoadAsync();

			if (recents.FirstOrDefault(entry => string.Equals(entry.Folder, folder, StringComparison.OrdinalIgnoreCase) && !entry.IsMissing()) is { } entry)
				return entry.ProjectFile;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The list of projects could not be read to look for the converted file of {0}.", full);
		}

		return projectFiles is [var only] ? only : null;
	}

	/// <summary>
	/// Opens a project that was moved: looks for its project file in the folder that the user picked.
	/// </summary>
	/// <param name="missingProjectFile">The path that the project file had.</param>
	/// <param name="folder">The folder that the user picked.</param>
	/// <param name="reportProblems">Whether a project that cannot be opened is explained to the user in a box.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new project file is written.</param>
	/// <returns>How opening ended. The entry of the missing project in the list of the start page is replaced by the project file that was found.</returns>
	public async Task<ShellOpenOutcome> RelocateProjectAsync(string missingProjectFile, string folder, bool reportProblems = true, CancellationToken cancellationToken = default)
	{
		if (IsEnding)
			return await RefuseToOpenAtEndAsync(reportProblems);

		SessionOpenResult result = await _manager.RelocateAsync(missingProjectFile, folder, cancellationToken);

		if (result.Status is SessionOpenStatus.Opened or SessionOpenStatus.AlreadyOpen && !string.Equals(Path.GetFullPath(missingProjectFile), result.ProjectFile, StringComparison.OrdinalIgnoreCase))
			await TryRecentAsync(() => _recents.ReplaceAsync(missingProjectFile, result.ProjectFile, cancellationToken));

		return await CompleteOpenAsync(result, reportProblems);
	}

	/// <summary>
	/// Asks the user for the folder that a missing project was moved to and opens the project from there.
	/// </summary>
	/// <param name="missingProjectFile">The path that the project file had.</param>
	/// <param name="startFolder">The folder that the picker opens in, or <see langword="null"/> for the nearest folder of the missing project that exists.</param>
	/// <param name="cancellationToken">A token that cancels the migration before the new project file is written.</param>
	/// <returns>How opening ended, or <see langword="null"/> when the user canceled the picker.</returns>
	public async Task<ShellOpenOutcome?> BrowseForMissingProjectAsync(string missingProjectFile, string? startFolder = null, CancellationToken cancellationToken = default)
	{
		string? initial = startFolder ?? ProjectRelocation.FindNearestExistingFolder(Path.GetDirectoryName(Path.GetFullPath(missingProjectFile)) ?? string.Empty);
		PickerResult picked = await _dialogs.PickFolderAsync(this, FolderPickerOptions.Default with { Title = _text["TombIDE.Shell.Browse.Title"], InitialFolderPath = initial });

		return picked.FirstPath is { } folder ? await RelocateProjectAsync(missingProjectFile, folder, cancellationToken: cancellationToken) : null;
	}

	/// <summary>
	/// Brings a session to the front. The session that was in front becomes a background project.
	/// </summary>
	/// <param name="session">The session.</param>
	public void SwitchTo(ProjectSessionViewModel session)
	{
		if (!_sessions.Contains(session))
			throw new ArgumentException("The session is not open.", nameof(session));

		Activate(session);
	}

	/// <summary>
	/// Shows the start page. Every project stays open in the background.
	/// </summary>
	public void ShowStartPage()
	{
		StartPage.Show(StartPageKind.Home);
		Activate(null);
	}

	/// <summary>
	/// Shows the page that creates a new project. Every project stays open in the background.
	/// </summary>
	public void ShowNewProject()
	{
		StartPage.Show(StartPageKind.NewProject);
		Activate(null);
	}

	/// <summary>
	/// Shows the page that imports the game folder of a program as a project. Every project stays open in the background.
	/// </summary>
	/// <param name="executablePath">The program of the game (its launcher, or its engine).</param>
	public void ShowImportProject(string executablePath)
	{
		StartPage.ShowImport(executablePath);
		Activate(null);
	}

	/// <summary>
	/// Asks the user for the program of a game ("Import Project Using a .exe File...") and shows the Import Project page for its folder; the previous step is the file
	/// dialog, so a canceled dialog leaves the page that was shown.
	/// </summary>
	/// <returns>A task that ends when the page is shown, or the dialog was canceled.</returns>
	public async Task ImportProjectAsync()
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.ImportProject.PickerTitle"],
			InitialFolderPath = _activeSession?.Root,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.ImportProject.PickerFilter"], ["*.exe"])]
		};

		PickerResult picked = await _dialogs.PickOpenFilesAsync(this, options);

		if (picked.FirstPath is { } file)
			ShowImportProject(file);
	}

	/// <summary>
	/// Asks the user for a project file and opens it.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the migration before the new project file is written.</param>
	/// <returns>How opening ended, or <see langword="null"/> when the user canceled the picker.</returns>
	public async Task<ShellOpenOutcome?> OpenProjectFileAsync(CancellationToken cancellationToken = default)
	{
		OpenFilePickerOptions options = OpenFilePickerOptions.Default with
		{
			Title = _text["TombIDE.Shell.OpenFile.Title"],
			InitialFolderPath = _activeSession?.Root,
			Filters = [new FilePickerFilter(_text["TombIDE.Shell.OpenFile.Filter"], ["*" + ProjectExtension])]
		};

		PickerResult picked = await _dialogs.PickOpenFilesAsync(this, options);

		return picked.FirstPath is { } file ? await OpenProjectAsync(file, cancellationToken: cancellationToken) : null;
	}

	/// <summary>
	/// Renames a project through the Rename Project dialog: a project that is open and one that is only on the list of the start page. The list of projects follows
	/// the new project file.
	/// </summary>
	/// <param name="projectFile">The project file of the project.</param>
	/// <returns><see langword="true"/> when the project was renamed; <see langword="false"/> when the user canceled or the rename could not be made.</returns>
	public Task<bool> RenameProjectAsync(string projectFile)
		=> _renameFlow.RenameAsync(this, projectFile);

	/// <summary>
	/// Brings a project to the front in the Script mode, so that a question of its studio about unsaved text is asked over that text (a project folder is about to move).
	/// </summary>
	/// <param name="session">The session.</param>
	internal void BringToFrontForQuestion(ProjectSessionViewModel session)
		=> ShowStudioOf(session);

	/// <summary>
	/// Closes a session: the pages and the studio are asked about what they have unsaved, and when they agree the studio is stopped and the session ends. When the session was in front, the project that
	/// was in front before it comes to the front, or the start page when there is none.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <param name="whenAgreed">Runs when nothing is asked any more, before the studio is stopped, which can take a while.</param>
	/// <returns><see langword="true"/> when the session is closed; <see langword="false"/> when the user canceled.</returns>
	public async Task<bool> CloseSessionAsync(ProjectSessionViewModel session, Action? whenAgreed = null)
	{
		if (!_sessions.Contains(session))
			return true;

		if (!await AskToCloseAsync(session))
			return false;

		whenAgreed?.Invoke();

		await StopAndRemoveAsync(session);

		return true;
	}

	/// <summary>
	/// Closes every project, for the IDE to exit. With more than one project open, or with unsaved work in one, the Close Projects review is shown first; every studio is asked in
	/// turn, and the first that cancels keeps the IDE open (the projects that closed before stay closed). A project that opens meanwhile is closed in the same way.
	/// </summary>
	/// <returns><see langword="true"/> when no project is open any more and the IDE can exit.</returns>
	public Task<bool> CloseAllAsync()
		=> CloseAllAsync(isEnd: false);

	/// <summary>
	/// Does the same as <see cref="CloseAllAsync()"/> for a caller that ends the IDE whenever it succeeds, so <see cref="IsEnding"/> stays set, and waits for what was given to
	/// <see cref="AddEndingWork"/>.
	/// </summary>
	/// <returns><see langword="true"/> when no project is open any more and the IDE ends.</returns>
	public async Task<bool> CloseAllToEndAsync()
	{
		if (!await CloseAllAsync(isEnd: true))
			return false;

		await Task.WhenAll(_endingWork.Select(static work => work()));

		return true;
	}

	/// <summary>
	/// Adds work that has to be done between the close of the last project and the end of the IDE, such as telling of a build that the close canceled.
	/// </summary>
	/// <param name="work">Does the work. The IDE does not end before it, so it gives up by itself after a while, and it does not fail.</param>
	public void AddEndingWork(Func<Task> work)
		=> _endingWork.Add(work);

	private async Task<bool> CloseAllAsync(bool isEnd)
	{
		// Another project can open while a question is on the screen, so the projects are closed again until none is left.
		while (_sessions.Count > 0)
		{
			if (!await CloseOpenSessionsAsync(isEnd))
				return false;
		}

		IsEnding |= isEnd;

		return true;
	}

	private async Task<bool> CloseOpenSessionsAsync(bool isEnd)
	{
		ProjectSessionViewModel[] open = [.. _sessions];

		if (open.Length > 1 || open.Any(static session => session.HasUnsavedWork))
		{
			bool accepted = await _dialogs.ShowDialogAsync(this, new CloseProjectsReviewViewModel(open, _text), DialogOptions.Default);

			if (!accepted)
				return false;
		}

		IsClosingAll = true;

		try
		{
			// The projects in the background are asked first, so that the one in front stays on screen for the last question.
			foreach (ProjectSessionViewModel session in open.OrderBy(static session => session.IsActive))
			{
				if (!await CloseSessionAsync(session))
					return false;
			}

			// Set here and not by the caller: what waits for the thread, such as a notice that a project closed, can run before the caller goes on.
			IsEnding |= isEnd && _sessions.Count == 0;

			return true;
		}
		finally
		{
			IsClosingAll = false;
		}
	}

	/// <summary>
	/// Gets a value indicating whether <see cref="CloseAllAsync"/> is closing the projects: the project in front changes then because the IDE ends, not because the user went back to the start
	/// page, so what remembers the project in front (<c>LastProjectTracker</c>) keeps what it has.
	/// </summary>
	public bool IsClosingAll { get; private set; }

	/// <summary>
	/// Gets a value indicating whether every project has closed for the IDE to end, which nothing holds up any more: no project opens now, because it would end without its question.
	/// </summary>
	public bool IsEnding { get; private set; }

	/// <summary>
	/// Restarts the IDE: every project is closed (the review, and the question of every studio), and when they all close the application ends and a new process starts, with the
	/// project that the user names, or with the start pages.
	/// </summary>
	/// <param name="projectFile">The project file that the new process opens, or <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when the restart is under way; <see langword="false"/> when the user canceled.</returns>
	public async Task<bool> RestartAsync(string? projectFile = null)
	{
		if (!await CloseAllToEndAsync())
			return false;

		_host.RequestRelaunch(projectFile);
		_host.Exit();

		return true;
	}

	/// <summary>
	/// Tells whether closing the IDE now would lose work, without asking anybody (the system ending the session).
	/// </summary>
	/// <returns><see langword="true"/> when a studio has unsaved documents, or a page holds text that is in no file yet.</returns>
	public bool HasUnsavedWork()
		=> _sessions.Any(static session => session.HasUnsavedWork || session.HasUnsavedPageWork);

	// A project that opened while the IDE ends would end without the question about its unsaved text.
	private async Task<ShellOpenOutcome> RefuseToOpenAtEndAsync(bool reportProblems)
	{
		if (reportProblems)
			await _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Open.Ending"]);

		return new ShellOpenOutcome(ShellOpenStatus.Ending, null, null);
	}

	private async Task<ShellOpenOutcome> CompleteOpenAsync(SessionOpenResult result, bool reportProblems)
	{
		// The last project can have closed while the file of this one was read.
		if (IsEnding && result is { Status: SessionOpenStatus.Opened, Session: { } late })
		{
			await _manager.CloseAsync(late);

			return await RefuseToOpenAtEndAsync(reportProblems);
		}

		switch (result.Status)
		{
			case SessionOpenStatus.Opened when result.Session is { } opened:
			{
				ProjectSessionViewModel session = _sessionFactory.Create(opened);

				session.DialogOwner = this;
				session.RenameProjectRequest = () => RenameProjectAsync(session.ProjectFile);

				_sessions.Add(session);

				session.Startup.CancelRequested += (_, _) => _ = CancelStartAsync(session);

				Activate(session);

				_ = StartSessionAsync(session);

				await TryRecentAsync(() => _recents.RecordOpenedAsync(opened.Project.FilePath));

				return new ShellOpenOutcome(ShellOpenStatus.Opened, session, result);
			}

			case SessionOpenStatus.AlreadyOpen when result.Session is { } existing:
			{
				// A session without a view model is the one that renames a project which is only on the list: the project opens when the rename is done.
				if (_sessions.FirstOrDefault(candidate => candidate.Session == existing) is not { } session)
				{
					if (reportProblems)
						await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Open.Busy", existing.Project.FilePath));

					return new ShellOpenOutcome(ShellOpenStatus.Busy, null, result);
				}

				Activate(session);

				await TryRecentAsync(() => _recents.RecordOpenedAsync(existing.Project.FilePath));

				return new ShellOpenOutcome(ShellOpenStatus.AlreadyOpen, session, result);
			}

			default:
				if (reportProblems)
					await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], Describe(result));

				return new ShellOpenOutcome(ToShellStatus(result.Status), null, result);
		}
	}

	// Cancel on the loading surface: the start stops, the project closes, and the start page comes back.
	private async Task CancelStartAsync(ProjectSessionViewModel session)
	{
		session.Startup.Cancel();

		if (await CloseSessionAsync(session))
			ShowStartPage();
	}

	/// <summary>
	/// Tells the shell that its window came to the front: the project files of the open projects are compared with the projects (a file that something else edited is offered for Reload or Keep Mine),
	/// and the studios are told, so that they can review their changed documents.
	/// </summary>
	/// <returns>A task that ends when every open project was looked at.</returns>
	public async Task NotifyWindowActivatedAsync()
	{
		await _externalChanges.RunAsync([.. _sessions]);

		// Another TombIDE may have changed the list of projects (converted one, renamed one) while this window was in the background; the rows of the start page are read again when it did.
		await StartPage.Home.RefreshIfListChangedAsync();
	}

	/// <summary>
	/// Tells the shell that its window went to the background: the studios are told, so that they can save what the user asked them to save when the focus leaves and hold their questions
	/// until the window is in front again.
	/// </summary>
	public void NotifyWindowDeactivated()
	{
		foreach (ProjectSessionViewModel session in _sessions)
			session.Studio?.NotifyWindowDeactivated();
	}

	// The start of a session makes files on a pool thread behind the loading view; whatever happens there never ends the shell.
	private static async Task StartSessionAsync(ProjectSessionViewModel session)
	{
		try
		{
			_ = await session.StartAsync();
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The start of the session of {0} failed.", session.Name);
		}
	}

	/// <summary>
	/// Tells why a project was not opened, for a caller of <see cref="OpenProjectAsync"/> that shows the reason itself.
	/// </summary>
	/// <param name="outcome">How opening ended.</param>
	/// <param name="projectFile">The path of the project file.</param>
	/// <returns>The reason, in the language of the program.</returns>
	public string Describe(ShellOpenOutcome outcome, string projectFile) => outcome switch
	{
		{ Status: ShellOpenStatus.InvalidFileType } => _text["TombIDE.Shell.Open.InvalidFileType"],
		{ Status: ShellOpenStatus.Busy } => _text.Format("TombIDE.Shell.Open.Busy", projectFile),
		{ Status: ShellOpenStatus.Ending } => _text["TombIDE.Shell.Open.Ending"],
		{ Result: { } result } => Describe(result),
		_ => _text.Format("TombIDE.Shell.Open.Failed", projectFile)
	};

	private string Describe(SessionOpenResult result) => result.Status switch
	{
		SessionOpenStatus.FileMissing => _text.Format("TombIDE.Shell.Open.FileMissing", result.ProjectFile),
		SessionOpenStatus.Unreadable => _text.Format("TombIDE.Shell.Open.Unreadable", result.ProjectFile, result.FileError?.Message ?? string.Empty),
		SessionOpenStatus.LockedByAnotherProcess => _text.Format("TombIDE.Shell.Open.Locked", result.ProjectFile, result.Holder?.ToString() ?? _text["TombIDE.Shell.Open.UnknownHolder"]),
		SessionOpenStatus.NotFoundInFolder => _text.Format("TombIDE.Shell.Open.NotFoundInFolder", result.Candidates.Count),
		_ => _text.Format("TombIDE.Shell.Open.Failed", result.ProjectFile)
	};

	private static ShellOpenStatus ToShellStatus(SessionOpenStatus status) => status switch
	{
		SessionOpenStatus.FileMissing => ShellOpenStatus.FileMissing,
		SessionOpenStatus.Unreadable => ShellOpenStatus.Unreadable,
		SessionOpenStatus.LockedByAnotherProcess => ShellOpenStatus.LockedByAnotherProcess,
		SessionOpenStatus.NotFoundInFolder => ShellOpenStatus.NotFoundInFolder,
		SessionOpenStatus.AlreadyOpen => ShellOpenStatus.AlreadyOpen,
		_ => ShellOpenStatus.Opened
	};

	// The list of the start page is a convenience: a list that cannot be written is logged and never fails the open.
	private static async Task TryRecentAsync<T>(Func<Task<T>> change)
	{
		try
		{
			_ = await change();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The list of projects could not be updated.");
		}
	}

	private async Task<bool> AskToCloseAsync(ProjectSessionViewModel session)
	{
		// A page whose operation runs (an engine update that replaces files, an archive, a level that is made) keeps the project open: the project comes to the front on that page, and the
		// user waits for it or cancels it. Closing under it would end the process in the middle of the files, or leave the operation without its page.
		if (!session.CanLeaveCurrentPage)
		{
			if (!ReferenceEquals(_activeSession, session))
				Activate(session);

			await _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Busy.Message", session.Name, session.BusyTitle));

			return false;
		}

		try
		{
			// The pages come first: going to the Script page below leaves the page in front, and its question must not come together with the one of the studio.
			if (!await session.RequestLeavePagesAsync(isClosing: true))
			{
				if (!ReferenceEquals(_activeSession, session))
					Activate(session);

				return false;
			}
		}
		catch (Exception exception)
		{
			// As for the studio below: a question that fails never costs the user's work.
			s_logger.Error(exception, "A page of {0} could not answer the close request.", session.Name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Close.PageFailed", session.Name, exception.Message));

			return false;
		}

		// The studio names a document by its file name only (two projects can both have a Script.txt), so a project with unsaved text comes to the front in the Script mode before its studio
		// asks: the user sees the text that the question is about, and a project in the background is never answered for by mistake.
		if (session.HasUnsavedWork)
			ShowStudioOf(session);

		try
		{
			return await session.RequestCloseAsync();
		}
		catch (Exception exception)
		{
			// A question that fails counts as a refusal, so unsaved work is never lost to an error.
			s_logger.Error(exception, "The studio of {0} could not answer the close request.", session.Name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Close.StudioFailed", session.Name, exception.Message));

			return false;
		}
	}

	private void ShowStudioOf(ProjectSessionViewModel session)
	{
		if (!ReferenceEquals(_activeSession, session))
			Activate(session);

		_ = session.NavigateTo(ShellPageIds.Script);
	}

	private async Task StopAndRemoveAsync(ProjectSessionViewModel session)
	{
		try
		{
			await session.StopAsync();
		}
		catch (Exception exception)
		{
			// The session ends anyway; a studio that stops badly must not keep a project open.
			s_logger.Error(exception, "The studio of {0} did not stop cleanly.", session.Name);
		}

		bool wasActive = ReferenceEquals(_activeSession, session);

		_ = _recentlyActive.Remove(session);
		_ = _sessions.Remove(session);
		_ = _background.Remove(session);

		await _manager.CloseAsync(session.Session);

		if (wasActive)
			Activate(_recentlyActive.LastOrDefault());
	}

	private void Activate(ProjectSessionViewModel? session)
	{
		if (_activeSession is { } previous)
			previous.IsActive = false;

		if (session is not null)
		{
			session.IsActive = true;

			_ = _recentlyActive.Remove(session);
			_recentlyActive.Add(session);
		}

		ActiveSession = session;

		SynchronizeBackground();
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(PropertyChangedEventArgs e)
	{
		base.OnPropertyChanged(e);

		// The page in front lends its notices to the region; the start pages and the loading surface have none.
		if (e.PropertyName == nameof(MainContent))
			Notices.ShowPage(MainContent as ShellPageViewModel);
	}

	private void OnActiveSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ProjectSessionViewModel.CurrentPage))
		{
			OnPropertyChanged(nameof(MainContent));
		}
		else if (e.PropertyName == nameof(ProjectSessionViewModel.Name))
		{
			OnPropertyChanged(nameof(WindowTitle));
		}
		else if (e.PropertyName == nameof(ProjectSessionViewModel.IsStarting))
		{
			OnPropertyChanged(nameof(MainContent));
			NotifyProjectActionsChanged();
		}
		else if (e.PropertyName == nameof(ProjectSessionViewModel.CanLeaveCurrentPage))
		{
			NavigateBackCommand.NotifyCanExecuteChanged();
			NavigateForwardCommand.NotifyCanExecuteChanged();
			NotifyProjectActionsChanged();
		}
	}

	private Task ShowShortcutsAsync()
		=> _shortcuts.ShowAsync(this);

	/// <summary>
	/// Gets the command of the registry that the page in front answers (the commands of the list of levels): it runs the page's command, and cannot run when the page in front has none.
	/// </summary>
	/// <param name="commandId">The id of the command (<see cref="ShellCommandIds"/>).</param>
	/// <returns>The command.</returns>
	internal ICommand GetPageCommand(string commandId)
		=> _pageCommands[commandId];

	// The commands of a page that is in front are the page's own; the commands of the Game page run from anywhere, so they ask the Game page of the project in front, which the session keeps.
	private IPageCommandSource? FindPageOf(string commandId)
		=> (GameCommandIds.RunsFromAnyPage(commandId) ? _activeSession?.GetPage(ShellPageIds.Game) : _activeSession?.CurrentPage) as IPageCommandSource;

	private void OnActiveNavigationChanged(object? sender, EventArgs e)
	{
		NavigateBackCommand.NotifyCanExecuteChanged();
		NavigateForwardCommand.NotifyCanExecuteChanged();

		foreach (PageCommandRelay relay in _pageCommands.Values)
			relay.Refresh();

		NavigationChanged?.Invoke(this, EventArgs.Empty);
	}

	// Back goes back in the history of the project in front; on a page of the start host (New Project, Import Project) it goes back to the start page, unless the page works.
	private void GoBack()
	{
		if (_activeSession is { } session)
			_ = session.GoBack();
		else if (CanLeaveStartHostPage())
			ShowStartPage();
	}

	private bool CanGoBack()
		=> _activeSession is { } session ? session.Navigation.CanGoBack && session.CanLeaveCurrentPage : CanLeaveStartHostPage();

	private bool CanLeaveStartHostPage()
		=> StartPage.Kind != StartPageKind.Home && StartPage.CanLeave;

	private bool CanRunProjectActions()
		=> _activeSession is { } session && session.Actions.CanRun;

	private void NotifyProjectActionsChanged()
	{
		LaunchGameCommand.NotifyCanExecuteChanged();
		OpenProjectFolderCommand.NotifyCanExecuteChanged();
		RenameProjectCommand.NotifyCanExecuteChanged();
		((RelayCommand)UpdateEngineCommand).NotifyCanExecuteChanged();
	}

	private Task LaunchGameAsync()
		=> _activeSession is { } session ? session.Actions.LaunchGameAsync() : Task.CompletedTask;

	private Task OpenProjectFolderAsync()
		=> _activeSession is { } session ? session.Actions.OpenProjectFolderAsync() : Task.CompletedTask;

	private void SynchronizeBackground()
	{
		ProjectSessionViewModel[] wanted = [.. _sessions.Where(session => !ReferenceEquals(session, _activeSession))];

		if (wanted.SequenceEqual(_background))
			return;

		_background.Clear();

		foreach (ProjectSessionViewModel session in wanted)
			_background.Add(session);
	}
}
