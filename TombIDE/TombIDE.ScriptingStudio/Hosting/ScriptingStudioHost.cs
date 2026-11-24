using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Automation;
using TombLib.WPF;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The studio of one project: owns the project's service scope and the WPF content in an <see cref="ElementHost"/> of the host form.
/// </summary>
/// <remarks>
/// Everything here runs on the UI thread of the host. Nothing waits on a task: <see cref="RequestCloseAsync"/> and
/// <see cref="StopAsync"/> are awaited by the host's async event handlers (plan T40).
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
	private Control? _container;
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
	/// Gets the task of the startup steps, which <see cref="Mount"/> starts and does not wait for; <see cref="Task.CompletedTask"/> before the studio is mounted.
	/// </summary>
	public Task Startup { get; private set; } = Task.CompletedTask;

	/// <inheritdoc/>
	public event EventHandler? ExternalContentChanged;

	/// <summary>
	/// Gets or sets how long <see cref="StopAsync"/> waits for the startup steps; the tests shorten it.
	/// </summary>
	internal TimeSpan StartupStopLimit { get; set; } = DefaultStartupStopLimit;

	private ILogger Logger
		=> _logger ??= _scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger<ScriptingStudioHost>() ?? (ILogger)NullLogger.Instance;

	/// <inheritdoc/>
	public IScriptingStudioRequests Requests => _scope.ServiceProvider.GetRequiredService<ScriptRequestRouter>();

	/// <inheritdoc/>
	public void Mount(Control hostContainer, Form ownerForm)
	{
		ArgumentNullException.ThrowIfNull(hostContainer);
		ArgumentNullException.ThrowIfNull(ownerForm);
		ObjectDisposedException.ThrowIf(_stopped, this);

		if (_elementHost is not null)
			throw new InvalidOperationException("The studio is already mounted.");

		_projectScope.SetOwner(ownerForm.Handle);

		_elementHost = new StableElementHost
		{
			Dock = DockStyle.Fill,
			Child = _scope.ServiceProvider.GetRequiredService<StudioPlaceholderView>()
		};

		_container = hostContainer;
		hostContainer.Controls.Add(_elementHost);

		Startup = RunStartupStepsAsync();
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

		// The startup steps use services of the scope: they are told to stop and awaited, for a limited time, before the scope goes.
		await _startupCancellation.CancelAsync().ConfigureAwait(true);
		await WaitForStartupAsync().ConfigureAwait(true);

		// What the studio remembers is saved while the window and the services are alive.
		await RunStopStepsAsync().ConfigureAwait(true);

		_projectScope.ExternalContentChanged -= OnExternalContentChanged;

		// The dialogs that are shown from now on have no owner, as the form is going.
		DialogOwner.Unregister(_projectScope.OwnerHandle);

		// The workbench window owns the docking and the key hooks, so it goes before the scope that holds its services.
		(_projectScope.Content as IDisposable)?.Dispose();

		if (_elementHost is not null)
		{
			if (_themedRoot is not null)
				HostedThemeRoots.Unregister(_themedRoot);

			_container?.Controls.Remove(_elementHost);
			_elementHost.Child = null;
			_elementHost.Dispose();
			_elementHost = null;
		}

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
		if (_elementHost is null || _projectScope.Content is not { } content)
			return;

		_elementHost.Child = content;

		// No window is above the content, so the palette and the colours of the editors reach it through the registration only.
		if (content is FrameworkElement root)
		{
			// A new content replaces the old one, which no longer follows the theme (a registered root that is still alive would be refreshed for as long as it lives).
			if (_themedRoot is not null && !ReferenceEquals(_themedRoot, root))
				HostedThemeRoots.Unregister(_themedRoot);

			HostedThemeRoots.Register(root);
			HostedThemeRoots.Refresh(root);
			_themedRoot = root;
		}
	}

	private void OnExitRequested(object? sender, EventArgs e)
		=> ExitRequested?.Invoke(this, e);

	private void OnExternalContentChanged(object? sender, EventArgs e)
		=> ExternalContentChanged?.Invoke(this, e);
}
