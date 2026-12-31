using Microsoft.Extensions.DependencyInjection;
using TestSupport;
using TombIDE.ScriptingStudio.Agent;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Tests.Agent;

/// <summary>
/// The command reference of the Scripting Studio bridge for agents: the committed file is what the catalog gives now, and the catalog
/// that is made without a studio describes the commands as a running studio does.
/// </summary>
[TestClass]
public class StudioAgentReferenceTests
{
	[TestMethod]
	public void TheCommittedReferenceIsCurrent()
		=> AgentReferenceFiles.AssertCurrent(StudioAgentReference.Create());

	[TestMethod]
	public void EveryArgumentThatMayBeNullCanBeLeftOut()
		=> AgentReferenceFiles.AssertEveryArgumentThatMayBeNullCanBeLeftOut(StudioAgentReference.Create());

	[TestMethod]
	public void TheReferenceDescribesTheCommandsAsTheStudioDoes() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var host = studio.Provider.GetRequiredService<CommandHost>();
		var running = new AgentToolReference(AgentTools.TombIde, StudioAgentDefinition.Instructions, StudioAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors]);

		Assert.AreEqual(AgentCommandReferenceWriter.Write(running), AgentCommandReferenceWriter.Write(StudioAgentReference.Create()));
	});
}
