using Nickelony.Toolkit.KeyBindings;
using System.IO;
using TombEditor.Commands;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The command palette took the place of the menu search, so a key that the user set for the old command moves to the new one, once per file.
/// </summary>
[TestClass]
public class KeyBindingMigrationsTests
{
    private readonly List<string> _folders = [];

    [TestCleanup]
    public void DeleteFolders()
    {
        foreach (string folder in _folders.Where(Directory.Exists))
            Directory.Delete(folder, recursive: true);
    }

    [TestMethod]
    public void TheKeyOfTheMenuSearchMovesToTheCommandPaletteOnce_AndAnEntryOfTheOldNameThatTheUserMakesLaterStays()
    {
        string folder = Path.Combine(Path.GetTempPath(), "te-migration-tests-" + Guid.NewGuid().ToString("N"));

        _ = Directory.CreateDirectory(folder);
        _folders.Add(folder);

        string file = Path.Combine(folder, "TombEditorKeyBindings.json");

        File.WriteAllText(file, FileText("SearchMenus", "F9"));

        KeyBindingOverrides first = Load(file);

        Assert.AreEqual(CommandPaletteCommand.Name, first.Entries.Single().CommandId, "The entry of the old command is the entry of the new one.");
        Assert.AreEqual("F9", first.Entries.Single().Bindings.Single().Strokes.Single().KeyName);
        Assert.IsFalse(File.ReadAllText(file).Contains("SearchMenus", StringComparison.Ordinal), "The file was rewritten.");
        Assert.IsTrue(KeyBindingMigrations.IsApplied(file, KeyBindingMigrations.MenuSearchToCommandPalette), "The note beside the file says that the migration ran.");

        // The migration is done: an entry under the old name is not touched again.
        File.WriteAllText(file, FileText("SearchMenus", "F8"));

        Assert.AreEqual("SearchMenus", Load(file).Entries.Single().CommandId);
    }

    private static KeyBindingOverrides Load(string file)
        => Task.Run(() => new TombEditorKeyBindingOverrideStore(file).LoadAsync()).GetAwaiter().GetResult();

    // The text of a file as the Toolkit writes it, written by hand so that the test does not depend on the writer.
    private static string FileText(string commandId, string key)
        => "{\"version\":" + KeyBindingOverrides.CurrentVersion + ",\"commands\":[{\"id\":\"" + commandId + "\",\"bindings\":[{\"strokes\":[{\"key\":\"" + key + "\",\"modifiers\":\"\"}]}]}]}";
}
