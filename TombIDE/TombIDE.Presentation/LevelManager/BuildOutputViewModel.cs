using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombIDE.Core.Build;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The build output of the Level Manager: Re-build Level and Re-build All Levels start Tomb Editor in its batch mode without a window, and this view model turns
/// what it reports into the Output pane (a line for each thing that happened, a strip with the progress and Cancel Build, a Problems list), the build state of the rows of the list, and the
/// message, the mini progress bar and the failure count of the status bar.
/// </summary>
/// <remarks>
/// <para>
/// One build runs at a time for a project. A level that is re-built while another build runs waits in the queue (its row says "Queued") and starts when the build before it is done; Re-build
/// All Levels, Create and Import are disabled while a build runs, and Re-build Level is disabled for a level that is building or queued. Cancel Build kills the Tomb Editor process
/// that was started, empties the queue and leaves the levels that were not finished without a result. The request is made from the project of the session at the moment the user asks for the
/// build; a build writes nothing to the project file.
/// </para>
/// <para>
/// The build of a project that is closing is canceled. Only the project in front shows its build in the status bar; a project that comes to the front shows its build there from then on.
/// </para>
/// </remarks>
public sealed class BuildOutputViewModel : ObservableObject, IDisposable, IRecipient<BuildRunningRequest>
{
	/// <summary>The least height of the Output pane in pixels: its header band, the strip of the build and a few lines.</summary>
	public const double MinimumPaneHeight = 120.0;

	/// <summary>The height of the Output pane in pixels until the user changes it.</summary>
	public const double DefaultPaneHeight = 206.0;

	/// <summary>The greatest height that is kept for the Output pane in pixels, so that a damaged setting cannot make a pane that no screen holds.</summary>
	public const double MaximumPaneHeight = 2000.0;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private static readonly BuildResult s_nothingToBuild = new(BuildOutcome.NothingToBuild, ExitCode: null, [], null);
	private static readonly BuildResult s_canceled = new(BuildOutcome.Canceled, ExitCode: null, [], null);

	private readonly ProjectSessionViewModel _session;
	private readonly LevelManagerServices _services;
	private readonly LevelListViewModel _list;
	private readonly LevelDetailsViewModel _details;
	private readonly Localizer _text;
	private readonly Queue<BuildJob> _queue = new();
	private readonly ObservableCollection<BuildOutputLine> _lines = [];
	private readonly ObservableCollection<BuildProblem> _problems = [];
	private readonly Task _heightLoaded;

	private Task _worker = Task.CompletedTask;
	private Task<BuildResult?> _lastRebuild = Task.FromResult<BuildResult?>(null);
	private CancellationTokenSource? _cancellation;
	private BuildJob? _running;
	private bool _isVisible;
	private bool _isBuilding;
	private int _selectedTabIndex;
	private double _progress;
	private string _progressText = string.Empty;
	private string _stripText = string.Empty;
	private string _statusMessage = string.Empty;
	private int _failedCount;
	private double _paneHeight = DefaultPaneHeight;
	private bool _paneHeightChosen;
	private CancellationTokenSource? _heightSave;
	private Task _heightSaved = Task.CompletedTask;

	/// <summary>
	/// Creates the output.
	/// </summary>
	/// <param name="session">The project that the levels belong to.</param>
	/// <param name="services">What the pages of the Level Manager need from the application.</param>
	/// <param name="list">The list of levels, whose rows show the build state.</param>
	/// <param name="details">The details of the selected level, which "Level settings" shows.</param>
	public BuildOutputViewModel(ProjectSessionViewModel session, LevelManagerServices services, LevelListViewModel list, LevelDetailsViewModel details)
	{
		_session = session;
		_services = services;
		_list = list;
		_details = details;
		_text = services.Text;

		Lines = new ReadOnlyObservableCollection<BuildOutputLine>(_lines);
		Problems = new ReadOnlyObservableCollection<BuildProblem>(_problems);

		CancelBuildCommand = new RelayCommand(CancelBuild, () => _isBuilding);
		CloseCommand = new RelayCommand(Close, () => !_isBuilding);
		ClearCommand = new RelayCommand(Clear, () => !_isBuilding && (_lines.Count > 0 || _problems.Count > 0));
		OpenInEditorCommand = new RelayCommand<BuildOutputLine>(OpenInEditor);
		ShowSettingsCommand = new RelayCommand<BuildOutputLine>(ShowSettings);

		session.PropertyChanged += OnSessionPropertyChanged;

		_heightLoaded = LoadPaneHeightAsync();
	}

