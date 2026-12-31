using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.QuickPick;
using System.ComponentModel;
using TombIDE.Core.Build;
using TombIDE.Core.CodeEditors;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Launching;
using TombIDE.Core.Game;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Publish;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Updates;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Core.Tests.Shell;

/// <summary>Runs the work that is brought to the UI thread at once, on the calling thread.</summary>
internal sealed class ImmediateDispatcher : IUiDispatcher
{
	public bool CheckAccess()
		=> true;

	public void VerifyAccess()
	{ }

	public void Invoke(Action callback)
		=> callback();

	public T Invoke<T>(Func<T> callback)
		=> callback();

	public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
	{
		if (cancellationToken.IsCancellationRequested)
			return Task.FromCanceled(cancellationToken);

		callback();

		return Task.CompletedTask;
	}

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
		=> callback();

	public IDisposable Schedule(TimeSpan delay, Action callback)
	{
		callback();

		return new NoDisposable();
	}

	private sealed class NoDisposable : IDisposable
	{
		public void Dispose()
		{ }
	}
}

/// <summary>A dispatcher that keeps what is posted to it until a test runs it, as the UI thread runs it later; everything else runs at once.</summary>
internal sealed class QueuedDispatcher : IUiDispatcher
{
	private readonly Queue<Action> _posted = new();

	public int PostedCount => _posted.Count;

	public void RunPosted()
	{
		while (_posted.Count > 0)
			_posted.Dequeue()();
	}

	public bool CheckAccess()
		=> true;

	public void VerifyAccess()
	{ }

	public void Invoke(Action callback)
		=> callback();

	public T Invoke<T>(Func<T> callback)
		=> callback();

	public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
	{
		callback();

		return Task.CompletedTask;
	}

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
		=> _posted.Enqueue(callback);

	public IDisposable Schedule(TimeSpan delay, Action callback)
		=> new NoDisposable();

	private sealed class NoDisposable : IDisposable
	{
		public void Dispose()
		{ }
	}
}

/// <summary>Takes a folder out of the way as the recycle bin does, and records it; a test can make it fail like a folder that is in use.</summary>
internal sealed class FakeRecycler : IFolderRecycler
{
	public List<string> Recycled { get; } = [];

	public bool Fail { get; set; }

	public void Recycle(string folder)
	{
		if (Fail)
			throw new IOException("A file is in use.");

		Recycled.Add(folder);

		// The indexer or a virus scanner can hold a file of a folder that was just made for a moment, as it can for the real recycle bin.
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				Directory.Delete(folder, recursive: true);

				return;
			}
			catch (IOException) when (attempt < 10)
			{
				Thread.Sleep(50);
			}
		}
	}

	public void RecycleFile(string file)
	{
		if (Fail)
			throw new IOException("A file is in use.");

		Recycled.Add(file);
		File.Delete(file);
	}
}

/// <summary>Records what the shell tells the user.</summary>
internal sealed class RecordingPrompts : IShellPrompts
{
	public List<string> Errors { get; } = [];

	public List<string> Information { get; } = [];

	/// <summary>Gets or sets what happens while a question is there, before it is answered.</summary>
	public Action? WhenAsked { get; set; }

	public Task ShowErrorAsync(string title, string message)
	{
		Errors.Add(message);

		return Task.CompletedTask;
	}

	public Task ShowInformationAsync(string title, string message)
	{
		Information.Add(message);

		return Task.CompletedTask;
	}

	/// <summary>The questions that were asked, in order.</summary>
	public List<string> Confirmations { get; } = [];

	/// <summary>What the user answers to a question.</summary>
	public bool ConfirmAnswer { get; set; } = true;

	/// <summary>How many times the About window was shown.</summary>
	public int AboutShown { get; private set; }

	public void ShowAbout()
		=> AboutShown++;

	public Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
	{
		Confirmations.Add(message);
		WhenAsked?.Invoke();

		return Task.FromResult(ConfirmAnswer);
	}

	/// <summary>The questions with three answers that were asked, in order.</summary>
	public List<string> Choices { get; } = [];

	/// <summary>What the user answers to a question with three answers; <see langword="null"/> stands for Escape and the X too.</summary>
	public bool? ChoiceAnswer { get; set; }

	public Task<bool?> ChooseAsync(string title, string message, string firstText, string secondText, string cancelText)
	{
		Choices.Add(message);

		return Task.FromResult(ChoiceAnswer);
	}
}

/// <summary>A dialog service that answers the Close Projects review and the folder picker as the test says, and records the dialogs.</summary>
internal sealed class FakeDialogService : IDialogService
{
	public bool AcceptReview { get; set; } = true;

	public string? PickedFolder { get; set; }

	public string? PickedFile { get; set; }

	/// <summary>The file that the user saves to in the save picker, or <see langword="null"/> for a canceled picker.</summary>
	public string? PickedSaveFile { get; set; }

	/// <summary>The options of the last save picker.</summary>
	public SaveFilePickerOptions? LastSaveOptions { get; private set; }

	public List<CloseProjectsReviewViewModel> Reviews { get; } = [];

	/// <summary>The Rename Project dialogs that were shown, in order.</summary>
	public List<ProjectRenameDialogViewModel> RenameDialogs { get; } = [];

	/// <summary>What the user does in a Rename Project dialog (types a name, sets the folder option); returns whether the dialog is accepted. Without it the dialog is canceled.</summary>
	public Func<ProjectRenameDialogViewModel, bool>? RenameAnswer { get; set; }

