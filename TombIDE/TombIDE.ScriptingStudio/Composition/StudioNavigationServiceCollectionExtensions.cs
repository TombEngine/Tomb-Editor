using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Navigation;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The navigation slice of the composition root: the navigation service of one project and, later, its history commands.
/// </summary>
public static class StudioNavigationServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the <see cref="INavigationService"/> that every source of a jump uses.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the documents slice. The service is also a startup step that does nothing, so it exists before the first editor opens; register this
	/// slice before the workbench slice, whose steps build the window.
	/// </remarks>
	public static IServiceCollection AddStudioNavigation(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<NavigationService>();
		services.AddScoped<INavigationService>(static provider => provider.GetRequiredService<NavigationService>());
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<NavigationService>());

		// The reference group and the code group of the editor layout; it sets itself as the group policy of the session when it is created.
		services.AddScoped<ReferenceGroupService>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ReferenceGroupService>());

		// The commands of the history, and the keys that they declare up front (the key catalog is fixed when the key bindings are first created).
		services.AddScoped<NavigationCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<NavigationCommands>());
		services.AddKeyBindingContributor<NavigationKeyBindings>();

		// The places that a host with a history of its own keeps (the shell of the new TombIDE): nothing happens in a studio that has no link to a host.
		services.AddScoped<StudioPlaces>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<StudioPlaces>());

		return services;
	}
}