	/// <summary>Gets the lines of the output, in the order that they happened.</summary>
	public ReadOnlyObservableCollection<BuildOutputLine> Lines { get; }

	/// <summary>Gets the problems that the builds found: the levels that were not built and the warnings.</summary>
	public ReadOnlyObservableCollection<BuildProblem> Problems { get; }

	/// <summary>Gets a value indicating whether the Output pane is shown: it opens with the first build and the user closes it.</summary>
	public bool IsVisible
	{
		get => _isVisible;
		private set => SetProperty(ref _isVisible, value);
	}

	/// <summary>
	/// Gets or sets the height of the Output pane in pixels, which the user changes with the splitter above it. It is the same for every project and is kept in the settings of the IDE (a change is
	/// written when it has been still for <see cref="HeightSaveDelay"/>). A value is held between <see cref="MinimumPaneHeight"/> and <see cref="MaximumPaneHeight"/>.
	/// </summary>
	public double PaneHeight
	{
		get => _paneHeight;
		set
		{
			if (!SetPaneHeight(value))
				return;

			_paneHeightChosen = true;
			_heightSaved = SavePaneHeightAsync();
		}
	}

	/// <summary>Gets or sets how long the height has to be still before it is written to the settings, so that dragging the splitter is not a write for each pixel.</summary>
	public TimeSpan HeightSaveDelay { get; set; } = TimeSpan.FromMilliseconds(400);

	/// <summary>Gets a value indicating whether a build runs or waits.</summary>
	public bool IsBuilding
	{
		get => _isBuilding;
		private set
		{
			if (!SetProperty(ref _isBuilding, value))
				return;

			OnPropertyChanged(nameof(IsIdle));
			NotifyCommands();

			Changed?.Invoke(this, EventArgs.Empty);

			// The pages of other features follow the build through the messenger.
			_ = _session.Messenger.Send(new BuildStateChangedMessage(_session.Session, value));
		}
	}

	/// <summary>Gets a value indicating whether no build runs.</summary>
	public bool IsIdle => !_isBuilding;

	/// <summary>
	/// Lets go of the messenger of the session; the Level Manager page calls it when the session ends.
	/// </summary>
	public void Dispose()
	{
		_session.PropertyChanged -= OnSessionPropertyChanged;
		_session.Messenger.UnregisterAll(this);
	}

	/// <inheritdoc/>
	// A page that was made while the build runs asks for the state that it missed.
	public void Receive(BuildRunningRequest message)
	{
		if (ReferenceEquals(message.Session, _session.Session) && !message.HasReceivedResponse)
			message.Reply(_isBuilding);
	}

	/// <summary>Gets or sets the tab that is shown: <c>0</c> is the Output and <c>1</c> the Problems.</summary>
	public int SelectedTabIndex
	{
		get => _selectedTabIndex;
		set => SetProperty(ref _selectedTabIndex, value);
	}

	/// <summary>Gets how far the whole build is, from 0 to 1.</summary>
	public double Progress
	{
		get => _progress;
		private set => SetProperty(ref _progress, value);
	}

	/// <summary>Gets the text on the progress bar: the level that is built and its step ("Sun Altar: compiling rooms (14 of 31)").</summary>
	public string ProgressText
	{
		get => _progressText;
		private set => SetProperty(ref _progressText, value);
	}

	/// <summary>Gets the text before the bar: "Re-build All Levels: 3 of 4", or what the last build did when none runs.</summary>
	public string StripText
	{
		get => _stripText;
		private set => SetProperty(ref _stripText, value);
	}