	/// <summary>The Rename Launcher dialogs that were shown, in order.</summary>
	public List<LauncherRenameDialogViewModel> LauncherRenameDialogs { get; } = [];

	/// <summary>What the user does in a Rename Launcher dialog; returns whether the dialog is accepted. Without it the dialog is canceled.</summary>
	public Func<LauncherRenameDialogViewModel, bool>? LauncherRenameAnswer { get; set; }

	/// <summary>The Rename Level dialogs that were shown, in order.</summary>
	public List<LevelRenameDialogViewModel> LevelRenameDialogs { get; } = [];

	/// <summary>What the user does in a Rename Level dialog; returns whether the dialog is accepted. Without it the dialog is canceled.</summary>
	public Func<LevelRenameDialogViewModel, bool>? LevelRenameAnswer { get; set; }

	public Task<TResult> ShowDialogAsync<TResult>(INotifyPropertyChanged? owner, IDialogViewModel<TResult> viewModel, DialogOptions? options = null)
	{
		if (viewModel is CloseProjectsReviewViewModel review)
		{
			Reviews.Add(review);

			return Task.FromResult((TResult)(object)AcceptReview);
		}

		if (viewModel is ProjectRenameDialogViewModel rename)
		{
			RenameDialogs.Add(rename);

			bool accepted = RenameAnswer?.Invoke(rename) ?? false;

			if (accepted)
				Assert.IsTrue(rename.CanAccept, "The test accepted a dialog whose OK is disabled.");

			return Task.FromResult((TResult)(object)accepted);
		}

		if (viewModel is LevelRenameDialogViewModel levelRename)
		{
			LevelRenameDialogs.Add(levelRename);

			bool accepted = LevelRenameAnswer?.Invoke(levelRename) ?? false;

			if (accepted)
				Assert.IsTrue(levelRename.CanAccept, "The test accepted a dialog whose OK is disabled.");

			return Task.FromResult((TResult)(object)accepted);
		}

		if (viewModel is LauncherRenameDialogViewModel launcherRename)
		{
			LauncherRenameDialogs.Add(launcherRename);

			bool accepted = LauncherRenameAnswer?.Invoke(launcherRename) ?? false;

			if (accepted)
				Assert.IsTrue(launcherRename.CanAccept, "The test accepted a dialog whose OK is disabled.");

			return Task.FromResult((TResult)(object)accepted);
		}


		throw new NotSupportedException("The test did not expect this dialog: " + viewModel.GetType().Name);
	}

	public Task<TResult> ShowAsync<TResult>(INotifyPropertyChanged? owner, IDialogViewModel<TResult> viewModel, DialogOptions? options = null)
		=> throw new NotSupportedException();

	public bool Activate(INotifyPropertyChanged viewModel)
		=> false;

	public bool Close(INotifyPropertyChanged viewModel)
		=> false;

	public int CloseAll(INotifyPropertyChanged? owner = null)
		=> 0;

	public Task<PickerResult> PickOpenFilesAsync(INotifyPropertyChanged? owner, OpenFilePickerOptions? options = null)
		=> Task.FromResult(PickedFile is null ? PickerResult.Canceled : new PickerResult([PickedFile]));

	public Task<PickerResult> PickSaveFileAsync(INotifyPropertyChanged? owner, SaveFilePickerOptions? options = null)
	{
		LastSaveOptions = options;

		return Task.FromResult(PickedSaveFile is null ? PickerResult.Canceled : new PickerResult([PickedSaveFile]));
	}

	/// <summary>How many times the user was asked for a folder.</summary>
	public int FolderPicks { get; private set; }

	public Task<PickerResult> PickFolderAsync(INotifyPropertyChanged? owner, FolderPickerOptions? options = null)
	{
		FolderPicks++;

		return Task.FromResult(PickedFolder is null ? PickerResult.Canceled : new PickerResult([PickedFolder]));
	}
}

/// <summary>A studio that the test controls: whether it has unsaved work, what it answers when asked to close, and what it was asked.</summary>
internal sealed class FakeStudio(ProjectSession session, IMessenger messenger) : ISessionStudio
{
	private readonly ProjectSession _session = session;
	private readonly IMessenger _messenger = messenger;

	public bool HasUnsavedWork { get; set; }

	public bool AgreesToClose { get; set; } = true;

	public Exception? ThrowOnClose { get; set; }

	public int CloseRequests { get; private set; }

	public int Stops { get; private set; }

	public int Activations { get; private set; }

	public object? MountedInto { get; private set; }

	public int Starts { get; private set; }

	public int Mounts { get; private set; }

	public List<object> Unmounted { get; } = [];

	public int Deactivations { get; private set; }

	public ISessionScriptRequests ScriptRequests { get; set; } = NoScriptRequests.Instance;

	/// <summary>The modes that the studio adds to the Quick Pick of the shell.</summary>
	public IReadOnlyList<QuickPickMode> QuickPickModes { get; set; } = [];

	/// <summary>The places that the shell asked the studio to show, in order.</summary>
	public List<NavigationLocation> ShownPlaces { get; } = [];

	/// <summary>What the studio answers when asked to show a place: the place as shown (a place that moved with edits), or <see langword="null"/> for a place that cannot be shown. By default the place as it is.</summary>
	public Func<NavigationLocation, NavigationLocation?>? ResolvePlace { get; set; }

