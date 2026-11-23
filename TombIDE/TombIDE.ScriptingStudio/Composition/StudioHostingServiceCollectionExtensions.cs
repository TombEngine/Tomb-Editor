using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The hosting slice of the composition root: the host factory and the per-project scope.
/// </summary>
public static class StudioHostingServiceCollectionExtensions
{
	/// <summary>
	/// Registers the host factory, which creates one service scope per opened project, and the services every project scope starts with.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioHosting(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddSingleton<IScriptingStudioHostFactory, ScriptingStudioHostFactory>();

		// The project source is the one thing the host passes in; it reaches the scope through ProjectScope.Initialize.
		services.AddScoped<ProjectScope>();
		services.AddScoped(static provider => provider.GetRequiredService<ProjectScope>().Source);

		services.AddScoped<StudioCloseCoordinator>();
		services.AddScoped<StudioPlaceholderView>();

		return services;
	}
}