	/// <summary>Gets the text of the Problems tab: "Problems", with the number of problems.</summary>
	public string ProblemsTabText => _problems.Count == 0 ? _text["TombIDE.Shell.LevelManager.Build.Output.ProblemsTab"] : _text.Format("TombIDE.Shell.LevelManager.Build.Output.ProblemsTabCount", _problems.Count);

	/// <summary>Gets a value indicating whether the Problems list has nothing in it.</summary>
	public bool HasNoProblems => _problems.Count == 0;

	/// <summary>Cancels the build that runs and empties the queue.</summary>
	public ICommand CancelBuildCommand { get; }

	/// <summary>Hides the Output pane; it is disabled while a build runs.</summary>
	public ICommand CloseCommand { get; }

	/// <summary>Empties the Output and the Problems.</summary>
	public ICommand ClearCommand { get; }

	/// <summary>Opens the level of a line in Tomb Editor.</summary>
	public ICommand OpenInEditorCommand { get; }

	/// <summary>Shows the settings of the level of a line: the level is selected and the details show their Settings tab.</summary>
	public ICommand ShowSettingsCommand { get; }

	/// <summary>Raised when a build starts or the last one ends.</summary>
	public event EventHandler? Changed;

	/// <summary>
	/// Gets a task that ends when the height that the user kept was read from the settings.
	/// </summary>
	/// <returns>The task.</returns>
	public Task WhenHeightLoadedAsync()
		=> _heightLoaded;

	/// <summary>
	/// Gets a task that ends when the last change of <see cref="PaneHeight"/> is written to the settings (or was dropped for a newer one).
	/// </summary>
	/// <returns>The task.</returns>
	public Task WhenHeightSavedAsync()
		=> _heightSaved;

	/// <summary>
	/// Gets a task that ends when every build that was asked for is done.
	/// </summary>
	/// <returns>
	/// The result of the build that <see cref="RebuildLevelAsync"/> or <see cref="RebuildAllAsync"/> asked for last before this call, or <see langword="null"/> when the last call started none.
	/// </returns>
	public async Task<BuildResult?> WhenIdleAsync()
	{
		Task<BuildResult?> rebuild = _lastRebuild;

		await _worker;

		return await rebuild;
	}

	/// <summary>
	/// Builds one level again, or queues it behind the build that runs. The task ends when the build is queued, so that Re-build Level of another level can be asked for meanwhile.
	/// </summary>
	/// <param name="row">The level.</param>
	/// <returns>A task that ends when the build is started or queued.</returns>
	public Task RebuildLevelAsync(LevelRowViewModel row)
	{
		_lastRebuild = !row.IsBuilding && !RefuseWhileBusy() ? FollowAsync(BuildLevelAsync(row)) : Task.FromResult<BuildResult?>(null);

		return Task.CompletedTask;
	}

	/// <summary>
	/// Builds every level of the project again. It does nothing while a build runs.
	/// </summary>
	/// <returns>A task that ends when the build is started.</returns>
	public Task RebuildAllAsync()
	{
		_lastRebuild = !_isBuilding && !RefuseWhileBusy() ? FollowAsync(BuildAllAsync()) : Task.FromResult<BuildResult?>(null);

		return Task.CompletedTask;
	}

	private static async Task<BuildResult?> FollowAsync(Task<BuildResult> build)
		=> await build;

	// The build writes into the engine folder, which an operation without a page (an engine update of an agent) may be replacing.
	private bool RefuseWhileBusy()
		=> _session.RefuseWhileBusy(_services.Status, _services.Text);

	/// <summary>
	/// Builds one level for a caller that waits for the result (an agent): the build is queued as Re-build Level queues it, and shows in the Output pane and on the row like a build of the user.
	/// </summary>
	/// <param name="row">The level.</param>
	/// <returns>
	/// The result once the build ran. A build that is canceled (Cancel Build, or the project closing) gives <see cref="BuildOutcome.Canceled"/>, and a level whose <c>.prj2</c> file is not there
	/// gives <see cref="BuildOutcome.NothingToBuild"/>.
	/// </returns>
	public Task<BuildResult> BuildLevelAsync(LevelRowViewModel row)
	{
		Project project = _session.Session.Project;
		ProjectLevel level = project.ListLevels().FirstOrDefault(other => string.Equals(other.Directory, row.Level.Directory, StringComparison.OrdinalIgnoreCase)) ?? row.Level;
		BuildRequest? request = BuildRequest.ForLevel(level);

		if (request is null)
		{
			ShowRefusal(row.Name);

			return Task.FromResult(s_nothingToBuild);
		}

		return Enqueue(new BuildJob(_text.Format("TombIDE.Shell.LevelManager.Build.Strip.Level", row.Name), request, [row], IsAll: false));
	}

