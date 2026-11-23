using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Scripting.Resources;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The workspace slice of the composition root: the engine profiles and the workspace of the opened project.
/// </summary>
public static class StudioWorkspaceServiceCollectionExtensions
{
	/// <summary>
	/// Registers the engine profile catalog, the content locator and, per project scope, the <see cref="ScriptWorkspace"/> that
	/// <c>ScriptWorkspaceFactory</c> builds from the project source of the host.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The workspace is scoped, so it is only available in a project scope (it needs the project source). Nothing else in the studio builds one.
	/// </remarks>
	public static IServiceCollection AddStudioWorkspace(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddSingleton(static provider => ScriptEngineProfileCatalog.CreateBundled(provider.GetService<ILoggerFactory>()?.CreateLogger<ScriptEngineProfileCatalog>()));
		services.AddSingleton<IScriptResourceLocator>(static _ => new ScriptResourceLocator(DefaultPaths.ProgramDirectory));

		services.AddScoped<ScriptWorkspaceFactory>();
		services.AddScoped(static provider => provider.GetRequiredService<ScriptWorkspaceFactory>().Create(provider.GetRequiredService<IScriptingStudioProjectSource>()));

		return services;
	}
}
