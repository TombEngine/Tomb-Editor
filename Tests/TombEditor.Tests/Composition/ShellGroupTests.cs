using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Shell;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Shell command group: it declares the legacy ids of the types Windows and Settings as the legacy contributor did, and the entries of each type are one line each in the block of its family.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ShellGroupTests
{
    // The layout switches are declared by one line in a loop, one for each saved layout.
    private const string LayoutSwitch = "SwitchLayout";

    [TestMethod]
    public void TheGroupDeclaresTheLegacyIdsOfTheTypesWindowsAndSettings_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] shell = [.. CommandHandler.Commands.Where(static command => command.Type is CommandType.Windows or CommandType.Settings).Select(static command => command.Name)];

            Assert.IsTrue(shell.Length > 25, "The group holds the Window menu, the layouts, the settings windows and the start of the other programs.");
            LegacyClaimChecks.AssertDeclaredByGroup<ShellCommandContributor>(rig, shell);
        });
    }

    [TestMethod]
    public void TheEntryOfEveryLegacyCommandOfTheTypeWindowsIsOneLineOfItsBlock_AndTheLayoutSwitchesAreOneLineInALoop()
    {
        IReadOnlyDictionary<string, string> entries = LegacyClaimChecks.ReadOneLineEntries(CommandType.Windows, "Commands", "Shell", "WindowLegacyCommands.cs");
        string block = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Commands", "Shell", "WindowLegacyCommands.cs"));
        string[] windows = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Windows).Select(static command => command.Name)];

        CollectionAssert.AreEquivalent(windows.Where(static name => !name.StartsWith(LayoutSwitch, StringComparison.Ordinal)).ToArray(), entries.Keys.ToArray());
        Assert.IsTrue(windows.Any(static name => name.StartsWith(LayoutSwitch, StringComparison.Ordinal)), "The table holds the layout switches.");
        StringAssert.Contains(block, "table.Add(\"" + LayoutSwitch + "\" + visibleLayoutIndex, \"Switch to layout \" + visibleLayoutIndex, CommandType.Windows, args => args.Editor.SwitchLayout(currentLayoutIndex));");
        LegacyClaimChecks.AssertNoStatementBodies(entries);
    }

    [TestMethod]
    public void TheEntryOfEveryLegacyCommandOfTheTypeSettingsIsOneLineOfItsBlock_AndCallsItsBody()
    {
        IReadOnlyDictionary<string, string> entries = LegacyClaimChecks.ReadOneLineEntries(CommandType.Settings, "Commands", "Shell", "SettingsLegacyCommands.cs");
        string[] settings = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Settings).Select(static command => command.Name)];

        CollectionAssert.AreEquivalent(settings, entries.Keys.ToArray(), "Every command of the type is one line of the block.");
        LegacyClaimChecks.AssertNoStatementBodies(entries);
    }
}