	/// <summary>
	/// Builds every level of the project for a caller that waits for the result (an agent): the build is queued behind the build that runs, if any, and shows in the Output pane and on the rows
	/// like Re-build All Levels.
	/// </summary>
	/// <returns>
	/// The result once the build ran. A build that is canceled gives <see cref="BuildOutcome.Canceled"/>, and a project with no level that can be built gives <see cref="BuildOutcome.NothingToBuild"/>.
	/// </returns>
	public Task<BuildResult> BuildAllAsync()
	{
		BuildRequest? request = BuildRequest.ForProject(_session.Session.Project);

		if (request is null)
		{
			ShowRefusal(string.Empty);

			return Task.FromResult(s_nothingToBuild);
		}

		return BuildListed(request, _text["TombIDE.Shell.LevelManager.Heading.RebuildAll"], CancellationToken.None);
	}

	/// <summary>
	/// Builds chosen levels of the project in one build, in the order of the project: the build is queued behind the build that runs, if any, and shows in the Output pane and on the rows.
	/// </summary>
	/// <param name="folders">The folders of the levels. A level without a <c>.prj2</c> file is left out.</param>
	/// <param name="cancellationToken">A token that cancels this build, also while it waits, and no other one.</param>
	/// <returns>
	/// The result once the build ran. A build that is canceled gives <see cref="BuildOutcome.Canceled"/>, and one with no level that can be built gives <see cref="BuildOutcome.NothingToBuild"/>.
	/// </returns>
	public Task<BuildResult> BuildLevelsAsync(IReadOnlyCollection<string> folders, CancellationToken cancellationToken = default)
	{
		BuildRequest? request = BuildRequest.ForProject(_session.Session.Project, level => folders.Contains(level.Directory, StringComparer.OrdinalIgnoreCase));

		if (request is null)
		{
			ShowRefusal(string.Empty);

			return Task.FromResult(s_nothingToBuild);
		}

		return BuildListed(request, _text["TombIDE.Shell.LevelManager.Heading.RebuildSome"], cancellationToken);
	}

	private Task<BuildResult> BuildListed(BuildRequest request, string title, CancellationToken cancellationToken)
	{
		LevelRowViewModel[] rows = [.. request.Levels.Select(level => _list.AllRows.FirstOrDefault(row => string.Equals(row.Level.Directory, level.Directory, StringComparison.OrdinalIgnoreCase))).OfType<LevelRowViewModel>()];

		// A level that the list does not show any more (it was removed meanwhile) has no row to report to; the build leaves it out.
		if (rows.Length != request.Levels.Count)
		{
			BuildRequest narrowed = new([.. request.Levels.Zip(request.Prj2Files).Where(pair => rows.Any(row => string.Equals(row.Level.Directory, pair.First.Directory, StringComparison.OrdinalIgnoreCase))).Select(static pair => pair.Second)]) { Levels = [.. rows.Select(static row => row.Level)] };

			if (narrowed.Prj2Files.Count == 0)
			{
				ShowRefusal(string.Empty);

				return Task.FromResult(s_nothingToBuild);
			}

			request = narrowed;
		}

		return Enqueue(new BuildJob(title, request, rows, IsAll: true) { Cancellation = cancellationToken });
	}

	private void ShowRefusal(string levelName)
	{
		Open();

		_lines.Add(new BuildOutputLine(BuildLineKind.Error, levelName.Length == 0 ? _text["TombIDE.Shell.LevelManager.Build.Output.NothingToBuild"] : _text.Format("TombIDE.Shell.LevelManager.Build.Output.NoFile", levelName)));

		NotifyCommands();
	}

