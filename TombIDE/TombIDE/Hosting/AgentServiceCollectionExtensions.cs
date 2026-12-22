using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombIDE.Agent;
using TombIDE.Core.Launching;
using TombIDE.Core.LevelManager;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Hosting;

/// <summary>
/// The agent bridge of the shell: the commands of the projects, the levels, the plugins, the builds, the engine, the release archive, the game and its launcher in the command host of the shell, the bridge that serves them to an agent
/// (<c>TombIDE.exe --mcp-relay projects</c>), and the controller that runs it as the agent settings of the suite say.
/// </summary>
public static class AgentServiceCollectionExtensions
{
	/// <summary>
	/// Registers the commands of an agent in the shell, the bridge of the shell (off until the settings turn it on) and its controller. Call it after <c>AddTombIdeShell</c> and
	/// <c>AddTombIdeStudio</c>, whose services the commands and the controller use; start the controller when the window is on screen.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// The commands are in the catalog of the host like the commands of the shell, so registering them gives an agent nothing until the user turns the bridge on. The command host
	/// of the shell has the UI dispatcher, so every command runs on the UI thread.
	/// </remarks>
	public static IServiceCollection AddTombIdeAgent(this IServiceCollection services)
	{
		services.AddSingleton<IGameStopper, GameStopper>();
		services.AddSingleton<LevelEditorLauncher>();
		services.AddSingleton(static provider =>
		{
			SuiteAgentSettingsStore settings = provider.GetRequiredService<StudioContainers>().AgentSettings;

			return new AgentInstanceLookup(AgentInstanceRegistry.BesideSettingsFile(settings.FilePath), settings.ReadSwitch, provider.GetRequiredService<TimeProvider>());
		});

		services.AddCommandContributor<ProjectCommands>();
		services.AddCommandContributor<LevelCommands>();
		services.AddCommandContributor<PluginCommands>();
		services.AddCommandContributor<PlayCommands>();
		services.AddCommandContributor<BrandingCommands>();
		services.AddCommandContributor<GameImageCommands>();
		services.AddCommandContributor<ProjectSetupCommands>();
		services.AddCommandContributor<EngineCommands>();
		services.AddCommandContributor<PublishCommands>();
		services.AddCommandContributor<LevelEditorCommands>();

		// The store of the agent settings is the one that every studio shares, so the Options window of a studio and this bridge never write each other's changes away.
		// The permissions are read from the catalog of the shell when the controller starts, after the agent commands have registered.
		services.AddSingleton(static provider => new AgentToolSwitch(
			provider.GetRequiredService<StudioContainers>().AgentSettings,
			AgentTools.TombIdeProjects,
			() => ProjectAgentDefinition.CreatePermissions(provider.GetRequiredService<CommandHost>())));
		services.AddAgentBridge(
			static _ => AgentAllowRule.None,
			static provider =>
			{
				var agentSwitch = provider.GetRequiredService<AgentToolSwitch>();

				return new AgentBridgeOptions
				{
					Name = AgentInstance.CreateBridgeName(AgentTools.TombIdeProjectsId),
					Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(provider.GetRequiredService<StudioContainers>().AgentSettings.FilePath), AgentTools.TombIdeProjectsId),
					Instructions = ProjectAgentDefinition.Instructions,
					IsOpenFor = descriptor => agentSwitch.IsOpenFor(descriptor.Id),
					RunsWithoutAsking = agentSwitch.RunsWithoutAsking
				};
			});

		services.AddSingleton<AgentBridgeUserRequest>();
		services.AddSingleton(static provider => new AgentToolController(
			provider.GetRequiredService<AgentBridgeHost>(),
			provider.GetRequiredService<StudioContainers>().AgentSettings,
			provider.GetRequiredService<AgentToolSwitch>(),
			provider.GetRequiredService<IAgentApprovalPrompt>(),
			provider.GetRequiredService<ILocalizationService>(),
			provider.GetRequiredService<IUiDispatcher>(),
			provider.GetRequiredService<AgentBridgeUserRequest>(),
			provider.GetRequiredService<IMessageBoxService>(),
			provider.GetService<ILogger<AgentToolController>>()));
		services.AddSingleton<ProjectAgentController>();

		// The AI agents page of every studio lists the commands of this bridge beside those of the studio.
		services.AddSingleton(static provider =>
		{
			var controller = provider.GetRequiredService<AgentToolController>();

			return new HostAgentTools(() => [new AgentToolPermissions(controller.Tool, controller.Permissions)]);
		});

		return services;
	}
}
