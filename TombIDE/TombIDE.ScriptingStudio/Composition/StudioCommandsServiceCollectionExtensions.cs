using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.ScriptingStudio.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The commands slice of the composition root: the command host of the workbench.
/// </summary>
public static class StudioCommandsServiceCollectionExtensions
{
	/// <summary>
	/// Registers the <c>CommandHost</c> (catalog, runner, operation tracker) of <c>TombLib.Workbench</c>.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// <para>
	/// The host is one per application, and the project scopes use it through handles: a slice that lives for one opened project registers its
	/// commands with <c>CommandHost.Register</c> when its scope starts and disposes the handle with the scope, and it declares its default key
	/// bindings up front through an <c>IKeyBindingContributor</c>. Such a slice is never an <c>ICommandContributor</c>: the contributors are
	/// resolved inside the host's factory, so they are singletons. Singleton slices (the palette, the workbench commands) are contributors.
	/// </para>
	/// <para>
	/// The host runs its handlers on the <c>IUiDispatcher</c> of the container, which <c>AddScriptingStudio</c> registers; no handler may
	/// assume it runs on the UI thread.
	/// </para>
	/// </remarks>
	public static IServiceCollection AddStudioCommands(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		return services.AddWorkbenchCommands(provider => new CommandHostOptions { Dispatcher = provider.GetService<IUiDispatcher>(), GetAccessKey = StudioAccessKeys.Of, GetIcon = StudioCommandIcons.Of, MenuLayout = StudioMenuTable.Layout });
	}
}
