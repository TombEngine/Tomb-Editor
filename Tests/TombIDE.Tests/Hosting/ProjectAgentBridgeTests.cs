using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The agent bridge of the shell: the relay picks it by its argument, its commands are all on the list of the projects, which names none of the studio's, and it is a tool of the
/// agent settings of the suite.
/// </summary>
[TestClass]
public class ProjectAgentBridgeTests
{
	[TestMethod]
	public void TheRelayConnectsToTheBridgeOfTheShellOnlyWhenItIsNamed()
	{
		Assert.AreEqual(ProjectAgentRelay.BridgeName, ProjectAgentRelay.SelectBridge([AgentBridgeOptions.DefaultRelayArgument, "projects"]));
		Assert.AreEqual(ProjectAgentRelay.BridgeName, ProjectAgentRelay.SelectBridge(["PROJECTS", AgentBridgeOptions.DefaultRelayArgument]));
		Assert.AreEqual(AgentBridgeOptions.DefaultName, ProjectAgentRelay.SelectBridge([AgentBridgeOptions.DefaultRelayArgument]), "The relay of the studio stays as it was.");

		// The setup text of an agent names these arguments, and the entry point must find the relay in them.
		Assert.IsTrue(AgentBridgeRelay.IsRequested(ProjectAgentRelay.RelayArguments));
		Assert.AreEqual(ProjectAgentRelay.BridgeName, ProjectAgentRelay.SelectBridge(ProjectAgentRelay.RelayArguments));
		Assert.AreNotEqual(AgentBridgeOptions.DefaultName, ProjectAgentRelay.BridgeName, "Two bridges of one user need two pipes.");
	}

	[TestMethod]
	public void EveryCommandOfTheShell_IsOnTheListOfTheProjects_AndTheFileWritingOnesStartOff()
	{
		using var host = new CommandHost();

		// Making the descriptors reads none of the services; the host checks that each one is well formed.
		_ = host.Register(new ProjectCommands(null!, null!, null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelCommands(null!, null!, null!));
		_ = host.Register(new PluginCommands(null!, null!));
		_ = host.Register(new PlayCommands(null!, null!, null!, null!, null!, null!, null!, TimeProvider.System));

		string[] ids = [.. host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

		CollectionAssert.AreEquivalent(ids, ProjectAgentDefinition.CommandIds.ToArray(), "A command that is not on the list is out of reach of every agent, and the list names only commands of the shell.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query), "The bridge refuses interactive commands.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => !string.IsNullOrWhiteSpace(descriptor.Description)), "An agent reads what a command does from its description.");
		Assert.IsFalse(ids.Intersect(StudioAgentDefinition.CommandIds).Any(), "The two bridges of TombIDE serve different commands.");

		// Every query is recommended; of the actions only opening and closing a project, which change no file.
		AgentPermissionSet permissions = ProjectAgentDefinition.CreatePermissions(host);
		string[] recommendedActions = [.. permissions.Permissions.Where(static permission => permission.Kind is CommandKind.Action && permission.IsRecommended).Select(static permission => permission.CommandId)];

		Assert.AreEqual(ids.Length, permissions.Permissions.Count);
		CollectionAssert.AreEquivalent(new[] { AgentCommandIds.OpenProject, AgentCommandIds.CloseProject }, recommendedActions);
	}

	[TestMethod]
	public void TheBridgeOfTheProjectsIsAToolOfTheSuite_WithTheRelayArgumentsOfTheShell()
	{
		Assert.AreEqual(ProjectAgentRelay.BridgeName, AgentTools.TombIdeProjects.Id, "The id of the entry in the agent settings is the name of the bridge.");
		CollectionAssert.AreEqual(ProjectAgentRelay.RelayArguments.ToArray(), AgentTools.TombIdeProjects.RelayArguments.ToArray());
		Assert.IsTrue(AgentTools.All.Contains(AgentTools.TombIdeProjects), "The AI agents page and the setup of the agents list it.");
	}
}