	private Task<BuildResult> Enqueue(BuildJob job)
	{
		Open();

		// A level that builds now (an agent queued Re-build All behind its build) keeps showing that build, and then its result until the queued build reaches it.
		foreach (LevelRowViewModel row in job.Rows.Where(static row => row.BuildState != LevelBuildState.Running))
			row.SetBuildState(LevelBuildState.Queued);

		_queue.Enqueue(job);

		if (_isBuilding)
		{
			// A caller that gives up does not wait for the builds before its own.
			job.WhenCanceled = job.Cancellation.Register(() => _services.Dispatcher.Post(() =>
			{
				if (_queue.Contains(job))
					Skip(job);
			}));

			PushStatus();

			return job.Completion.Task;
		}

		IsBuilding = true;
		_failedCount = 0;
		_problems.Clear();
		OnProblemsChanged();

		// The first line of a run of builds says what it is; the pane keeps the lines of the runs before.
		if (_lines.Count > 0)
			_lines.Add(new BuildOutputLine(BuildLineKind.Info, string.Empty));

		_worker = RunQueueAsync();

		return job.Completion.Task;
	}

	private void Open()
	{
		IsVisible = true;

		SelectedTabIndex = 0;
	}

	private async Task RunQueueAsync()
	{
		try
		{
			while (_queue.TryDequeue(out BuildJob? job))
			{
				job.WhenCanceled.Dispose();

				if (job.Cancellation.IsCancellationRequested)
				{
					Skip(job);
					continue;
				}

				_running = job;
				await RunAsync(job);
				_running = null;
			}
		}
		finally
		{
			_running = null;
			IsBuilding = false;

			Progress = 0.0;
			ProgressText = string.Empty;

			PushStatus();
		}
	}

	private async Task RunAsync(BuildJob job)
	{
		using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(job.Cancellation);

		_cancellation = cancellation;

		var run = new BuildRun(this, job);
		BuildResult result;

		StripText = job.IsAll ? _text.Format("TombIDE.Shell.LevelManager.Build.Strip.All", job.Title, 0, job.Rows.Count) : job.Title;
		Progress = 0.0;
		ProgressText = string.Empty;

		PushStatus();

		try
		{
			result = await _services.Builder.BuildAsync(job.Request, new DispatchedProgress<BuildEvent>(_services.Dispatcher, run.Handle), cancellation.Token);
		}
		catch (OperationCanceledException)
		{
			result = new BuildResult(BuildOutcome.Canceled, ExitCode: null, [], null);
		}
		catch (Exception exception)
		{
			// The service reports its failures in the result; anything else is a fault of ours, and the build must not leave the rows queued.
			s_logger.Error(exception, "The build of {0} failed unexpectedly.", job.Title);

			result = new BuildResult(BuildOutcome.UnexpectedError, ExitCode: null, [], exception.Message);
		}
		finally
		{
			_cancellation = null;
		}

		try
		{
			run.Finish(result);
		}
		finally
		{
			_ = job.Completion.TrySetResult(result);
		}

		_ = _session.Messenger.Send(new LevelsBuiltMessage(_session.Session, job.Request, result));
	}

	private void CancelBuild()
	{
		if (!_isBuilding)
			return;

		// What waits in the queue is never started.
		while (_queue.TryDequeue(out BuildJob? waiting))
			Skip(waiting);

		_cancellation?.Cancel();
	}

	private void Skip(BuildJob waiting)
	{
		waiting.WhenCanceled.Dispose();

		// A build that was canceled by itself stays in the queue until its turn.
		if (!waiting.Completion.TrySetResult(s_canceled))
			return;

		IEnumerable<BuildJob> others = _queue.Where(static job => !job.Completion.Task.IsCompleted);

		if (_running is { } running)
			others = others.Append(running);

		// A level that another build has too still shows that one.
		foreach (LevelRowViewModel row in waiting.Rows.Except(others.SelectMany(static job => job.Rows)))
			row.SetBuildState(LevelBuildState.None);
	}

	private void Close()
	{
		if (_isBuilding)
			return;

		IsVisible = false;

		// The failures of the builds that the pane showed go with it.
		_failedCount = 0;

		PushStatus();
	}

