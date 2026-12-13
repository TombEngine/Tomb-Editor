using System.IO;
using System.Text.RegularExpressions;
using TestSupport;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The switch of the keys from the old filter and the hotkey table of the configuration to the router and the file of the key bindings: what is gone, and the order of the start that the migration needs.
/// </summary>
[TestClass]
public partial class KeySwitchTests
{
    // The files that may still say UI_Hotkeys in code: the property of the configuration, which stays as legacy data so that an older version finds its keys (DECISIONS H.7), and the migration,
    // which reads the element of the XML by its name, once, when the file of the key bindings is missing.
    private static readonly string[] s_codeAllowed = ["Configuration.cs", "HotkeyMigrationStartup.cs"];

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
    public void TheOldKeyFilterAndItsHelpersAreGone()
    {
        Assert.IsFalse(File.Exists(Path.Combine(Golden.RepositoryRoot, "TombEditor", "MainWindow.Hotkeys.cs")));
        Assert.IsFalse(File.Exists(Path.Combine(Golden.RepositoryRoot, "TombEditor", "KeyBindingsWrapper.cs")));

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
    public void TheProgramMigratesBeforeAnythingThatCanRewriteTheXml_AndOnlyWhenItIsNoBatchRun()
    {
        string source = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Program.cs"));
        int migration = source.IndexOf("HotkeyMigrationStartup.RunWhenMissing", StringComparison.Ordinal);

        Assert.IsTrue(migration > 0, "Program.cs starts the migration.");
        Assert.AreEqual(1, Regex.Count(source, "HotkeyMigrationStartup\\.RunWhenMissing"), "The migration is called once.");
        Assert.IsTrue(migration > source.IndexOf("LoadOrUseDefault<Configuration>", StringComparison.Ordinal), "The path of the file is known after the load.");
        Assert.IsTrue(migration > source.IndexOf("MigrateLegacyBrightness()", StringComparison.Ordinal), "The migrations of the configuration that do not save come first.");

        foreach (string writer in new[] { "ThemeSelectionStore.FromDelegates", "InitializeWPF", "SaveTry()" })
            Assert.IsTrue(migration < source.IndexOf(writer, StringComparison.Ordinal), writer + " can write the XML, so the migration comes first.");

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
        Assert.IsTrue(Regex.IsMatch(source, "TombEditorKeys\\.StartAsync\\(\\w+, this, toolboxScopes, dockManager, editorDockManager\\)"), "The router is attached to the window, to the two floating toolboxes and to the floating windows of both docking managers.");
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
