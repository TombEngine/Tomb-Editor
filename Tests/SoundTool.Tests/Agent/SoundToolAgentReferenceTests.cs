#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Agent;
using TestSupport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;

namespace SoundTool.Tests.Agent;

/// <summary>
/// The command reference of SoundTool for agents: the committed file is what the catalog gives now, and the catalog that the reference composes without the window
/// describes the commands as the program does.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolAgentReferenceTests
{
    [TestMethod]
    public void TheCommittedReferenceIsCurrent()
        => AgentReferenceFiles.AssertCurrent(SoundToolAgentReference.Create());

    [TestMethod]
    public void EveryArgumentThatMayBeNullCanBeLeftOut()
        => AgentReferenceFiles.AssertEveryArgumentThatMayBeNullCanBeLeftOut(SoundToolAgentReference.Create());

    [TestMethod]
    public void TheReferenceDescribesTheCommandsAsTheProgramDoes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            var program = new AgentToolReference(AgentTools.SoundTool, SoundToolAgentDefinition.Instructions, SoundToolAgentDefinition.CreatePermissions(host.Host), [.. host.Host.Catalog.Descriptors]);

            Assert.AreEqual(AgentCommandReferenceWriter.Write(program), AgentCommandReferenceWriter.Write(SoundToolAgentReference.Create()));
        });
    }
}
