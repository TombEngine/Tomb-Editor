using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.Windowing.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.Building;
using TombLib.Workbench.Palette;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The studio of one project: owns the project's service scope and the WPF content, which it shows as the child of a WPF container of the host window.
/// </summary>
/// <remarks>
/// <para>
/// Everything here runs on the UI thread of the host. Nothing waits on a task: <see cref="RequestCloseAsync"/> and <see cref="StopAsync"/> are awaited by the host's async event
/// handlers.
/// </para>
/// <para>
/// The studio runs from <see cref="Start"/> to <see cref="StopAsync"/> and is shown while it is mounted. Mounting is symmetric: <see cref="Unmount"/> releases what the mount made (the
/// child of the container and the handle of the owner window that the mount recorded) and keeps the content and the services, so the next <c>Mount</c>, into the same container or another one,
/// shows the same documents.
/// </para>
/// </remarks>
internal sealed class ScriptingStudioHost : IScriptingStudioHost
{
	private readonly AsyncServiceScope _scope;
	private readonly ProjectScope _projectScope;

	/// <summary>
	/// The longest that <see cref="StopAsync"/> waits for the startup steps after it told them to stop: a step that ignores its token, or a machine that
	/// is starved, must not hold the close for ever.
	/// </summary>
	internal static readonly TimeSpan DefaultStartupStopLimit = TimeSpan.FromSeconds(10);

	private readonly CancellationTokenSource _startupCancellation = new();