	private void Clear()
	{
		_lines.Clear();
		_problems.Clear();

		_failedCount = 0;

		OnProblemsChanged();
		NotifyCommands();
		PushStatus();
	}

	private void OpenInEditor(BuildOutputLine? line)
	{
		if (line?.Row is not { } row)
			return;

		_list.SelectedRow = row;
		_list.OpenInEditorCommand.Execute(null);
	}

	private void ShowSettings(BuildOutputLine? line)
	{
		if (line?.Row is not { } row)
			return;

		_list.SelectedRow = row;
		_details.IsResourcesTab = false;
	}

	private static double ClampPaneHeight(double height)
		=> double.IsFinite(height) ? Math.Clamp(height, MinimumPaneHeight, MaximumPaneHeight) : DefaultPaneHeight;

	private bool SetPaneHeight(double value)
		=> SetProperty(ref _paneHeight, ClampPaneHeight(value), nameof(PaneHeight));

	// The height the user kept last time. A height that the user changed before the settings were read is the newer choice and stays.
	private async Task LoadPaneHeightAsync()
	{
		try
		{
			IdeSettings settings = await _services.Settings.LoadAsync();

			if (!_paneHeightChosen && settings.BuildOutputHeight is { } height)
				_ = SetPaneHeight(height);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The height of the Output pane could not be read from the settings.");
		}
	}

	private async Task SavePaneHeightAsync()
	{
		_heightSave?.Cancel();

		var save = new CancellationTokenSource();

		_heightSave = save;

		try
		{
			await Task.Delay(HeightSaveDelay, save.Token);

			double height = _paneHeight;

			_ = await _services.Settings.UpdateAsync(current => current with { BuildOutputHeight = height });
		}
		catch (OperationCanceledException)
		{
			// A newer change has its own write.
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The height of the Output pane could not be saved.");
		}
	}

