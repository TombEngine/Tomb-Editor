using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using System;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The automation slice of the composition root: the requests that ProjectMaster makes of the studio.
/// </summary>
public static class StudioAutomationServiceCollectionExtensions
{
	/// <summary>
	/// Registers the request router of the project scope, which the host of the project returns as its <see cref="IScriptingStudioRequests"/>.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The router is not registered as the interface: the application registers its own <see cref="IScriptingStudioRequests"/> (the relay that
	/// ProjectMaster resolves), and one container must not hold two answers to one interface.
	/// Needs the workspace slice. Modules add <see cref="IScriptIntegrationFactory"/> and <see cref="IStudioPluginsListener"/> as scoped services; the documents core
	/// replaces the <see cref="IWorkspaceEditSink"/>, which refuses every edit until then.
	/// </remarks>
	public static IServiceCollection AddStudioAutomation(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.TryAddScoped<IWorkspaceEditSink, UnavailableWorkspaceEditSink>();
		services.AddScoped<ScriptRequestRouter>();

		// The built-in integrations, by id; a profile names the one that serves its engine.
		foreach (ScriptIntegrationId id in ScriptIntegrationRegistry.BuiltInIds)
		{
			ScriptIntegrationId captured = id;

			services.AddScoped<IScriptIntegrationFactory>(provider => new BuiltInScriptIntegrationFactory(captured, provider.GetRequiredService<IDocumentSnapshotSource>(), provider.GetRequiredService<ILoggerFactory>()));
		}

		return services;
	}
}
