using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using System;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Routes <see cref="ILogger"/> output into NLog (plan T42, T47f).
/// </summary>
public static class StudioLoggingServiceCollectionExtensions
{
	/// <summary>
	/// Registers <see cref="ILoggerFactory"/> and <see cref="ILogger{TCategoryName}"/> with NLog as their only provider.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The Nickelony components (document store, file watcher, language server providers, settings and key binding stores) take an
	/// <see cref="ILogger"/>; with this registration their warnings land in the same NLog targets as the code that logs through
	/// NLog directly, and so in the file that <c>TombLib.Utils.Logging</c> writes next to the executable. NLog filters by its own
	/// rules, so the Microsoft level is left open.
	/// </remarks>
	public static IServiceCollection AddStudioLogging(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddLogging(builder => builder
			.ClearProviders()
			.SetMinimumLevel(LogLevel.Trace)
			.AddNLog());

		return services;
	}
}
