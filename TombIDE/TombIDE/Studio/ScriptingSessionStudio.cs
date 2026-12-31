using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.Studio;

/// <summary>
/// The Scripting Studio of one session as the shell sees it (<see cref="ISessionStudio"/>): the studio host of the hosting contract, mounted into the container that the view of the Script mode
/// offers, with the requests of the session mapped to the studio's own.
/// </summary>
/// <remarks>
/// The studio stays alive while its view comes and goes. <see cref="Mount"/> puts it into the newest container (it moves from an older one), and <see cref="Unmount"/> takes it out of a container
/// that went away, whichever of the two the view layer calls first.
/// </remarks>
public sealed class ScriptingSessionStudio : ISessionStudio, IStudioAccess
{
	private readonly ProjectSession _session;
	private readonly IAsyncDisposable _services;
	private readonly IScriptingStudioHost _host;
	private readonly ISessionScriptRequests _requests;
	private readonly IApplicationHost _application;
	private readonly IShellStatus _status;
	private readonly Localizer _text;
	private readonly IMessenger _messenger;

	private StudioHostTarget? _mountedInto;
	private bool _isStopped;
	private int _shows;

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
	/// <param name="openQuickPick">Opens the Quick Pick of the shell with the text that the studio gives (the prefix of a mode and its query).</param>
	/// <param name="messenger">The messenger of the IDE, which the studio tells when it changed script files that nobody was working in.</param>
	public ScriptingSessionStudio(
		ProjectSession session,
		IAsyncDisposable services,
		IScriptingStudioHost host,
		IApplicationHost application,
		IShellStatus status,
		Localizer text,
		Dispatcher dispatcher,
		Action<string> openQuickPick,
		IMessenger messenger)
	{
		_session = session;
		_services = services;
		_host = host;
		_application = application;
		_status = status;
		_text = text;
		_messenger = messenger;
		_requests = new StudioRequestMapper(host.Requests, dispatcher, file => text.Format("TombIDE.Shell.Game.ChangeReferenceDescription", file));

		// The studio makes no palette popup and no Back and Forward of its own: the Quick Pick and the history of the shell are the ones of the application.
		host.AttachShell(new ShellLink(openQuickPick, ReportPlace, RefuseBuild));

		host.ExitRequested += OnExitRequested;
		host.ExternalContentChanged += OnExternalContentChanged;
		host.EditorFontChanged += OnEditorFontChanged;

		EditorFont = ToEditorFont(host.EditorFont);
	}

	/// <inheritdoc/>
	public event EventHandler<StudioPlaceEventArgs>? PlaceChanged;

	/// <inheritdoc/>
	public event EventHandler? EditorFontChanged;

	/// <inheritdoc/>
	public EditorFont EditorFont { get; private set; }

	/// <inheritdoc/>
	public bool HasUnsavedWork => _host.HasUnsavedWork;

	/// <inheritdoc/>
	public IReadOnlyList<QuickPickMode> QuickPickModes => _isStopped ? [] : _host.QuickPickModes;

	/// <inheritdoc/>
	public void CommitPlace()
	{
		if (!_isStopped)
			_host.CommitPlace();
	}

	/// <inheritdoc/>
	public async Task<NavigationLocation?> ShowPlaceAsync(NavigationLocation place, CancellationToken cancellationToken = default)
	{
		if (_isStopped)
			return null;

		// The studio moves while it shows the place (it may have to start first, or open the file): what it reports meanwhile is the place that is being shown, which the history has.
		_shows++;

		try
		{
			StudioPlace? shown = await _host.ShowPlaceAsync(new StudioPlace(place.Document, place.Line, Unwrap(place.Token)), cancellationToken).ConfigureAwait(true);

			return shown is null ? null : ToLocation(shown);
		}
		finally
		{
			_shows--;
		}
	}

	/// <inheritdoc/>
	public ISessionScriptRequests ScriptRequests => _isStopped ? NoScriptRequests.Instance : _requests;

	/// <summary>Gets a value indicating whether the studio is mounted into a container now.</summary>
	public bool IsMounted => _host.IsMounted;

	event EventHandler? IStudioAccess.Started
	{
		add => _host.Started += value;
		remove => _host.Started -= value;
	}

	event EventHandler<StudioEditorMenuEventArgs>? IStudioAccess.EditorMenuOpening
	{
		add => _host.EditorMenuOpening += value;
		remove => _host.EditorMenuOpening -= value;
	}

	event EventHandler<StudioScriptBuiltEventArgs>? IStudioAccess.ScriptBuilt
	{
		add => _host.ScriptBuilt += value;
		remove => _host.ScriptBuilt -= value;
	}

	bool IStudioAccess.HasStarted => !_isStopped && _host.HasStarted;

	IStudioScripts IStudioAccess.Scripts => _host.Scripts;

	IStudioProblems IStudioAccess.Problems => _host.Problems;

