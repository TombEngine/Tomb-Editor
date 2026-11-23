using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using TombIDE.ScriptingStudio.Automation;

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

	private ElementHost? _elementHost;
	private Control? _container;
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
	}

	/// <inheritdoc/>
	public event EventHandler? ExitRequested;

	/// <inheritdoc/>
	public event EventHandler? ExternalContentChanged;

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

		_elementHost = new ElementHost
		{
			Dock = DockStyle.Fill,
			Child = _scope.ServiceProvider.GetRequiredService<StudioPlaceholderView>()
		};

		_container = hostContainer;
		hostContainer.Controls.Add(_elementHost);
	}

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
		_projectScope.ExternalContentChanged -= OnExternalContentChanged;

		if (_elementHost is not null)
		{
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

	private void OnExitRequested(object? sender, EventArgs e)
		=> ExitRequested?.Invoke(this, e);

	private void OnExternalContentChanged(object? sender, EventArgs e)
		=> ExternalContentChanged?.Invoke(this, e);
}
