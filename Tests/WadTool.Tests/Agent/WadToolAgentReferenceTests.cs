#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using WadTool.Agent;

namespace WadTool.Tests.Agent;

/// <summary>
/// The command reference of WadTool for agents: the committed file is what the catalog gives now, and the catalog that the reference composes without the window
/// describes the commands as the program does.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolAgentReferenceTests
{
    [TestMethod]
    public void TheCommittedReferenceIsCurrent()
        => AgentReferenceFiles.AssertCurrent(WadToolAgentReference.Create());

    // The value of a Lua property is sent as null to remove it, so a value that was left out by mistake never removes one.
    [TestMethod]
    public void EveryArgumentThatMayBeNullCanBeLeftOut()
        => AgentReferenceFiles.AssertEveryArgumentThatMayBeNullCanBeLeftOut(WadToolAgentReference.Create(), "object.setLuaProperties $.values[].value");

    [TestMethod]
    public void TheReferenceDescribesTheCommandsAsTheProgramDoes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            var program = new AgentToolReference(AgentTools.WadTool, WadToolAgentDefinition.Instructions, WadToolAgentDefinition.CreatePermissions(host.Host), [.. host.Host.Catalog.Descriptors]);

            Assert.AreEqual(AgentCommandReferenceWriter.Write(program), AgentCommandReferenceWriter.Write(WadToolAgentReference.Create()));
        });
    }
}
