using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Shell;
using TombEditor.Commands.View;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Modes command group: it declares the interactive ids of the type General that set how the user works, with the descriptor of an entry of the table, leaves the others of the type to the groups that own them,
/// and the entries of the type are one line each in the block of the family.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ModesGroupTests
{
    [TestMethod]
    public void TheGroupDeclaresTheInteractiveIdsOfTheTypeGeneral_ButThoseThatTheView_TheShellAndTheUndoClaim()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] others = [.. ViewCommandContributor.GeneralCommandIds, .. ShellCommandContributor.GeneralCommandIds, .. TombEditorUndoContributor.InteractiveCommandIds];
            string[] modes = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.General).Select(static command => command.Name).Except(others)];

            Assert.IsTrue(modes.Length > 30, "The group holds the mode switches, the tool keys, the highlighted splits and the step height.");
            CollectionAssert.IsSubsetOf(new[] { "CancelAnyAction", "Switch2DMode", "SwitchTool14", "IncreaseStepHeight", "HighlightSplit9" }, modes);

            foreach (string id in others)
                Assert.AreEqual(CommandType.General, CommandHandler.GetCommand(id).Type, id + " is a command of the family that another group claims.");

            InteractiveClaim.Verify<ModesCommandContributor>(rig, modes);
        });
    }

    [TestMethod]
    public void TheEntryOfEveryInteractiveCommandOfTheTypeIsOneLineOfTheGeneralBlock_AndCallsItsBody()
    {
        IReadOnlyDictionary<string, string> entries = InteractiveClaim.ReadOneLineEntries(CommandType.General, "Commands", "Modes", "GeneralInteractiveCommands.cs");
        string[] general = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.General).Select(static command => command.Name)];
        string block = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Commands", "Modes", "GeneralInteractiveCommands.cs"));

        // The command palette is declared under the name that its key and the palette share, a constant, so the block names it by that constant.
        CollectionAssert.AreEquivalent(general.Where(static name => name != CommandPaletteCommand.Name).ToArray(), entries.Keys.ToArray(), "Every command of the type is one line of the block.");
        Assert.AreEqual(1, Regex.Matches(block, "table\\.Add\\(CommandPaletteCommand\\.Name, \"[^\"\n]*\", CommandType\\.General, [^\n]*\\);\r?\n").Count, "The command palette is one line of the block.");
        InteractiveClaim.AssertNoStatementBodies(entries);
    }
}