	public event EventHandler<StudioPlaceEventArgs>? PlaceChanged;

	public event EventHandler? EditorFontChanged;

	public EditorFont EditorFont { get; private set; } = EditorFont.Default;

	/// <summary>Changes the font of the script editors, as the Options window of the studio does.</summary>
	public void ChangeEditorFont(EditorFont font)
	{
		EditorFont = font;

		EditorFontChanged?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>Says that the studio changed script files that nobody was working in, as it does when a level script is generated: the studio of a session tells the messenger of the IDE.</summary>
	public void ChangeExternalContent()
	{
		// As the adapter of the real studio: once it stopped it tells nobody anything.
		if (Stops == 0)
			_ = _messenger.Send(new StudioContentChangedMessage(_session));
	}

	/// <summary>Says where the user is now, as the studio does when the user moves.</summary>
	public void ReportPlace(NavigationLocation place)
		=> PlaceChanged?.Invoke(this, new StudioPlaceEventArgs(place));

	/// <summary>Replaces the answer of the studio to a request to show a place, so that a test holds a show open and finishes it later; it gets the token that the shell passed.</summary>
	public Func<NavigationLocation, CancellationToken, Task<NavigationLocation?>>? ShowHandler { get; set; }

	/// <summary>The tokens that the shell passed with each request to show a place.</summary>
	public List<CancellationToken> ShowTokens { get; } = [];

	/// <summary>How many times the shell asked the studio to report the place that the user is at before it moved the history.</summary>
	public int Commits { get; private set; }

	/// <summary>Runs when the shell commits the place, so a test can report a place that was pending.</summary>
	public Action? WhenCommitted { get; set; }

	public void CommitPlace()
	{
		Commits++;
		WhenCommitted?.Invoke();
	}

	public Task<NavigationLocation?> ShowPlaceAsync(NavigationLocation place, CancellationToken cancellationToken = default)
	{
		ShownPlaces.Add(place);
		ShowTokens.Add(cancellationToken);

		if (ShowHandler is { } handler)
			return handler(place, cancellationToken);

		return Task.FromResult(ResolvePlace is null ? place : ResolvePlace(place));
	}

	/// <summary>Runs when the studio is asked to close, before it answers, so a test can see what the shell shows at that moment.</summary>
	public Action? WhenAsked { get; set; }

	public void Start()
		=> Starts++;

	public Task<bool> RequestCloseAsync(CancellationToken cancellationToken = default)
	{
		CloseRequests++;
		WhenAsked?.Invoke();

		return ThrowOnClose is { } exception ? Task.FromException<bool>(exception) : Task.FromResult(AgreesToClose);
	}

	public Task StopAsync()
	{
		Stops++;

		return Task.CompletedTask;
	}

	public void Mount(object container)
	{
		MountedInto = container;
		Mounts++;
	}

	public void Unmount(object container)
	{
		Unmounted.Add(container);

		if (ReferenceEquals(MountedInto, container))
			MountedInto = null;
	}

	public void NotifyWindowDeactivated()
		=> Deactivations++;

	public void NotifyWindowActivated()
		=> Activations++;
}

/// <summary>
/// A build service that reports what the test scripts instead of starting the level editor: by default every level of the request is built, and a level whose file name is in
/// <see cref="FailingFiles"/> is not. A test holds a build open with <see cref="Gate"/>.
/// </summary>
internal sealed class FakeBuildService : IBuildService
{
	/// <summary>The requests that were made, in order.</summary>
	public List<BuildRequest> Requests { get; } = [];

	/// <summary>The names of the <c>.prj2</c> files that are not built.</summary>
	public HashSet<string> FailingFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>When set, a build reports its first level and then waits for the gate (or for its cancellation).</summary>
	public TaskCompletionSource? Gate { get; set; }

	/// <summary>Gets or sets what a canceled build still waits for, such as Tomb Editor to end.</summary>
	public Task Ending { get; set; } = Task.CompletedTask;

	/// <summary>When set, the build does not run and gives this result.</summary>
	public BuildResult? Result { get; set; }

	/// <summary>The number of builds that ended because they were canceled.</summary>
	public int Canceled { get; private set; }