	IStudioPanes IStudioAccess.Panes => _host.Panes;

	Task<bool> IStudioAccess.StartAndWaitAsync(CancellationToken cancellationToken)
		=> _isStopped ? Task.FromResult(false) : _host.StartAndWaitAsync(cancellationToken);

	/// <inheritdoc/>
	public void Start()
	{
		if (!_isStopped)
			_host.Start();
	}

	/// <summary>
	/// Makes a plain text editor in the font and the colors of the editors of this studio, for a place of the shell that is no document of the studio (the README of the Publish page).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the studio.</param>
	/// <returns>The editor, which the caller disposes; <see langword="null"/> when the studio has stopped.</returns>
	public async Task<IStudioTextEditor?> CreateTextEditorAsync(CancellationToken cancellationToken = default)
		=> _isStopped ? null : await _host.CreateTextEditorAsync(cancellationToken);

	/// <summary>
	/// Builds the script of the project as the Build command of this studio does, for a part of the shell that is not the studio (an agent of the projects bridge).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the build.</param>
	/// <returns>How the build ended; <see cref="ScriptBuildOutcome.NotRun"/> when the studio has stopped.</returns>
	public Task<ScriptBuildReport> BuildScriptAsync(CancellationToken cancellationToken = default)
		=> _isStopped ? Task.FromResult(new ScriptBuildReport(ScriptBuildOutcome.NotRun, [], TimeSpan.Zero)) : _host.BuildScriptAsync(cancellationToken);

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
		_host.EditorFontChanged -= OnEditorFontChanged;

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

	private static EditorFont ToEditorFont(StudioEditorFont font)
		=> new(font.Family, font.Size);

	private void OnEditorFontChanged(object? sender, EventArgs e)
	{
		EditorFont font = ToEditorFont(_host.EditorFont);

		// Every setting of the editors raises the event.
		if (font == EditorFont)
			return;

		EditorFont = font;

		EditorFontChanged?.Invoke(this, EventArgs.Empty);
	}

	private void ReportPlace(StudioPlace place)
	{
		if (!_isStopped && _shows == 0)
			PlaceChanged?.Invoke(this, new StudioPlaceEventArgs(ToLocation(place)));
	}

	// A page or an agent works in the folders that a build of the script writes into: the build waits until the user or the agent starts it again.
	private string? RefuseBuild()
	{
		SessionBusyRequest request = _messenger.Send(new SessionBusyRequest(_session));

		if (!request.HasReceivedResponse)
			return null;

		string message = _text.Format("TombIDE.Shell.Busy.Message", _session.DisplayName, request.Response);

		_status.Report(message);

		return message;
	}

	// The shell asks the token for the line that the place is at now (the title bar shows "Back to Gameflow.lua:42"); the token of the studio says so through the contract of the host.
	private static NavigationLocation ToLocation(StudioPlace place)
		=> new(place.Document, place.Line, place.Token is IStudioPlaceToken live ? new LiveToken(live) : place.Token);

	private static object? Unwrap(object? token)
		=> token is LiveToken wrapped ? wrapped.Inner : token;

	// File > Exit of the studio closes the application, which asks every project through the close gate first.
	private void OnExitRequested(object? sender, EventArgs e)
		=> _application.Exit();

	// The studio changed script files that nobody was working in (a level was registered): the status bar says so, and the shell draws attention to the Script mode until it is opened.
	private void OnExternalContentChanged(object? sender, EventArgs e)
	{
		_status.Report(_text.Format("TombIDE.Shell.Studio.ExternalChange", _session.DisplayName));

		_ = _messenger.Send(new StudioContentChangedMessage(_session));
	}
}

/// <summary>
/// What the shell gives a studio: its Quick Pick, the place where the studio reports where the user is, and the answer whether a build may start.
/// </summary>
/// <param name="openQuickPick">Opens the Quick Pick of the shell.</param>
/// <param name="reportPlace">Takes a place that the studio reports.</param>
/// <param name="refuseBuild">Refuses a build while the project is busy.</param>
internal sealed class ShellLink(Action<string> openQuickPick, Action<StudioPlace> reportPlace, Func<string?> refuseBuild) : IScriptingStudioShellLink
{
	/// <inheritdoc/>
	public void OpenQuickPick(string text)
		=> openQuickPick(text);

	/// <inheritdoc/>
	public void ReportPlace(StudioPlace place)
		=> reportPlace(place);

	/// <inheritdoc/>
	public string? RefuseBuild()
		=> refuseBuild();
}

/// <summary>
/// The token of a place as the shell keeps it: it tells the line that the place is at now, and holds the token of the studio, which the studio gets back when the place is shown again.
/// </summary>
/// <param name="Inner">The token of the studio.</param>
internal sealed record LiveToken(IStudioPlaceToken Inner) : IPlaceToken
{
	/// <inheritdoc/>
	public int CurrentLine => Inner.CurrentLine;
}
