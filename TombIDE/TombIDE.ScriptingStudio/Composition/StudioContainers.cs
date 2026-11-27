using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Workbench.Layouts;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Makes the service container of the studio of one project and owns the few services that the studios of all projects share (plan step 8.1): the host that opens several projects at once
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
/// The key bindings are not shared: a shortcut that the user changes in one studio is read by the studio of another project the next time it starts.
/// </para>
/// </remarks>
public sealed class StudioContainers : IAsyncDisposable
{
	private readonly Action<IServiceCollection> _configure;
	private readonly ServiceProvider _user;
	private readonly AccountRoutedSettingsStore _settings;
	private readonly NamedLayoutStore _layouts;

	/// <summary>
	/// Creates the container of the shared services. Call it on the UI thread.
	/// </summary>
	/// <param name="configure">
	/// Registers what the host gives every studio: the localization service, the UI dispatcher, the logging, and the options that name the files (<c>StudioSettingsOptions</c>,
	/// <c>StudioWorkbenchOptions</c>, <c>StudioDocumentOptions</c>, <c>StudioDockOptions</c>). It runs for each container.
	/// </param>
	public StudioContainers(Action<IServiceCollection> configure)
	{
		ArgumentNullException.ThrowIfNull(configure);

		_configure = configure;
		_user = Build(shareUserServices: false);
		_settings = _user.GetRequiredService<AccountRoutedSettingsStore>();
		_layouts = _user.GetRequiredService<NamedLayoutStore>();
	}

	/// <summary>
	/// Makes the container of the studio of one project. Call it on the UI thread.
	/// </summary>
	/// <returns>The container, which the caller disposes after the studio it made has stopped.</returns>
	public StudioContainer Create()
	{
		ServiceProvider provider = Build(shareUserServices: true);

		return new StudioContainer(provider, provider.GetRequiredService<IScriptingStudioHostFactory>());
	}

	/// <summary>
	/// Ends the shared services: the settings stores end and the named layouts reach the disk.
	/// </summary>
	/// <returns>A task that is complete when the shared services ended.</returns>
	public async ValueTask DisposeAsync()
		=> await _user.DisposeAsync().ConfigureAwait(false);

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

	internal StudioContainer(ServiceProvider provider, IScriptingStudioHostFactory hosts)
	{
		_provider = provider;
		Hosts = hosts;
	}

	/// <summary>Gets the factory that makes the studio host of the project in this container.</summary>
	public IScriptingStudioHostFactory Hosts { get; }

	/// <summary>
	/// Ends the container. Call it after the studio host that it made has stopped.
	/// </summary>
	/// <returns>A task that is complete when the services ended.</returns>
	public async ValueTask DisposeAsync()
		=> await _provider.DisposeAsync().ConfigureAwait(false);
}
