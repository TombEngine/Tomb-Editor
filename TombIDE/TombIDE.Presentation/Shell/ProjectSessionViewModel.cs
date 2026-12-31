using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell.Actions;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// One open project in the shell: the <see cref="ProjectSession"/> of Core with what the interface adds to it, which is the studio of the session, its
/// navigation history and its pages. The shell holds the pointer to the session in front; a background session is one that is open and not in front.
/// </summary>
public sealed class ProjectSessionViewModel : ObservableObject, IRecipient<StudioContentChangedMessage>, IRecipient<SessionBusyRequest>
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IUiDispatcher _dispatcher;
	private readonly IMessenger _messenger;
	private readonly Func<ISessionStudio?> _createStudio;
	private readonly IReadOnlyList<ISessionPageFactory> _pageFactories;
	private readonly Dictionary<string, ShellPageViewModel> _pages = new(StringComparer.Ordinal);
	private readonly List<Func<Task>> _pendingWork = [];

	private bool _isActive;
	private bool _scriptNeedsAttention;
	private bool _scriptPulsePending;
	private bool _isStarting;
	private bool _isClosing;
	private string? _launcherPath;
	private int _launcherLookups;
	private int _launcherIconVersion;
	private (string Name, string File, string Root, string? Launcher, int Icon) _listed;
	private ISessionStudio? _studio;
	private ShellPageViewModel? _currentPage;
	private CancellationTokenSource? _showCancellation;
	private string? _operation;

	/// <summary>
	/// Creates the view model.
	/// </summary>
	/// <param name="session">The session of Core.</param>
	/// <param name="studio">The studio of the session, or <see langword="null"/> when it has none.</param>
	/// <param name="createStudio">Makes a new studio for the session, for the restart that a rename of the project folder needs.</param>
	/// <param name="pageFactories">The factories of the pages that the session can show; the first one is the page that a new session starts on.</param>
	/// <param name="dispatcher">Brings the changes of the session, which can come from any thread, to the UI thread.</param>
	/// <param name="createActions">Makes the actions of the project (launch the game, show the folder) for this session.</param>
	/// <param name="messenger">The messenger of the IDE: this session publishes what changed in it, and the pages of the session register with it.</param>
	public ProjectSessionViewModel(
		ProjectSession session,
		ISessionStudio? studio,
		Func<ISessionStudio?> createStudio,
		Func<ProjectSessionViewModel, SessionStartup> createStartup,
		IEnumerable<ISessionPageFactory> pageFactories,
		IUiDispatcher dispatcher,
		Func<ProjectSessionViewModel, ProjectActions> createActions,
		IMessenger messenger)
	{
		Session = session;
		_messenger = messenger;
		Actions = createActions(this);
		_studio = studio;
		_createStudio = createStudio;
		Startup = createStartup(this);
		StudioMount = new StudioMount(studio, Startup.RunAsync, () => _isClosing || session.IsClosed || Startup.IsCanceled);
		_dispatcher = dispatcher;
		_pageFactories = [.. pageFactories];

		session.Changed += OnSessionChanged;
		Navigation.Changed += OnNavigationChanged;

		if (studio is not null)
			Follow(studio);

		if (_pageFactories.Count > 0)
			Navigation.NavigateTo(new NavigationEntry(_pageFactories[0].Id));

		_listed = (Name, ProjectFile, Root, null, 0);
		LauncherReady = RefreshLauncherAsync();

		// The studio tells the session what changed in its files through the messenger, and asks it whether something runs; the session ends the registrations when it stops. They are the last
		// statements, so that a constructor that throws leaves nothing registered.
		messenger.Register<StudioContentChangedMessage>(this);
		messenger.Register<SessionBusyRequest>(this);
	}

	/// <summary>Gets the session of Core.</summary>
	public ProjectSession Session { get; }

	/// <summary>Gets the messenger of the IDE, which the pages of the session register with and which they unregister from when the session ends (<see cref="ShellPageViewModel.Dispose"/>).</summary>
	public IMessenger Messenger => _messenger;

	/// <summary>Gets the studio of the session, or <see langword="null"/> when it has none. It is another studio after a rename of the project folder (<see cref="RenameAsync"/>).</summary>
	public ISessionStudio? Studio => _studio;

	/// <summary>Gets the font of the script editors of the project, which a page uses for a longer text of the user.</summary>
	public EditorFont EditorFont => _studio?.EditorFont ?? EditorFont.Default;

	/// <summary>Gets the requests that the pages of the session make of the scripts of its project; the studio of this session answers them, and a session without a studio changes nothing.</summary>
	public ISessionScriptRequests ScriptRequests => _studio?.ScriptRequests ?? NoScriptRequests.Instance;

	/// <summary>Gets the mount point of the studio: the view of the session offers its container here (<see cref="AttachStudioContainer"/>), and the studio mounts when its files are ready.</summary>
	public StudioMount StudioMount { get; }

	/// <summary>Gets the steps that the project goes through before it can be used.</summary>
	public SessionStartup Startup { get; }

	/// <summary>Gets the loading surface, which the content area shows while <see cref="IsStarting"/>.</summary>
	public LoadingViewModel Loading => Startup.Loading;

	/// <summary>Gets the notice that the open converted the project file or made a backup, or <see langword="null"/>; the pages of the session show it until it is dismissed.</summary>
	public ConversionNoticeViewModel? Notice => Startup.Notice;

	/// <summary>Gets the actions of the project: launch the game, show the folder.</summary>
	public ProjectActions Actions { get; }

	/// <summary>
	/// Gets the view model that the dialogs of the session's pages are owned by: the shell, which the window of the application shows. It is <see langword="null"/> for a session that no shell
	/// holds (a test).
	/// </summary>
	public INotifyPropertyChanged? DialogOwner { get; internal set; }

	/// <summary>
	/// Gets what Rename Project... of a page does: the shell shows the dialog of the project and renames it, as the title bar does. It is <see langword="null"/> for a session that no shell holds (a test).
	/// The task ends with <see langword="true"/> when the project was renamed.
	/// </summary>
	public Func<Task<bool>>? RenameProjectRequest { get; internal set; }

	/// <summary>Gets the navigation history of the session.</summary>
	public SessionNavigation Navigation { get; } = new();

	/// <summary>Gets the name of the project, as the user typed it.</summary>
	public string Name => Session.DisplayName;

	/// <summary>Gets the full path of the project file.</summary>
	public string ProjectFile => Session.Project.FilePath;

	/// <summary>Gets the project folder.</summary>
	public string Root => Session.Project.Root;

	/// <summary>
	/// Gets the program that starts the game of the project, whose icon the lists of projects show (the logo when it has none), or <see langword="null"/> until it is found, and when there is none.
	/// It is looked for on a pool thread, so that no list reads a folder on the UI thread, and again whenever the project changes (a rename of the folder moves the program) and after a rename of the
	/// launcher (<see cref="RefreshLauncherAsync"/>).
	/// </summary>
	public string? LauncherPath
	{
		get => _launcherPath;
		private set => SetProperty(ref _launcherPath, value);
	}

	/// <summary>
	/// Gets a number that changes each time the icon inside the launcher was changed (the Game page writes one). The path of the launcher stays the same then, so a view that shows the icon binds
	/// this too, and reads the icon again when it changes.
	/// </summary>
	public int LauncherIconVersion => _launcherIconVersion;

	/// <summary>Gets a task that ends when the newest look for the launcher is done and <see cref="LauncherPath"/> is set.</summary>
	public Task LauncherReady { get; private set; }

	/// <summary>
	/// Raised, on the UI thread, once for each change of what the lists of projects show about the project: its name, its project file, its folder, its launcher and the icon of its launcher. The start page, whose rows are made
	/// from these, refreshes from it; a rename of the project or of its launcher raises it, and a change of the project document that touches none of them does not.
	/// </summary>
	public event EventHandler? ListedDetailsChanged;

	/// <summary>Gets the display name of the engine of the project.</summary>
	public string EngineName => Session.Project.Engine.DisplayName;

	/// <summary>Gets the name of the picture of the level badge of the engine of the project.</summary>
	public string EngineBadge => Session.Project.Engine.LevelBadge;

	/// <summary>Gets the optional features of the engine of the project: what the sidebar offers for it.</summary>
	public EngineFeatures Features => Session.Project.Engine.Features;

	/// <summary>Gets a value indicating whether the session is still making what it needs to show its project: the loading view is shown while this is <see langword="true"/>.</summary>
	public bool IsStarting
	{
		get => _isStarting;
		private set => SetProperty(ref _isStarting, value);
	}

	/// <summary>Gets a value indicating whether the session agreed to close and is stopping. Work that finishes now must not start anything that the stop would have to undo.</summary>
	public bool IsClosing => _isClosing;

	/// <summary>Gets a value indicating whether closing the session would lose work.</summary>
	public bool HasUnsavedWork => _studio?.HasUnsavedWork == true;

	/// <summary>Gets a value indicating whether the session is the one in front; set by the shell.</summary>
	public bool IsActive
	{
		get => _isActive;
		internal set
		{
			if (SetProperty(ref _isActive, value))
			{
				OnPropertyChanged(nameof(IsBackground));
				ClearScriptAttentionWhenShown();
			}
		}
	}

	/// <summary>
	/// Gets a value indicating whether the studio changed script files while the Script page was not on screen (a level script was generated), so that the Script tile of the sidebar draws attention.
	/// It belongs to the session, so that a project in the background keeps it until the user comes back and opens the page.
	/// </summary>
	public bool ScriptNeedsAttention
	{
		get => _scriptNeedsAttention;
		private set => SetProperty(ref _scriptNeedsAttention, value);
	}

	/// <summary>
	/// Gets a value indicating whether the new content of the studio has not pulsed on the Script tile yet. It is set each time the studio says it has new content, also while the tile already
	/// keeps its dot, and <see cref="TakeScriptPulse"/> clears it, so that the tile pulses once for each piece of new content and not each time the sidebar is made again.
	/// </summary>
	public bool ScriptPulsePending => _scriptPulsePending;

	/// <summary>
	/// Hands the pulse that is pending to the tile that will play it.
	/// </summary>
	/// <returns><see langword="true"/> when a pulse was pending; the pending state is cleared.</returns>
	public bool TakeScriptPulse()
	{
		bool pending = _scriptPulsePending;

		_scriptPulsePending = false;

		return pending;
	}

	/// <summary>Gets a value indicating whether the session is open but not in front.</summary>
	public bool IsBackground => !_isActive;

	/// <summary>Gets the page that the navigation history is at, made when it is first needed.</summary>
	public ShellPageViewModel? CurrentPage
	{
		get
		{
			if (_currentPage is null && Navigation.Current is { } entry)
			{
				_currentPage = PageFor(entry);

				if (_currentPage is not null)
					_currentPage.PropertyChanged += OnCurrentPagePropertyChanged;
			}

			return _currentPage;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the session can leave the page in front: no operation of the page runs (<see cref="ShellPageViewModel.CanLeave"/>), and none without a page
	/// (<see cref="BeginOperation"/>). While it is <see langword="false"/> the session goes to no other page and the project does not close.
	/// </summary>
	public bool CanLeaveCurrentPage => _operation is null && _currentPage is not { CanLeave: false };

	/// <summary>Gets a value indicating whether an operation without a page works in the folders of the project (<see cref="BeginOperation"/>).</summary>
	public bool HasOperation => _operation is not null;

	/// <summary>Gets what keeps the project busy, for a message: the title of the operation that runs without a page, or of the page in front.</summary>
	public string BusyTitle => _operation ?? CurrentPage?.Title ?? string.Empty;

	/// <summary>
	/// Marks the project as busy with an operation that works in its folders without a page of its own (an engine update that an agent asked for), as a page that is busy does: until it ends the project is
	/// not closed or renamed, and the session goes to no other page.
	/// </summary>
	/// <param name="title">What the operation is called in a message: the title of the page that does the same.</param>
	/// <returns>Ends the operation when it is disposed.</returns>
	/// <exception cref="InvalidOperationException">The project is busy already (<see cref="CanLeaveCurrentPage"/>).</exception>
	public IDisposable BeginOperation(string title)
	{
		if (!CanLeaveCurrentPage)
			throw new InvalidOperationException($"The project '{Name}' is busy already ({BusyTitle}).");

		SetOperation(title);

		return new SessionOperation(this);
	}

	private void SetOperation(string? title)
	{
		_operation = title;

		OnPropertyChanged(nameof(HasOperation));
		OnPropertyChanged(nameof(BusyTitle));
		OnPropertyChanged(nameof(CanLeaveCurrentPage));
	}

	private sealed class SessionOperation(ProjectSessionViewModel session) : IDisposable
	{
		private bool _isEnded;

		public void Dispose()
		{
			if (_isEnded)
				return;

			_isEnded = true;

			session.SetOperation(null);
		}
	}

	/// <summary>
	/// Gets a page of the session that its factory keeps (a mode page), made when it is first asked for.
	/// </summary>
	/// <param name="pageId">The id of the page.</param>
	/// <returns>The page, or <see langword="null"/> when no factory makes it, the page is made again for each visit, or the session began to close (no page is made then, because nobody would end it).</returns>
	public ShellPageViewModel? GetPage(string pageId)
		=> _pageFactories.FirstOrDefault(factory => factory.Id == pageId) is { IsReusable: true } ? PageFor(new NavigationEntry(pageId)) : null;

	/// <summary>
	/// Starts the session: makes the files that the studio needs on a pool thread, then mounts the studio as soon as the view has offered its container.
	/// </summary>
	/// <returns><see langword="true"/> when the session went on to the end of its start; <see langword="false"/> when it began to close meanwhile.</returns>
	public async Task<bool> StartAsync()
	{
		IsStarting = true;

		try
		{
			bool started = await StudioMount.StartAsync();

			if (started)
			{
				PreparePages();

				await NotifyPluginsAsync();
			}

			return started;
		}
		finally
		{
			IsStarting = false;
		}
	}

	/// <summary>
	/// Tells whether a rename of the project with its folder moves the folder: only when its name changes, in case too.
	/// </summary>
	/// <param name="newName">The new name, as the user typed it.</param>
	/// <returns><see langword="false"/> when the folder has the name already.</returns>
	public bool WouldMoveFolder(string newName)
		=> !string.Equals(Path.GetFileName(Session.Project.Root), ProjectFileNames.Sanitize(newName.Trim()), StringComparison.Ordinal);

	/// <summary>
	/// Renames the project, and its folder when asked to. A rename of the folder moves every file that the studio has open, so the studio is asked about its unsaved
	/// documents first, stopped, and made again over the renamed project when the rename is done (also when it failed, so that the project is not left without its studio). A rename of
	/// the name alone leaves every path that the studio holds as it is, so the studio keeps running.
	/// </summary>
	/// <param name="renamer">The service that renames.</param>
	/// <param name="newName">The new name, as the user typed it.</param>
	/// <param name="renameFolder">Whether the project folder is renamed after the sanitized name.</param>
	/// <param name="canStillRename">Looks once more, after the question of the studio and before anything is stopped, whether the folder can move: the question can be there for a long time.</param>
	/// <param name="cancellationToken">A token that cancels the rename before the project file is replaced.</param>
	/// <returns>What the rename did, or <see langword="null"/> when the user canceled the question of the studio about its unsaved documents or <paramref name="canStillRename"/> said no.</returns>
	/// <exception cref="ProjectChangeException">The rename cannot be made.</exception>
	public async Task<ProjectRenameResult?> RenameAsync(IProjectRenamer renamer, string newName, bool renameFolder, Func<Task<bool>>? canStillRename = null, CancellationToken cancellationToken = default)
	{
		// A folder that stays keeps every path of the studio, so the studio is neither asked nor stopped.
		if (!renameFolder || !WouldMoveFolder(newName) || _studio is not { } studio)
			return await Session.RenameAsync(renamer, newName, renameFolder, cancellationToken);

		if (!await studio.RequestCloseAsync(cancellationToken) || (canStillRename is not null && !await canStillRename()))
			return null;

		try
		{
			await studio.StopAsync();
		}
		catch (Exception exception)
		{
			// A studio that stops badly must not keep the folder from being renamed; its services end with the process at the latest.
			s_logger.Error(exception, "The studio of {0} did not stop cleanly before the rename.", Name);
		}

		try
		{
			return await Session.RenameAsync(renamer, newName, renameFolder, cancellationToken);
		}
		finally
		{
			RestartStudio();
		}
	}

	/// <summary>
	/// Runs a change of the project that moves or replaces what the studio has open (a script, levels or plugins folder) with the studio stopped, and starts a studio over the project as it is
	/// afterwards, as a rename of the project folder does. The studio is asked about its unsaved documents first.
	/// </summary>
	/// <param name="change">The change.</param>
	/// <returns><see langword="true"/> when the change ran; <see langword="false"/> when the user canceled the question of the studio about its unsaved documents.</returns>
	public async Task<bool> RunWithStudioRestartAsync(Func<Task> change)
	{
		if (_studio is not { } studio)
		{
			await change();

			return true;
		}

		if (!await studio.RequestCloseAsync())
			return false;

		try
		{
			await studio.StopAsync();
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The studio of {0} did not stop cleanly before the change.", Name);
		}

		try
		{
			await change();
		}
		finally
		{
			RestartStudio();
		}

		return true;
	}

	/// <summary>
	/// Applies a change of a folder of the project that was planned and confirmed, with the studio stopped (<see cref="RunWithStudioRestartAsync"/>): what Change of the Game page and the command of an
	/// agent do.
	/// </summary>
	/// <param name="folders">The service that writes the change.</param>
	/// <param name="change">The change.</param>
	/// <returns><see langword="true"/> when the folder changed; <see langword="false"/> when the user canceled the question of the studio about its unsaved documents.</returns>
	/// <exception cref="ProjectChangeException">The project file cannot take the change.</exception>
	public Task<bool> ChangeFolderAsync(ProjectFolderService folders, ProjectFolderChange change)
		=> RunWithStudioRestartAsync(() => folders.ApplyAsync(Session.Project, change));

	/// <summary>
	/// Offers the container that the studio of the session is shown in. The view calls it when the region of the studio is loaded, every time it is loaded: the studio moves to the newest
	/// container.
	/// </summary>
	/// <param name="container">The container, a view object that the studio of the view layer knows.</param>
	public void AttachStudioContainer(object container)
		=> StudioMount.AttachContainer(container);

	/// <summary>
	/// Tells the session that a container which the view offered is going away (the view is unloaded). The studio keeps running and keeps its state; it is mounted again when a view offers
	/// a container.
	/// </summary>
	/// <param name="container">The container that went away.</param>
	public void DetachStudioContainer(object container)
		=> StudioMount.DetachContainer(container);

	/// <summary>
	/// Goes to a page.
	/// </summary>
	/// <param name="pageId">The id of the page; a page that no factory makes is not shown.</param>
	/// <param name="argument">What the page shows, or <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when a factory makes the page; <see langword="false"/> also while the page in front cannot be left (<see cref="CanLeaveCurrentPage"/>).</returns>
	public bool NavigateTo(string pageId, string? argument = null)
	{
		if (!CanLeaveCurrentPage || _pageFactories.All(factory => factory.Id != pageId))
			return false;

		// The page in front, with no new argument, is where the session is already: a place in a document that its entry holds is not a reason for another entry.
		if (argument is null && Navigation.Current is { Argument: null } current && current.PageId == pageId)
			return true;

		Navigation.NavigateTo(new NavigationEntry(pageId, argument));

		return true;
	}

	/// <summary>
	/// Brings the Script page to the front, or does nothing when it is in front: what the Command Center does before the studio accepts an item of one of its modes.
	/// </summary>
	public void ShowScriptPage()
		=> _ = NavigateTo(ShellPageIds.Script);

	/// <summary>
	/// Goes back in the navigation history of the session (Alt+Left, the Back button of the title bar and of a sub-page): an entry that cannot be shown any more (a page that is gone, a
	/// deleted file) is skipped and forgotten.
	/// </summary>
	/// <returns><see langword="true"/> when the session went back; <see langword="false"/> also while the page in front cannot be left.</returns>
	public bool GoBack()
		=> CanLeaveCurrentPage && Move(isBack: true);

	/// <summary>
	/// Goes forward in the navigation history of the session (Alt+Right).
	/// </summary>
	/// <returns><see langword="true"/> when the session went forward; <see langword="false"/> also while the page in front cannot be left.</returns>
	public bool GoForward()
		=> CanLeaveCurrentPage && Move(isBack: false);

	/// <summary>
	/// Gets the ids of the modes that the project offers, in the order of the sidebar.
	/// </summary>
	/// <returns>The ids of the mode pages that are available for the engine of the project.</returns>
	public IReadOnlyList<string> GetModePageIds()
		=> [.. _pageFactories.Where(factory => factory.IsModePage && factory.IsAvailableFor(this)).Select(static factory => factory.Id)];

	/// <summary>
	/// Gets the key of the label of a mode under its tile in the sidebar.
	/// </summary>
	/// <param name="pageId">The id of the page.</param>
	/// <returns>The key, or <see langword="null"/> when no factory makes the page.</returns>
	public string? GetPageSidebarLabelKey(string pageId)
		=> _pageFactories.FirstOrDefault(factory => factory.Id == pageId)?.SidebarLabelKey;

	/// <summary>
	/// Gets the id of the mode that a page belongs to, so that a sub-page keeps its mode selected in the sidebar.
	/// </summary>
	/// <param name="pageId">The id of the page.</param>
	/// <returns>The id of the mode, or <see langword="null"/> when no factory makes the page.</returns>
	public string? GetModeIdOfPage(string pageId)
		=> _pageFactories.FirstOrDefault(factory => factory.Id == pageId)?.ModeId;

	/// <summary>
	/// Gets the key of the picture of a page.
	/// </summary>
	/// <param name="pageId">The id of the page.</param>
	/// <returns>The key, or <see langword="null"/> when the page has none or no factory makes it.</returns>
	public string? GetPageIconKey(string pageId)
		=> _pageFactories.FirstOrDefault(factory => factory.Id == pageId)?.IconKey;

	/// <summary>
	/// Gets the key of the title of a page.
	/// </summary>
	/// <param name="pageId">The id of the page.</param>
	/// <returns>The key, or <see langword="null"/> when no factory makes the page.</returns>
	public string? GetPageTitleKey(string pageId)
		=> _pageFactories.FirstOrDefault(factory => factory.Id == pageId)?.TitleKey;

	/// <summary>
	/// Asks whether the session can close: the studio asks for its unsaved documents.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the session can close.</returns>
	public Task<bool> RequestCloseAsync(CancellationToken cancellationToken = default)
		=> _studio is null ? Task.FromResult(true) : _studio.RequestCloseAsync(cancellationToken);

	/// <summary>Gets a value indicating whether a page holds something of the user that is in no file yet (<see cref="ShellPageViewModel.HasUnsavedWork"/>).</summary>
	public bool HasUnsavedPageWork => GetOpenPages().Any(static page => page.HasUnsavedWork);

	/// <summary>
	/// Asks the pages whether they can be left (<see cref="ShellPageViewModel.RequestLeaveAsync"/>): before the project closes, and before the session goes to the Script page to ask there, so that a
	/// question of a page and one of the studio never come at the same time.
	/// </summary>
	/// <param name="isClosing"><see langword="true"/> when the project closes.</param>
	/// <returns><see langword="true"/> when every page agreed; the first page that does not is in front.</returns>
	public async Task<bool> RequestLeavePagesAsync(bool isClosing)
	{
		foreach (ShellPageViewModel page in GetOpenPages())
		{
			if (!await page.RequestLeaveAsync(isClosing))
				return false;
		}

		return true;
	}

	/// <summary>
	/// Registers work that a page keeps back for a moment and that must be done before something else uses the files of the project: a change that waits to be saved. The work is done
	/// before the game is launched and before the project closes. It asks the user nothing: a page that has a question asks it in <see cref="ShellPageViewModel.RequestLeaveAsync"/>.
	/// </summary>
	/// <param name="flush">Does the work now, and ends when it is done; it does nothing when there is none.</param>
	public void RegisterPendingWork(Func<Task> flush)
		=> _pendingWork.Add(flush);

	/// <summary>
	/// Does the work that the pages kept back (<see cref="RegisterPendingWork"/>), and waits for it. A page whose work fails does not keep the others from it.
	/// </summary>
	/// <returns>A task that is complete when the work is done.</returns>
	public async Task FlushPendingWorkAsync()
	{
		foreach (Func<Task> flush in _pendingWork.ToArray())
		{
			try
			{
				await flush();
			}
			catch (Exception exception) when (exception is not OperationCanceledException)
			{
				s_logger.Error(exception, "Work that a page of {0} kept back could not be done.", Name);
			}
		}
	}

	/// <summary>
	/// Stops the studio and lets go of the session. The session leaves the list of open projects through the shell.
	/// </summary>
	/// <returns>A task that is complete when the studio has stopped.</returns>
	public async Task StopAsync()
	{
		// What the pages kept back is written while the project is still open.
		await FlushPendingWorkAsync();

		_isClosing = true;

		_showCancellation?.Cancel();

		OnPropertyChanged(nameof(IsClosing));

		Session.Changed -= OnSessionChanged;
		Navigation.Changed -= OnNavigationChanged;

		// A strong messenger keeps what is registered with it alive: the session and its pages let go of it when the session ends.
		_messenger.UnregisterAll(this);

		if (_currentPage is not null)
			_currentPage.PropertyChanged -= OnCurrentPagePropertyChanged;

		// The page in front that its factory does not keep is not in the map: it ends here, before the pages that the map keeps.
		DisposeIfNotKept(_currentPage);

		_currentPage = null;

		foreach (ShellPageViewModel page in _pages.Values)
			page.Dispose();

		_pages.Clear();

		if (_studio is not null)
		{
			Unfollow(_studio);

			await _studio.StopAsync().ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Looks for the launcher of the project again, on a pool thread, and sets <see cref="LauncherPath"/> when it is done. The session does it by itself when the project changes; the Game page calls it
	/// after the launcher was renamed, which changes no document of the project.
	/// </summary>
	/// <returns>A task that ends when <see cref="LauncherPath"/> is up to date.</returns>
	public Task RefreshLauncherAsync()
		=> LauncherReady = LookForLauncherAsync();

	/// <summary>
	/// Tells the lists of projects that the icon inside the launcher changed, with the launcher where it was: the Game page calls it after it applied an icon and after it took the change back.
	/// </summary>
	public void NotifyLauncherIconChanged()
	{
		_launcherIconVersion++;

		OnPropertyChanged(nameof(LauncherIconVersion));
		RaiseListedDetailsChanged();
	}

	private async Task LookForLauncherAsync()
	{
		int lookup = ++_launcherLookups;
		string? launcher = null;

		try
		{
			launcher = await Task.Run(() => Session.Project.FindLauncher()).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The launcher of {0} could not be looked for.", Name);
		}

		try
		{
			await _dispatcher.InvokeAsync(() =>
			{
				// A newer look is under way or done, or the project was closed meanwhile: this answer is not the one to show.
				if (lookup != _launcherLookups || _isClosing)
					return;

				LauncherPath = launcher;

				RaiseListedDetailsChanged();
			}).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			// The application is ending: there is no list left to show the launcher in.
		}
	}

	private void RaiseListedDetailsChanged()
	{
		(string, string, string, string?, int) now = (Name, ProjectFile, Root, _launcherPath, _launcherIconVersion);

		if (now == _listed)
			return;

		_listed = now;

		ListedDetailsChanged?.Invoke(this, EventArgs.Empty);
	}

	// The plugins were set up behind the loading view (a plugin that changed outside the IDE is deployed); the studio is told, as the Plugin Manager tells it, so that the script files
	// that came with them are known. A studio that cannot follow only means that the next change of the plugins tells it again.
	private async Task NotifyPluginsAsync()
	{
		if (!Features.SupportsPlugins)
			return;

		try
		{
			await ScriptRequests.PluginsChangedAsync();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Warn(exception, "The Scripting Studio of {0} could not follow the plugins when the project started.", Name);
		}
	}

	// A page whose problems the status bar counts is made when the session has started, so that its files are read before the user goes to it.
	private void PreparePages()
	{
		foreach (ISessionPageFactory factory in _pageFactories.Where(candidate => candidate is { IsPreparedAtStart: true, IsReusable: true } && candidate.IsAvailableFor(this)))
		{
			try
			{
				_ = PageFor(new NavigationEntry(factory.Id));
			}
			catch (Exception exception)
			{
				s_logger.Error(exception, "The page {0} of {1} could not be made when the project started.", factory.Id, Name);
			}
		}
	}

	// The studio that stopped is replaced by a new one over the project as it is now; the view keeps its container, and the new studio mounts into it.
	private void RestartStudio()
	{
		if (_isClosing || Session.IsClosed)
			return;

		// It runs in the finally of a rename: a studio that cannot be made or started must not replace the outcome of the rename (a renamed project, or the error that the user is shown).
		// The session goes on without a studio, as a session whose engine has none, until the project is opened again.
		if (_studio is not null)
			Unfollow(_studio);

		try
		{
			_studio = _createStudio();
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The studio of {0} could not be made again after the rename.", Name);
			_studio = null;
		}

		if (_studio is not null)
			Follow(_studio);

		OnPropertyChanged(nameof(Studio));
		OnPropertyChanged(nameof(EditorFont));
		OnPropertyChanged(nameof(ScriptRequests));

		try
		{
			StudioMount.Replace(_studio);
		}
		catch (Exception exception)
		{
			s_logger.Error(exception, "The studio of {0} could not be started again after the rename.", Name);
		}
	}

	private void Follow(ISessionStudio studio)
	{
		studio.PlaceChanged += OnStudioPlaceChanged;
		studio.EditorFontChanged += OnStudioEditorFontChanged;
	}

	private void Unfollow(ISessionStudio studio)
	{
		studio.PlaceChanged -= OnStudioPlaceChanged;
		studio.EditorFontChanged -= OnStudioEditorFontChanged;
	}

	private void OnStudioEditorFontChanged(object? sender, EventArgs e)
		=> OnPropertyChanged(nameof(EditorFont));

	// A page that no factory makes cannot be shown, and neither can a place in a file that was deleted meanwhile.
	private bool CanShow(NavigationEntry entry)
		=> _pageFactories.Any(factory => factory.Id == entry.PageId)
			&& (entry.Location is not { } location || !Path.IsPathRooted(location.Document) || File.Exists(location.Document));

	// The studio says where the user is while the Script page is in front. A place that comes while another page is in front (the studio restores its tabs, a request of a page opens a file)
	// is not a move of the user, and the history is not told.
	private void OnStudioPlaceChanged(object? sender, StudioPlaceEventArgs e)
	{
		if (_isClosing || Navigation.Current is not { PageId: ShellPageIds.Script } current)
			return;

		Navigation.RecordPlace(new NavigationEntry(ShellPageIds.Script, current.Argument, e.Place));
	}

	/// <inheritdoc/>
	// The studio changed script files that nobody was working in. The Script mode shows it by itself while it is on screen; otherwise its tile draws attention until the page is opened.
	// The studio may say so from any thread.
	public void Receive(StudioContentChangedMessage message)
	{
		if (!ReferenceEquals(message.Session, Session))
			return;

		_dispatcher.Post(() =>
		{
			if (_isClosing || IsScriptPageOnScreen)
				return;

			ScriptNeedsAttention = true;
			_scriptPulsePending = true;

			// Raised for each piece of new content, also when the dot is on already: the tile pulses again.
			OnPropertyChanged(nameof(ScriptPulsePending));
		});
	}

	/// <summary>
	/// Answers what keeps this project busy, when something does.
	/// </summary>
	/// <param name="message">The question; another session has its own view model.</param>
	public void Receive(SessionBusyRequest message)
	{
		if (ReferenceEquals(message.Session, Session) && !CanLeaveCurrentPage)
			message.Reply(BusyTitle);
	}

	private bool IsScriptPageOnScreen
		=> _isActive && Navigation.Current is { PageId: ShellPageIds.Script };

	private void ClearScriptAttentionWhenShown()
	{
		if (!IsScriptPageOnScreen)
			return;

		ScriptNeedsAttention = false;
		_scriptPulsePending = false;
	}

	// Back and Forward move the history; an entry that holds a place in a document is then shown by the studio, which finds the place again through the token of the entry. The place that the user is
	// at is committed first: a caret that rested less than the studio's delay is still a place to come back to. A show that is still running belongs to a move that the user has left behind, so it
	// is canceled: two quick presses must end at the entry where the history is, not at the show that finished last.
	private bool Move(bool isBack)
	{
		_studio?.CommitPlace();

		NavigationEntry? entry = isBack ? Navigation.GoBack(CanShow) : Navigation.GoForward(CanShow);

		if (entry is null)
			return false;

		_showCancellation?.Cancel();
		_showCancellation = null;

		if (entry.Location is { } place && _studio is { } studio)
		{
			_showCancellation = new CancellationTokenSource();

			_ = ShowPlaceAsync(studio, entry, place, _showCancellation);
		}

		return true;
	}

	private async Task ShowPlaceAsync(ISessionStudio studio, NavigationEntry entry, NavigationLocation place, CancellationTokenSource cancellation)
	{
		try
		{
			NavigationLocation? shown = await studio.ShowPlaceAsync(place, cancellation.Token);

			// The place moved with the edits above it: the entry keeps the line that the studio shows now, and nothing else changes in the history.
			if (shown is not null && !cancellation.IsCancellationRequested && ReferenceEquals(Navigation.Current, entry))
				Navigation.Refine(entry with { Location = shown });
		}
		catch (OperationCanceledException)
		{
			// A newer move replaced this one.
		}
		catch (Exception exception)
		{
			s_logger.Warn(exception, "The studio of {0} could not show the place {1}.", Name, place.Document);
		}
		finally
		{
			if (ReferenceEquals(_showCancellation, cancellation))
				_showCancellation = null;

			cancellation.Dispose();
		}
	}

	private ShellPageViewModel? PageFor(NavigationEntry entry)
	{
		// A page that is made after the session began to close would register with the messenger of the IDE and nobody would end it.
		if (_isClosing)
			return null;

		if (_pages.TryGetValue(entry.PageId, out ShellPageViewModel? page))
			return page;

		ISessionPageFactory? factory = _pageFactories.FirstOrDefault(candidate => candidate.Id == entry.PageId);

		if (factory is null)
			return null;

		page = factory.Create(this, entry.Argument);

		if (factory.IsReusable)
			_pages[entry.PageId] = page;

		return page;
	}

	private void OnNavigationChanged(object? sender, EventArgs e)
	{
		if (_currentPage is not null)
			_currentPage.PropertyChanged -= OnCurrentPagePropertyChanged;

		// A page that its factory does not keep is made again for each visit: it ends when the session leaves it.
		DisposeIfNotKept(_currentPage);

		_currentPage = null;
		OnPropertyChanged(nameof(CurrentPage));
		OnPropertyChanged(nameof(CanLeaveCurrentPage));
		ClearScriptAttentionWhenShown();
	}

	// The pages that their factories keep, and the page in front, which can be one that is made again for each visit.
	private ShellPageViewModel[] GetOpenPages()
		=> [.. _pages.Values.Append(_currentPage).OfType<ShellPageViewModel>().Distinct()];

	private void DisposeIfNotKept(ShellPageViewModel? page)
	{
		if (page is not null && !_pages.ContainsValue(page))
			page.Dispose();
	}

	private void OnCurrentPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellPageViewModel.CanLeave))
			OnPropertyChanged(nameof(CanLeaveCurrentPage));
	}

	// The session changes on whichever thread wrote the project file; the properties change on the UI thread.
	private void OnSessionChanged(object? sender, EventArgs e)
		=> _dispatcher.Post(() =>
		{
			OnPropertyChanged(nameof(Name));
			OnPropertyChanged(nameof(ProjectFile));
			OnPropertyChanged(nameof(Root));
			OnPropertyChanged(nameof(EngineName));

			// The launcher is where the project folder is: a rename of the folder moves it, and the lists must not keep the old path (the icon would turn into the logo).
			_ = RefreshLauncherAsync();

			try
			{
				// With the folder moved the launcher in the lists is the old one until the look is done, which raises the event with both: the lists never get the new folder with the old launcher.
				if (string.Equals(Root, _listed.Root, StringComparison.Ordinal))
					RaiseListedDetailsChanged();
			}
			finally
			{
				// The pages of the session follow the project through the messenger, on this thread and after the properties above are new.
				_ = _messenger.Send(new SessionChangedMessage(Session));
			}
		});
}
