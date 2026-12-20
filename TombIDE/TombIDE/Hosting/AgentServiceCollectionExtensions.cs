using Microsoft.Extensions.DependencyInjection;
using TombIDE.Agent;
using TombIDE.Core.Launching;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.Hosting;

/// <summary>
/// The agent bridge of the shell: the commands of the projects, the levels, the plugins, the builds and the game in the command host of the shell, the bridge that serves them to an agent
/// (<c>TombIDE.exe --mcp-relay projects</c>), and the controller that runs it as the settings of the agent bridge say.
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
	/// The commands are in the catalog of the host like the commands of the shell, so registering them gives an agent nothing until the user turns the bridge on and allows them. The command host
	/// of the shell has the UI dispatcher, so every command runs on the UI thread.
	/// </remarks>
	public static IServiceCollection AddTombIdeAgent(this IServiceCollection services)
	{
		services.AddSingleton<IGameLogReader, GameLogReader>();
		services.AddSingleton<IGameStopper, GameStopper>();

		services.AddCommandContributor<ProjectCommands>();
		services.AddCommandContributor<LevelCommands>();
		services.AddCommandContributor<PluginCommands>();
		services.AddCommandContributor<PlayCommands>();

		services.AddAgentBridge(static _ => AgentAllowRule.None, static _ => new AgentBridgeOptions
		{
			Name = ProjectAgentRelay.BridgeName,
			Instructions = ProjectAgentController.Instructions,
			RelayArguments = ProjectAgentRelay.RelayArguments
		});
		services.AddSingleton<ProjectAgentController>();

		return services;
	}
}
