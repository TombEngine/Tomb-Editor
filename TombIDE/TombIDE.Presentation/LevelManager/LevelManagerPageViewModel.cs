using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Build;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The Level Manager: the heading with the project-wide commands, the list of levels on the left and the details of the selected level on the right. The
/// project starts on this page. It reads the list when it is first made (and scans the levels folder for levels that the project does not list, as the start of a project did), and follows the
/// project of the session while it is shown.
/// </summary>
/// <remarks>
/// Re-build All Levels and Publish run what <see cref="RebuildAllLevelsAsync"/> and <see cref="PublishAsync"/> hold; the page sets both, and a button is disabled while its member is <see langword="null"/>.
/// </remarks>
public sealed class LevelManagerPageViewModel : ShellPageViewModel, IPageCommandSource
{
	private readonly LevelManagerServices _services;
	private readonly SessionEngineStatus _engine;

	private Func<Task>? _rebuildAll;
	private Func<Task>? _publish;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project that the page shows the levels of.</param>
	/// <param name="services">What the page needs from the application.</param>
	public LevelManagerPageViewModel(ProjectSessionViewModel session, LevelManagerServices services)
	{
		_services = services;

		Session = session;
		Title = services.Text["TombIDE.Shell.Modes.Levels.Title"];
		List = new LevelListViewModel(session, services);
		Details = new LevelDetailsViewModel(List, session, services);

		Build = new BuildOutputViewModel(session, services, List, Details);
		_engine = services.EngineStatus.For(session);

		var rename = new LevelRenameFlow(session, services);

		List.RenameLevelAsync = async row =>
		{
			if (await rename.RenameAsync(row.Level) is { } result)
				await List.ReloadFromAsync(result.Project, result.Level.Directory);
		};

		_rebuildAll = Build.RebuildAllAsync;
		_publish = () =>
		{
			_ = session.NavigateTo(ShellPageIds.Publish);

			return Task.CompletedTask;
		};
		List.RebuildLevelAsync = Build.RebuildLevelAsync;

		RebuildAllLevelsCommand = new AsyncRelayCommand(() => _rebuildAll?.Invoke() ?? Task.CompletedTask, () => _rebuildAll is not null && !List.IsEmpty && !Build.IsBuilding);
		var logs = new LogCleaningFlow(session, services);

		DeleteLogsCommand = new AsyncRelayCommand(logs.RunAsync, () => !Build.IsBuilding);
		PublishCommand = new AsyncRelayCommand(() => _publish?.Invoke() ?? Task.CompletedTask, () => _publish is not null && !List.IsEmpty && !Build.IsBuilding);

		List.LevelsChanged += (_, _) =>
		{
			OnPropertyChanged(nameof(Context));

			RebuildAllLevelsCommand.NotifyCanExecuteChanged();
			PublishCommand.NotifyCanExecuteChanged();
		};

		Build.Changed += (_, _) =>
		{
			List.IsBuildRunning = Build.IsBuilding;

			RebuildAllLevelsCommand.NotifyCanExecuteChanged();
			DeleteLogsCommand.NotifyCanExecuteChanged();
			PublishCommand.NotifyCanExecuteChanged();
		};

		// The state of the engine adds a notice under the heading when it needs the user.
		_engine.PropertyChanged += (_, _) =>
		{
			OnPropertyChanged(nameof(EngineNotice));
			OnPropertyChanged(nameof(LegacyNotice));
			OnPropertyChanged(nameof(Notices));
		};

		_ = _engine.RefreshAsync(force: false);

		// The first read scans the levels folder: a level that was put there since the project was last open joins the list.
		Loaded = List.ReloadAsync(scan: true);

		// The recipients of the page register together, as the last statement, so that a constructor that throws leaves nothing registered.
		session.Messenger.Register<SessionChangedMessage>(List);
		session.Messenger.Register<BuildRunningRequest>(Build);
	}

	/// <summary>Gets the project that the page shows the levels of.</summary>
	public ProjectSessionViewModel Session { get; }

	/// <inheritdoc/>
	public override void Dispose()
	{
		Build.Dispose();
		List.Dispose();

		base.Dispose();
	}

	/// <summary>Gets the list of levels, on the left.</summary>
	public LevelListViewModel List { get; }

