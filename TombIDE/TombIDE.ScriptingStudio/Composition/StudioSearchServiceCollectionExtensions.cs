using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Features.References;
using TombIDE.ScriptingStudio.Features.Results;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The search slice of the composition root (phase 7): Find in Files, Replace in Files, and the references and the rename of a symbol.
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

		services.AddScoped<ResultNavigator>();
		services.AddScoped<FindInFilesViewModel>();
		services.AddScoped<FindScopeService>();
		services.AddScoped<FindWidgetState>();
		services.AddScoped<FindWidgetHosting>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<FindWidgetHosting>());
		services.AddScoped<IStudioPaneContributor, FindInFilesPaneContributor>();

		services.AddScoped<SearchCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<SearchCommands>());
		services.AddKeyBindingContributor<SearchKeyBindings>();

		// The references and the rename of a symbol.
		services.AddScoped<ReferencesViewModel>();
		services.AddScoped<IStudioPaneContributor, ReferencesPaneContributor>();
		services.AddScoped<ReferencesCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ReferencesCommands>());
		services.AddKeyBindingContributor<ReferencesKeyBindings>();
		services.AddScoped<HoverActionShortcuts>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<HoverActionShortcuts>());

		return services;
	}
}
