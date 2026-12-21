using System.IO;
using System.Security.Cryptography;
using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

[TestClass]
public sealed class LegacyConfigurationImporterTests
{
    [TestMethod]
    public async Task TheFirstStart_ImportsEverySettingOfTheOldFile_AndLeavesTheFileAsItIs()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("AllChanged.xml");
        byte[] before = SHA256.HashData(File.ReadAllBytes(folder.Files.LegacyConfigurationFile));

        using TombEditorSettingsHost host = await folder.StartAsync();
        IReadOnlyList<SettingValue> expected = new ConfigurationForwarder(typeof(LegacyConfigurationShape)).Capture(SettingsFolder.Deserialize(folder.Files.LegacyConfigurationFile));

        Assert.IsTrue(host.Import is { Done: true, FileFound: true, AlreadyDone: false });
        Assert.AreEqual(expected.Count, host.Import.Imported, "Each setting of the fixture differs from its default, so each one is written.");

        foreach ((SettingDescriptor descriptor, object? value) in expected)
        {
            Assert.IsTrue(host.Settings.IsSet(descriptor, SettingScopes.User), descriptor.Id + " is in the files.");
            Assert.IsTrue(SettingValueComparer.AreEqual(value, host.Settings.GetValue(descriptor)), descriptor.Id);
        }

