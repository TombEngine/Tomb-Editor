using Microsoft.Extensions.DependencyInjection;
using System;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.DependencyInjection;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The agent bridge slice of the composition root (plan T7, phase 9): the bridge host of the application, and per project the commands that an agent can reach and the controller that
/// runs the bridge as the settings say.
/// </summary>
public static class StudioAgentServiceCollectionExtensions
{
	/// <summary>The text that tells an agent what the application cannot say through its tools: how positions are counted, and how to change a document.</summary>
	internal const string Instructions =
		"This is TombIDE, the script editor of Tomb Raider level projects. Lines and characters count from 0, in UTF-16 code units, as editor.getContext reports them. "
		+ "Call editor.getContext to see what the user has open and selected, and editor.goTo to show them a place. Change a document with editor.proposeChange: the user reviews the change "
		+ "and applies or rejects it, and an applied change stays unsaved until the user saves it. After a change, build with build.start and read the problems with "
		+ "editor.getWorkspaceDiagnostics. Only the commands that the user allowed are listed; a command that is not listed does not exist for you.";

	/// <summary>
	/// Registers the agent bridge host (off until a setting turns it on) and the agent commands and controller of a project.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the commands, documents, building and search slices. The host never starts by itself and its rule allows nothing until the controller reads the settings.
	/// </remarks>
	public static IServiceCollection AddStudioAgentBridge(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddAgentBridge(static _ => AgentAllowRule.None, static _ => new AgentBridgeOptions { Instructions = Instructions });

		services.AddScoped<IAgentChangePrompt, WpfAgentChangePrompt>();
		services.AddScoped<AgentChangeReview>();
		services.AddScoped<AgentCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentCommands>());

		services.AddScoped<AgentBridgeController>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentBridgeController>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<AgentBridgeController>());

		return services;
	}
}
