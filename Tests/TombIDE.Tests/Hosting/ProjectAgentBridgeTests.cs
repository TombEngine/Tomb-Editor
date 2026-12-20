using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.Core.Hosting;
using TombIDE.Hosting;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The agent bridge of the shell: the relay picks it by its argument, its commands are in the composition and are all reachable through a permission, and no command of the studio is among them.
/// </summary>
[TestClass]
public class ProjectAgentBridgeTests
{
	private static readonly string[] s_shellCommandIds =
	[
		AgentCommandIds.ListProjects, AgentCommandIds.ListProjectTemplates, AgentCommandIds.CreateProject, AgentCommandIds.OpenProject, AgentCommandIds.CloseProject,
		AgentCommandIds.GetProject, AgentCommandIds.RenameProject, AgentCommandIds.ListLevels, AgentCommandIds.CreateLevel, AgentCommandIds.ImportLevel,
		AgentCommandIds.GetLevelScript, AgentCommandIds.AddLevelScript, AgentCommandIds.BuildLevels, AgentCommandIds.ListPlugins, AgentCommandIds.InstallPlugin,
		AgentCommandIds.UninstallPlugin, AgentCommandIds.StartGame, AgentCommandIds.StopGame, AgentCommandIds.ReadGameLog
	];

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
		Assert.IsTrue(ProjectAgentRelay.BridgeName.Length <= 24);
	}

	[TestMethod]
	public void TheCommandsOfTheShell_AreTheOnesThatThePermissionsOfTheProjectsName_AndEachIsReachable()
	{
		using var host = new CommandHost();

		// Making the descriptors reads none of the services; the host checks that each one is well formed.
		_ = host.Register(new ProjectCommands(null!, null!, null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelCommands(null!, null!, null!));
		_ = host.Register(new PluginCommands(null!, null!));
		_ = host.Register(new PlayCommands(null!, null!, null!, null!, null!, null!, null!, TimeProvider.System));

		string[] ids = [.. host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];

		CollectionAssert.AreEquivalent(s_shellCommandIds, ids);
		Assert.IsTrue(ids.All(AgentSettings.AllowableCommandIds.Contains), "A command that no permission names is out of reach of every agent.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query), "The bridge refuses interactive commands.");
		Assert.IsTrue(host.Catalog.Descriptors.All(static descriptor => !string.IsNullOrWhiteSpace(descriptor.Description)), "An agent reads what a command does from its description.");

		// The permissions of the projects name only commands of the shell, and those of the scripts none of them.
		string[] projectPermissions = ["agent.allow.readProjects", "agent.allow.manageProjects", "agent.allow.manageLevels", "agent.allow.managePlugins", "agent.allow.buildLevels", "agent.allow.playGame"];

		foreach ((var setting, string[] commandIds) in AgentSettings.Permissions)
		{
			bool isProjects = projectPermissions.Contains(setting.Id);

			Assert.AreEqual(isProjects, commandIds.All(ids.Contains), setting.Id);
			Assert.AreEqual(isProjects, commandIds.Any(ids.Contains), setting.Id);
		}
	}

	[TestMethod]
	public void TheCompositionRegistersTheCommandsTheBridgeAndItsController()
	{
		var environment = new AppEnvironment("program", "program\\TombIDE.exe", "config", null, "instance");
		var services = new ServiceCollection();

		_ = services.AddTombIdeCore(environment).AddTombIdeStudio(environment).AddTombIdeShell(environment).AddTombIdeAgent();

		Type[] contributors = [.. services.Where(static descriptor => descriptor.ServiceType == typeof(ICommandContributor)).Select(static descriptor => descriptor.ImplementationType).OfType<Type>()];

		CollectionAssert.IsSubsetOf(new[] { typeof(ProjectCommands), typeof(LevelCommands), typeof(PluginCommands), typeof(PlayCommands) }, contributors);
		Assert.AreEqual(1, services.Count(static descriptor => descriptor.ServiceType == typeof(AgentBridgeHost)), "One bridge in the shell; the studios have their own containers.");
		Assert.IsTrue(services.Any(static descriptor => descriptor.ServiceType == typeof(ProjectAgentController)));
	}
}
