using TestSupport;
using TombEditor.Agent;
using TombEditor.Tests.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The command reference of Tomb Editor for agents: the committed file is what the catalog gives now, and the catalog that the reference composes without the window
/// describes the commands as the program does.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentReferenceTests
{
    [TestMethod]
    public void TheCommittedReferenceIsCurrent()
        => AgentReferenceFiles.AssertCurrent(TombEditorAgentReference.Create());

    [TestMethod]
    public void TheReferenceDescribesTheCommandsAsTheProgramDoes()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(editor: null, localized: true);

            var program = new AgentToolReference(
                AgentTools.TombEditor,
                TombEditorAgentDefinition.Instructions,
                TombEditorAgentDefinition.CreatePermissions(rig.Host),
                [.. rig.Host.Catalog.Descriptors]);

            Assert.AreEqual(AgentCommandReferenceWriter.Write(program), AgentCommandReferenceWriter.Write(TombEditorAgentReference.Create()));
        });
    }
}
