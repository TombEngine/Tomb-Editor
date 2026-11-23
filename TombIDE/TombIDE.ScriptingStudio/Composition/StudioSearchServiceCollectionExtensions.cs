using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The search slice of the composition root (phase 7): Find in Files and Replace in Files.
/// </summary>
public static class StudioSearchServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the Find in Files view model, its pane, its commands and the keys of the commands.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioSearch(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<FindInFilesViewModel>();
		services.AddScoped<IStudioPaneContributor, FindInFilesPaneContributor>();

		services.AddScoped<SearchCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<SearchCommands>());
		services.AddKeyBindingContributor<SearchKeyBindings>();

		return services;
	}
}
