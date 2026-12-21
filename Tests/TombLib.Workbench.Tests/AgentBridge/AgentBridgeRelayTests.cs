using System.IO;
using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

[TestClass]
public class AgentBridgeRelayTests
{
    [TestMethod]
    public void TheRelayRunsOnlyForTheFirstArgument()
    {
        string settingsFile = Path.Combine(Path.GetTempPath(), "never-read.json");

        Assert.IsFalse(AgentBridgeRelay.TryRun([], AgentTools.WadTool, settingsFile));
        Assert.IsFalse(AgentBridgeRelay.TryRun(["file.wad2", AgentBridgeOptions.DefaultRelayArgument], AgentTools.WadTool, settingsFile), "A later argument never starts the relay.");
        Assert.IsFalse(AgentBridgeRelay.TryRun(["file.wad2"], AgentTools.WadTool, settingsFile));
    }
}
