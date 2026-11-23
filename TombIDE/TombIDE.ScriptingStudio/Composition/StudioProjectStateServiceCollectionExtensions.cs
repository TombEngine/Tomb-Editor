using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.State;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The project state slice of the composition root: the one owner of <c>.tide</c> (plan T46).
/// </summary>
public static class StudioProjectStateServiceCollectionExtensions
{
	/// <summary>
	/// Registers the <c>ProjectStateService</c> of the project scope.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the hosting slice. Slices that persist per-project state (tabs, layout, bookmarks, explorer expansion) and the project settings file ask this
	/// service and never build a <c>.tide</c> path themselves.
	/// </remarks>
	public static IServiceCollection AddStudioProjectState(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped(static provider =>
		{
			IScriptingStudioProjectSource source = provider.GetRequiredService<IScriptingStudioProjectSource>();

			return new ProjectStateService(source.ProjectRoot, source.ScriptFolder, provider.GetRequiredService<ILoggerFactory>().CreateLogger<ProjectStateService>());
		});

		return services;
	}
}
