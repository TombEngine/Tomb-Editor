using TombIDE.Core.Hosting;
using TombLib.Workbench.AgentBridge;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The switch of the agent relay is spelled in two places that cannot reference each other: the parser of the command line in Core (so that the switch is never taken for a file) and the
/// bridge of the Workbench (which the entry point asks, and which the agent snippets name). They must agree.
/// </summary>
[TestClass]
public class AgentRelaySwitchTests
{
	[TestMethod]
	public void CoreAndTheWorkbenchSpellTheSwitchTheSame()
		=> Assert.AreEqual(AgentBridgeOptions.DefaultRelayArgument, CommandLineOptions.AgentRelaySwitch);

	[TestMethod]
	public void TheParserOfCoreTakesTheSwitchOfTheWorkbenchForTheRelayAndNotForAFile()
	{
		CommandLineOptions options = CommandLineOptions.Parse(["x.trproj", AgentBridgeOptions.DefaultRelayArgument]);

		Assert.IsTrue(options.IsAgentRelay);
		CollectionAssert.AreEqual(new[] { "x.trproj" }, options.Files.ToArray());
	}

	[TestMethod]
	public void TheRelayIsFoundWithoutReadingTheRest()
	{
		Assert.IsTrue(AgentBridgeRelay.IsRequested(["x.trproj", "--MCP-RELAY"]));
		Assert.IsFalse(AgentBridgeRelay.IsRequested(["x.trproj"]));
	}
}