	private ILogger? _logger;
	private volatile string? _runningStep;
	private Decorator? _decorator;
	private bool _isStarted;
	private bool _stopped;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptingStudioHost"/> class.
	/// </summary>
	/// <param name="scope">The service scope of the project, owned by the host from now on.</param>
	public ScriptingStudioHost(AsyncServiceScope scope)
	{
		_scope = scope;
		_projectScope = scope.ServiceProvider.GetRequiredService<ProjectScope>();
		_projectScope.ExitRequested += OnExitRequested;
		_projectScope.ExternalContentChanged += OnExternalContentChanged;
		_projectScope.ContentChanged += OnContentChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? ExitRequested;

	/// <inheritdoc/>
	public event EventHandler? Started;

	/// <inheritdoc/>
	public event EventHandler<StudioEditorMenuEventArgs>? EditorMenuOpening;

	/// <inheritdoc/>
	public event EventHandler<StudioScriptBuiltEventArgs>? ScriptBuilt;

	/// <inheritdoc/>
	public bool HasStarted => _isStarted && !_stopped && Startup.IsCompletedSuccessfully;

	/// <summary>
	/// Gets the task of the startup steps, which <see cref="Start"/> starts and does not wait for; <see cref="Task.CompletedTask"/> before the studio is started.
	/// </summary>
	public Task Startup { get; private set; } = Task.CompletedTask;

	/// <inheritdoc/>
	public event EventHandler? ExternalContentChanged;

	/// <inheritdoc/>
	public event EventHandler? EditorFontChanged
	{
		add => LiveEditorSettings.Changed += value;
		remove => LiveEditorSettings.Changed -= value;
	}

	/// <inheritdoc/>
	public StudioEditorFont EditorFont => new(LiveEditorSettings.Current.FontFamily, LiveEditorSettings.Current.FontSize);

	/// <summary>
	/// Gets or sets how long <see cref="StopAsync"/> waits for the startup steps; the tests shorten it.
	/// </summary>
	internal TimeSpan StartupStopLimit { get; set; } = DefaultStartupStopLimit;

	/// <summary>
	/// Gets the services of the scope of the project, for the tests that look into a running studio.
	/// </summary>
	internal IServiceProvider Services => _scope.ServiceProvider;

	private EditorSettingsService LiveEditorSettings => _scope.ServiceProvider.GetRequiredService<EditorSettingsService>();

	private ILogger Logger
		=> _logger ??= _scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger<ScriptingStudioHost>() ?? (ILogger)NullLogger.Instance;

	/// <inheritdoc/>
	public IScriptingStudioRequests Requests => _scope.ServiceProvider.GetRequiredService<ScriptRequestRouter>();

	/// <inheritdoc/>
	public IStudioScripts Scripts => _scope.ServiceProvider.GetRequiredService<StudioScripts>();

	/// <inheritdoc/>
	public IStudioProblems Problems => _scope.ServiceProvider.GetRequiredService<StudioProblems>();

	/// <inheritdoc/>
	public IStudioPanes Panes => _scope.ServiceProvider.GetRequiredService<ExtensionPanes>();

	/// <inheritdoc/>
	public bool IsMounted => _decorator is not null;

	/// <inheritdoc/>
	public IReadOnlyList<QuickPickMode> QuickPickModes
		=> _isStarted && !_stopped && _projectScope.ShellLink is not null ? _scope.ServiceProvider.GetRequiredService<PaletteHost>().GetModes() : [];

	/// <inheritdoc/>
	public void AttachShell(IScriptingStudioShellLink link)
	{
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (_isStarted)
			throw new InvalidOperationException("The studio has started, and builds its window for the host that it had then. Attach the shell before it starts.");

		_projectScope.AttachShell(link);
	}

	/// <inheritdoc/>
	public void CommitPlace()
	{
		if (_isStarted && !_stopped && _projectScope.ShellLink is not null)
			_scope.ServiceProvider.GetRequiredService<StudioPlaces>().ReportNow();
	}

	/// <inheritdoc/>
	public async Task<StudioPlace?> ShowPlaceAsync(StudioPlace place, CancellationToken cancellationToken = default)
	{
		if (_stopped || _projectScope.ShellLink is null)
			return null;

		Start();

		await Startup.WaitAsync(cancellationToken).ConfigureAwait(true);

		return _stopped ? null : await _scope.ServiceProvider.GetRequiredService<StudioPlaces>().ShowAsync(place, cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Start()
	{
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (_isStarted)
			return;

		_isStarted = true;

		Logger.LogDebug("Starting the studio of {Project}: engine {Engine}, script profile {Profile}.", _projectScope.Source.DisplayName, _projectScope.Source.EngineId, _projectScope.Source.ScriptProfileId);

		Startup = RunStartupStepsAsync();

		_projectScope.SetStartup(Startup);

		_ = TellStartedAsync();
	}

	/// <inheritdoc/>
	public async Task<bool> StartAndWaitAsync(CancellationToken cancellationToken = default)
	{
		if (_stopped)
			return false;

		Start();

		await Startup.WaitAsync(cancellationToken).ConfigureAwait(true);

		return !_stopped;
	}

	/// <inheritdoc/>
	public void Mount(Decorator hostContainer, Window ownerWindow)
	{
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (ReferenceEquals(_decorator, hostContainer))
			return;

		// A studio that is mounted elsewhere leaves that container first: the view of the old place may not have said that it went away yet.
		ReleaseDecorator();

		// The window is the host's to make the owner of the dialogs of the process (the studios of several projects share it), so only the handle is recorded here.
		_projectScope.SetOwner(ownerWindow.EnsureNativeWindow().Handle);

		_decorator = hostContainer;

		ShowContent();

		Start();
	}

	/// <inheritdoc/>
	public void Unmount()
	{
		if (!IsMounted)
			return;

		ReleaseDecorator();

		_projectScope.ClearOwner();
	}

	/// <inheritdoc/>
	public async Task<IStudioTextEditor> CreateTextEditorAsync(CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_stopped, this);

		Start();

		// The settings are read by the startup steps; an editor that is made before then would have the defaults.
		try
		{
			await Startup.WaitAsync(cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// A studio whose startup failed has its own message; the editor takes the settings that are there.
			Logger.LogWarning(exception, "The startup of the studio of {Project} failed before a text editor was made.", _projectScope.Source.DisplayName);
		}

		ObjectDisposedException.ThrowIf(_stopped, this);

		return new StudioTextEditor(LiveEditorSettings);
	}

	/// <inheritdoc/>
	public async Task<ScriptBuildReport> BuildScriptAsync(CancellationToken cancellationToken = default)
	{
		// The builders read the settings and the documents that the startup steps load.
		if (!await StartAndWaitAsync(cancellationToken).ConfigureAwait(true))
			return new ScriptBuildReport(ScriptBuildOutcome.NotRun, [], TimeSpan.Zero);

		BuildService build = _scope.ServiceProvider.GetRequiredService<BuildService>();

		if (!build.HasBuilders)
			return new ScriptBuildReport(ScriptBuildOutcome.NoBuilder, [], TimeSpan.Zero);

		BuildOutcome? outcome = await build.BuildAsync(cancellationToken, ScriptBuildTrigger.Program).ConfigureAwait(true);

		if (outcome is null)
			return new ScriptBuildReport(ScriptBuildOutcome.NotRun, [], TimeSpan.Zero);

		return Report(outcome);
	}

	private static ScriptBuildReport Report(BuildOutcome outcome)
		=> new(outcome.Succeeded ? ScriptBuildOutcome.Succeeded : ScriptBuildOutcome.Failed, outcome.Problems, outcome.Duration);

	/// <inheritdoc/>
	public bool HasUnsavedWork
		=> !_stopped && _scope.ServiceProvider.GetServices<IStudioUnsavedWorkSource>().Any(static source => source.HasUnsavedWork);

	/// <inheritdoc/>
	public Task<bool> RequestCloseAsync()
		=> _stopped ? Task.FromResult(true) : _scope.ServiceProvider.GetRequiredService<StudioCloseCoordinator>().CanCloseAsync(CancellationToken.None);

	/// <inheritdoc/>
	public async Task StopAsync()
	{
		if (_stopped)
			return;

		_stopped = true;
		_projectScope.ExitRequested -= OnExitRequested;
		_projectScope.ContentChanged -= OnContentChanged;

		// A studio that never started has nothing to remember: its stop steps would write an empty session over the one of the project.
		if (_isStarted)
		{
			// The startup steps use services of the scope: they are told to stop and awaited, for a limited time, before the scope goes.
			await _startupCancellation.CancelAsync().ConfigureAwait(true);
			await WaitForStartupAsync().ConfigureAwait(true);

			// What the studio remembers is saved while the window and the services are alive.
			await RunStopStepsAsync().ConfigureAwait(true);
		}

		_projectScope.ExternalContentChanged -= OnExternalContentChanged;

		// The windows that the studio opens from now on have no owner of their own, as the window is going.
		_projectScope.ClearOwner();

		// The workbench window owns the docking and the key hooks, so it goes before the scope that holds its services.
		(_projectScope.Content as IDisposable)?.Dispose();

		ReleaseDecorator();

		await _scope.DisposeAsync().ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void NotifyMainWindowFocusChanged(bool isFocused)
	{
		if (!_stopped)
			_projectScope.NotifyMainWindowFocusChanged(isFocused);
	}

	/// <inheritdoc/>
	public void NotifyHostTabActivated()
	{
		if (!_stopped)
			_projectScope.NotifyHostTabActivated();
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
		=> await StopAsync().ConfigureAwait(true);

	// Puts the content in the container: the workbench once it is built, the placeholder until then.
	private void ShowContent()
	{
		UIElement content = _projectScope.Content ?? _scope.ServiceProvider.GetRequiredService<StudioPlaceholderView>();

		if (_decorator is not null)
			_decorator.Child = content;
	}

	// The WPF container lets go of its child, so that the content can be the child of the next one.
	private void ReleaseDecorator()
	{
		if (_decorator is null)
			return;

		_decorator.Child = null;
		_decorator = null;
	}

	// Waits for the startup steps to end after they were told to stop. A step that is still running when the limit passes is named in a warning, and the stop goes on without it: the
	// process ends right after, and what a step does late is logged. The stop steps (which write the session and the drafts) are not bounded.
	private async Task WaitForStartupAsync()
	{
		if (Startup.IsCompleted)
		{
			await ObserveAsync(Startup).ConfigureAwait(true);

			return;
		}

		var clock = Stopwatch.StartNew();
		Task finished = await Task.WhenAny(Startup, Task.Delay(StartupStopLimit)).ConfigureAwait(true);

		if (finished == Startup)
		{
			await ObserveAsync(Startup).ConfigureAwait(true);

			return;
		}

		string step = _runningStep ?? "(none)";

		Logger.LogWarning("The startup step {Step} was still running {Seconds:F1} s after the studio was told to stop, so the stop goes on without it.", step, clock.Elapsed.TotalSeconds);

		// What the step does after this is logged and never thrown at the caller.
		_ = Startup.ContinueWith(
			task => Logger.LogWarning(task.Exception, "The startup step {Step} that the stop did not wait for ended with an error.", step),
			CancellationToken.None,
			TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
			TaskScheduler.Default);
	}

	private async Task ObserveAsync(Task startup)
	{
		try
		{
			await startup.ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			Logger.LogError(exception, "The startup of the studio ended with an error.");
		}
	}

	private async Task RunStartupStepsAsync()
	{
		ILogger logger = Logger;

		foreach (IStudioStartupStep step in StudioSteps.Order(_scope.ServiceProvider.GetServices<IStudioStartupStep>()))
		{
			string name = step.GetType().Name;
			var clock = Stopwatch.StartNew();

			_runningStep = name;

			try
			{
				await step.StartAsync(_startupCancellation.Token).ConfigureAwait(true);
			}
			catch (OperationCanceledException) when (_startupCancellation.IsCancellationRequested)
			{
				logger.LogDebug("The startup step {Step} was canceled after {Milliseconds} ms.", name, clock.ElapsedMilliseconds);

				return;
			}
			catch (Exception exception)
			{
				// One failing step must not leave the studio half started; the next steps run.
				logger.LogError(exception, "The startup step {Step} failed.", name);
			}
			finally
			{
				_runningStep = null;
			}

			logger.LogDebug("The startup step {Step} took {Milliseconds} ms.", name, clock.ElapsedMilliseconds);
		}
	}

	private async Task TellStartedAsync()
	{
		await ObserveAsync(Startup).ConfigureAwait(true);

		if (!HasStarted)
			return;

		// A studio that was put together without its editors or its builders has nothing to tell of them.
		if (_scope.ServiceProvider.GetService<EditorContextMenus>() is { } menus)
			menus.Opening += (_, e) => EditorMenuOpening?.Invoke(this, e);

		if (_scope.ServiceProvider.GetService<BuildService>() is { } builds)
			builds.Finished += (_, e) => ScriptBuilt?.Invoke(this, new StudioScriptBuiltEventArgs(Report(e.Outcome), e.Outcome.Trigger == ScriptBuildTrigger.Save));

		Started?.Invoke(this, EventArgs.Empty);
	}

	private async Task RunStopStepsAsync()
	{
		ILogger logger = Logger;

		foreach (IStudioStopStep step in StudioSteps.Order(_scope.ServiceProvider.GetServices<IStudioStopStep>()))
		{
			var clock = Stopwatch.StartNew();

			try
			{
				await step.StopAsync(CancellationToken.None).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				// A failing save must not keep the application from closing; the next steps still run.
				logger.LogError(exception, "The stop step {Step} failed.", step.GetType().Name);
			}

			logger.LogDebug("The stop step {Step} took {Milliseconds} ms.", step.GetType().Name, clock.ElapsedMilliseconds);
		}
	}

	private void OnContentChanged(object? sender, EventArgs e)
	{
		if (IsMounted)
			ShowContent();
	}

	private void OnExitRequested(object? sender, EventArgs e)
		=> ExitRequested?.Invoke(this, e);

	private void OnExternalContentChanged(object? sender, EventArgs e)
		=> ExternalContentChanged?.Invoke(this, e);
}
