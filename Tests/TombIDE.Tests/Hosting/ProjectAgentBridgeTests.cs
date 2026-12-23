using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.Core.Game;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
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
	public void TheRelayConnectsToTheBridgesOfTheShellOnlyWhenTheyAreNamed()
	{
		Assert.AreSame(AgentTools.TombIdeProjects, ProjectAgentRelay.SelectTool([AgentBridgeOptions.DefaultRelayArgument, "projects"]));
		Assert.AreSame(AgentTools.TombIdeProjects, ProjectAgentRelay.SelectTool(["PROJECTS", AgentBridgeOptions.DefaultRelayArgument]));
		Assert.AreSame(AgentTools.TombIde, ProjectAgentRelay.SelectTool([AgentBridgeOptions.DefaultRelayArgument]), "The relay alone reaches the studios.");

		// The setup text of an agent names these arguments, and the entry point must find the relay in them.
		Assert.IsTrue(AgentBridgeRelay.IsRequested(AgentTools.TombIdeProjects.RelayArguments));
		Assert.AreSame(AgentTools.TombIdeProjects, ProjectAgentRelay.SelectTool(AgentTools.TombIdeProjects.RelayArguments));
	}

	[TestMethod]
	public void EveryCommandOfTheShell_IsOnTheListOfTheProjects_AndTheFileWritingOnesStartOff()
	{
		using var host = new CommandHost();

		// Making the descriptors reads none of the services; the host checks that each one is well formed.
		_ = host.Register(new ProjectCommands(null!, null!, null!, null!, null!, null!, null!, null!));
		_ = host.Register(new LevelCommands(null!, null!, null!, null!, null!, null!));
		_ = host.Register(new PluginCommands(null!, null!, null!));
		_ = host.Register(new PlayCommands(null!, null!, null!, null!, null!, null!, null!, TimeProvider.System));
		_ = host.Register(new BrandingCommands(null!, DescribeOnlyService.For<ILauncherRenamer>(), DescribeOnlyService.For<ILauncherIconService>(), DescribeOnlyService.For<IImageSlotStore>(), DescribeOnlyService.For<ISplashSettingsStore>()));
		_ = host.Register(new GameImageCommands(null!, DescribeOnlyService.For<IImageSlotStore>()));
		_ = host.Register(new ProjectSetupCommands(null!, null!, null!, null!, null!));
		_ = host.Register(new EngineCommands(null!, null!, null!, null!, null!));
		_ = host.Register(new PublishCommands(null!, null!, null!, null!));
		_ = host.Register(new LevelEditorCommands(null!, null!, null!));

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
}