	public async Task<BuildResult> BuildAsync(BuildRequest request, IProgress<BuildEvent>? progress = null, CancellationToken cancellationToken = default)
	{
		Requests.Add(request);

		if (Result is { } fixedResult)
			return fixedResult;

		progress?.Report(new BuildStarted(request.Prj2Files.Count));

		List<LevelBuildResult> levels = [];

		for (int index = 1; index <= request.Prj2Files.Count; index++)
		{
			string file = request.Prj2Files[index - 1];

			progress?.Report(new LevelBuildStarted(index, request.Prj2Files.Count, file));
			progress?.Report(new BuildProgress(index, 45, "compiling rooms"));

			if (index == 1 && Gate is { } gate)
			{
				try
				{
					await gate.Task.WaitAsync(cancellationToken);
				}
				catch (OperationCanceledException)
				{
					Canceled++;
					await Ending;

					return new BuildResult(BuildOutcome.Canceled, ExitCode: null, levels, null);
				}
			}

			bool fails = FailingFiles.Contains(Path.GetFileName(file));

			progress?.Report(new BuildNote(index, IsWarning: true, "a texture is large"));

			LevelBuildFinished finished = fails
				? new LevelBuildFinished(index, LevelBuildStatus.Failed, "NO_WAD", null, "A wad must be loaded.")
				: new LevelBuildFinished(index, LevelBuildStatus.Succeeded, null, Path.ChangeExtension(file, ".ten"), string.Empty);

			progress?.Report(finished);

			levels.Add(new LevelBuildResult(index, file, finished.Status, finished.Reason, finished.OutputPath, finished.Text.Length == 0 ? null : finished.Text, []));
		}

		bool anyFailed = levels.Any(static level => level.Status == LevelBuildStatus.Failed);

		progress?.Report(new BuildEnded(levels.Count - (anyFailed ? 1 : 0), anyFailed ? 1 : 0, 0, anyFailed ? 1 : 0));

		return new BuildResult(anyFailed ? BuildOutcome.LevelsFailed : BuildOutcome.Succeeded, anyFailed ? 1 : 0, levels, null);
	}
}

/// <summary>
/// An update service that reports what the test scripts. Without a scripted status an engine that has no update rules is not supported and one that has them has no package. A test sets
/// <see cref="Status"/> and <see cref="Blockers"/>, holds an update open with <see cref="Gate"/> and makes it fail with <see cref="Failure"/>.
/// </summary>
internal sealed class FakeEngineUpdates : IEngineUpdateService
{
	/// <summary>The status that every project gets, or <see langword="null"/> for the default one.</summary>
	public Func<Project, EngineUpdateStatus>? Status { get; set; }

	/// <summary>What keeps an update from starting.</summary>
	public List<UpdateBlocker> Blockers { get; } = [];

	/// <summary>When set, an update reports its first steps and then waits for the gate (or for its cancellation, until the files are replaced).</summary>
	public TaskCompletionSource? Gate { get; set; }

	/// <summary>When set, the update throws it.</summary>
	public Exception? Failure { get; set; }

	/// <summary>When set, runs when the files are replaced, right before the update answers.</summary>
	public Action? Replaced { get; set; }

	/// <summary>The updates that were started, by project name.</summary>
	public List<string> Updates { get; } = [];

	/// <summary>What a read of the state waits for before it answers.</summary>
	public Task StatusReady { get; set; } = Task.CompletedTask;

	/// <summary>How many times the state of an engine was asked for.</summary>
	public int StatusReads { get; private set; }

	public async Task<EngineUpdateStatus> GetStatusAsync(Project project, IEnginePackageSource source, CancellationToken cancellationToken = default)
	{
		StatusReads++;

		await StatusReady;

		return Status?.Invoke(project) ?? new EngineUpdateStatus(
			project.Engine,
			new InstalledVersionSource().ReadInstalled(project),
			Latest: null,
			project.Engine.Update is null ? EngineUpdateState.NotSupported : EngineUpdateState.PackageUnavailable,
			BlockReason: null,
			Package: null,
			[]);
	}

	public Task<IReadOnlyList<UpdateBlocker>> CheckPreflightAsync(Project project, EngineUpdateStatus status, CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<UpdateBlocker>>([.. Blockers]);

	public async Task<EngineUpdateResult> UpdateAsync(Project project, EngineUpdateStatus status, IEnginePackageSource source, IProgress<EngineUpdateProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		Updates.Add(project.Name);

		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Checking, 0.0));
		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Acquiring, 0.2));

		if (Gate is { } gate)
			await gate.Task.WaitAsync(cancellationToken);

		if (Failure is { } failure)
			throw failure;

		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Replacing, 0.6));
		progress?.Report(new EngineUpdateProgress(EngineUpdateStep.Finishing, 1.0));

		Replaced?.Invoke();

		return new EngineUpdateResult(status.Installed, status.Latest ?? status.Installed, Path.Combine(project.Root, "_UPDATE_BACKUP", "now"), status.ReplacedPaths, []);
	}
}

/// <summary>The publish service of a test: the real one, unless the test puts another in its place after the pages were made.</summary>
internal sealed class SwitchablePublishService : IPublishService
{
	public IPublishService Inner { get; set; } = new TombIDE.Core.Publish.PublishService();

	public string SuggestFileName(Project project)
		=> Inner.SuggestFileName(project);

	public Task<PublishPlan> PlanAsync(Project project, CancellationToken cancellationToken = default)
		=> Inner.PlanAsync(project, cancellationToken);

	public Task<PublishPlan> PlanAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Inner.PlanAsync(currentProject, cancellationToken);

