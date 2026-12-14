using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Processes;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// The Update Engine page of the Level Manager (plan step 6.6, design V19; covers [ENGINE-UPDATES]): "Level Manager &gt; Update Engine", one calm column in four states. Available: the headline that
/// says what is available, what is replaced, what is kept and the checks that must pass first (the game must not run, no engine file may be open), with Not Now and Update Engine. Working: one
/// progress bar with the current step and Cancel, until the files start to be replaced. Done: what changed and where the backup is, with Show Backup in Explorer, Re-build All Levels and Done. Failed:
/// what went wrong and that the previous files were put back, with Show Log, Close and Try Again. An engine that is up to date offers Reapply Engine Update on the same page.
/// </summary>
public sealed class UpdateEnginePageViewModel : OperationPageViewModelBase, IRecipient<BuildStateChangedMessage>
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly SessionEngineStatus _engine;
	private readonly ObservableCollection<UpdateCheckRow> _checks = [];

	private UpdatePageState _state = UpdatePageState.Checking;
	private string _headline = string.Empty;
	private string _subline = string.Empty;
	private string _packageText = string.Empty;
	private string _replacedText = string.Empty;
	private string _resultText = string.Empty;
	private string _detailText = string.Empty;
	private string _backupFolder = string.Empty;
	private bool _canCancelUpdate = true;
	private bool _isBlocked;
	private bool _isBuildRunning;

	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The project whose engine is updated.</param>
	/// <param name="services">What the pages of the Level Manager need from the application.</param>
	public UpdateEnginePageViewModel(ProjectSessionViewModel session, LevelManagerServices services)
		: base(
			services.Text,
			_ => new SubPageHeadingViewModel(session, services.Text, services.Shortcuts, [services.Text["TombIDE.Shell.Modes.Levels.Title"], services.Text["TombIDE.Shell.EngineUpdate.Title"]]))
	{
		_session = session;
		_services = services;
		_engine = services.EngineStatus.For(session);

		// A build that runs already did not tell this page: the build output of the session answers.
		BuildRunningRequest request = session.Messenger.Send(new BuildRunningRequest(session.Session));

		_isBuildRunning = request.HasReceivedResponse && request.Response;

		Title = services.Text["TombIDE.Shell.EngineUpdate.Title"];
		Checks = new ReadOnlyObservableCollection<UpdateCheckRow>(_checks);

		UpdateCommand = new AsyncRelayCommand(UpdateAsync, () => IsIdle && !_isBlocked && _state is UpdatePageState.Available or UpdatePageState.Reapply);
		CheckAgainCommand = new AsyncRelayCommand(LoadAsync, () => IsIdle);
		CancelCommand = new RelayCommand(CancelOrLeave, () => !IsBusy || _canCancelUpdate);
		NotNowCommand = new RelayCommand(LeavePage, () => IsIdle);
		ShowBackupCommand = new RelayCommand(ShowBackup, () => _backupFolder.Length > 0);
		RebuildAllCommand = new RelayCommand(RebuildAll);
		DoneCommand = new RelayCommand(LeavePage);
		ShowLogCommand = new AsyncRelayCommand(ShowLogAsync);
		TryAgainCommand = new AsyncRelayCommand(LoadAsync, () => IsIdle);

		Loaded = LoadAsync();

		// The last statement, so that a constructor that throws leaves nothing registered. The page is not kept: the session disposes it when it leaves it.
		session.Messenger.Register(this);
	}

	/// <summary>Gets a task that ends when the state of the engine was read for the first time.</summary>
	public Task Loaded { get; }

	/// <summary>Gets what the page shows.</summary>
	public UpdatePageState State
	{
		get => _state;
		private set
		{
			if (!SetProperty(ref _state, value))
				return;

			foreach (string name in new[] { nameof(IsChecking), nameof(IsAvailable), nameof(IsReapply), nameof(IsOffer), nameof(IsWorking), nameof(IsDone), nameof(IsFailed), nameof(IsNotUpdatable), nameof(ShowsChecks) })
				OnPropertyChanged(name);

			NotifyCommands();
		}
	}

	/// <summary>Gets a value indicating whether the state of the engine is being read.</summary>
	public bool IsChecking => _state == UpdatePageState.Checking;

	/// <summary>Gets a value indicating whether an update is offered.</summary>
	public bool IsAvailable => _state == UpdatePageState.Available;

	/// <summary>Gets a value indicating whether the engine is up to date and the update can be applied again.</summary>
	public bool IsReapply => _state == UpdatePageState.Reapply;

	/// <summary>Gets a value indicating whether the page offers to apply an update, a new one or the same again: the sections and the footer of the offer are shown.</summary>
	public bool IsOffer => _state is UpdatePageState.Available or UpdatePageState.Reapply;

	/// <summary>Gets a value indicating whether the update runs.</summary>
	public bool IsWorking => _state == UpdatePageState.Working;

	/// <summary>Gets a value indicating whether the update is done.</summary>
	public bool IsDone => _state == UpdatePageState.Done;

	/// <summary>Gets a value indicating whether the update failed.</summary>
	public bool IsFailed => _state == UpdatePageState.Failed;

	/// <summary>Gets a value indicating whether there is nothing to update: the engine has no package here, is too old, or is newer than this TombIDE.</summary>
	public bool IsNotUpdatable => _state == UpdatePageState.NotUpdatable;

	/// <summary>Gets a value indicating whether the checks of "Before updating" are shown.</summary>
	public bool ShowsChecks => IsOffer;

	/// <summary>Gets the headline: what is available, installed, done or wrong.</summary>
	public string Headline
	{
		get => _headline;
		private set => SetProperty(ref _headline, value);
	}

	/// <summary>Gets the muted line under the headline: what the project uses now, and where the package is.</summary>
	public string Subline
	{
		get => _subline;
		private set => SetProperty(ref _subline, value);
	}

	/// <summary>Gets the line that says where the package comes from.</summary>
	public string PackageText
	{
		get => _packageText;
		private set => SetProperty(ref _packageText, value);
	}

	/// <summary>Gets the text of "What will be replaced".</summary>
	public string ReplacedText
	{
		get => _replacedText;
		private set => SetProperty(ref _replacedText, value);
	}

	/// <summary>Gets the text of "What is kept".</summary>
	public string KeptText => _services.Text["TombIDE.Shell.EngineUpdate.Kept.Text"];

	/// <summary>Gets the first line of the result of an update, done or failed.</summary>
	public string ResultText
	{
		get => _resultText;
		private set
		{
			if (SetProperty(ref _resultText, value))
				OnPropertyChanged(nameof(HasResultText));
		}
	}

	/// <summary>Gets a value indicating whether the result has a first line.</summary>
	public bool HasResultText => _resultText.Length > 0;

	/// <summary>Gets the lines under the result: where the backup is, the warnings, or what to do next.</summary>
	public string DetailText
	{
		get => _detailText;
		private set
		{
			if (SetProperty(ref _detailText, value))
				OnPropertyChanged(nameof(HasDetailText));
		}
	}

	/// <summary>Gets a value indicating whether the result has more lines.</summary>
	public bool HasDetailText => _detailText.Length > 0;

	/// <summary>Gets the checks that must pass before the update starts.</summary>
	public ReadOnlyObservableCollection<UpdateCheckRow> Checks { get; }

	/// <summary>Gets a value indicating whether a check failed, so that the update cannot start until the user fixed it and checked again.</summary>
	public bool IsBlocked => _isBlocked;

	/// <summary>Gets the hint at the left of the footer.</summary>
	public string FooterHint => _isBlocked ? _services.Text["TombIDE.Shell.EngineUpdate.Footer.Blocked"] : string.Empty;

	/// <summary>Gets the text of the primary button: "Update Engine", or "Reapply Engine Update" for an engine that is up to date.</summary>
	public string UpdateText => _services.Text[_state == UpdatePageState.Reapply ? "TombIDE.Shell.EngineUpdate.Footer.Reapply" : "TombIDE.Shell.EngineUpdate.Footer.Update"];

	/// <summary>Gets a value indicating whether Cancel can still stop the update: not after the files started to be replaced.</summary>
	public bool CanCancelUpdate => _canCancelUpdate;

	/// <summary>Gets the folder with the backup of the files that the update replaced, or an empty text.</summary>
	public string BackupFolder => _backupFolder;

	/// <summary>Applies the update.</summary>
	public IAsyncRelayCommand UpdateCommand { get; }

	/// <summary>Runs the checks again, after the user closed the game.</summary>
	public IAsyncRelayCommand CheckAgainCommand { get; }

	/// <summary>Cancels the update, until the files start to be replaced.</summary>
	public ICommand CancelCommand { get; }

	/// <summary>Leaves the page without updating.</summary>
	public ICommand NotNowCommand { get; }

	/// <summary>Shows the backup in the file explorer.</summary>
	public ICommand ShowBackupCommand { get; }

	/// <summary>Goes to the Level Manager and builds every level again with the new engine.</summary>
	public ICommand RebuildAllCommand { get; }

	/// <summary>Leaves the page after the update.</summary>
	public ICommand DoneCommand { get; }

	/// <summary>Shows the log file.</summary>
	public IAsyncRelayCommand ShowLogCommand { get; }

	/// <summary>Reads the state again and offers the update again, after a failure.</summary>
	public IAsyncRelayCommand TryAgainCommand { get; }

	/// <inheritdoc/>
	public override void Dispose()
	{
		_session.Messenger.UnregisterAll(this);

		base.Dispose();
	}

	/// <inheritdoc/>
	// A build that ends clears the blocker and enables Update at once; a build that starts blocks it. The page that is working or done keeps what it shows.
	public void Receive(BuildStateChangedMessage message)
	{
		if (!ReferenceEquals(message.Session, _session.Session))
			return;

		_isBuildRunning = message.IsBuilding;

		if (IsIdle && _state is UpdatePageState.Available or UpdatePageState.Reapply)
			ShowStatus();
	}

	/// <inheritdoc/>
	protected override void Leave()
		=> _ = _session.GoBack();

	/// <inheritdoc/>
	protected override void OnBusyChanged()
		=> NotifyCommands();

	private async Task LoadAsync()
	{
		State = UpdatePageState.Checking;
		Headline = _services.Text["TombIDE.Shell.EngineUpdate.Checking"];
		Subline = string.Empty;

		await _engine.RefreshAsync();

		ShowStatus();
	}

	private void ShowStatus()
	{
		_checks.Clear();

		ResultText = string.Empty;
		DetailText = string.Empty;
		SummaryText = string.Empty;

		if (_engine.Status is not { } status)
		{
			ShowNotUpdatable(_services.Text["TombIDE.Shell.EngineUpdate.Page.Unreadable"], string.Empty);

			return;
		}

		string engine = status.Engine.DisplayName;

		switch (_engine.Kind)
		{
			case EngineStatusKind.UpdateAvailable:
				Headline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.Available", engine, status.Latest?.ToString() ?? string.Empty);
				Subline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.AvailableLine", status.Installed);
				ShowOffer(status, UpdatePageState.Available);
				break;
			case EngineStatusKind.Latest:
				Headline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.Installed", engine, status.Installed);
				Subline = _services.Text["TombIDE.Shell.EngineUpdate.Page.InstalledLine"];
				ShowOffer(status, UpdatePageState.Reapply);
				break;
			case EngineStatusKind.ManualUpdate:
				ShowNotUpdatable(_engine.Notice?.Message ?? string.Empty, _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.UsesLine", engine, status.Installed));
				break;
			case EngineStatusKind.NewerThanIde:
				ShowNotUpdatable(_engine.Notice?.Message ?? string.Empty, _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.UsesLine", engine, status.Installed));
				break;
			case EngineStatusKind.PackageUnavailable:
				ShowNotUpdatable(_services.Text.Format("TombIDE.Shell.EngineUpdate.Page.NoPackage", engine), _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.UsesLine", engine, status.Installed));
				break;
			default:
				ShowNotUpdatable(_services.Text.Format("TombIDE.Shell.EngineUpdate.Page.NotSupported", engine), string.Empty);
				break;
		}
	}

	private void ShowNotUpdatable(string headline, string subline)
	{
		Headline = headline;
		Subline = subline;

		SetBlocked(false);

		State = UpdatePageState.NotUpdatable;
	}

	private void ShowOffer(EngineUpdateStatus status, UpdatePageState state)
	{
		ReplacedText = _services.Text.Format("TombIDE.Shell.EngineUpdate.Replaced.Text", string.Join(", ", status.ReplacedPaths));
		PackageText = status.Package is { } package ? DescribePackage(package) : string.Empty;

		foreach (UpdateCheckRow row in BuildChecks())
			_checks.Add(row);

		SetBlocked(_engine.Blockers.Count > 0 || IsLevelBuildRunning());

		State = state;

		OnPropertyChanged(nameof(UpdateText));
	}

	private string DescribePackage(EnginePackage package)
	{
		string size = package.SizeBytes is { } bytes ? " (" + Math.Max(1, (int)Math.Round(bytes / 1048576.0)) + " MB)" : string.Empty;

		return _services.Text.Format("TombIDE.Shell.EngineUpdate.Page.Package", package.SourceName) + size;
	}

	// The checks that "Before updating" lists: each is a tick when it passes, and the reason in the error color when a blocker names it.
	private UpdateCheckRow[] BuildChecks()
	{
		UpdateBlocker? folder = _engine.Blockers.FirstOrDefault(static blocker => blocker.Kind == UpdateBlockerKind.EngineFolderMissing);
		UpdateBlocker? game = _engine.Blockers.FirstOrDefault(static blocker => blocker.Kind == UpdateBlockerKind.GameRunning);
		UpdateBlocker[] files = [.. _engine.Blockers.Where(static blocker => blocker.Kind is UpdateBlockerKind.FileLocked or UpdateBlockerKind.NotWritable)];

		return
		[
			folder is null
				? new UpdateCheckRow(_services.Text["TombIDE.Shell.EngineUpdate.Check.Folder"], isPassed: true)
				: new UpdateCheckRow(_engine.DescribeBlocker(folder), isPassed: false),
			game is null
				? new UpdateCheckRow(_services.Text["TombIDE.Shell.EngineUpdate.Check.Game"], isPassed: true)
				: new UpdateCheckRow(_engine.DescribeBlocker(game), isPassed: false),
			files.Length == 0
				? new UpdateCheckRow(_services.Text["TombIDE.Shell.EngineUpdate.Check.Files"], isPassed: true)
				: new UpdateCheckRow(string.Join(Environment.NewLine, files.Select(blocker => _engine.DescribeBlocker(blocker))), isPassed: false),
			IsLevelBuildRunning()
				? new UpdateCheckRow(_services.Text["TombIDE.Shell.EngineUpdate.Check.BuildRunning"], isPassed: false)
				: new UpdateCheckRow(_services.Text["TombIDE.Shell.EngineUpdate.Check.Build"], isPassed: true)
		];
	}

	// Tomb Editor writes into the engine folder while it builds the levels (the compiled levels, the node catalogs of the scripts), so the files are not replaced under it.
	private bool IsLevelBuildRunning()
		=> _isBuildRunning;

	private void SetBlocked(bool blocked)
	{
		_isBlocked = blocked;

		OnPropertyChanged(nameof(IsBlocked));
		OnPropertyChanged(nameof(FooterHint));

		NotifyCommands();
	}

	private async Task UpdateAsync()
	{
		if (_engine.Status is not { CanApply: true } status)
			return;

		// A build that started after the checks were shown is a blocker too: the checks are shown again with it.
		if (IsLevelBuildRunning())
		{
			ShowStatus();

			return;
		}

		string engine = status.Engine.DisplayName;
		CancellationToken token = BeginOperation();

		_canCancelUpdate = true;

		OnPropertyChanged(nameof(CanCancelUpdate));

		Headline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Working.Headline", engine, status.Latest?.ToString() ?? string.Empty);
		Subline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Working.Line", _session.Name, status.Installed);
		ProgressText = _services.Text["TombIDE.Shell.EngineUpdate.Step.Checking"];
		State = UpdatePageState.Working;

		_services.Status.Report(_services.Text.Format("TombIDE.Shell.EngineUpdate.Status.Updating", engine));
		_services.Status.ReportProgress(0.0, null);

		try
		{
			EngineUpdateResult result = await _services.EngineStatus.Updates.UpdateAsync(
				_session.Session.Project,
				status,
				_services.EngineStatus.Source,
				new DispatchedProgress<EngineUpdateProgress>(_services.Dispatcher, ReportProgress),
				token);

			ShowDone(status, result);
		}
		catch (OperationCanceledException)
		{
			s_logger.Info("The update of {0} was canceled.", _session.Name);

			_services.Status.Report(_services.Text["TombIDE.Shell.EngineUpdate.Status.Canceled"]);

			await RestoreOfferAsync();

			SummaryText = _services.Text["TombIDE.Shell.EngineUpdate.Status.Canceled"];
		}
		catch (Exception exception) when (exception is EngineUpdateException or IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			s_logger.Warn(exception, "The update of {0} did not finish.", _session.Name);

			ShowFailed(status, exception);
		}
		finally
		{
			_services.Status.ReportProgress(null, null);

			EndOperation();
		}

		_engine.NotifyInstalledChanged();

		_ = _engine.RefreshAsync();
	}

	private void ReportProgress(EngineUpdateProgress progress)
	{
		Progress = progress.Fraction;
		ProgressText = _services.Text["TombIDE.Shell.EngineUpdate.Step." + progress.Step];

		// The update cannot be canceled once the files start to be replaced.
		if (_canCancelUpdate && progress.Step >= EngineUpdateStep.Replacing)
		{
			_canCancelUpdate = false;

			OnPropertyChanged(nameof(CanCancelUpdate));
			NotifyCommands();
		}

		_services.Status.ReportProgress(progress.Fraction, null);
	}

	private async Task RestoreOfferAsync()
	{
		await _engine.RefreshAsync();

		ShowStatus();
	}

	private void ShowDone(EngineUpdateStatus status, EngineUpdateResult result)
	{
		string engine = status.Engine.DisplayName;

		_backupFolder = result.BackupFolder;

		OnPropertyChanged(nameof(BackupFolder));

		Headline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Done.Headline", engine, result.To);
		Subline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Done.Line", _session.Name, result.From);
		ResultText = _services.Text.Format("TombIDE.Shell.EngineUpdate.Done.Replaced", result.ReplacedPaths.Count);
		DetailText = string.Join(
			Environment.NewLine,
			new[] { _services.Text.Format("TombIDE.Shell.EngineUpdate.Done.Backup", result.BackupFolder) }
				.Concat(result.Warnings.Select(warning => _services.Text.Format("TombIDE.Shell.EngineUpdate.Done.Warning", warning)))
				.Append(_services.Text["TombIDE.Shell.EngineUpdate.Done.Rebuild"]));

		_services.Status.Report(_services.Text.Format("TombIDE.Shell.EngineUpdate.Status.Updated", engine, result.To));

		State = UpdatePageState.Done;

		((RelayCommand)ShowBackupCommand).NotifyCanExecuteChanged();
	}

	private void ShowFailed(EngineUpdateStatus status, Exception exception)
	{
		string engine = status.Engine.DisplayName;

		Headline = _services.Text["TombIDE.Shell.EngineUpdate.Failed.Headline"];
		Subline = _services.Text.Format("TombIDE.Shell.EngineUpdate.Failed.Line", _session.Name, engine, status.Installed);

		if (exception is EngineUpdateException failure)
		{
			ResultText = Describe(failure);
			DetailText = failure.Problem is EngineUpdateProblem.ReplacingFailed or EngineUpdateProblem.ReplacingBlocked
				? failure.IsRestored
					? _services.Text["TombIDE.Shell.EngineUpdate.Failed.Restored"]
					: _services.Text.Format("TombIDE.Shell.EngineUpdate.Failed.NotRestored", failure.BackupFolder ?? string.Empty)
				: _services.Text["TombIDE.Shell.EngineUpdate.Failed.Unchanged"];

			if (failure.BackupFolder is { Length: > 0 } backup)
			{
				_backupFolder = backup;

				OnPropertyChanged(nameof(BackupFolder));
			}
		}
		else
		{
			ResultText = _services.Text.Format("TombIDE.Shell.EngineUpdate.Failed.Problem.Other", exception.Message);
			DetailText = _services.Text["TombIDE.Shell.EngineUpdate.Failed.Unchanged"];
		}

		_services.Status.ReportFailure(_services.Text.Format("TombIDE.Shell.EngineUpdate.Status.Failed", engine));

		State = UpdatePageState.Failed;

		((RelayCommand)ShowBackupCommand).NotifyCanExecuteChanged();
	}

	private string Describe(EngineUpdateException failure)
	{
		if (failure.Problem == EngineUpdateProblem.Blocked)
			return string.Join(Environment.NewLine, failure.Blockers.Select(blocker => _engine.DescribeBlocker(blocker)));

		if (failure.Problem == EngineUpdateProblem.ReplacingBlocked)
			return _services.Text.Format("TombIDE.Shell.EngineUpdate.Failed.Problem.ReplacingBlocked", failure.BlockedFolder ?? string.Empty);

		return _services.Text.Format("TombIDE.Shell.EngineUpdate.Failed.Problem." + failure.Problem, failure.InnerException?.Message ?? failure.Message);
	}

	private void ShowBackup()
	{
		try
		{
			_services.Starter.OpenFolder(_backupFolder);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The backup folder {0} could not be shown.", _backupFolder);

			_ = _services.Prompts.ShowErrorAsync(_services.Text["TombIDE.Shell.Title"], _services.Text.Format("TombIDE.Shell.StartPage.OpenFolderFailed", _backupFolder, exception.Message));
		}
	}

	private void RebuildAll()
	{
		_ = _session.NavigateTo(ShellPageIds.Levels);

		if (_session.GetPage(ShellPageIds.Levels) is LevelManagerPageViewModel levels)
			_ = levels.Build.RebuildAllAsync();
	}

	private async Task ShowLogAsync()
	{
		string? log = _services.LogFile.Path;

		if (log is null || !File.Exists(log))
		{
			await _services.Prompts.ShowInformationAsync(_services.Text["TombIDE.Shell.Title"], _services.Text["TombIDE.Shell.EngineUpdate.Failed.NoLog"]);

			return;
		}

		try
		{
			_services.Starter.Reveal(log);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The log file {0} could not be shown.", log);

			await _services.Prompts.ShowErrorAsync(_services.Text["TombIDE.Shell.Title"], exception.Message);
		}
	}

	private void NotifyCommands()
	{
		UpdateCommand.NotifyCanExecuteChanged();
		CheckAgainCommand.NotifyCanExecuteChanged();
		TryAgainCommand.NotifyCanExecuteChanged();
		(CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();
		(NotNowCommand as RelayCommand)?.NotifyCanExecuteChanged();
	}
}

/// <summary>
/// What the Update Engine page shows.
/// </summary>
public enum UpdatePageState
{
	/// <summary>The state of the engine is being read.</summary>
	Checking,

	/// <summary>A newer package is there and the update is offered.</summary>
	Available,

	/// <summary>The engine is up to date; the update can be applied again.</summary>
	Reapply,

	/// <summary>There is nothing to update: no package, too old, or newer than this TombIDE.</summary>
	NotUpdatable,

	/// <summary>The update runs.</summary>
	Working,

	/// <summary>The update is done.</summary>
	Done,

	/// <summary>The update did not finish.</summary>
	Failed
}

/// <summary>
/// A check of "Before updating": a tick and its text, or the error icon and the reason.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="IsPassed">Whether the check passed.</param>
public sealed class UpdateCheckRow(string text, bool isPassed)
{
	/// <summary>Gets the text.</summary>
	public string Text { get; } = text;

	/// <summary>Gets a value indicating whether the check passed.</summary>
	public bool IsPassed { get; } = isPassed;

	/// <summary>Gets the key of the icon: the tick, or the error icon.</summary>
	public string IconKey => IsPassed ? "Misc/tick" : "General/severity-error";
}