	private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ProjectSessionViewModel.IsClosing) && _session.IsClosing)
			CancelBuild();
		else if (e.PropertyName == nameof(ProjectSessionViewModel.IsActive) && _session.IsActive)
			PushStatus();
	}

	// The status bar shows the build of the project in front: the message, the mini bar and the failures.
	private void PushStatus()
	{
		if (!_session.IsActive)
			return;

		if (_isBuilding)
		{
			_services.Status.Report(_statusMessage);
			_services.Status.ReportProgress(_progress, _failedCount > 0 ? _text.Format("TombIDE.Shell.LevelManager.Build.Status.Failed", _failedCount) : null);
		}
		else
		{
			if (_statusMessage.Length > 0)
				_services.Status.Report(_statusMessage);

			_services.Status.ReportProgress(null, _failedCount > 0 ? _text.Format("TombIDE.Shell.LevelManager.Build.Status.Failed", _failedCount) : null);
		}
	}

	private void NotifyCommands()
	{
		(CancelBuildCommand as RelayCommand)?.NotifyCanExecuteChanged();
		(CloseCommand as RelayCommand)?.NotifyCanExecuteChanged();
		(ClearCommand as RelayCommand)?.NotifyCanExecuteChanged();
	}

	private void OnProblemsChanged()
	{
		OnPropertyChanged(nameof(ProblemsTabText));
		OnPropertyChanged(nameof(HasNoProblems));

		NotifyCommands();
	}

	private string Relative(string path)
	{
		try
		{
			string relative = Path.GetRelativePath(_session.Session.Project.Root, path);

			return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
		}
		catch (ArgumentException)
		{
			return path;
		}
	}

	private sealed record BuildJob(string Title, BuildRequest Request, IReadOnlyList<LevelRowViewModel> Rows, bool IsAll)
	{
		// Cancels this build alone; Cancel Build cancels every one.
		public CancellationToken Cancellation { get; init; }

		// Lets go of the token when the build waits no longer.
		public CancellationTokenRegistration WhenCanceled { get; set; }

		// Ends with the result of the build, for a caller that waits for it; a build that never starts ends canceled.
		public TaskCompletionSource<BuildResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	// What one build did to the output: the line of the level that is built, the time it took, and the count of the levels that are done.
	private sealed class BuildRun(BuildOutputViewModel owner, BuildJob job)
	{
		private readonly Stopwatch _stopwatch = new();

		private BuildOutputLine? _current;
		private int _done;
		private int _failed;

		public void Handle(BuildEvent buildEvent)
		{
			switch (buildEvent)
			{
				case BuildStarted started:
					owner._lines.Add(new BuildOutputLine(BuildLineKind.Info, owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Started", job.Title, started.LevelCount)));
					break;
				case LevelBuildStarted started:
					Start(started);
					break;
				case BuildProgress progress:
					Report(progress);
					break;
				case BuildNote note when note.Text.Length > 0:
					Note(note);
					break;
				case LevelBuildFinished finished:
					Finish(finished);
					break;
				case BuildErrorReported error:
					AddError(error.Text, row: null);
					break;
				case BuildText text when text.Text.Length > 0:
					owner._lines.Add(new BuildOutputLine(text.IsError ? BuildLineKind.Warning : BuildLineKind.Info, text.Text));
					break;
			}

			owner.NotifyCommands();
		}

		private LevelRowViewModel? RowOf(int index)
			=> index >= 1 && index <= job.Rows.Count ? job.Rows[index - 1] : null;

		private void Start(LevelBuildStarted started)
		{
			LevelRowViewModel? row = RowOf(started.Index);
			string name = row?.Name ?? Path.GetFileNameWithoutExtension(started.Prj2Path);

			row?.SetBuildState(LevelBuildState.Running, 0);

			_stopwatch.Restart();

			_current = new BuildOutputLine(BuildLineKind.Progress, owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Building", name), row);

			owner._lines.Add(_current);

			owner.StripText = job.IsAll ? owner._text.Format("TombIDE.Shell.LevelManager.Build.Strip.All", job.Title, started.Index, started.LevelCount) : job.Title;
			owner.Progress = Fraction(started.Index, 0, started.LevelCount);
			owner.ProgressText = name;
			owner._statusMessage = job.IsAll
				? owner._text.Format("TombIDE.Shell.LevelManager.Build.Status.BuildingOf", name, started.Index, started.LevelCount)
				: owner._text.Format("TombIDE.Shell.LevelManager.Build.Status.Building", name);

			owner.PushStatus();
		}

		private void Report(BuildProgress progress)
		{
			LevelRowViewModel? row = RowOf(progress.Index);
			string name = row?.Name ?? string.Empty;
			int percent = progress.Percent ?? 0;

			row?.SetBuildState(LevelBuildState.Running, percent);

			string text = progress.Text.Length == 0
				? owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.ProgressPercent", name, percent)
				: progress.Percent is null
					? owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.ProgressStep", name, progress.Text)
					: owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.ProgressBoth", name, percent, progress.Text);

			if (_current is not null)
				_current.Text = text;

			owner.ProgressText = progress.Text.Length == 0 ? name : owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.ProgressStep", name, progress.Text);
			owner.Progress = Fraction(progress.Index, percent, job.Rows.Count);

			owner.PushStatus();
		}

		private double Fraction(int index, int percent, int count)
			=> count <= 0 ? 0.0 : Math.Clamp(((index - 1) + (percent / 100.0)) / count, 0.0, 1.0);

		private void Note(BuildNote note)
		{
			LevelRowViewModel? row = RowOf(note.Index);

			if (!note.IsWarning)
			{
				owner._lines.Add(new BuildOutputLine(BuildLineKind.Info, "   " + note.Text, row));

				return;
			}

			owner._lines.Add(new BuildOutputLine(BuildLineKind.Warning, (row is null ? string.Empty : row.Name + ": ") + note.Text, row));
			owner._problems.Add(new BuildProblem(row?.Name ?? string.Empty, note.Text, IsWarning: true, row));
			owner.OnProblemsChanged();
		}

		private void Finish(LevelBuildFinished finished)
		{
			LevelRowViewModel? row = RowOf(finished.Index);
			string name = row?.Name ?? string.Empty;
			double seconds = _stopwatch.Elapsed.TotalSeconds;

			_done++;

			switch (finished.Status)
			{
				case LevelBuildStatus.Succeeded:
					row?.SetBuildState(LevelBuildState.Succeeded);
					SetCurrent(BuildLineKind.Success, finished.OutputPath is { } output
						? owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Built", name, seconds, owner.Relative(output))
						: owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.BuiltNoFile", name, seconds), row);
					break;
				case LevelBuildStatus.Failed:
					row?.SetBuildState(LevelBuildState.Failed);

					_failed++;

					owner._failedCount++;

					string reason = finished.Text.Length > 0 ? finished.Text : finished.Reason ?? string.Empty;

					SetCurrent(BuildLineKind.Error, owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Failed", name, reason), row);

					owner._problems.Add(new BuildProblem(name, reason, IsWarning: false, row));
					owner.OnProblemsChanged();
					break;
				case LevelBuildStatus.Skipped:
					row?.SetBuildState(LevelBuildState.None);
					SetCurrent(BuildLineKind.Info, owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Skipped", name), row);
					break;
				default:
					row?.SetBuildState(LevelBuildState.None);
					SetCurrent(BuildLineKind.Info, owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.LevelCanceled", name), row);
					break;
			}

			_current = null;

			owner.Progress = Fraction(finished.Index + 1, 0, job.Rows.Count);
			owner.PushStatus();
		}

		private void SetCurrent(BuildLineKind kind, string text, LevelRowViewModel? row)
		{
			// The line of the running level is the result when nothing came after it; a warning that came meanwhile stays above the result.
			if (_current is not null && owner._lines.Count > 0 && ReferenceEquals(owner._lines[^1], _current))
			{
				_current.Kind = kind;
				_current.Text = text;

				return;
			}

			if (_current is not null)
				_ = owner._lines.Remove(_current);

			owner._lines.Add(new BuildOutputLine(kind, text, row));
		}

		private void AddError(string text, LevelRowViewModel? row)
		{
			owner._lines.Add(new BuildOutputLine(BuildLineKind.Error, text, row));
			owner._problems.Add(new BuildProblem(string.Empty, text, IsWarning: false, row));
			owner.OnProblemsChanged();
		}

		public void Finish(BuildResult result)
		{
			// A level that was started and never finished, or never started, has no result: it goes back to what it was before this build.
			foreach (LevelRowViewModel row in job.Rows)
			{
				if (row.IsBuilding)
					row.SetBuildState(LevelBuildState.None);
			}

			if (_current is not null)
			{
				_current.Kind = BuildLineKind.Info;
				_current.Text = owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.LevelCanceled", _current.Row?.Name ?? string.Empty);
				_current = null;
			}

			string summary = Summarize(result);

			if (result.Outcome is not (BuildOutcome.Succeeded or BuildOutcome.LevelsFailed or BuildOutcome.Canceled))
				AddError(result.Message is { Length: > 0 } message ? message : owner._text.Format("TombIDE.Shell.LevelManager.Build.Output.Ended", result.Outcome), row: null);

			owner._lines.Add(new BuildOutputLine(result.Outcome == BuildOutcome.Succeeded ? BuildLineKind.Success : result.Outcome == BuildOutcome.Canceled ? BuildLineKind.Info : BuildLineKind.Error, summary));

			owner._statusMessage = summary;
			owner.StripText = summary;
			owner.NotifyCommands();
		}

		private string Summarize(BuildResult result)
		{
			int built = _done - _failed;

			return result.Outcome switch
			{
				BuildOutcome.Succeeded => owner._text.Format(built == 1 ? "TombIDE.Shell.LevelManager.Build.Summary.SucceededOne" : "TombIDE.Shell.LevelManager.Build.Summary.Succeeded", job.Title, built),
				BuildOutcome.LevelsFailed => owner._text.Format("TombIDE.Shell.LevelManager.Build.Summary.Failed", job.Title, built, _failed),
				BuildOutcome.Canceled => owner._text.Format("TombIDE.Shell.LevelManager.Build.Summary.Canceled", job.Title),
				_ => owner._text.Format("TombIDE.Shell.LevelManager.Build.Summary.NotRun", job.Title)
			};
		}
	}
}