	public Task<PublishResult> PublishAsync(Project project, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
		=> Inner.PublishAsync(project, request, progress, cancellationToken);

	public Task<PublishResult> PublishAsync(Func<Project> currentProject, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
		=> Inner.PublishAsync(currentProject, request, progress, cancellationToken);
}

/// <summary>The dispatcher of a page whose view a test shows: it runs the work at once on the calling thread, unless the test puts the dispatcher of the window in its place.</summary>
internal sealed class SwitchableDispatcher : IUiDispatcher
{
	public IUiDispatcher Inner { get; set; } = new ImmediateDispatcher();

	public bool CheckAccess()
		=> Inner.CheckAccess();

	public void VerifyAccess()
		=> Inner.VerifyAccess();

	public void Invoke(Action callback)
		=> Inner.Invoke(callback);

	public T Invoke<T>(Func<T> callback)
		=> Inner.Invoke(callback);

	public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
		=> Inner.InvokeAsync(callback, cancellationToken);

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
		=> Inner.Post(callback, priority);

	public IDisposable Schedule(TimeSpan delay, Action callback)
		=> Inner.Schedule(delay, callback);
}

/// <summary>The plugin service of a test: the real one over the folders of the workspace, unless the test puts another in its place after the pages were made.</summary>
internal sealed class SwitchablePluginService(IPluginService inner) : IPluginService
{
	public IPluginService Inner { get; set; } = inner;

	/// <summary>What a list of a project that can be renamed fails with.</summary>
	public Exception? ListFailure { get; set; }

	/// <summary>How many times the plugins of a project were listed.</summary>
	public int ListCalls { get; private set; }

	public Task<IReadOnlyList<PluginInfo>> ListAsync(Project project, CancellationToken cancellationToken = default)
	{
		ListCalls++;

		return Inner.ListAsync(project, cancellationToken);
	}

	public Task<IReadOnlyList<PluginInfo>> ListAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
	{
		ListCalls++;

		return ListFailure is { } failure ? Task.FromException<IReadOnlyList<PluginInfo>>(failure) : Inner.ListAsync(currentProject, cancellationToken);
	}

	public Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default)
		=> Inner.InitializeAsync(project, cancellationToken);

	public Task<PluginMigrationResult> InitializeAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Inner.InitializeAsync(currentProject, cancellationToken);

	public Task<string> FindLibraryAsync(Project project, PluginSource source, CancellationToken cancellationToken = default)
		=> Inner.FindLibraryAsync(project, source, cancellationToken);

	public Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
		=> Inner.InstallAsync(project, source, progress, cancellationToken);

	public Task<PluginInstallResult> InstallAsync(Func<Project> currentProject, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
		=> Inner.InstallAsync(currentProject, source, progress, cancellationToken);

	public Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default)
		=> Inner.DeployAsync(project, cancellationToken);

	public Task<PluginDeployResult> DeployAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> Inner.DeployAsync(currentProject, cancellationToken);

	public Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default)
		=> Inner.RemoveAsync(project, plugin, cancellationToken);

	public Task<PluginRemoveResult> RemoveAsync(Func<Project> currentProject, PluginInfo plugin, CancellationToken cancellationToken = default)
		=> Inner.RemoveAsync(currentProject, plugin, cancellationToken);
}

/// <summary>A plugin service that holds the install at its start, as an install that takes long does: it reports a step, says it has started and waits for the gate or the cancellation.</summary>
internal sealed class GatedPluginService(IPluginService inner) : IPluginService
{
	public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public bool Committed { get; init; }

	public Task<IReadOnlyList<PluginInfo>> ListAsync(Project project, CancellationToken cancellationToken = default)
		=> inner.ListAsync(project, cancellationToken);

	public Task<IReadOnlyList<PluginInfo>> ListAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> inner.ListAsync(currentProject, cancellationToken);

	public Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default)
		=> inner.InitializeAsync(project, cancellationToken);

	public Task<PluginMigrationResult> InitializeAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> inner.InitializeAsync(currentProject, cancellationToken);

	public Task<string> FindLibraryAsync(Project project, PluginSource source, CancellationToken cancellationToken = default)
		=> inner.FindLibraryAsync(project, source, cancellationToken);

	public Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
		=> InstallAsync(() => project, source, progress, cancellationToken);

	public async Task<PluginInstallResult> InstallAsync(Func<Project> currentProject, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		progress?.Report(Committed ? new PluginProgress(PluginStep.Copying, 0.8, CanCancel: false) : new PluginProgress(PluginStep.Copying, 0.4));

		Started.TrySetResult();

		await Gate.Task.WaitAsync(cancellationToken);

		return await inner.InstallAsync(currentProject, source, progress, CancellationToken.None);
	}

	public Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default)
		=> inner.DeployAsync(project, cancellationToken);

	public Task<PluginDeployResult> DeployAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
		=> inner.DeployAsync(currentProject, cancellationToken);

	public Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default)
		=> inner.RemoveAsync(project, plugin, cancellationToken);

	public Task<PluginRemoveResult> RemoveAsync(Func<Project> currentProject, PluginInfo plugin, CancellationToken cancellationToken = default)
		=> inner.RemoveAsync(currentProject, plugin, cancellationToken);
}

/// <summary>A source of packages that has none.</summary>
internal sealed class EmptyPackageSource : IEnginePackageSource
{
	public string Name => "Empty";

	public Task<IReadOnlyList<EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
		=> Task.FromResult<IReadOnlyList<EnginePackage>>([]);

	public Task<string> AcquireAsync(EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
		=> throw new InvalidOperationException("The empty source has no package.");
}

/// <summary>Records what the pages ask of the scripts of a session.</summary>
internal sealed class RecordingScriptRequests : ISessionScriptRequests
{
	public List<string> Calls { get; } = [];

	/// <summary>What the scripts say about every level.</summary>
	public LevelScriptStatus Status { get; set; } = new(true, false);

	/// <summary>What they say after a level was removed from them, or <see langword="null"/> when a removal changes nothing.</summary>
	public LevelScriptStatus? RemovalStatus { get; set; }

	/// <summary>Whether the scripts have a place for a new level.</summary>
	public bool CanRegister { get; set; } = true;

	/// <summary>What they say after a level was added to them.</summary>
	public LevelScriptStatus RegisteredStatus { get; set; } = new(true, true);

	/// <summary>Whether the scripts have the name of a level where it can be changed.</summary>
	public bool CanRename { get; set; } = true;

	/// <summary>What working out a change fails with, or <see langword="null"/> when it works.</summary>
	public Exception? CheckFailure { get; set; }

