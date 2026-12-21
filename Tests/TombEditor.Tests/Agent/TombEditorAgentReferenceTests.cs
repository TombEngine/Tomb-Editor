using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Tests.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The command reference of Tomb Editor for agents: the committed file is what the catalog gives now, and the catalog that the reference composes without the window
/// describes the commands as the program does. The catalog is composed without WPF, so what these tests check about every command runs wherever .NET runs.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class TombEditorAgentReferenceTests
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

    [TestMethod]
    public void EveryArgumentThatMayBeNullCanBeLeftOut()
    {
        string[] required =
        [
            .. TombEditorAgentReference.Create().Catalog.SelectMany(static descriptor =>
                JsonSchemaCheck.FindRequiredNullableMembers(descriptor.ParameterSchema).Select(member => descriptor.Id + " " + member))
        ];

        Assert.AreEqual(0, required.Length, "These arguments may be null but have no default, so a call that leaves them out is refused: " + string.Join(", ", required));
    }

    [TestMethod]
    public void EveryCommandHasItsEnglishTitleDescriptionAndCategory()
    {
        string[] missing =
        [
            .. TombEditorAgentReference.Create().Catalog.SelectMany(static descriptor => new[] { descriptor.Title, descriptor.Description, descriptor.Category }
                .Where(static text => text is not null && TextKey().IsMatch(text))
                .Select(text => descriptor.Id + ": " + text))
        ];

        Assert.AreEqual(0, missing.Length, "A text that the English file lacks shows as its key: " + string.Join(", ", missing));
    }

    // A command group shows the key of a text that the language file lacks, such as Seams.Category. A legacy command has no description.
    [GeneratedRegex(@"^[A-Z][A-Za-z]*(\.[A-Z][A-Za-z]*)+$")]
    private static partial Regex TextKey();
}
