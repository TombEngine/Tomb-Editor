using Microsoft.Extensions.DependencyInjection;
using System;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The composition root of the new Scripting Studio.
/// </summary>
public static class ScriptingStudioNextServiceCollectionExtensions
{
	/// <summary>
	/// Registers the new studio: the host factory and, per slice, its services. Scoped services live as long as one opened project.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// TombIDE registers exactly one studio composition (plan T23): this one or the old studio's, never both. Logging is registered by the
	/// application (<see cref="StudioLoggingServiceCollectionExtensions.AddStudioLogging"/>), because the log starts before the composition.
	/// </remarks>
	public static IServiceCollection AddScriptingStudioNext(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		return services.AddStudioHosting();
	}
}
