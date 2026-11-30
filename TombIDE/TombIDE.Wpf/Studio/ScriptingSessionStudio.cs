using Nickelony.Toolkit.Localization;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// The Scripting Studio of one session as the shell sees it (<see cref="ISessionStudio"/>): the studio host of the hosting contract, mounted into the container that the view of the Script mode
/// offers, with the requests of the session mapped to the studio's own (plan step 8.1).
/// </summary>
/// <remarks>
/// The studio stays alive while its view comes and goes. <see cref="Mount"/> puts it into the newest container (it moves from an older one), and <see cref="Unmount"/> takes it out of a container
/// that went away, whichever of the two the view layer calls first.
/// </remarks>
public sealed class ScriptingSessionStudio : ISessionStudio
{
	private readonly ProjectSession _session;
	private readonly IAsyncDisposable _services;
	private readonly IScriptingStudioHost _host;
	private readonly ISessionScriptRequests _requests;
	private readonly IApplicationHost _application;
	private readonly IShellStatus _status;
	private readonly Localizer _text;

	private StudioHostTarget? _mountedInto;
	private bool _isStopped;

	/// <summary>
	/// Creates the studio of a session.
	/// </summary>
	/// <param name="session">The session whose project the studio works on.</param>
	/// <param name="services">The service container of the studio, which ends when the studio stops.</param>
	/// <param name="host">The studio host, made by the container for this session.</param>
	/// <param name="application">The application, which File &gt; Exit of the studio closes.</param>
	/// <param name="status">Where the studio's silent changes are reported.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">The dispatcher of the thread of the studio (the UI thread), which every request of the session runs on.</param>
	public ScriptingSessionStudio(ProjectSession session, IAsyncDisposable services, IScriptingStudioHost host, IApplicationHost application, IShellStatus status, Localizer text, Dispatcher dispatcher)
	{
		_session = session;
		_services = services;
		_host = host;
		_application = application;
		_status = status;
		_text = text;
		_requests = new StudioRequestMapper(host.Requests, dispatcher, file => text.Format("TombIDE.Shell.Game.ChangeReferenceDescription", file));

		host.ExitRequested += OnExitRequested;
		host.ExternalContentChanged += OnExternalContentChanged;
	}

	/// <inheritdoc/>
	public bool HasUnsavedWork => _host.HasUnsavedWork;

	/// <inheritdoc/>
	public ISessionScriptRequests ScriptRequests => _isStopped ? NoScriptRequests.Instance : _requests;

	/// <summary>Gets a value indicating whether the studio is mounted into a container now.</summary>
	public bool IsMounted => _host.IsMounted;

	/// <inheritdoc/>
	public void Start()
	{
		if (!_isStopped)
			_host.Start();
	}

	/// <summary>
	/// Makes a plain text editor in the font and the colours of the editors of this studio, for a place of the shell that is no document of the studio (the README of the Publish page).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the studio.</param>
	/// <returns>The editor, which the caller disposes; <see langword="null"/> when the studio has stopped.</returns>
	public async Task<IStudioTextEditor?> CreateTextEditorAsync(CancellationToken cancellationToken = default)
		=> _isStopped ? null : await _host.CreateTextEditorAsync(cancellationToken);

	/// <inheritdoc/>
	public void Mount(object container)
	{
		if (container is not StudioHostTarget target)
			throw new ArgumentException("The container of the Scripting Studio is a " + nameof(StudioHostTarget) + ".", nameof(container));

		if (_isStopped)
			return;

		_host.Mount(target.Surface, target.Owner);

		_mountedInto = target;

		// The studio came into view: it knows that its place in the window became active.
		_host.NotifyHostTabActivated();
	}

	/// <inheritdoc/>
	public void Unmount(object container)
	{
		if (!ReferenceEquals(_mountedInto, container))
			return;

		_mountedInto = null;

		if (!_isStopped)
			_host.Unmount();
	}

	/// <inheritdoc/>
	public Task<bool> RequestCloseAsync(CancellationToken cancellationToken = default)
		=> _host.RequestCloseAsync();

	/// <inheritdoc/>
	public async Task StopAsync()
	{
		if (_isStopped)
			return;

		_isStopped = true;
		_mountedInto = null;

		_host.ExitRequested -= OnExitRequested;
		_host.ExternalContentChanged -= OnExternalContentChanged;

		await _host.StopAsync().ConfigureAwait(true);

		// The services of this project end with its studio; the settings and the layouts of the user stay with the application.
		await _services.DisposeAsync().ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void NotifyWindowActivated()
		=> _host.NotifyMainWindowFocusChanged(true);

	/// <inheritdoc/>
	public void NotifyWindowDeactivated()
		=> _host.NotifyMainWindowFocusChanged(false);

	// File > Exit of the studio closes the application, which asks every project through the close gate first.
	private void OnExitRequested(object? sender, EventArgs e)
		=> _application.Exit();

	// The studio changed script files that nobody was working in (a level was registered): the Script mode is not on screen, so the status bar says so.
	private void OnExternalContentChanged(object? sender, EventArgs e)
		=> _status.Report(_text.Format("TombIDE.Shell.Studio.ExternalChange", _session.DisplayName));
}
