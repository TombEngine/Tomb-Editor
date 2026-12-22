using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Shell;
using TombEditor.Settings;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The Shell command group: it declares the interactive ids of the types Windows and Settings, and the commands of the type General that ask the main window and its panels, with the descriptor of
/// an entry of the table, and the entries of the types Windows and Settings are one line each in the block of their family.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ShellGroupTests
{
    // The table holds one layout switch for each saved layout, SwitchLayout1 first.
    private const string LayoutSwitch = "SwitchLayout";

    [TestMethod]
    public void TheGroupDeclaresTheInteractiveIdsOfTheTypesWindowsAndSettings_AndTheGeneralCommandsOfTheMainWindow_AsInteractiveWrappersWithTheTitlesOfBefore()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null);

            string[] shell = [.. CommandHandler.Commands.Where(static command => command.Type is CommandType.Windows or CommandType.Settings).Select(static command => command.Name)];
            string[] general = ["QuitEditor", "SamplePaletteFromTextures", "ResetPalette", "InPlaceSearchRooms", "InPlaceSearchItems", "InPlaceSearchTextures", "InPlaceSearchImportedGeometry", CommandPaletteCommand.Name];

            Assert.IsTrue(shell.Length > 25, "The group holds the Window menu, the layouts, the settings windows and the start of the other programs.");
            InteractiveClaim.Verify<ShellCommandContributor>(rig, [.. shell, .. general]);
        });
    }

    [TestMethod]
    public void TheEntryOfEveryInteractiveCommandOfTheTypeWindowsIsOneLineOfItsBlock_AndTheTableHoldsALayoutSwitchForEachSavedLayout()
    {
        IReadOnlyDictionary<string, string> entries = InteractiveClaim.ReadOneLineEntries(CommandType.Windows, "Commands", "Shell", "WindowInteractiveCommands.cs");
        string[] windows = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Windows).Select(static command => command.Name)];
        string[] layoutSwitches = [.. Enumerable.Range(1, UiStateSettings.MaxSavedLayouts).Select(static index => LayoutSwitch + index)];

        CollectionAssert.AreEquivalent(windows.Where(static name => !name.StartsWith(LayoutSwitch, StringComparison.Ordinal)).ToArray(), entries.Keys.ToArray());
        CollectionAssert.AreEqual(layoutSwitches, windows.Where(static name => name.StartsWith(LayoutSwitch, StringComparison.Ordinal)).ToArray(), "The table holds the layout switches, in order.");
        InteractiveClaim.AssertNoStatementBodies(entries);
    }

    [TestMethod]
    public void TheEntryOfEveryInteractiveCommandOfTheTypeSettingsIsOneLineOfItsBlock_AndCallsItsBody()
    {
        IReadOnlyDictionary<string, string> entries = InteractiveClaim.ReadOneLineEntries(CommandType.Settings, "Commands", "Shell", "SettingsInteractiveCommands.cs");
        string[] settings = [.. CommandHandler.Commands.Where(static command => command.Type == CommandType.Settings).Select(static command => command.Name)];

        CollectionAssert.AreEquivalent(settings, entries.Keys.ToArray(), "Every command of the type is one line of the block.");
        InteractiveClaim.AssertNoStatementBodies(entries);
    }
}
