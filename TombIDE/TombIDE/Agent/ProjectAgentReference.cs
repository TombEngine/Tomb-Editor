using Nickelony.Toolkit.Localization;
using System;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.LevelManager;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Processes;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Recents;
using TombIDE.Core.Settings;
using TombIDE.Core.Utilities;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombIDE.Agent;

/// <summary>
/// The command reference of the projects bridge of TombIDE for agents (<c>docs/agents/tombide-projects-commands.md</c>): the commands that an agent can reach, from a catalog
/// that is composed without the window, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// The catalog holds the contributors of <see cref="Hosting.AgentServiceCollectionExtensions.AddTombIdeAgent"/>, which declare every command that
/// <see cref="ProjectAgentDefinition"/> lists. No command of it runs: the services refuse every call (<see cref="DescribeOnlyService"/>), and the shell is missing. A listed
/// command that the catalog lacks fails <see cref="Create"/>.
/// </remarks>
public static class ProjectAgentReference
{
	/// <summary>
	/// Creates the reference.
	/// </summary>
	/// <returns>The reference, with every listed command.</returns>
	/// <exception cref="InvalidOperationException">The English texts were not found beside the program, or the catalog lacks a listed command.</exception>
	public static AgentToolReference Create()
	{
		using var host = new CommandHost();

		// The contributors keep the shell to run their commands and read nothing of it while they make the descriptors, and no command of the reference runs, so the
		// shell, which cannot be made without the window of TombIDE, is missing, and so is the tracker of the engines, which starts its first check of them.
		ShellViewModel shell = null!;
		EngineStatusTracker engines = null!;
		Localizer text = AppLocalization.CreateEnglish().Localizer;

		_ = host.Register(new ProjectCommands(
			shell,
			DescribeOnlyService.For<IEngineCatalog>(),
			DescribeOnlyService.For<IEnginePackageCatalog>(),
			DescribeOnlyService.For<IProjectCreator>(),
			DescribeOnlyService.For<IProjectRenamer>(),
			DescribeOnlyService.For<IRecentProjectsStore>(),
			DescribeOnlyService.For<IRecentProjectSummaryReader>(),
			new NewProjectOptions(string.Empty)));

		_ = host.Register(new LevelCommands(shell, DescribeOnlyService.For<ILevelCreator>(), DescribeOnlyService.For<ILevelImporter>(), DescribeOnlyService.For<ILevelList>(), DescribeOnlyService.For<ILevelRenamer>(), text));
		_ = host.Register(new PluginCommands(shell, DescribeOnlyService.For<IPluginService>(), text));
		_ = host.Register(new BrandingCommands(shell, DescribeOnlyService.For<ILauncherRenamer>(), DescribeOnlyService.For<ILauncherIconService>(), DescribeOnlyService.For<IImageSlotStore>(), DescribeOnlyService.For<ISplashSettingsStore>()));
		_ = host.Register(new GameImageCommands(shell, DescribeOnlyService.For<IImageSlotStore>()));

		_ = host.Register(new PlayCommands(
			shell,
			DescribeOnlyService.For<IGameLauncher>(),
			DescribeOnlyService.For<IGameStopper>(),
			DescribeOnlyService.For<IGameLogReader>(),
			DescribeOnlyService.For<IGameProcessProbe>(),
			DescribeOnlyService.For<IShellStatus>(),
			text,
			TimeProvider.System));

		_ = host.Register(new ProjectSetupCommands(shell, DescribeOnlyService.For<IProjectImporter>(), new ProjectFolderService(), DescribeOnlyService.For<IShellStatus>(), text));
		_ = host.Register(new EngineCommands(shell, engines, DescribeOnlyService.For<ILogCleaner>(), DescribeOnlyService.For<IShellStatus>(), text));
		_ = host.Register(new PublishCommands(shell, DescribeOnlyService.For<IPublishService>(), DescribeOnlyService.For<IShellStatus>(), text));

		_ = host.Register(new LevelEditorCommands(
			shell,
			new LevelEditorLauncher(new SuiteTools([]), DescribeOnlyService.For<IProgramStarter>()),
			new AgentInstanceLookup(new AgentInstanceRegistry(AgentInstanceRegistry.FolderName), static _ => AgentSwitchState.Off, TimeProvider.System)));

		return new AgentToolReference(AgentTools.TombIdeProjects, ProjectAgentDefinition.Instructions, ProjectAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors])
			.RequireEvery(ProjectAgentDefinition.CommandIds);
	}
}