	/// <summary>What a registration fails with, or <see langword="null"/> when it works.</summary>
	public Exception? RegisterFailure { get; set; }

	/// <summary>What the entry of a plugin fails with, or <see langword="null"/> when it works.</summary>
	public Exception? PluginFailure { get; set; }

	/// <summary>Gets or sets what reading takes the time of, after the status was looked up, or <see langword="null"/> when it is done at once.</summary>
	public Task? ReadGate { get; set; }

	public async Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
	{
		LevelScriptStatus status = Status;

		Calls.Add("status " + levelName);

		if (ReadGate is { } gate)
			await gate;

		return status;
	}

	public Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
	{
		Calls.Add("register " + registration.LevelName);

		if (RegisterFailure is { } failure)
			return Task.FromException<bool>(failure);

		if (CanRegister)
			Status = RegisteredStatus;

		return Task.FromResult(CanRegister);
	}

	public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
	{
		Calls.Add("rename " + oldName + " " + newName);

		return Task.FromResult(CanRename);
	}

	public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
		=> CheckFailure is { } failure ? Task.FromException<(bool, bool)>(failure) : Task.FromResult((CanRename, RemovalStatus is not null));

	public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
	{
		Calls.Add("remove " + levelName);

		if (RemovalStatus is not { } status)
			return Task.FromResult(false);

		Status = status;

		return Task.FromResult(true);
	}

	public Task AddPluginAsync(PluginScriptRequest plugin, CancellationToken cancellationToken = default)
	{
		Calls.Add("plugin " + plugin.PluginName);

		return PluginFailure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
	}

	public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
	{
		Calls.Add("plugins changed");

		return Task.CompletedTask;
	}

	public List<ScriptReferenceChange> ReferenceChanges { get; } = [];

	/// <summary>What the scripts answer to a change of the name of a picture.</summary>
	public bool ChangesReferences { get; set; } = true;

	/// <summary>What the request throws instead of answering, or <see langword="null"/>.</summary>
	public Exception? ChangeThrows { get; set; }

	public Task<bool> ChangeAsync(ScriptReferenceChange change, CancellationToken cancellationToken = default)
	{
		Calls.Add("reference " + change.OldValue + " " + change.NewValue);
		ReferenceChanges.Add(change);

		return ChangeThrows is { } failure ? Task.FromException<bool>(failure) : Task.FromResult(ChangesReferences);
	}

	/// <summary>The names of the scripts that the studio holds open with unsaved changes.</summary>
	public HashSet<string> UnsavedFiles { get; } = new(StringComparer.OrdinalIgnoreCase);

	public Task<bool> HasUnsavedChangesAsync(string file, CancellationToken cancellationToken = default)
		=> Task.FromResult(UnsavedFiles.Contains(System.IO.Path.GetFileName(file)));

	/// <summary>Whether the session has a studio that can show a place in a script.</summary>
	public bool CanOpenAt { get; set; } = true;

	/// <summary>The places that the pages asked to show.</summary>
	public List<ScriptLocation> Opened { get; } = [];

	/// <summary>What the studio answers to a request to show a place.</summary>
	public bool Opens { get; set; } = true;

	public Task<bool> OpenAtAsync(ScriptLocation location, CancellationToken cancellationToken = default)
	{
		Calls.Add("open " + System.IO.Path.GetFileName(location.File) + ":" + location.Line + ":" + location.Column);
		Opened.Add(location);

		return Task.FromResult(Opens);
	}
}

/// <summary>Makes the studio of each session from a function, and keeps the studios by project name.</summary>
internal sealed class FakeStudioFactory(IMessenger messenger) : ISessionStudioFactory
{
	public Dictionary<string, FakeStudio> Studios { get; } = [];

	/// <summary>Every studio that was made, in order.</summary>
	public List<FakeStudio> Created { get; } = [];

	public Action<FakeStudio>? Configure { get; set; }

	/// <summary>Whether the sessions that open from now on have no studio.</summary>
	public bool NoStudio { get; set; }

	public ISessionStudio? Create(ProjectSession session)
	{
		if (NoStudio)
			return null;

		var studio = new FakeStudio(session, messenger);

		Configure?.Invoke(studio);
		Studios[session.DisplayName] = studio;
		Created.Add(studio);

		return studio;
	}
}

/// <summary>Records the calls that the shell makes to the application that hosts it.</summary>
internal sealed class FakeApplicationHost : IApplicationHost
{
	public int Exits { get; private set; }

	public List<string?> Relaunches { get; } = [];

	public void Exit()
		=> Exits++;

	public void RequestRelaunch(string? projectFile)
		=> Relaunches.Add(projectFile);
}

/// <summary>A preparation that the test controls: it finishes at once, or when the test says.</summary>
internal sealed class FakePreparation : IProjectPreparation
{
	public TaskCompletionSource? Gate { get; set; }

	public Exception? Failure { get; set; }

	public List<string> Prepared { get; } = [];

	public async Task PrepareAsync(ProjectSession session, CancellationToken cancellationToken = default)
	{
		Prepared.Add(session.DisplayName);

		if (Gate is { } gate)
			await gate.Task;

		if (Failure is { } failure)
			throw failure;
	}
}

/// <summary>Records the programs, folders, files and addresses that the shell starts, and starts nothing.</summary>
internal sealed class FakeProgramStarter : IProgramStarter
{
	public List<(string FileName, string[] Arguments, string? WorkingDirectory)> Programs { get; } = [];

