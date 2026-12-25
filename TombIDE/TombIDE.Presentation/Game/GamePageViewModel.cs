using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Engines;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Game page: one scrolling page with five sections, Project, Notes for agents, Launcher icon, Splash screen and In-game images, and a jump bar that marks the section in
/// view and shows the number of problems of each. It replaces the Utilities of the old IDE. The sections and the slots come from the engine's data; nothing here knows which engine it is.
/// </summary>
/// <remarks>
/// The page cannot be left while it writes something (<see cref="CanLeave"/>): the project stays open until a picture, the icon, the launcher or a folder is written. It reads the files of the
/// project when it is made and when the view shows it again, so that a change made elsewhere (a game flow edited in the Scripting Studio) shows. The problems of the page count: the jump bar
/// shows the number of each section, the status bar the total, and F8 and Shift+F8 step through them.
/// </remarks>
public sealed class GamePageViewModel : ShellPageViewModel, IPageCommandSource, IRecipient<SessionChangedMessage>
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly GameServices _services;
	private readonly Dictionary<string, ICommand> _commands = new(StringComparer.Ordinal);
	private IReadOnlyList<GameProblem> _problems = [];
	private GameScrollRequest? _scrollRequest;
	private string _root;
	private int _cursor = -1;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	public GamePageViewModel(ProjectSessionViewModel session, GameServices services)
	{
		_services = services;
		_root = session.Root;

		Session = session;
		Title = services.Text["TombIDE.Shell.Modes.Game.Title"];

		Busy = new GameBusyState();
		Shape = new ScreenShapeSelection(services.Settings);
		Project = new ProjectSectionViewModel(session, services, Busy);
		Notes = new AgentNotesSectionViewModel(session, services);
		Icon = new LauncherIconSectionViewModel(session, services, Busy);
		Splash = new SplashSectionViewModel(session, services, Busy, Shape);
		Images = new ImageSlotsSectionViewModel(session, services, Busy, Shape);
		Sections = [Project, Notes, Icon, Splash, Images];

		foreach (GameSectionViewModel section in Sections)
		{
			GameSectionViewModel jumped = section;

			section.JumpCommand = new RelayCommand(() => Scroll(new GameScrollRequest(jumped.Id)));
			section.ProblemsChanged += (_, _) => UpdateProblems();
		}

		NextProblemCommand = new RelayCommand(() => StepProblem(+1), () => _problems.Count > 0);
		PreviousProblemCommand = new RelayCommand(() => StepProblem(-1), () => _problems.Count > 0);

		Busy.Changed += (_, _) => OnPropertyChanged(nameof(CanLeave));
		Project.ProjectChanged += (_, _) => _ = RefreshAsync();

		// A change of the splash settings or of the notes waits a moment before it is written; the launch of the game and the end of the project do not wait for it, and so does the page when it is left.
		session.RegisterPendingWork(Splash.FlushAsync);
		session.RegisterPendingWork(() =>
		{
			Notes.SaveNow();

			return Task.CompletedTask;
		});

		session.PropertyChanged += OnSessionPropertyChanged;

		Loaded = LoadAsync();

		// The last statement, so that a constructor that throws leaves nothing registered.
		session.Messenger.Register(this);
	}

	/// <summary>Gets the project that the page is about.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <summary>Gets whether the page writes something.</summary>
	public GameBusyState Busy { get; }

	/// <summary>Gets the screen shape of the previews of the page, which is one choice for every full-screen picture.</summary>
	public ScreenShapeSelection Shape { get; }

	/// <summary>Gets the Project section.</summary>
	public ProjectSectionViewModel Project { get; }

	/// <summary>Gets the Notes for agents section.</summary>
	public AgentNotesSectionViewModel Notes { get; }

	/// <summary>Gets the Launcher icon section.</summary>
	public LauncherIconSectionViewModel Icon { get; }

	/// <summary>Gets the Splash screen section.</summary>
	public SplashSectionViewModel Splash { get; }

	/// <summary>Gets the In-game images section.</summary>
	public ImageSlotsSectionViewModel Images { get; }

	/// <summary>Gets the sections, in the order of the page.</summary>
	public IReadOnlyList<GameSectionViewModel> Sections { get; }

	/// <summary>Gets the sections that the page shows, which are the items of the jump bar.</summary>
	public IReadOnlyList<GameSectionViewModel> VisibleSections => [.. Sections.Where(static section => section.IsVisible)];

	/// <summary>Gets a task that ends when the page has read the files of the project for the first time.</summary>
	public Task Loaded { get; }

	/// <summary>Gets the key of the picture of the mode.</summary>
	public string IconKey => "Misc/ide-game";

	/// <summary>Gets the muted text after the title.</summary>
	public string Context => _services.Text["TombIDE.Shell.Game.Context"];

	/// <inheritdoc/>
	public override IReadOnlyList<NoticeViewModel> Notices => Session.Notice is { } notice ? [notice] : [];

	/// <summary>Gets the problems of the page that count, in the order of the page.</summary>
	public IReadOnlyList<GameProblem> Problems => _problems;

	/// <summary>Gets the number of problems of the page.</summary>
	public int ProblemCount => _problems.Count;

	/// <summary>Gets what the view is asked to bring into view, or <see langword="null"/>; the view clears it with <see cref="ConsumeScrollRequest"/> when it has done it.</summary>
	public GameScrollRequest? ScrollRequest => _scrollRequest;

	/// <inheritdoc/>
	public override bool CanLeave => Busy.IsIdle;

	/// <summary>Goes to the next problem of the page (F8).</summary>
	public IRelayCommand NextProblemCommand { get; }

	/// <summary>Goes to the previous problem of the page (Shift+F8).</summary>
	public IRelayCommand PreviousProblemCommand { get; }

	/// <summary>
	/// Reads the files of the project again: the names and folders, the log of the game, the icon, the splash screen and every slot. The view calls it when it shows the page again.
	/// </summary>
	/// <returns>A task that is complete when the page shows what the project has.</returns>
	public async Task RefreshAsync()
	{
		_root = Session.Root;

		// Each section is read on its own: a file that none of them expected stops its section and not the ones after it, and the refresh never faults (it is started and not awaited in places).
		await RefreshSectionAsync(() =>
		{
			Project.Refresh();

			return Task.CompletedTask;
		});

		await RefreshSectionAsync(() =>
		{
			Notes.Refresh();

			return Task.CompletedTask;
		});

		await RefreshSectionAsync(Project.Log.RefreshAsync);
		await RefreshSectionAsync(Icon.RefreshAsync);
		await RefreshSectionAsync(Splash.RefreshAsync);
		await RefreshSectionAsync(Images.RefreshAsync);

		OnPropertyChanged(nameof(VisibleSections));
		UpdateProblems();
	}

	private async Task RefreshSectionAsync(Func<Task> refresh)
	{
		try
		{
			await refresh();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Error(exception, "A section of the Game page of {0} could not be read.", Session.Name);
		}
	}

	/// <summary>
	/// Takes the request that the view has done: the page does not offer it again.
	/// </summary>
	public void ConsumeScrollRequest()
	{
		if (_scrollRequest is null)
			return;

		_scrollRequest = null;

		OnPropertyChanged(nameof(ScrollRequest));
	}

	/// <summary>
	/// Tells the page which section is in view, from the scroll position: the jump bar underlines its item.
	/// </summary>
	/// <param name="sectionId">The id of the section whose title is nearest to the top of the view.</param>
	public void SetCurrentSection(string sectionId)
	{
		foreach (GameSectionViewModel section in Sections)
			section.IsCurrent = section.Id == sectionId;
	}

	/// <inheritdoc/>
	public ICommand? FindCommand(string commandId)
	{
		if (_commands.TryGetValue(commandId, out ICommand? known))
			return known;

		ICommand? command = Resolve(commandId) is { } inner ? new RevealingCommand(inner, () => Reveal(RequestFor(commandId))) : null;

		if (command is not null)
			_commands[commandId] = command;

		return command;
	}

	private async Task LoadAsync()
	{
		await Shape.LoadAsync();
		await RefreshAsync();
	}

	private ICommand? Resolve(string commandId)
	{
		if (GameCommandIds.GetSlotId(commandId) is { } slotId)
			return Images.Find(slotId)?.ChangeCommand;

		return commandId switch
		{
			GameCommandIds.RenameLauncher => Project.RenameLauncherCommand,
			GameCommandIds.ChangeIcon => Icon.ChangeCommand,
			GameCommandIds.ResetIcon => Icon.ResetCommand,
			GameCommandIds.ChangeSplash => Splash.HasLauncher ? Splash.Picture.ChangeCommand : null,
			GameCommandIds.EditSplashBars => new RelayCommand(() => { }, () => Splash.HasLauncher),
			GameCommandIds.SplashLivePreview => Splash.LivePreviewCommand,
			GameCommandIds.ChangeScriptFolder => Project.FindChangeCommand(GameLocationKind.Script),
			GameCommandIds.ChangeLevelsFolder => Project.FindChangeCommand(GameLocationKind.Levels),
			GameCommandIds.ChangePluginsFolder => Project.FindChangeCommand(GameLocationKind.Plugins),
			GameCommandIds.OpenEngineFolder => Project.FindOpenCommand(GameLocationKind.EngineFolder),
			GameCommandIds.OpenScriptFolder => Project.FindOpenCommand(GameLocationKind.Script),
			GameCommandIds.OpenLevelsFolder => Project.FindOpenCommand(GameLocationKind.Levels),
			GameCommandIds.OpenLog => Project.Log.OpenCommand,
			GameCommandIds.NextProblem => NextProblemCommand,
			GameCommandIds.PreviousProblem => PreviousProblemCommand,
			_ => null
		};
	}

	// Where a command brings the view: the section that it works in, and for a slot the slot.
	private static GameScrollRequest RequestFor(string commandId)
	{
		if (GameCommandIds.GetSlotId(commandId) is { } slotId)
			return new GameScrollRequest(GameSectionIds.Images, slotId);

		return commandId switch
		{
			GameCommandIds.ChangeIcon or GameCommandIds.ResetIcon => new GameScrollRequest(GameSectionIds.Icon),
			GameCommandIds.ChangeSplash or GameCommandIds.SplashLivePreview => new GameScrollRequest(GameSectionIds.Splash),
			GameCommandIds.EditSplashBars => new GameScrollRequest(GameSectionIds.Splash, FocusBars: true),
			_ => new GameScrollRequest(GameSectionIds.Project)
		};
	}

	// Goes to the page when another one is in front, and asks the view to bring a section into view. False when the page in front cannot be left.
	private bool Reveal(GameScrollRequest request)
	{
		if (!ReferenceEquals(Session.CurrentPage, this) && !Session.NavigateTo(ShellPageIds.Game))
			return false;

		Scroll(request);

		return true;
	}

	private void Scroll(GameScrollRequest request)
	{
		_scrollRequest = request;

		OnPropertyChanged(nameof(ScrollRequest));
	}

	private void StepProblem(int direction)
	{
		if (_problems.Count == 0)
			return;

		_cursor = (_cursor + direction + _problems.Count) % _problems.Count;

		GameProblem problem = _problems[_cursor];

		if (ReferenceEquals(Session.CurrentPage, this) || Session.NavigateTo(ShellPageIds.Game))
			Scroll(new GameScrollRequest(problem.SectionId, problem.SlotId));
	}

	private void UpdateProblems()
	{
		_problems = [.. Sections.Where(static section => section.IsVisible).SelectMany(static section => section.Problems)];

		if (_cursor >= _problems.Count)
			_cursor = -1;

		OnPropertyChanged(nameof(Problems));
		OnPropertyChanged(nameof(ProblemCount));

		NextProblemCommand.NotifyCanExecuteChanged();
		PreviousProblemCommand.NotifyCanExecuteChanged();

		_services.Status.ReportPageProblems(Session, _problems.Count, _problems.Count > 0 ? NextProblemCommand : null);
	}

	// The page is left: what waits to be written is written now, so the next page, and the game, read the files as the user left them.
	private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName != nameof(ProjectSessionViewModel.CurrentPage) || ReferenceEquals(Session.CurrentPage, this))
			return;

		if (Splash.HasPendingSave)
			_ = FlushQuietlyAsync(Splash.FlushAsync, "splash screen");

		if (Notes.HasPendingSave)
			_ = FlushQuietlyAsync(() => RequestLeaveAsync(isClosing: false), "notes for agents");
	}

	private async Task FlushQuietlyAsync(Func<Task> flush, string subject)
	{
		try
		{
			await flush();
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			s_logger.Error(exception, "The changes of the {0} of {1} could not be saved when the page was left.", subject, Session.Name);
		}
	}

	/// <inheritdoc/>
	public override bool HasUnsavedWork => Notes.HasPendingSave;

	/// <inheritdoc/>
	public override async Task<bool> RequestLeaveAsync(bool isClosing)
	{
		if (await Notes.RequestLeaveAsync(isClosing))
			return true;

		// The question can come while the session is still on its way to another page.
		_services.Dispatcher.Post(() => _ = Reveal(new GameScrollRequest(GameSectionIds.Notes)));

		return false;
	}

	/// <inheritdoc/>
	public override void Dispose()
	{
		Session.Messenger.UnregisterAll(this);

		base.Dispose();
	}

	/// <inheritdoc/>
	// The project changed: the names and folders are read again at once, and the pictures when the project folder moved.
	public void Receive(SessionChangedMessage message)
	{
		if (!ReferenceEquals(message.Session, Session.Session))
			return;

		Project.Refresh();
		Notes.Refresh();

		if (!string.Equals(_root, Session.Root, StringComparison.OrdinalIgnoreCase))
			_ = RefreshAsync();
	}
}