	/// <summary>Gets the details of the selected level, on the right.</summary>
	public LevelDetailsViewModel Details { get; }

	/// <summary>Gets the build output: the Output pane under the list and the details, and the build state of the rows.</summary>
	public BuildOutputViewModel Build { get; }

	/// <summary>Gets a task that ends when the list was read for the first time.</summary>
	public Task Loaded { get; }

	/// <summary>Gets the key of the picture of the mode.</summary>
	public string IconKey => "Misc/ide-levels";

	/// <summary>Gets the notice that the state of the engine adds (an update, an engine that is newer than this TombIDE), or <see langword="null"/> when the status bar item is enough.</summary>
	public EngineNoticeViewModel? EngineNotice => _engine.Notice;

	/// <summary>Gets the note that the project has a legacy structure, or <see langword="null"/>.</summary>
	public EngineNoticeViewModel? LegacyNotice => _engine.LegacyNotice;

	/// <summary>Gets the notices of the page, from the top: that the open converted the project file, the state of the engine, and the legacy structure of the project.</summary>
	public override IReadOnlyList<NoticeViewModel> Notices => [.. new NoticeViewModel?[] { Session.Notice, EngineNotice, LegacyNotice }.OfType<NoticeViewModel>()];

	/// <summary>Gets the muted text after the title: "4 levels", "0 levels" while the list is empty.</summary>
	public string Context
	{
		get
		{
			int count = List.LevelCount;

			return _services.Text.Format(count == 1 ? "TombIDE.Shell.Modes.Levels.ContextOne" : "TombIDE.Shell.Modes.Levels.Context", count);
		}
	}

	/// <summary>
	/// Gets or sets what Re-build All Levels does. While it is <see langword="null"/> the button is disabled.
	/// </summary>
	public Func<Task>? RebuildAllLevelsAsync
	{
		get => _rebuildAll;
		set
		{
			if (SetProperty(ref _rebuildAll, value))
				RebuildAllLevelsCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>
	/// Gets or sets what Publish... does. While it is <see langword="null"/> the button is disabled.
	/// </summary>
	public Func<Task>? PublishAsync
	{
		get => _publish;
		set
		{
			if (SetProperty(ref _publish, value))
				PublishCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Builds every level of the project; disabled with no levels.</summary>
	public IAsyncRelayCommand RebuildAllLevelsCommand { get; }

	/// <summary>Opens the Publish page; disabled with no levels and while a build runs, whose files the archive would take half written.</summary>
	public IAsyncRelayCommand PublishCommand { get; }

	/// <summary>Moves the logs and error dumps of the engine folder into the recycle bin, after a question.</summary>
	public IAsyncRelayCommand DeleteLogsCommand { get; }

	/// <inheritdoc/>
	public ICommand? FindCommand(string commandId) => commandId switch
	{
		ShellCommandIds.LevelOpenInEditor => List.OpenInEditorCommand,
		ShellCommandIds.LevelRebuild => List.RebuildCommand,
		ShellCommandIds.LevelRebuildAll => RebuildAllLevelsCommand,
		ShellCommandIds.LevelPublish => PublishCommand,
		ShellCommandIds.LevelDeleteLogs => DeleteLogsCommand,
		ShellCommandIds.LevelRename => List.RenameCommand,
		ShellCommandIds.LevelDelete or ShellCommandIds.DeleteSelected => List.DeleteCommand,
		ShellCommandIds.LevelMoveUp => List.MoveUpCommand,
		ShellCommandIds.LevelMoveDown => List.MoveDownCommand,
		_ => null
	};

	/// <inheritdoc/>
	public async Task<ShellCommandStop?> GetStartedWork(string commandId)
	{
		if (commandId is not (ShellCommandIds.LevelRebuild or ShellCommandIds.LevelRebuildAll))
			return null;

		return await Build.WhenIdleAsync() switch
		{
			null => ShellCommandStop.CannotRun,
			{ IsSuccess: true } => null,
			{ Outcome: BuildOutcome.Canceled } => new ShellCommandStop(_services.Text["TombIDE.Shell.LevelManager.Build.Canceled"], IsCanceled: true),
			{ Outcome: var outcome } => new ShellCommandStop(_services.Text["TombIDE.Shell.LevelManager.Build.NotBuilt"], HasFailed: outcome != BuildOutcome.NothingToBuild)
		};
	}
}
