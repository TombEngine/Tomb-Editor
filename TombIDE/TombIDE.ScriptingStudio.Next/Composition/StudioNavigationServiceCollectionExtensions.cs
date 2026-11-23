using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Navigation;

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

		return services;
	}
}
