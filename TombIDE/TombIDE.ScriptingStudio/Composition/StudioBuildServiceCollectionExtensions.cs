using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Output;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Palette;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Languages.GameFlow;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Workbench.Panes;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.Compilers;
using TombLib.Scripting.Engines.Building;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The build slice of the composition root, with the problems and the output that a build writes to.
/// </summary>
public static class StudioBuildServiceCollectionExtensions
{
	/// <summary>
	/// Registers the builders, the build service and its commands, build on save, the problems and the output of a project.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Call it after the documents slice: the Build menu comes after Options, because the menu order is the order of the first registration, and the Build
	/// startup step registers in the same stage as the other commands.
	/// </remarks>
	public static IServiceCollection AddStudioBuilding(this IServiceCollection services)
	{
		// The builder of a profile is created on demand; the compiler of the IrisScript builder follows the settings at the moment it is asked for.
		services.AddScoped(static provider =>
		{
			ISettings settings = provider.GetRequiredService<ISettings>();
			ILocalizationService localization = provider.GetRequiredService<ILocalizationService>();

			// An install that NG Center cannot work in is said in the language of the window.
			string DescribeSetupProblem(NgCenterSetupException exception)
				=> localization.Format("~TombIDE.Build.NgCenterSetup." + exception.Problem, exception.Detail, exception.Limit);

			return new ScriptBuilderRegistry(
				() => new IrisScriptBuildSettings(settings.Get(IrisScriptSettings.UseNgCenter), settings.Get(IrisScriptSettings.UseNewIncludeMethod), DescribeSetupProblem),
				provider.GetRequiredService<ILoggerFactory>(),
				() => settings.Get(GameFlowSettings.PauseCompiler));
		});

		services.AddScoped<ProblemCounts>();
		services.AddScoped<ProblemsService>();
		services.AddScoped<ProblemsAnalysisState>();
		services.AddScoped<ScriptFileCheck>();
		services.AddScoped<StudioProblems>();
		services.AddScoped<ProblemsViewModel>();
		services.AddScoped<ProblemsCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ProblemsCommands>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<ProblemsCommands>());
		services.AddScoped<IStudioPaneContributor, ProblemsPaneContributor>();

		services.AddScoped(static provider =>
		{
			string scriptFolder = provider.GetRequiredService<IScriptingStudioProjectSource>().ScriptFolder;

			return new OutputService(new OutputLinkScannerOptions { Folders = [scriptFolder] }, path => ScriptFolderPaths.InWorkspaceSpelling(scriptFolder, path));
		});
		services.AddScoped<OutputViewModel>();
		services.AddScoped<IStudioPaneContributor, OutputPaneContributor>();

		// The Script Catalog: the reference data of the engine profile.
		services.AddScoped<ScriptCatalogCapability>();
		services.AddScoped<ScriptCatalogViewModel>();
		services.AddScoped<IStudioPaneContributor, ScriptCatalogPaneContributor>();
		services.AddSingleton<IStudioClipboard, StudioClipboard>();
		services.AddSingleton<IReferenceDescriptionRenderer, PlainTextReferenceDescriptionRenderer>();
		services.AddScoped<ReferenceDescriptionService>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ReferenceDescriptionService>());
		services.AddScoped<IDefinitionFallback>(static provider => provider.GetRequiredService<ReferenceDescriptionService>());
		services.AddScoped<CatalogDefinitionStep>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<CatalogDefinitionStep>());
		services.AddScoped<ScriptCatalogCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<ScriptCatalogCommands>());
		services.AddKeyBindingContributor<ScriptCatalogKeyBindings>();
		services.AddScoped<StudioPaletteModes>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<StudioPaletteModes>());

		services.AddScoped<BuildService>();
		services.AddScoped<BuildCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<BuildCommands>());
		services.AddKeyBindingContributor<BuildKeyBindings>();

		services.AddScoped<IStatusBarContributor, BuildStatusContributor>();

		services.AddScoped<BuildOnSaveService>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<BuildOnSaveService>());

		return services;
	}
}
