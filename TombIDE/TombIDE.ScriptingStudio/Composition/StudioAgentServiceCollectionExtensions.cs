using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.StatusBar;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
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
	/// <summary>The text that tells an agent what the application cannot say through its tools: how positions are counted, how to change a document, and how to check it.</summary>
	internal const string Instructions =
		"This is TombIDE, the script editor of Tomb Raider level projects. Lines and characters count from 0, in UTF-16 code units, as editor.getContext reports them. "
		+ "Call editor.getContext to see what the user has open and selected, and editor.goTo to show them a place. Paths are relative to the script folder; files.list lists them. "
		+ "Change a document with editor.proposeChange when the user should review the change first, or write at once with editor.applyChange, files.write, files.create and "
		+ "files.rename: each write is one undo step of the studio, so the user can take it back. After a write, call script.check and fix what it reports; build.start runs the "
		+ "compiler of an engine that has one. Before writing a TombEngine level script, look the API up with api.search, api.list and api.read: they serve the Lua API of the "
		+ "engine version of the project. A command that is not listed does not exist for you, and depending on the mode the user chose, an edit "
		+ "may first ask the user, who can refuse it.";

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

				// Each studio (one for each open project) serves a bridge of its own, so an agent lists the projects and picks one.
				return new AgentBridgeOptions
				{
					Name = AgentInstance.CreateBridgeName(AgentTools.TombIdeId),
					Listing = new AgentInstanceListing(AgentInstanceRegistry.BesideSettingsFile(provider.GetRequiredService<SuiteAgentSettingsStore>().FilePath), AgentTools.TombIdeId),
					Instructions = Instructions,
					IsOpenFor = descriptor => agentSwitch.IsOpenFor(descriptor.Id),
					RunsWithoutAsking = agentSwitch.RunsWithoutAsking
				};
			});

		services.AddScoped<IAgentChangePrompt, WpfAgentChangePrompt>();
		services.AddScoped<AgentChangeReview>();
		services.AddScoped<AgentCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentCommands>());
		services.AddScoped<AgentDocumentWriter>();
		services.AddScoped<AgentFileCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentFileCommands>());
		services.AddScoped<AgentCheckCommand>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentCheckCommand>());
		services.AddScoped<AgentApiCommands>();
		services.AddScoped<IStudioStartupStep>(static provider => provider.GetRequiredService<AgentApiCommands>());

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
