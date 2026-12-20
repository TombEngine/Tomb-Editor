using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Makes the service container of the studio of one project and owns the few services that the studios of all projects share: the host that opens several projects at once
/// gets a studio of its own for each, in a container of its own.
/// </summary>
/// <remarks>
/// <para>
/// The studio's composition has one command host, one set of key bindings and one palette for a container, and a project registers its commands into the host when it starts, so two
/// projects in one container would register the same command ids twice (the command host refuses that). The unit of isolation is therefore a container for each project, which also makes
/// everything that belongs to a project (the documents, the tabs, the search, the language servers and their processes, the file watcher, the request router, the build, the command
/// handlers that act on the active document) belong to it alone: a language server process starts on the first document of its project that needs it, so a project in which no Lua file
/// was opened starts none, and closing a project ends exactly its own services.
/// </para>
/// <para>
/// What is shared are the settings and the named layouts of the user, because their files are written from the state in memory: two stores over one file would write each other's changes
/// away. They are made once here, given to every container as instances (a container never disposes an instance that it was given) and disposed with this object, which flushes the layouts.
/// The key bindings are not shared, as a set: each studio has its own over the one file. The shortcut table edits the file through the key bindings of the user container
/// (<see cref="GetKeyBindingsAsync"/>), with no project open as well, and then every open studio reads the file again (<see cref="ReloadKeyBindingsAsync"/>).
/// </para>
/// </remarks>
public sealed class StudioContainers : IAsyncDisposable
{
	private readonly Action<IServiceCollection> _configure;
	private readonly ServiceProvider _user;
	private readonly AccountRoutedSettingsStore _settings;
	private readonly NamedLayoutStore _layouts;
	private readonly SettingsService _userSettings;
	private readonly List<StudioContainer> _open = [];
	private readonly object _gate = new();

	/// <summary>
	/// Creates the container of the shared services. Call it on the UI thread.
	/// </summary>
	/// <param name="configure">
	/// Registers what the host gives every studio: the localization service, the UI dispatcher, the logging, and the options that name the files (<c>StudioSettingsOptions</c>,
	/// <c>StudioWorkbenchOptions</c>, <c>StudioDocumentOptions</c>). It runs for each container.
	/// </param>
	public StudioContainers(Action<IServiceCollection> configure)
	{
		_configure = configure;
		_user = Build(shareUserServices: false);
		_settings = _user.GetRequiredService<AccountRoutedSettingsStore>();
		_layouts = _user.GetRequiredService<NamedLayoutStore>();
		_userSettings = new SettingsService(
			_user.GetRequiredService<ISettingsRegistry>(),
			_settings,
			projectStore: null,
			_user.GetRequiredService<ILoggerFactory>().CreateLogger<SettingsService>(),
			_user.GetService<IUiDispatcher>() is { } dispatcher ? StudioSettingsServiceCollectionExtensions.CreatePost(dispatcher) : null);
	}

	/// <summary>
	/// Gets the settings of the user that belong to no project: the user scope over the stores that every studio shares, so a change that the Options window of any studio writes is seen here.
	/// The bridge of the shell reads the switch and the permissions of the agent bridges here (<see cref="Agent.AgentSettings"/>), with no project open as well; call
	/// <see cref="ISettings.ReloadAsync"/> once before the values are read, because nothing reads the files before the first studio starts.
	/// </summary>
	public ISettings UserSettings => _userSettings;

	/// <summary>
	/// Makes the container of the studio of one project. Call it on the UI thread.
	/// </summary>
	/// <returns>The container, which the caller disposes after the studio it made has stopped.</returns>
	public StudioContainer Create()
	{
		ServiceProvider provider = Build(shareUserServices: true);
		var container = new StudioContainer(provider, provider.GetRequiredService<IScriptingStudioHostFactory>(), Forget);

		lock (_gate)
			_open.Add(container);

		return container;
	}

	/// <summary>
	/// Gets the key bindings of the Scripting Studio that belong to no studio: the ones of the container of the shared services, over the same file. The shortcut table edits them, with no
	/// project open as well; their command host has no command, which the editing does not need (it only dispatches keys).
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the file.</param>
	/// <returns>The key bindings.</returns>
	public Task<WorkbenchKeyBindings> GetKeyBindingsAsync(CancellationToken cancellationToken)
		=> _user.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync(cancellationToken);

	/// <summary>
	/// Makes every open studio read the file of the key bindings again, after the shortcut table wrote it. A studio that closes meanwhile is skipped.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the reads.</param>
	/// <returns>A task that ends when every open studio has the keys of the file.</returns>
	public async Task ReloadKeyBindingsAsync(CancellationToken cancellationToken)
	{
		StudioContainer[] open;

		lock (_gate)
			open = [.. _open];

		foreach (StudioContainer container in open)
			await container.ReloadKeyBindingsAsync(cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Ends the shared services: the settings stores end and the named layouts reach the disk.
	/// </summary>
	/// <returns>A task that is complete when the shared services ended.</returns>
	public async ValueTask DisposeAsync()
	{
		_userSettings.Dispose();

		await _user.DisposeAsync().ConfigureAwait(false);
	}

	private void Forget(StudioContainer container)
	{
		lock (_gate)
			_ = _open.Remove(container);
	}

	private ServiceProvider Build(bool shareUserServices)
	{
		var services = new ServiceCollection();

		_configure(services);

		_ = services.AddScriptingStudio();

		if (shareUserServices)
		{
			services.Replace(ServiceDescriptor.Singleton(_settings));
			services.Replace(ServiceDescriptor.Singleton(_layouts));
		}

		return services.BuildServiceProvider();
	}
}

/// <summary>
/// The service container of the studio of one project, made by <see cref="StudioContainers"/>.
/// </summary>
public sealed class StudioContainer : IAsyncDisposable
{
	private readonly ServiceProvider _provider;
	private readonly Action<StudioContainer> _closed;

	private volatile bool _isDisposed;

	internal StudioContainer(ServiceProvider provider, IScriptingStudioHostFactory hosts, Action<StudioContainer> closed)
	{
		_provider = provider;
		_closed = closed;
		Hosts = hosts;
	}

	/// <summary>Gets the factory that makes the studio host of the project in this container.</summary>
	public IScriptingStudioHostFactory Hosts { get; }

	/// <summary>
	/// Ends the container. Call it after the studio host that it made has stopped.
	/// </summary>
	/// <returns>A task that is complete when the services ended.</returns>
	public async ValueTask DisposeAsync()
	{
		_isDisposed = true;
		_closed(this);

		await _provider.DisposeAsync().ConfigureAwait(false);
	}

	/// <summary>
	/// Gets the key bindings of the studio of this container.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait for the file.</param>
	/// <returns>The key bindings.</returns>
	internal Task<WorkbenchKeyBindings> GetKeyBindingsAsync(CancellationToken cancellationToken)
		=> _provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync(cancellationToken);

	/// <summary>
	/// Makes the key bindings of the studio read their file again.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>A task that ends when the keys of the file are in force, or at once for a studio that closed.</returns>
	internal async Task ReloadKeyBindingsAsync(CancellationToken cancellationToken)
	{
		// A studio that closes while the table writes has nothing to follow: its container is gone, or going.
		if (_isDisposed)
			return;

		try
		{
			WorkbenchKeyBindings keys = await GetKeyBindingsAsync(cancellationToken).ConfigureAwait(true);

			_ = await keys.ReloadAsync(cancellationToken).ConfigureAwait(true);
		}
		catch (ObjectDisposedException) when (_isDisposed)
		{
			// The studio closed during the read; the keys of a closed studio no longer matter.
		}
	}
}
