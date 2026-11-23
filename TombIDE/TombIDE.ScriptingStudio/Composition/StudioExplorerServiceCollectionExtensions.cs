using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Localization;
using TombIDE.ScriptingStudio.Workbench.Panes;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The File Explorer slice of the composition root: the tree, its file operations, its commands and its pane (plan T29, phase 7).
/// </summary>
public static class StudioExplorerServiceCollectionExtensions
{
	/// <summary>
	/// Registers the texts of the library controls, and per project scope the explorer: the questions, the file operations, the problem badges, the view
	/// model, the commands (a startup step) and the pane.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the documents, building (the problems) and workbench slices; it is composed before the workbench, so its commands are registered before the window is built.
	/// </remarks>
	public static IServiceCollection AddStudioExplorer(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.TryAddSingleton<ControlStrings>();

		services.AddScoped<ExplorerPrompts>();
		services.AddScoped<ExplorerFileOperations>();
		services.AddScoped<ExplorerProblemBadges>();
		services.AddScoped<ExplorerViewModel>();
		services.AddScoped<IStudioPaneContributor, ExplorerPaneContributor>();

		services.AddScoped<ExplorerCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ExplorerCommands>());
		services.AddScoped<IStudioStopStep, ExplorerStopStep>();

		return services;
	}
}
