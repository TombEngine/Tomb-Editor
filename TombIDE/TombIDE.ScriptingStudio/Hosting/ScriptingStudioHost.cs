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
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Workbench.Palette;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The studio of one project: owns the project's service scope and the WPF content, which it shows in an <see cref="ElementHost"/> of a WinForms host form or as the child of a
/// WPF container.
/// </summary>
/// <remarks>
/// <para>
/// Everything here runs on the UI thread of the host. Nothing waits on a task: <see cref="RequestCloseAsync"/> and <see cref="StopAsync"/> are awaited by the host's async event
/// handlers (plan T40).
/// </para>
/// <para>
/// The studio runs from <see cref="Start"/> to <see cref="StopAsync"/> and is shown while it is mounted. Mounting is symmetric: <see cref="Unmount"/> releases what the mount made (the
/// <see cref="ElementHost"/>, the child of the container, the owner of the dialogs that the mount registered) and keeps the content and the services, so the next <c>Mount</c>, into the
/// same container or another one, shows the same documents.
/// </para>
/// </remarks>
internal sealed class ScriptingStudioHost : IScriptingStudioHost
{
	private readonly AsyncServiceScope _scope;
	private readonly ProjectScope _projectScope;

	/// <summary>
	/// The longest that <see cref="StopAsync"/> waits for the startup steps after it told them to stop (phase 10 part A review, shutdown): a step that ignores its token, or a machine that
	/// is starved, must not hold the close for ever.
	/// </summary>
	internal static readonly TimeSpan DefaultStartupStopLimit = TimeSpan.FromSeconds(10);

	private readonly CancellationTokenSource _startupCancellation = new();

	private ILogger? _logger;
	private volatile string? _runningStep;
	private ElementHost? _elementHost;
	private System.Windows.Forms.Control? _container;
	private Decorator? _decorator;
	private bool _isStarted;
	private bool _stopped;
	private FrameworkElement? _themedRoot;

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

	/// <summary>
	/// Gets the task of the startup steps, which <see cref="Start"/> starts and does not wait for; <see cref="Task.CompletedTask"/> before the studio is started.
	/// </summary>
	public Task Startup { get; private set; } = Task.CompletedTask;

	/// <inheritdoc/>
	public event EventHandler? ExternalContentChanged;

	/// <summary>
	/// Gets or sets how long <see cref="StopAsync"/> waits for the startup steps; the tests shorten it.
	/// </summary>
	internal TimeSpan StartupStopLimit { get; set; } = DefaultStartupStopLimit;

	/// <summary>
	/// Gets the services of the scope of the project, for the tests that look into a running studio.
	/// </summary>
	internal IServiceProvider Services => _scope.ServiceProvider;

	private ILogger Logger
		=> _logger ??= _scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger<ScriptingStudioHost>() ?? (ILogger)NullLogger.Instance;

	/// <inheritdoc/>
	public IScriptingStudioRequests Requests => _scope.ServiceProvider.GetRequiredService<ScriptRequestRouter>();

	/// <inheritdoc/>
	public bool IsMounted => _elementHost is not null || _decorator is not null;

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
	}

	/// <inheritdoc/>
	public void Mount(System.Windows.Forms.Control hostContainer, Form ownerForm)
	{
		ArgumentNullException.ThrowIfNull(hostContainer);
		ArgumentNullException.ThrowIfNull(ownerForm);
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (IsMounted)
			throw new InvalidOperationException("The studio is already mounted.");

		_projectScope.SetOwner(ownerForm.Handle);

		_elementHost = new StableElementHost { Dock = DockStyle.Fill };
		_container = hostContainer;
		hostContainer.Controls.Add(_elementHost);

		ShowContent();

		Start();
	}

	/// <inheritdoc/>
	public void Mount(Decorator hostContainer, Window ownerWindow)
	{
		ArgumentNullException.ThrowIfNull(hostContainer);
		ArgumentNullException.ThrowIfNull(ownerWindow);
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (_elementHost is not null)
			throw new InvalidOperationException("The studio is mounted into a WinForms container; unmount it first.");

		if (ReferenceEquals(_decorator, hostContainer))
			return;

		// A studio that is mounted elsewhere leaves that container first: the view of the old place may not have said that it went away yet.
		ReleaseDecorator();

		// The window is the host's to make the owner of the dialogs of the process (the studios of several projects share it), so only the handle is recorded here.
		_projectScope.SetOwner(ownerWindow.EnsureNativeWindow().Handle, registerAsDialogOwner: false);

		_decorator = hostContainer;

		ShowContent();

		Start();
	}

	/// <inheritdoc/>
	public void Unmount()
	{
		if (!IsMounted)
			return;

		ReleaseElementHost();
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

		return new StudioTextEditor(_scope.ServiceProvider.GetRequiredService<EditorSettingsService>());
	}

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

		// The dialogs that are shown from now on have no owner, as the form is going.
		_projectScope.ClearOwner();

		// The workbench window owns the docking and the key hooks, so it goes before the scope that holds its services.
		(_projectScope.Content as IDisposable)?.Dispose();

		if (_themedRoot is not null)
		{
			HostedThemeRoots.Unregister(_themedRoot);
			_themedRoot = null;
		}

		ReleaseElementHost();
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

		if (_elementHost is not null)
			_elementHost.Child = content;
		else if (_decorator is not null)
			_decorator.Child = content;
	}

	// The WinForms host goes with its container; the content stays alive for the next mount.
	private void ReleaseElementHost()
	{
		if (_elementHost is null)
			return;

		_container?.Controls.Remove(_elementHost);

		// A container that was disposed before the studio stopped has disposed the host with it.
		if (!_elementHost.IsDisposed)
		{
			_elementHost.Child = null;
			_elementHost.Dispose();
		}

		_elementHost = null;
		_container = null;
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
		if (_projectScope.Content is not { } content)
			return;

		// No window is above the content of a WinForms host, so the palette and the colours of the editors reach it through the registration only; a WPF host has its window, and the
		// registration does no harm there.
		if (content is FrameworkElement root)
		{
			// A new content replaces the old one, which no longer follows the theme (a registered root that is still alive would be refreshed for as long as it lives).
			if (_themedRoot is not null && !ReferenceEquals(_themedRoot, root))
				HostedThemeRoots.Unregister(_themedRoot);

			HostedThemeRoots.Register(root);
			HostedThemeRoots.Refresh(root);
			_themedRoot = root;
		}

		if (IsMounted)
			ShowContent();
	}

	private void OnExitRequested(object? sender, EventArgs e)
		=> ExitRequested?.Invoke(this, e);

	private void OnExternalContentChanged(object? sender, EventArgs e)
		=> ExternalContentChanged?.Invoke(this, e);
}
