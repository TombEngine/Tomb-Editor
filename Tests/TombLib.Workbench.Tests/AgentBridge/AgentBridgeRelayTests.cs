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

        Assert.IsFalse(AgentBridgeRelay.TryRun([], AgentTools.TombIdeProjects, settingsFile));
        Assert.IsFalse(AgentBridgeRelay.TryRun(["project.trproj", AgentBridgeOptions.DefaultRelayArgument], AgentTools.TombIdeProjects, settingsFile), "A later argument never starts the relay.");
        Assert.IsFalse(AgentBridgeRelay.TryRun(["project.trproj"], AgentTools.TombIdeProjects, settingsFile));
    }
}
