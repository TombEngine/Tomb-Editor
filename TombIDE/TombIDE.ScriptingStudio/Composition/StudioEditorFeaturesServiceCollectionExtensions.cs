using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The editor quality-of-life slice of the composition root (owner feedback 2): the indentation of a document with its status item and commands, and what the later
/// steps of the feedback add (the line commands, the toggles of the view, the save pass).
/// </summary>
public static class StudioEditorFeaturesServiceCollectionExtensions
{
	/// <summary>
	/// Registers, per project scope, the services and the commands of the editor quality-of-life slice.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the documents slice (the session whose editors it serves) and the workbench slice (the status bar). The commands register in a startup step, so their
	/// menu entries follow the entries of the documents slice.
	/// </remarks>
	public static IServiceCollection AddStudioEditorFeatures(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<IndentationService>();
		services.AddScoped<IndentationMenu>();
		services.AddScoped<IndentationStatusContributor>();
		services.AddScoped<IStatusBarContributor>(static provider => provider.GetRequiredService<IndentationStatusContributor>());
		services.AddScoped<LineEndingService>();
		services.AddScoped<LineEndingStatusContributor>();
		services.AddScoped<IStatusBarContributor>(static provider => provider.GetRequiredService<LineEndingStatusContributor>());

		services.AddScoped<IndentationCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<IndentationCommands>());

		services.AddScoped<EditorFeatureCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<EditorFeatureCommands>());
		services.AddKeyBindingContributor<EditorKeyBindings>();

		return services;
	}
}
