using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.IO;
using TombIDE.Core;
using TombIDE.Core.Hosting;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Hosting;

/// <summary>
/// The extensions slice of the composition: what finds the extensions of TombIDE, starts them, and brings their commands to the window. The plugins of a project are another slice
/// (<c>PluginManager</c>) and have nothing to do with it.
/// </summary>
public static class TombIdeExtensionsServiceCollectionExtensions
{
	/// <summary>
	/// Registers the host of the extensions with the services of TombIDE, their commands, their menu and their dialog. The host finds and starts nothing by itself: the program does both before the
	/// window is made.
	/// </summary>
	/// <param name="services">The service collection, with the shell.</param>
	/// <param name="environment">Where this run of the IDE is.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// A command gets the key that its extension would like only when the shell has not given it to a command of its own, and when the user does not need it to type
	/// (<see cref="TextFieldKeys.LeaveFree"/>). Of the commands of the host, extensions see those of <see cref="ShellCommandCatalog"/>, which the user has in the menus.
	/// </remarks>
	public static IServiceCollection AddTombIdeExtensions(this IServiceCollection services, AppEnvironment environment)
	{
		services.TryAddSingleton(provider => new ExtensionEnvironment(
			SuiteUserData.TombIDE, "TombIDE", GetExtensionsFolder(environment), GetDataFolder(environment), static () => AppLocalization.Instance.LanguageTag)
		{
			SuppliedFolder = SuiteUserData.SuppliedExtensionsFolder,
			ProgramLibrary = typeof(IOpenProjects).Assembly,
			MoreLibraries = [typeof(ExtensionWindow).Assembly],
			LogFile = Logging.LogFileName,
			OffersCommand = id => provider.GetRequiredService<ShellViewModel>().Commands.Find(id) is not null
		});
		services.AddSingleton<ProjectOpening>();
		services.AddSingleton<ProjectRenameSteps>();
		services.AddSingleton<ProjectRenaming>();
		services.AddSingleton<GameSteps>();
		services.AddSingleton<IOpenProjects, OpenProjects>();
		services.AddSingleton<IProjectGame, ProjectGame>();
		services.AddSingleton<LevelSteps>();
		services.AddSingleton<IProjectLevels, ProjectLevels>();
		services.AddSingleton<PublishSteps>();
		services.AddSingleton<IProjectPublishing, ProjectPublishing>();
		services.AddSingleton<ProjectPluginLists>();
		services.AddSingleton<OpenStudios>();
		services.AddSingleton<IProjectScripts, ProjectScripts>();
		services.AddSingleton<IProjectBuilds, ProjectBuilds>();
		services.AddSingleton<ScriptProblemLists>();
		services.AddSingleton<MissingProjectExtensions>();
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IOpenProjects>()));
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IProjectGame>()));
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IProjectLevels>()));
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IProjectPublishing>()));
		services.AddSingleton(static provider => ExtensionService.CreateForEach<IProjectPlugins>(extension => ActivatorUtilities.CreateInstance<ProjectPluginChanges>(provider, extension)));
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IProjectScripts>()));
		services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IProjectBuilds>()));
		services.AddSingleton(static provider => ExtensionService.CreateForEach<IScriptEdits>(extension => ActivatorUtilities.CreateInstance<ScriptEdits>(provider, extension)));
		services.AddSingleton(static provider => ExtensionService.CreateForEach<IScriptProblems>(extension => new ExtensionScriptProblems(extension, provider.GetRequiredService<ScriptProblemLists>())));
		services.AddSingleton(static provider => ExtensionService.CreateForEach<IOwnProjectData>(extension => ActivatorUtilities.CreateInstance<OwnProjectData>(provider, extension)));
		services.AddSingleton<IExtensionMessages, TombIdeExtensionMessages>();
		services.AddSingleton<TombIdeExtensionSettings>();
		services.AddSingleton<IExtensionSettings>(static provider => provider.GetRequiredService<TombIdeExtensionSettings>());
		services.AddSingleton<IExtensionWindowSettings>(static provider => provider.GetRequiredService<TombIdeExtensionSettings>());
		services.AddSingleton<IProgramActivity, ShellActivity>();

		services.AddExtensionHosting();
		services.AddGameDataForExtensions();
		services.AddExtensionCommands(static provider => [provider.GetRequiredService<ShellCommandContributor>()], TextFieldKeys.LeaveFree);
		services.AddSingleton<ShortcutTexts>();
		services.AddExtensionSurfaces();
		services.AddExtensionsMenu();
		services.AddExtensionWindows();
		services.AddExtensionPanels();
		services.AddSingleton<StudioPanels>();
		services.AddSingleton<IExtensionsEditor, ExtensionsEditor>();

		// The shell tells about its own commands itself, so only the failures of the others are shown.
		services.AddSingleton(static provider => new CommandFailureReporter(
			provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<IMessageService>(), "TombIDE", ExtensionCommands.IsExtensionCommand));

		return services;
	}

	// The folders are the ones that the programs of the suite share, as for the themes; a configuration folder that was named keeps its own.
	internal static string GetExtensionsFolder(AppEnvironment environment)
		=> IsDefault(environment) ? SuiteUserData.ExtensionsFolder : Path.Combine(environment.ConfigDirectory, Path.GetFileName(SuiteUserData.ExtensionsFolder));

	internal static string GetDataFolder(AppEnvironment environment)
		=> IsDefault(environment) ? SuiteUserData.ExtensionDataFolder : Path.Combine(environment.ConfigDirectory, Path.GetFileName(SuiteUserData.ExtensionDataFolder));

	private static bool IsDefault(AppEnvironment environment)
		=> FolderPaths.IsSame(environment.ConfigDirectory, ConfigFolder.DefaultFolder());
}
