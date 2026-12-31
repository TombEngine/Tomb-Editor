#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NLog;
using SoundTool.Settings;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using TombLib.Utils;
using TombLib.WPF;

namespace SoundTool.Tests;

/// <summary>
/// The JSON settings of SoundTool: where the file lives, the migration from the XML configuration and the list of recent files of the earlier versions,
/// and the round trip of the store. Every file is in a folder of the test, never in the real user data.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolSettingsTests
{
    [TestMethod]
    public void TheVariableOfTheEnvironmentIsRead()
    {
        string? before = Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, @"D:\Tests\Root");

            Assert.AreEqual(@"D:\Tests\Root\SoundTool\SoundToolSettings.json", SoundToolUserData.SettingsFile);
            Assert.AreEqual(@"D:\Tests\Root\SoundTool\SoundToolKeyBindings.json", SoundToolUserData.KeyBindingsFile);
        }
        finally
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, before);
        }
    }

    [TestMethod]
    public void TheDefaultsAreThoseOfTheXmlConfiguration()
    {
        var defaults = new SoundToolSettings();
        var legacy = new Configuration();

        Assert.AreEqual(legacy.Log_MinLevel.Name, defaults.LogMinLevel);
        Assert.AreEqual(legacy.Log_WriteToFile, defaults.LogWriteToFile);
        Assert.AreEqual(legacy.Log_ArchiveN, defaults.LogArchiveCount);
        Assert.AreEqual(legacy.SoundTool_LastMainSFXPath, defaults.LastMainSfxPath);
        Assert.AreEqual(legacy.SoundTool_AllowMultipleInstances, defaults.AllowMultipleInstances);
        Assert.AreEqual(legacy.Window_FormMain_Size.Width, defaults.Window.Width);
        Assert.AreEqual(legacy.Window_FormMain_Size.Height, defaults.Window.Height);
        Assert.IsNull(defaults.Window.Left);
        Assert.IsNull(defaults.ColorThemeId);
        Assert.AreEqual(0, defaults.RecentFiles.Count);
    }

    [TestMethod]
    public void TheMigrationCarriesEveryValueOfTheOldConfigurationAndTheRecentFiles()
    {
        var legacy = new Configuration
        {
            SoundTool_ReferenceProject = @"C:\Levels\Reference.prj2",
            SoundTool_LastCatalogPath = @"C:\Sounds\catalog.xml",
            SoundTool_LastMainSFXSamplePath = @"C:\Samples",
            SoundTool_LastMainSFXPath = @"C:\Game\MAIN",
            SoundTool_AllowMultipleInstances = true,
            UI_ColorTheme = "darkui.classic",
            Window_FormMain_Position = new Point(40, 60),
            Window_FormMain_Size = new Size(1000, 700),
            Window_FormMain_Maximized = true,
            Log_MinLevel = NLog.LogLevel.Warn,
            Log_WriteToFile = false,
            Log_ArchiveN = 5
        };

        var settings = SoundToolSettingsMigration.FromLegacy(legacy, [@"C:\Sounds\catalog.xml", @"C:\Sounds\other.xml"]);

        Assert.AreEqual(@"C:\Levels\Reference.prj2", settings.ReferenceProject);
        Assert.AreEqual(@"C:\Sounds\catalog.xml", settings.LastCatalogPath);
        Assert.AreEqual(@"C:\Samples", settings.LastMainSfxSamplePath);
        Assert.AreEqual(@"C:\Game\MAIN", settings.LastMainSfxPath);
        Assert.IsTrue(settings.AllowMultipleInstances);
        Assert.AreEqual("darkui.classic", settings.ColorThemeId);
        Assert.AreEqual(new SoundToolWindowPlacement(40, 60, 1000, 700, true), settings.Window);
        Assert.AreEqual("Warn", settings.LogMinLevel);
        Assert.IsFalse(settings.LogWriteToFile);
        Assert.AreEqual(5, settings.LogArchiveCount);
        CollectionAssert.AreEqual(new[] { @"C:\Sounds\catalog.xml", @"C:\Sounds\other.xml" }, RecentFileList.NewestFirst(settings.RecentFiles).ToArray());
    }

    [TestMethod]
    public void TheMigrationOfAFreshInstallIsTheDefaults_AndKeepsAtMostTenRecentFiles()
    {
        var settings = SoundToolSettingsMigration.FromLegacy(new Configuration(), null);

        Assert.AreEqual(new SoundToolSettings().LastMainSfxPath, settings.LastMainSfxPath);
        Assert.IsNull(settings.Window.Left, "The old default position (-1) means that the system chooses the place.");
        Assert.IsNull(settings.Window.Top);
        Assert.AreEqual(0, settings.RecentFiles.Count);

        string[] many = [.. Enumerable.Range(0, 15).Select(index => @"C:\Sounds\" + index + ".xml")];

        Assert.AreEqual(10, SoundToolSettingsMigration.FromLegacy(new Configuration(), many).RecentFiles.Count);
    }

    [TestMethod]
    [DataRow(-1920, 60)]
    [DataRow(40, -1000)]
    [DataRow(-1, 60)]
    public void TheMigrationKeepsAPlaceLeftOfTheMainMonitorOrAboveIt(int left, int top)
    {
        var settings = SoundToolSettingsMigration.FromLegacy(new Configuration { Window_FormMain_Position = new Point(left, top) }, null);

        Assert.AreEqual((left, top), (settings.Window.Left, settings.Window.Top));
    }

    [TestMethod]
    public void APlaceLeftOfTheMainMonitorIsGivenToTheWindow_AndKeptAgain()
    {
        var settings = new MemorySoundToolSettings(new SoundToolSettings { Window = new SoundToolWindowPlacement(-1500, -40, 900, 650) });
        var store = new SettingsWindowPlacementStore(settings);

        Assert.AreEqual(new StoredWindowPlacement(new Point(-1500, -40), new Size(900, 650), false), store.Read("Main"));

        store.Write("Main", new StoredWindowPlacement(new Point(-1400, -30), new Size(910, 660), false));
        Assert.AreEqual(new SoundToolWindowPlacement(-1400, -30, 910, 660), settings.Current.Window);

        store.Write("Main", new StoredWindowPlacement(null, null, true));
        Assert.AreEqual(new SoundToolWindowPlacement(-1400, -30, 910, 660, true), settings.Current.Window, "A maximized window keeps the place that it returns to.");
    }

    [TestMethod]
    public void TheZeroThatTheEarlierVersionsWroteForTheOldLogs_IsTheNewDefault()
        => Assert.AreEqual(3, SoundToolSettingsMigration.FromLegacy(new Configuration { Log_ArchiveN = 0 }, null).LogArchiveCount);

    [TestMethod]
    [DataRow("60", null, "darkui.black")]
    [DataRow("90", null, null)]
    [DataRow("75", "darkui.dark", "darkui.black")]
    [DataRow("50", "darkui.classic", "darkui.classic")]
    public void TheMigrationTurnsTheOldBrightnessIntoATheme(string brightness, string? theme, string? expected)
    {
        var settings = SoundToolSettingsMigration.FromLegacy(new Configuration { UI_FormColor_Brightness = brightness, UI_ColorTheme = theme }, null);

        Assert.AreEqual(expected, settings.ColorThemeId);
    }

    [TestMethod]
    public void TheStoreWritesTheMigratedFileOnceAndReadsItBack()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundTool", "SoundToolSettings.json");
        int migrations = 0;

        var store = SoundToolSettingsStore.Open(file, () =>
        {
            migrations++;

            return new SoundToolSettings { ReferenceProject = "ref.prj2", RecentFiles = Entries("a.xml") };
        });

        Assert.AreEqual(1, migrations);
        Assert.IsTrue(File.Exists(file), "The first file is written at once.");
        Assert.AreEqual("ref.prj2", store.Current.ReferenceProject);

        string text = File.ReadAllText(file);

        StringAssert.Contains(text, "\"version\": 2");
        StringAssert.Contains(text, "\"referenceProject\": \"ref.prj2\"");

        var reopened = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists, so nothing is migrated."));

        Assert.AreEqual("ref.prj2", reopened.Current.ReferenceProject);
        CollectionAssert.AreEqual(new[] { "a.xml" }, RecentFileList.NewestFirst(reopened.Current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void AChangeIsWrittenAtOnce_AndTheRoundTripKeepsEveryValue()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        store.Update(settings => settings with
        {
            ReferenceProject = @"C:\Levels\One.prj2",
            LastCatalogPath = @"C:\Sounds\one.xml",
            LastMainSfxSamplePath = @"C:\Samples",
            LastMainSfxPath = @"C:\Game\MAIN",
            AllowMultipleInstances = true,
            ColorThemeId = "darkui.light",
            Window = new SoundToolWindowPlacement(10, 20, 900, 600, true),
            LogMinLevel = "Error",
            LogWriteToFile = false,
            LogArchiveCount = 5,
            RecentFiles = Entries("x.xml", "y.xml")
        });

        var reopened = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var current = reopened.Current;

        Assert.AreEqual(@"C:\Levels\One.prj2", current.ReferenceProject);
        Assert.AreEqual(@"C:\Sounds\one.xml", current.LastCatalogPath);
        Assert.AreEqual(@"C:\Samples", current.LastMainSfxSamplePath);
        Assert.AreEqual(@"C:\Game\MAIN", current.LastMainSfxPath);
        Assert.IsTrue(current.AllowMultipleInstances);
        Assert.AreEqual("darkui.light", current.ColorThemeId);
        Assert.AreEqual(new SoundToolWindowPlacement(10, 20, 900, 600, true), current.Window);
        Assert.AreEqual("Error", current.LogMinLevel);
        Assert.IsFalse(current.LogWriteToFile);
        Assert.AreEqual(5, current.LogArchiveCount);
        CollectionAssert.AreEqual(new[] { "x.xml", "y.xml" }, RecentFileList.NewestFirst(current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void TheStoreNormalizesTheRecentFilesAndTheLogLevel()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        store.Update(settings => settings with
        {
            LogMinLevel = "Loud",
            LogArchiveCount = -4,
            RecentFiles = [.. Enumerable.Range(0, 14).Select(index => new RecentFileEntry("f" + (index % 12) + ".xml", Now.AddSeconds(index)))]
        });

        Assert.AreEqual("Debug", store.Current.LogMinLevel, "An unknown level is the default.");
        Assert.AreEqual(0, store.Current.LogArchiveCount);
        Assert.AreEqual(14, store.Current.RecentFiles.Count, "The store leaves the list as it is, so the file holds what the merge removes later; the list that is shown is folded and capped.");
        Assert.AreEqual(10, RecentFileList.NewestFirst(store.Current.RecentFiles).Count, "At most ten, and no file twice.");
    }

    [TestMethod]
    public void TheCountOfLogsThatAnEarlierBuildStoredIsNoChoiceOfTheUser()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 1, \"logArchiveCount\": 0 }");

        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        Assert.AreEqual(3, store.Current.LogArchiveCount);

        store.Update(static settings => settings with { LogArchiveCount = 0 });

        Assert.AreEqual(0, SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.LogArchiveCount, "A 0 that is set now stays.");
    }

    [TestMethod]
    public void AFileThatIsNotSettingsIsSetAsideUnderANameOfItsOwn_AndTheDefaultsApplyWithoutMigrating()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var startupLog = new List<LogEventInfo>();

        File.WriteAllText(file, "{ this is not json");

        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("A damaged file is not a missing one."), startupLog);

        Assert.AreEqual(new SoundToolSettings().LastMainSfxPath, store.Current.LastMainSfxPath);
        Assert.IsFalse(store.IsReadOnly);
        Assert.AreEqual(1, Directory.GetFiles(folder.Path, "SoundToolSettings.json.corrupt-*").Length, "The damaged file is kept for the user.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn), "The warning waits for the log to start.");

        store.Update(settings => settings with { AllowMultipleInstances = true });

        Assert.IsTrue(SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.AllowMultipleInstances, "The program writes its settings again.");

        // Another damaged file does not replace the first backup.
        File.WriteAllText(file, "{ and another");
        SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        string[] backups = Directory.GetFiles(folder.Path, "SoundToolSettings.json.corrupt-*");

        Assert.AreEqual(2, backups.Length);
        CollectionAssert.AreEquivalent(new[] { "{ this is not json", "{ and another" }, backups.Select(File.ReadAllText).ToArray());
    }

    [TestMethod]
    public void AFileOfANewerVersionIsLeftAlone_AndTheSessionKeepsItsChangesInMemory()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        const string Newer = "{ \"version\": 99, \"referenceProject\": \"from the future\", \"somethingNew\": 1 }";
        var startupLog = new List<LogEventInfo>();

        File.WriteAllText(file, Newer);

        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."), startupLog);

        Assert.IsTrue(store.IsReadOnly);
        Assert.AreEqual(string.Empty, store.Current.ReferenceProject, "The defaults apply, not a guess at the newer file.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn));

        store.Update(settings => settings with { AllowMultipleInstances = true });

        Assert.IsTrue(store.Current.AllowMultipleInstances, "The change lives in memory.");
        Assert.AreEqual(Newer, File.ReadAllText(file), "The file is never written.");
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.corrupt*").Length, "The file is not set aside.");
    }

    [TestMethod]
    public void AChangeThatAnotherInstanceMadeToTheFileDoesNotLoseOurChange()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var first = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var second = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        second.Update(settings => settings with { ReferenceProject = "from the second" });
        first.Update(settings => settings with { LastCatalogPath = "from the first" });

        Assert.AreEqual("from the first", first.Current.LastCatalogPath, "Our change is in effect.");

        var third = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        Assert.AreEqual("from the first", third.Current.LastCatalogPath, "Our change reached the file.");
        Assert.AreEqual("from the second", third.Current.ReferenceProject, "The change of the other instance is merged, not overwritten.");
    }

    [TestMethod]
    public void ALockedFileKeepsTheChangeInMemory_AndTheNextChangeWritesBoth()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Update(settings => settings with { ReferenceProject = "locked out" });

            Assert.AreEqual("locked out", store.Current.ReferenceProject, "The change is in effect although the write failed.");
        }

        Assert.AreEqual(string.Empty, SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.ReferenceProject, "Nothing reached the file while it was locked.");

        store.Update(settings => settings with { LastCatalogPath = "after the lock" });

        var reopened = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current;

        Assert.AreEqual("locked out", reopened.ReferenceProject, "The document is written whole, so the earlier change arrives too.");
        Assert.AreEqual("after the lock", reopened.LastCatalogPath);
    }

    [TestMethod]
    public void AFileThatCannotBeCreatedStillGivesTheMigratedSettingsToTheSession()
    {
        using var folder = new TemporaryFolder();
        string blocker = Path.Combine(folder.Path, "not-a-folder");

        File.WriteAllText(blocker, "a file where the folder should be");

        var store = SoundToolSettingsStore.Open(
            Path.Combine(blocker, "SoundToolSettings.json"),
            static () => new SoundToolSettings { ReferenceProject = "migrated" });

        Assert.AreEqual("migrated", store.Current.ReferenceProject, "The write failed, and the session uses the migrated values.");

        store.Update(settings => settings with { AllowMultipleInstances = true });

        Assert.IsTrue(store.Current.AllowMultipleInstances);
        Assert.AreEqual("migrated", store.Current.ReferenceProject);
    }

    [TestMethod]
    public void AnInstallFolderThatCannotBeWrittenGivesTheDefaults_AndALoggedWarning()
    {
        var startupLog = new List<LogEventInfo>();

        var settings = SoundToolSettingsMigration.ReadInstalled(startupLog, static () => throw new UnauthorizedAccessException("The install folder is read only."));

        Assert.AreEqual(new SoundToolSettings().LastMainSfxPath, settings.LastMainSfxPath);
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is UnauthorizedAccessException));
    }

    [TestMethod]
    public void NullStringsOfAHandEditedFileBecomeEmptyStrings()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 1, \"referenceProject\": null, \"lastCatalogPath\": null, \"lastMainSfxSamplePath\": null, \"lastMainSfxPath\": null, \"logMinLevel\": null, \"recentFiles\": null, \"window\": null }");

        var current = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current;

        Assert.AreEqual(string.Empty, current.ReferenceProject);
        Assert.AreEqual(string.Empty, current.LastCatalogPath);
        Assert.AreEqual(string.Empty, current.LastMainSfxSamplePath);
        Assert.AreEqual(string.Empty, current.LastMainSfxPath);
        Assert.AreEqual("Debug", current.LogMinLevel);
        Assert.AreEqual(0, current.RecentFiles.Count);
        Assert.AreEqual(new SoundToolWindowPlacement(), current.Window);
    }

    [TestMethod]
    public void AfterAMergeTheSessionHoldsWhatTheOtherInstanceChanged_AndDoesNotUndoItWithTheNextChange()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var first = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var second = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        second.Update(settings => settings with { ReferenceProject = "from the second" });
        first.Update(settings => settings with { LastCatalogPath = "from the first" });

        Assert.AreEqual("from the second", first.Current.ReferenceProject, "The merge brought the other change into the session.");

        first.Update(settings => settings with { AllowMultipleInstances = true });

        var reopened = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current;

        Assert.AreEqual("from the second", reopened.ReferenceProject, "The next change of the first instance does not set it back.");
        Assert.AreEqual("from the first", reopened.LastCatalogPath);
        Assert.IsTrue(reopened.AllowMultipleInstances);
    }

    [TestMethod]
    public void TheRecentFilesOfTwoInstancesAreMergedInTheOrderOfTheirTimes_AndCapped()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var first = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var second = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        first.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "a.xml", Now) });
        second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "b.xml", Now.AddMinutes(1)) });
        first.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "c.xml", Now.AddMinutes(2)) });
        second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "a.xml", Now.AddMinutes(3)) });

        CollectionAssert.AreEqual(
            new[] { "a.xml", "c.xml", "b.xml" },
            RecentFileList.NewestFirst(SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles).ToArray(),
            "The newest time wins for a file that both opened, and the rest is in the order of the times.");

        for (int index = 0; index < 12; index++)
            second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "s" + index + ".xml", Now.AddMinutes(10 + index)) });

        Assert.AreEqual(SoundToolSettings.MaxRecentFiles, SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles.Count);
    }

    [TestMethod]
    public void ReopeningACatalogMovesItToTheTop_InTheSameCase_AndTheOrderSurvivesARestart()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        foreach (var (name, minutes) in new[] { ("a.xml", 0), ("b.xml", 1), ("c.xml", 2), ("a.xml", 3) })
            store.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, name, Now.AddMinutes(minutes)) });

        var restarted = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        CollectionAssert.AreEqual(new[] { "a.xml", "c.xml", "b.xml" }, RecentFileList.NewestFirst(restarted.Current.RecentFiles).ToArray(), "The catalog that was opened again is on top after a restart.");
    }

    [TestMethod]
    public void ACatalogThatWasOpenedAgainSurvivesTheNextNewCatalogOfAFullListAfterARestart()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        for (int index = 0; index < 10; index++)
            store.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "f" + index + ".xml", Now.AddMinutes(index)) });

        store.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "f0.xml", Now.AddMinutes(10)) });

        var restarted = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        restarted.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "new.xml", Now.AddMinutes(11)) });

        string[] kept = [.. RecentFileList.NewestFirst(SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles)];

        Assert.AreEqual(10, kept.Length);
        Assert.AreEqual("new.xml", kept[0]);
        Assert.AreEqual("f0.xml", kept[1], "The catalog that was used last is not the one that is dropped.");
        CollectionAssert.DoesNotContain(kept, "f1.xml", "The oldest is dropped.");
    }

    [TestMethod]
    public void AFileOfTheFirstVersionKeepsTheOrderOfItsRecentFilesWhenItIsUpgraded_AndTheFirstOpeningStaysOnTop()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        // Version 1 kept the paths, the newest first.
        File.WriteAllText(file, "{ \"version\": 1, \"referenceProject\": \"ref.prj2\", \"recentFiles\": [ \"newest.xml\", \"middle.xml\", \"oldest.xml\" ] }");

        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."));

        Assert.AreEqual("ref.prj2", store.Current.ReferenceProject);
        CollectionAssert.AreEqual(new[] { "newest.xml", "middle.xml", "oldest.xml" }, RecentFileList.NewestFirst(store.Current.RecentFiles).ToArray());
        Assert.IsFalse(store.IsReadOnly);

        // The time of the opening is stamped before the save, as the program does, and is earlier than the time at which the merge reads the file again.
        store.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "c.xml", Now) });

        CollectionAssert.AreEqual(
            new[] { "c.xml", "newest.xml", "middle.xml", "oldest.xml" },
            RawEntries(file).OrderByDescending(static entry => entry.Opened).Select(static entry => entry.Path).ToArray(),
            "The file itself has the new catalog on top, and no entry twice.");
        Assert.AreEqual(4, RawEntries(file).Count);
        StringAssert.Contains(File.ReadAllText(file), "\"version\": 2");

        var restarted = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        CollectionAssert.AreEqual(new[] { "c.xml", "newest.xml", "middle.xml", "oldest.xml" }, RecentFileList.NewestFirst(restarted.Current.RecentFiles).ToArray());

        restarted.Update(static settings => settings with { RecentFiles = [] });

        Assert.AreEqual(0, RawEntries(file).Count, "A cleared list is empty in the file, not only in the session.");
        Assert.AreEqual(0, SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles.Count);
    }

    [TestMethod]
    public void ClearInTheFirstSessionAfterTheUpgradeEmptiesTheFile()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 1, \"recentFiles\": [ \"a.xml\", \"b.xml\" ] }");

        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."));

        store.Update(static settings => settings with { RecentFiles = [] });

        Assert.AreEqual(0, RawEntries(file).Count);
    }

    [TestMethod]
    public void TwoInstancesThatOpenedTheSameCatalogLeaveNothingThatClearCannotRemove_InTheFile()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        SoundToolSettingsStore.Open(file, static () => new SoundToolSettings { RecentFiles = Entries("a.xml", "b.xml") });

        var first = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var second = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        first.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "a.xml", Now.AddMinutes(1)) });
        second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "a.xml", Now.AddMinutes(2)) });
        second.Update(static settings => settings with { RecentFiles = [] });
        first.Update(settings => settings with { AllowMultipleInstances = true });

        Assert.AreEqual(0, RawEntries(file).Count, "The file holds no entry of the list that was cleared, not even a duplicate that the two instances made.");
        Assert.AreEqual(0, SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles.Count);
    }

    [TestMethod]
    public void ConcurrentOpeningsOfAFullListLeaveAtMostTenEntriesInTheFileAfterTheNextOpening()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        SoundToolSettingsStore.Open(file, static () => new SoundToolSettings { RecentFiles = Entries("f0.xml", "f1.xml", "f2.xml", "f3.xml", "f4.xml", "f5.xml", "f6.xml", "f7.xml", "f8.xml", "f9.xml") });

        var first = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());
        var second = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        first.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "x.xml", Now.AddMinutes(1)) });
        second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "y.xml", Now.AddMinutes(2)) });

        Assert.AreEqual(11, RawEntries(file).Count, "Both instances added to a full list, and the merge keeps what each added.");

        second.Update(settings => settings with { RecentFiles = RecentFileList.Open(settings.RecentFiles, "z.xml", Now.AddMinutes(3)) });

        var raw = RawEntries(file);

        Assert.IsTrue(raw.Count <= SoundToolSettings.MaxRecentFiles, "The next opening removes what the cap dropped, so the file is not longer than the list.");
        Assert.AreEqual("z.xml", raw.OrderByDescending(static entry => entry.Opened).First().Path);
    }

    [TestMethod]
    public void AStoreThatNeverWritesKeepsNoListOfUnwrittenChanges()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 99 }");

        var store = SoundToolSettingsStore.Open(file, static () => new SoundToolSettings());

        for (int index = 0; index < 5; index++)
            store.Update(settings => settings with { AllowMultipleInstances = !settings.AllowMultipleInstances });

        Assert.IsTrue(store.IsReadOnly);
        Assert.IsFalse(store.HasUnwrittenChanges, "A read-only session has nothing to retry, so the list does not grow.");
        Assert.IsTrue(store.Current.AllowMultipleInstances);
    }

    [TestMethod]
    public void TheOrderOfTheRecentFilesOfTheEarlierVersionsSurvivesTheMigration()
    {
        string[] oldList = ["new.xml", "middle.xml", "old.xml"];

        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        SoundToolSettingsStore.Open(file, () => SoundToolSettingsMigration.FromLegacy(new Configuration(), oldList, Now));

        CollectionAssert.AreEqual(oldList, RecentFileList.NewestFirst(SoundToolSettingsStore.Open(file, static () => new SoundToolSettings()).Current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void AFileOfANewerVersionWithAByteOrderMarkIsStillLeftAlone()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 99, \"referenceProject\": \"from the future\" }", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        byte[] before = File.ReadAllBytes(file);
        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."));

        store.Update(settings => settings with { AllowMultipleInstances = true });

        Assert.IsTrue(store.IsReadOnly);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(file), "The file is not merged into.");
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.corrupt*").Length);
    }

    [TestMethod]
    public void ADamagedFileWithAByteOrderMarkStillGoesTheCorruptFileRoute()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");

        File.WriteAllText(file, "{ not json at all", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var store = SoundToolSettingsStore.Open(file, () => throw new AssertFailedException("A damaged file is not a missing one."));

        Assert.IsFalse(store.IsReadOnly);
        Assert.AreEqual(1, Directory.GetFiles(folder.Path, "SoundToolSettings.json.corrupt-*").Length);
    }

    [TestMethod]
    public void AMigrationThatFailsInAnyWayGivesTheDefaults_AndOpenDoesNotThrow()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "SoundToolSettings.json");
        var startupLog = new List<LogEventInfo>();

        var store = SoundToolSettingsStore.Open(file, () => throw new InvalidOperationException("The old configuration is odd."), startupLog);

        Assert.AreEqual(new SoundToolSettings().LastMainSfxPath, store.Current.LastMainSfxPath);
        Assert.IsFalse(File.Exists(file), "Nothing is written, so the next start tries the migration again.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is InvalidOperationException));

        var installed = new List<LogEventInfo>();
        var settings = SoundToolSettingsMigration.ReadInstalled(installed, static () => throw new InvalidOperationException("The loader failed."));

        Assert.AreEqual(new SoundToolSettings().LastMainSfxPath, settings.LastMainSfxPath);
        Assert.AreEqual(1, installed.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is InvalidOperationException));
    }

    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    // The entries as the file holds them, read as plain JSON: nothing of the store (its parse, its normalizing) stands between the test and the bytes.
    private static List<RecentFileEntry> RawEntries(string file)
        => JsonNode.Parse(File.ReadAllText(file)) is JsonObject root && root["recentFiles"] is JsonArray list
            ? [.. list.Select(static node => new RecentFileEntry(node?["path"]?.GetValue<string>() ?? string.Empty, node?["opened"]?.GetValue<DateTime>() ?? default))]
            : [];

    private static IReadOnlyList<RecentFileEntry> Entries(params string[] newestFirst)
        => RecentFileList.FromNewestFirst(newestFirst, Now);

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "soundtool-settings-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }
}
