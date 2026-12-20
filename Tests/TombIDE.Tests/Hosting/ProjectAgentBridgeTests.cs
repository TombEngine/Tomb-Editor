using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The agent bridge of the shell: the relay picks it by its argument, its commands are all reachable through a permission, and the permissions of the projects and of the scripts do not
/// name each other's commands.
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
	public void EveryCommandOfTheShell_IsReachableThroughAPermissionOfTheProjects_AndNoneOfTheStudios()
	{
		using var host = new CommandHost();

		// Making the descriptors reads none of the services; the host checks that each one is well formed.
		_ = host.Register(new ProjectCommands(null!, null!, null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelCommands(null!, null!, null!));
		_ = host.Register(new PluginCommands(null!, null!));
		_ = host.Register(new PlayCommands(null!, null!, null!, null!, null!, null!, null!, TimeProvider.System));

		string[] ids = [.. host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

		Assert.IsTrue(ids.All(AgentSettings.AllowableCommandIds.Contains), "A command that no permission names is out of reach of every agent.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query), "The bridge refuses interactive commands.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => !string.IsNullOrWhiteSpace(descriptor.Description)), "An agent reads what a command does from its description.");

		// The permissions of the projects name only commands of the shell, and those of the scripts none of them.
		string[] projectPermissions =
		[
			AgentSettings.AllowReadProjects.Id, AgentSettings.AllowManageProjects.Id, AgentSettings.AllowManageLevels.Id, AgentSettings.AllowManagePlugins.Id,
			AgentSettings.AllowBuildProject.Id, AgentSettings.AllowPlayGame.Id
		];

		foreach ((var setting, string[] commandIds) in AgentSettings.Permissions)
		{
			bool isProjects = projectPermissions.Contains(setting.Id);

			Assert.AreEqual(isProjects, commandIds.All(ids.Contains), setting.Id);
			Assert.AreEqual(isProjects, commandIds.Any(ids.Contains), setting.Id);
		}
	}
}