	public List<string> Folders { get; } = [];

	public List<string> Files { get; } = [];

	public List<string> Addresses { get; } = [];

	public List<string> Revealed { get; } = [];

	public Exception? Failure { get; set; }

	/// <summary>What a test wants to look at when a program starts: the files of the project as the program finds them.</summary>
	public Action? OnStart { get; set; }

	public void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
	{
		if (Failure is { } failure)
			throw new ProcessStartException(fileName, failure);

		OnStart?.Invoke();

		Programs.Add((fileName, [.. arguments], workingDirectory));
	}

	public System.Diagnostics.Process? StartAndHold(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
	{
		Start(fileName, arguments, workingDirectory);

		return null;
	}

	public void OpenFolder(string folder)
	{
		if (Failure is { } failure)
			throw new ProcessStartException(folder, failure);

		Folders.Add(folder);
	}

	public void OpenFile(string path)
	{
		if (Failure is { } failure)
			throw new ProcessStartException(path, failure);

		Files.Add(path);
	}

	public void OpenAddress(string address)
	{
		if (Failure is { } failure)
			throw new ProcessStartException(address, failure);

		Addresses.Add(address);
	}

	public void Reveal(string path)
	{
		if (Failure is { } failure)
			throw new ProcessStartException(path, failure);

		Revealed.Add(path);
	}
}

/// <summary>Answers the questions of the shell as the test says, and records them.</summary>
internal sealed class FakeShellQuestions : IShellQuestions
{
	public VsCodeMissingChoice MissingChoice { get; set; } = VsCodeMissingChoice.Cancel;

	public LuaExtensionChoice LuaChoice { get; set; } = LuaExtensionChoice.NotNow;

	public int MissingAsked { get; private set; }

	public int LuaAsked { get; private set; }

	public ProjectChangedChoice ProjectChangedChoice { get; set; } = ProjectChangedChoice.NotNow;

	public List<string> ProjectChangedAsked { get; } = [];

	public Task<VsCodeMissingChoice> AskVsCodeMissingAsync()
	{
		MissingAsked++;

		return Task.FromResult(MissingChoice);
	}

	public Task<LuaExtensionChoice> AskInstallLuaExtensionAsync()
	{
		LuaAsked++;

		return Task.FromResult(LuaChoice);
	}

	public Task<ProjectChangedChoice> AskProjectChangedAsync(string projectName, string projectFile)
	{
		ProjectChangedAsked.Add(projectName);

		return Task.FromResult(ProjectChangedChoice);
	}
}

/// <summary>A Visual Studio Code that the test controls: which paths start it, where it is found, and what it was asked.</summary>
internal sealed class FakeVsCodeLocator : IVsCodeLocator
{
	public HashSet<string> Valid { get; } = new(StringComparer.OrdinalIgnoreCase);

	public string? Found { get; set; }

	public string? FromCodeExe { get; set; }

	public bool LuaInstalled { get; set; }

	public List<(string CodePath, string Folder)> Opened { get; } = [];

	public List<string> LuaInstalls { get; } = [];

	public Task<bool> VerifyAsync(string codePath, CancellationToken cancellationToken = default)
		=> Task.FromResult(Valid.Contains(codePath));

	public Task<string?> FindAsync(CancellationToken cancellationToken = default)
		=> Task.FromResult(Found);

	public Task<string?> FromCodeExecutableAsync(string codeExePath, CancellationToken cancellationToken = default)
		=> Task.FromResult(FromCodeExe);

	public Task<bool> IsLuaExtensionInstalledAsync(string codePath, CancellationToken cancellationToken = default)
		=> Task.FromResult(LuaInstalled);

	public void InstallLuaExtension(string codePath)
		=> LuaInstalls.Add(codePath);

	public void OpenFolder(string codePath, string folder)
		=> Opened.Add((codePath, folder));
}

/// <summary>Finds the programs of a project that the test says run.</summary>
internal sealed class FakeGameProbe : IGameProcessProbe
{
	public List<string> Running { get; } = [];

	public IReadOnlyList<string> FindRunning(string folder)
		=> [.. Running];
}

/// <summary>The shortcuts without a file or a keyboard: the default texts, and the shortcut table that records each time it was opened.</summary>
internal sealed class InMemoryShortcutBindings : IShortcutTexts, IShortcutEditor
{
	public event EventHandler? Changed
	{
		add { }
		remove { }
	}

	/// <summary>The owner of each opening of the shortcut table, in order.</summary>
	public List<INotifyPropertyChanged> Opened { get; } = [];

	public string Get(string commandId)
		=> ShellShortcuts.GetDefaultText(commandId);

	public Task ShowAsync(INotifyPropertyChanged owner)
	{
		Opened.Add(owner);

		return Task.CompletedTask;
	}
}

/// <summary>Notes who asked for the dialog of the extensions.</summary>
internal sealed class FakeExtensionsEditor : IExtensionsEditor
{
	/// <summary>The owner of each opening of the dialog, in order.</summary>
	public List<INotifyPropertyChanged> Opened { get; } = [];

	public Task ShowAsync(INotifyPropertyChanged owner)
	{
		Opened.Add(owner);

		return Task.CompletedTask;
	}
}

/// <summary>A launcher update that the test controls: it reports the status that the test sets, and may wait for the test.</summary>
internal sealed class FakeLauncherUpdater : ILauncherUpdater
{
	public LauncherUpdateResult Result { get; set; } = new(LauncherUpdateStatus.NotManaged);