        CollectionAssert.AreEqual(before, SHA256.HashData(File.ReadAllBytes(folder.Files.LegacyConfigurationFile)), "The old file is not changed.");
        Assert.IsTrue(File.Exists(folder.Files.ImportMarkerFile));
    }

    [TestMethod]
    public async Task TheUiState_GoesToItsOwnFile()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("AllChanged.xml");

        using (await folder.StartAsync())
        {
        }

        string settings = File.ReadAllText(folder.Files.SettingsFile);
        string state = File.ReadAllText(folder.Files.StateFile);

        Assert.IsTrue(settings.Contains("\"editor.undoDepth\"", StringComparison.Ordinal));
        Assert.IsTrue(settings.Contains("\"viewColors.selection\"", StringComparison.Ordinal));
        Assert.IsFalse(settings.Contains("\"state.", StringComparison.Ordinal), "The user settings file has no UI state.");
        Assert.IsTrue(state.Contains("\"state.windowPlacements\"", StringComparison.Ordinal));
        Assert.IsFalse(state.Contains("\"editor.", StringComparison.Ordinal), "The state file has no user setting.");
    }

    [TestMethod]
    public async Task TheImportRunsOnce_EvenWhenTheOldFileChangesLater()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("Older.xml");

        using (TombEditorSettingsHost first = await folder.StartAsync())
            Assert.AreEqual(50, first.Settings.Get(GeneralSettings.UndoDepth));

        folder.PlaceOldConfiguration("AllChanged.xml");

        using TombEditorSettingsHost second = await folder.StartAsync();

        Assert.IsTrue(second.Import.AlreadyDone);
        Assert.AreEqual(0, second.Import.Imported);
        Assert.AreEqual(50, second.Settings.Get(GeneralSettings.UndoDepth), "The second start reads the settings files only.");
    }

    [TestMethod]
    public async Task NoOldFile_MarksTheImportDone_AndTheDefaultsApply()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();

        Assert.IsTrue(host.Import is { Done: true, FileFound: false, Imported: 0 });
        Assert.IsTrue(File.Exists(folder.Files.ImportMarkerFile));
        Assert.IsFalse(File.Exists(folder.Files.SettingsFile), "Nothing is written when there is nothing to import.");
        Assert.AreEqual(GeneralSettings.UndoDepth.Default, host.Settings.Get(GeneralSettings.UndoDepth));
    }

    [TestMethod]
    public async Task AnOldFileThatIsNotXml_IsReported_AndNotTriedAgain()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("NotXml.xml");

        using TombEditorSettingsHost host = await folder.StartAsync();

        Assert.IsTrue(host.Import is { Done: true, FileFound: true, Imported: 0 });
        Assert.AreEqual(1, host.Import.Problems.Count);
        Assert.IsTrue(File.Exists(folder.Files.ImportMarkerFile));
        Assert.IsTrue(File.Exists(folder.Files.LegacyConfigurationFile), "The old file is never deleted.");
    }

    [TestMethod]
    public async Task AMalformedValue_IsReported_AndTheRestIsImported()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("Malformed.xml");

        using TombEditorSettingsHost host = await folder.StartAsync();

        Assert.IsTrue(host.Import.Done);
        Assert.AreEqual(12, host.Import.Problems.Count, string.Join("\n", host.Import.Problems));
        Assert.AreEqual(GeneralSettings.UndoDepth.Default, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual(12, host.Settings.Get(GeneralSettings.DefaultNewRoomSize));
    }

    [TestMethod]
    public async Task AValueThatTheUserAlreadySet_IsKept()
    {
        using var folder = new SettingsFolder();
        File.WriteAllText(folder.Files.SettingsFile, """{ "editor.undoDepth": 99 }""");
        folder.PlaceOldConfiguration("Older.xml");

        using TombEditorSettingsHost host = await folder.StartAsync();

        Assert.IsTrue(host.Import.Done);
        Assert.AreEqual(99, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual("Info", host.Settings.Get(GeneralSettings.LogMinimumLevel), "The settings that the user has not set are imported.");
    }

    [TestMethod]
    public async Task AWriteThatFails_LeavesTheImportForTheNextStart()
    {
        using var folder = new SettingsFolder();
        File.WriteAllText(folder.Files.StateFile, "{ broken");
        folder.PlaceOldConfiguration("Older.xml");

        using (TombEditorSettingsHost host = await folder.StartAsync())
        {
            Assert.IsFalse(host.Import.Done);
            Assert.IsFalse(File.Exists(folder.Files.ImportMarkerFile));
            Assert.IsFalse(File.Exists(folder.Files.SettingsFile), "Nothing of the import is written when one of the files refuses it.");
        }

        File.Delete(folder.Files.StateFile);

        using TombEditorSettingsHost next = await folder.StartAsync();

        Assert.IsTrue(next.Import is { Done: true, AlreadyDone: false });
        Assert.AreEqual(50, next.Settings.Get(GeneralSettings.UndoDepth));
    }

    [TestMethod]
    public async Task TheImportedSettings_ReadBackAsTheOldFileAfterARestart()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("AllChanged.xml");

        using (await folder.StartAsync())
        {
        }

        using TombEditorSettingsHost restarted = await folder.StartAsync();
        var forwarder = new ConfigurationForwarder(typeof(LegacyConfigurationShape));
        var configuration = new LegacyConfigurationShape();
        forwarder.Apply(restarted.Settings, configuration);

        IReadOnlyList<SettingValue> expected = forwarder.Capture(SettingsFolder.Deserialize(folder.Files.LegacyConfigurationFile));
        IReadOnlyList<SettingValue> actual = forwarder.Capture(configuration);

        for (int index = 0; index < expected.Count; index++)
            Assert.IsTrue(SettingValueComparer.AreEqual(expected[index].Value, actual[index].Value), expected[index].Descriptor.Id);
    }

    [TestMethod]
    public async Task TheRecentFilesOfTheApplicationSettings_AreImportedOnce_UnlessTheUserHasAList()
    {
        using var folder = new SettingsFolder();
        string[] recent = [@"C:\Levels\one.prj2", @"C:\Levels\two.prj2"];

        using (TombEditorSettingsHost first = await TombEditorSettingsHost.StartAsync(folder.Files, legacyRecentFiles: recent))
            CollectionAssert.AreEqual(recent, first.Settings.Get(UiStateSettings.RecentLevelFiles).ToArray(), "There is no old file, and the recent files are imported all the same.");

        using (TombEditorSettingsHost second = await TombEditorSettingsHost.StartAsync(folder.Files, legacyRecentFiles: [@"C:\Levels\three.prj2"]))
            CollectionAssert.AreEqual(recent, second.Settings.Get(UiStateSettings.RecentLevelFiles).ToArray(), "The import ran once.");

        using var other = new SettingsFolder();
        File.WriteAllText(other.Files.StateFile, """{ "state.recentLevelFiles": [ "C:\\Mine.prj2" ] }""");

        using TombEditorSettingsHost kept = await TombEditorSettingsHost.StartAsync(other.Files, legacyRecentFiles: recent);

        CollectionAssert.AreEqual(new[] { @"C:\Mine.prj2" }, kept.Settings.Get(UiStateSettings.RecentLevelFiles).ToArray(), "A list that the settings hold is kept.");
    }
}
