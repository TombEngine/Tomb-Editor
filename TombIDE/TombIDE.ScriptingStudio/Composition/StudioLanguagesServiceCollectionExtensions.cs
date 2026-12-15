using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.GameFlow;
using TombIDE.ScriptingStudio.Languages.Lua;
using TombIDE.ScriptingStudio.Languages.Trx;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.DependencyInjection;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Engines.Languages;
using TombLib.Scripting.Languages;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The languages slice of the composition root: the labels of the language libraries, the registry of the language bindings of a project, and the
/// language modules.
/// </summary>
public static class StudioLanguagesServiceCollectionExtensions
{
	/// <summary>
	/// Registers the labels of the language libraries, filled from <see cref="ILocalizationService"/>, the built-in languages built with them, the
	/// registry of the language bindings of a project and the access of the language features to the documents.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The built-in language list is the host-less set of the language libraries (no dispatcher, no open buffers), kept for what only reads the languages
	/// (the profile reader). The languages of a project come from the modules, which build them with the hosts only the studio has. A module is a
	/// scoped <see cref="IStudioLanguageModule"/> registration: the registry serves the bindings of every module that it finds.
	/// </remarks>
	public static IServiceCollection AddStudioLanguages(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddSingleton(static provider => StudioLanguageLabels.CreateIrisScript(provider.GetRequiredService<ILocalizationService>()));

		services.AddSingleton<IReadOnlyList<IScriptLanguage>>(static provider =>
			BuiltInScriptLanguages.Create(irisScriptHost: null, provider.GetRequiredService<IrisScriptLabels>()));

		services.AddScoped<DocumentAccess>();
		services.AddScoped<IDocumentSnapshotSource>(static provider => provider.GetRequiredService<DocumentAccess>());

		return services;
	}

	/// <summary>
	/// Registers the registry of the language bindings of a project and the step that activates its language modules. Call it after the slices whose commands
	/// the modules extend (the documents),
	/// because the menus of the window are in the order of the first registration.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	public static IServiceCollection AddStudioLanguageModules(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<LanguageBindingRegistry>();

		// The built-in modules; a module is a scoped service, and the registry serves the bindings of every one that it finds.
		services.AddScoped<IStudioLanguageModule, IrisScriptModule>();
		services.AddScoped<IStudioLanguageModule, GameFlowModule>();
		services.AddScoped<IStudioLanguageModule, TrxModule>();
		services.AddScoped<IStudioLanguageModule, LuaModule>();
		services.AddScoped<IrisScriptFilesListener>();
		services.AddScoped<IProjectFilesListener>(static provider => provider.GetRequiredService<IrisScriptFilesListener>());
		services.AddScoped<IStudioPluginsListener, IrisScriptPluginsListener>();
		services.AddKeyBindingContributor<IrisScriptKeyBindings>();

		services.AddScoped<LanguageActivationStep>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<LanguageActivationStep>());

		// The About entry comes behind the manuals that the modules add to the Help menu.
		services.AddSingleton<IAboutDialog, AboutDialog>();
		services.AddScoped<HelpCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<HelpCommands>());

		return services;
	}
}