	public List<string> Checked { get; } = [];

	public Task<LauncherUpdateResult> UpdateAsync(Project project, CancellationToken cancellationToken = default)
	{
		Checked.Add(project.Name);

		return Task.FromResult(Result);
	}
}

/// <summary>A clock that a test sets: the time, in the time zone UTC, so that the days of the start page groups do not depend on the computer of the test.</summary>
internal sealed class FakeClock : TimeProvider
{
	public DateTimeOffset Now { get; set; } = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

	public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

	public override DateTimeOffset GetUtcNow()
		=> Now;
}

/// <summary>A clock whose timers a test fires by hand: it keeps the callback and the due time of each timer that was created.</summary>
internal sealed class ManualTimer : TimeProvider
{
	private readonly List<(TimerCallback Callback, object? State)> _timers = [];
	private readonly object _gate = new();

	public TimeSpan DueTime { get; private set; }

	/// <summary>How many timers were created: a wait that a test fires is followed by the next wait of the code under test.</summary>
	public int Created
	{
		get
		{
			lock (_gate)
				return _timers.Count;
		}
	}

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		lock (_gate)
		{
			DueTime = dueTime;
			_timers.Add((callback, state));
		}

		return new NullTimer();
	}

	public void Fire(int index)
	{
		(TimerCallback Callback, object? State) timer;

		lock (_gate)
			timer = _timers[index];

		timer.Callback(timer.State);
	}

	private sealed class NullTimer : ITimer
	{
		public bool Change(TimeSpan dueTime, TimeSpan period)
			=> true;

		public void Dispose()
		{ }

		public ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;
	}
}

/// <summary>A remote source of engine packages that a test switches on and off, and fills with the packages that it offers.</summary>
internal sealed class FakeRemoteSource : TombIDE.Core.EnginePackages.IEnginePackageSource
{
	public string Name => "Remote";

	public bool Online { get; set; }

	public List<TombIDE.Core.EnginePackages.EnginePackage> Offers { get; } = [];

	public int ListCalls { get; private set; }

	public int Acquired { get; private set; }

	public Task<IReadOnlyList<TombIDE.Core.EnginePackages.EnginePackage>> ListAsync(CancellationToken cancellationToken = default)
	{
		ListCalls++;

		if (!Online)
			throw new TombIDE.Core.EnginePackages.PackageException(TombIDE.Core.EnginePackages.PackageProblem.SourceUnavailable, null, "The test source is offline.");

		return Task.FromResult<IReadOnlyList<TombIDE.Core.EnginePackages.EnginePackage>>([.. Offers]);
	}

	public Task<string> AcquireAsync(TombIDE.Core.EnginePackages.EnginePackage package, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
	{
		Acquired++;
		progress?.Report(1.0);

		return Task.FromResult(package.FilePath);
	}
}

/// <summary>Keeps the text that the page put on the clipboard.</summary>
internal sealed class FakeTextClipboard : ITextClipboard
{
	public List<string> Texts { get; } = [];

	public void SetText(string text)
		=> Texts.Add(text);
}

/// <summary>An updater that answers as the test says and records what the shell asked of it; by default the IDE does not run from an install.</summary>
internal sealed class FakeAppUpdater : IAppUpdater
{
	public AppUpdateCheck Check { get; set; } = new(AppUpdateState.NotInstalled, null, null, "stable", null);

	public IReadOnlyList<string> StillOpen { get; set; } = [];

	public Exception? CheckFailure { get; set; }

	public Exception? DownloadFailure { get; set; }

	public int Downloaded { get; private set; }

	public int OthersAsked { get; private set; }

	public int Applied { get; private set; }

	/// <summary>How many checks reached the updater.</summary>
	public int Checks { get; private set; }

	/// <summary>When set, a check does not answer until the test completes it, so that the test can start another check while this one runs.</summary>
	public TaskCompletionSource<AppUpdateCheck>? PendingCheck { get; set; }

	public Task<AppUpdateCheck> CheckAsync(CancellationToken cancellationToken = default)
	{
		Checks++;

		if (PendingCheck is not null)
			return PendingCheck.Task;

		return CheckFailure is null ? Task.FromResult(Check) : Task.FromException<AppUpdateCheck>(CheckFailure);
	}

	public Task DownloadAsync(CancellationToken cancellationToken = default)
	{
		if (DownloadFailure is not null)
			return Task.FromException(DownloadFailure);

		Downloaded++;

		return Task.CompletedTask;
	}

	public Task<IReadOnlyList<string>> CloseOtherToolsAsync(CancellationToken cancellationToken = default)
	{
		OthersAsked++;

		return Task.FromResult(StillOpen);
	}

	public void ApplyOnExit()
		=> Applied++;
}

/// <summary>
/// An importer that changes the file of the user and then ends with an exception.
/// </summary>
internal sealed class EndingImporter(Exception ending) : ILevelImporter
{
	public Task<LevelImportResult> ImportAsync(Project project, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
		=> ImportAsync(() => project, request, progress, cancellationToken);

	public Task<LevelImportResult> ImportAsync(Func<Project> currentProject, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
	{
		progress?.Report(new LevelImportProgress(1, 1, request.SourcePrj2File) { WasUpdated = true });

		return Task.FromException<LevelImportResult>(ending);
	}
}
