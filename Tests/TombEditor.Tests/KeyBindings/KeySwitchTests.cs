using System.IO;
using System.Text.RegularExpressions;
using TestSupport;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The keys of the router and the file of the key bindings: nothing reads the hotkey table of the configuration, no thread filter or hotkey helper is left, and the migration starts in the order it needs.
/// </summary>
[TestClass]
public partial class KeySwitchTests
{
    // The one file that may still say UI_Hotkeys in code: the migration, which reads the element of the XML by its name, once, when the file of the key bindings is
    // missing. The XML stays as it is, so that an older version finds its keys.
    private static readonly string[] s_codeAllowed = ["HotkeyMigrationStartup.cs"];

    [TestMethod]
    public void NothingReadsOrWritesTheHotkeyTableOfTheConfiguration_ButTheMigrationOfTheXml()
    {
        var offenders = new List<string>();

        foreach (string file in FindSources())
        {
            string[] lines = File.ReadAllLines(file);

            for (int index = 0; index < lines.Length; index++)
            {
                if (!lines[index].Contains("UI_Hotkeys", StringComparison.Ordinal))
                    continue;

                bool isComment = lines[index].TrimStart().StartsWith("//", StringComparison.Ordinal);

                if (!isComment && !s_codeAllowed.Contains(Path.GetFileName(file), StringComparer.Ordinal))
                    offenders.Add($"{Path.GetRelativePath(Golden.RepositoryRoot, file)}({index + 1}): {lines[index].Trim()}");
            }
        }

        Assert.AreEqual(0, offenders.Count, "UI_Hotkeys is read or written outside the configuration:\n" + string.Join("\n", offenders));
    }

    [TestMethod]
    public void NoSourceUsesTheThreadFilterOrTheHotkeyHelpers()
    {
        foreach (string file in FindSources())
        {
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                    continue;

                foreach (string name in new[] { "ThreadFilterMessage", "InstallHotkeyFilter", "RemoveHotkeyFilter", "ExecuteHotkey", "KeyBindingsWrapper", "RefreshHotkeyText" })
                    Assert.IsFalse(line.Contains(name, StringComparison.Ordinal), $"{Path.GetFileName(file)} still uses {name}: {line.Trim()}");
            }
        }
    }

    [TestMethod]
    public void TheProgramMigratesTheKeysAfterTheSettingsAndBeforeAnythingSaves_AndOnlyWhenItIsNoBatchRun()
    {
        string source = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Program.cs"));
        int migration = source.IndexOf("HotkeyMigrationStartup.RunWhenMissing", StringComparison.Ordinal);

        Assert.IsTrue(migration > 0, "Program.cs starts the migration.");
        Assert.AreEqual(1, Regex.Count(source, "HotkeyMigrationStartup\\.RunWhenMissing"), "The migration is called once.");
        Assert.IsTrue(migration > source.IndexOf("settingsFiles.LegacyConfigurationFile", StringComparison.Ordinal), "The path of the old XML configuration is known before the migration.");
        Assert.IsTrue(migration > source.IndexOf("StartSettings(settingsFiles, initialEvents)", StringComparison.Ordinal), "The settings, which import the XML once and never write it, are read first.");
        Assert.IsFalse(source.Contains("SaveTry()", StringComparison.Ordinal), "Nothing in the program writes the XML configuration.");

        foreach (string writer in new[] { "ThemeSelectionStore.FromDelegates", "InitializeWPF", "FlushSettings(settingsHost)" })
            Assert.IsTrue(migration < source.IndexOf(writer, StringComparison.Ordinal), writer + " saves the settings, so the migration of the keys comes first.");

        // The guard encloses the call: the statement that the condition governs is the call itself.
        Assert.IsTrue(MigrationUnderTheBatchGuard().IsMatch(source), "The call is the statement of the `if (!doBatchCompile)` guard, so batch mode starts nothing new.");
        Assert.IsTrue(source.Contains("TombEditorUserData.KeyBindingsFile", StringComparison.Ordinal));
        Assert.IsTrue(source.Contains("initialEvents", StringComparison.Ordinal), "The log of the migration is the list of the early events, because the logging is not set up yet.");
    }

    [TestMethod]
    public void TheMainWindowStartsTheRouterForItself_TheToolboxesAndBothDockingManagers()
    {
        string source = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "MainWindow.xaml.cs"));

        Assert.IsTrue(source.Contains("_toolPalette, _objectBrushToolbox", StringComparison.Ordinal), "Both floating toolboxes are scopes.");
        Assert.IsTrue(source.Contains("_commands.StartKeysAsync(this, toolboxScopes, dockManager, editorDockManager)", StringComparison.Ordinal), "The router is attached to the window, to the two floating toolboxes and to the floating windows of both docking managers.");

        string commands = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Commands", "WindowCommands.cs"));

        Assert.IsTrue(commands.Contains("keys.StartAsync(window, scopes, managers)", StringComparison.Ordinal), "The commands of the window hand all of them to the keys.");
    }

    private static IEnumerable<string> FindSources()
    {
        string folder = Path.Combine(Golden.RepositoryRoot, "TombEditor");

        return Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(static file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".xaml", StringComparison.Ordinal))
            .Where(static file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    [GeneratedRegex("if \\(!doBatchCompile\\)\\s*HotkeyMigrationStartup\\.RunWhenMissing\\([^;]*\\);")]
    private static partial Regex MigrationUnderTheBatchGuard();
}
