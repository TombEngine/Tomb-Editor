using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// The agent bridge slice of the composition root: the bridge host of the container, and per project the commands that an agent can reach and the controller that
/// runs the bridge as the agent settings of the suite say.
/// </summary>
public static class StudioAgentServiceCollectionExtensions
{
	/// <summary>The text that tells an agent what the application cannot say through its tools: how positions are counted, and how to change a document.</summary>
	internal const string Instructions =
		"This is TombIDE, the script editor of Tomb Raider level projects. Lines and characters count from 0, in UTF-16 code units, as editor.getContext reports them. "
		+ "Call editor.getContext to see what the user has open and selected, and editor.goTo to show them a place. Change a document with editor.proposeChange: the user reviews the change "
		+ "and applies or rejects it, and an applied change stays unsaved until the user saves it. After a change, build with build.start and read the problems with "
		+ "editor.getWorkspaceDiagnostics. A command that is not listed does not exist for you, and depending on the mode the user chose, an edit may first ask the user, who can refuse it.";

	/// <summary>
	/// Registers the agent bridge host (off until the switch of TombIDE in the agent settings of the suite turns it on) and the agent commands, the controller, the status of a connected
	/// agent and the AI agents page of a project.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The service collection.</returns>
	/// <remarks>
	/// Needs the commands, documents, building, search and settings slices. The host never starts by itself and its rule allows nothing until the controller reads the settings. A call
	/// is refused once the file on the disk says off, so a switch turned off in another tool takes effect at once.
	/// </remarks>
	public static IServiceCollection AddStudioAgentBridge(this IServiceCollection services)
	{
		// The permissions are read from the catalog when the controller starts, after the agent commands have registered.
		services.AddSingleton(static provider => new AgentToolSwitch(
			provider.GetRequiredService<SuiteAgentSettingsStore>(),
			AgentTools.TombIde,
			() => StudioAgentDefinition.CreatePermissions(provider.GetRequiredService<CommandHost>())));
		services.AddAgentBridge(
			static _ => AgentAllowRule.None,
			static provider =>
			{
				var agentSwitch = provider.GetRequiredService<AgentToolSwitch>();

				return new AgentBridgeOptions
				{
					Instructions = Instructions,
					IsOpenFor = descriptor => agentSwitch.IsOpenFor(descriptor.Id),
					RunsWithoutAsking = agentSwitch.RunsWithoutAsking
				};
			});

		services.AddScoped<IAgentChangePrompt, WpfAgentChangePrompt>();
		services.AddScoped<AgentChangeReview>();
		services.AddScoped<AgentCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentCommands>());

		services.AddSingleton<AgentBridgeUserRequest>();
		services.AddScoped(static provider => new AgentToolController(
			provider.GetRequiredService<AgentBridgeHost>(),
			provider.GetRequiredService<SuiteAgentSettingsStore>(),
			provider.GetRequiredService<AgentToolSwitch>(),
			provider.GetRequiredService<IAgentApprovalPrompt>(),
			provider.GetRequiredService<ILocalizationService>(),
			provider.GetRequiredService<IUiDispatcher>(),
			provider.GetRequiredService<AgentBridgeUserRequest>(),
			provider.GetRequiredService<IMessageBoxService>(),
			provider.GetService<ILogger<AgentToolController>>()));

		services.AddScoped<AgentBridgeController>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentBridgeController>());
		services.AddScoped<IStudioStopStep>(static provider => provider.GetRequiredService<AgentBridgeController>());
		services.AddScoped<IStatusBarContributor, AgentStatusContributor>();

		return services;
	}
}
