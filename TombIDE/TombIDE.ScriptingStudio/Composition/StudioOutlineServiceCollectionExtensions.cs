using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Features.Outline;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.ClassicScript;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The Outline slice of the composition root (plan T21, phase 7): the view model, the groupings of the languages, the commands and the pane.
/// </summary>
public static class StudioOutlineServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the Outline.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioOutline(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<IOutlineGrouper, ClassicScriptOutlineGrouper>();
		services.AddScoped<OutlineViewModel>();
		services.AddScoped<IStudioPaneContributor, OutlinePaneContributor>();

		services.AddScoped<OutlineCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<OutlineCommands>());

		return services;
	}
}
