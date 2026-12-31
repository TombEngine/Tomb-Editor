using Microsoft.VisualStudio.TestTools.UnitTesting;
using NLog;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using TombLib.Utils;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>
/// The JSON settings of WadTool: where the file lives, the migration from the XML configuration and the list of recent files of the earlier versions, the mapping to and from
/// the live configuration, the sync that carries only the changed values, and the round trip of the store. Every file is in a folder of the test, never in the real user data.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolSettingsTests
{
    private const string Brightness = nameof(Configuration.UI_FormColor_Brightness);

    // The user data paths.

    [TestMethod]
    public void TheVariableOfTheEnvironmentIsRead()
    {
        string? before = Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, @"D:\Tests\Root");

            Assert.AreEqual(@"D:\Tests\Root\WadTool", WadToolUserData.ToolFolder);
            Assert.AreEqual(@"D:\Tests\Root\WadTool\WadToolSettings.json", WadToolUserData.SettingsFile);
            Assert.AreEqual(@"D:\Tests\Root\WadTool\WadToolKeyBindings.json", WadToolUserData.KeyBindingsFile);
        }
        finally
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, before);
        }
    }

    [TestMethod]
    public void TheFileOfTheSettingsLivesBesideTheXmlConfigurationOfTheEarlierVersions()
    {
        Assert.AreEqual(SuiteUserData.GetToolFolder(new Configuration().ToolName), WadToolUserData.ToolFolder, "A downgrade finds its file where it always was, and the JSON file is next to it.");
    }

    // The mapping to and from the configuration.

    [TestMethod]
    public void TheDefaultsAreThoseOfTheXmlConfiguration()
    {
        var fromConfiguration = WadToolSettingsMapper.FromConfiguration(new Configuration());

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(fromConfiguration, new WadToolSettings()), "Every default of the record is the default of the configuration.");
        Assert.IsNull(new WadToolSettings().ColorThemeId, "Dark is the default, so no theme is stored.");
        Assert.AreEqual(0, new WadToolSettings().RecentFiles.Count);
        CollectionAssert.AreEquivalent(
            WadToolWindowPlacement.DefaultKeys.ToArray(),
            fromConfiguration.Windows.Keys.ToArray(),
            "The windows of the configuration are the windows that the record has entries for.");
    }

    [TestMethod]
    public void EveryPropertyOfTheConfigurationChangesExactlyOneSettingAndComesBack()
    {
        var defaults = WadToolSettingsMapper.FromConfiguration(new Configuration());
        var properties = MappedConfigurationProperties();

        Assert.IsTrue(properties.Count >= 80, "The reflection finds the properties of the configuration, those of its base class too.");

        foreach (var (property, index) in properties.Select((property, index) => (property, index)))
        {
            var configuration = new Configuration();
            var value = NonDefaultValue(property.PropertyType, property.GetValue(new Configuration()), property.Name, index);

            property.SetValue(configuration, value);

            var settings = WadToolSettingsMapper.FromConfiguration(configuration);

            Assert.AreEqual(1, SettingsDifferences(settings, defaults).Length, $"{property.Name} is mapped to one setting, and to no more than one.");

            var back = new Configuration();

            WadToolSettingsMapper.ToConfiguration(settings, back);

            CollectionAssert.AreEqual(Array.Empty<string>(), ConfigurationDifferences(back, configuration), $"{property.Name} survives the trip to the settings and back, and moves no other property.");
        }
    }

    [TestMethod]
    public void EveryPropertyOfTheConfigurationTogetherSurvivesTheRoundTrip()
    {
        var configuration = new Configuration();

        foreach (var (property, index) in MappedConfigurationProperties().Select((property, index) => (property, index)))
            property.SetValue(configuration, NonDefaultValue(property.PropertyType, property.GetValue(new Configuration()), property.Name, index));

        var back = new Configuration();

        WadToolSettingsMapper.ToConfiguration(WadToolSettingsMapper.FromConfiguration(configuration), back);

        CollectionAssert.AreEqual(Array.Empty<string>(), ConfigurationDifferences(back, configuration));
    }

    [TestMethod]
    public void EverySettingChangesExactlyTheConfigurationPropertiesOfItsOwnAndComesBack()
    {
        var defaultConfiguration = new Configuration();
        var properties = typeof(WadToolSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static property => !WadToolSettingsChanges.WithoutConfiguration.Contains(property.Name)).ToList();

        Assert.IsTrue(properties.Count >= 60);

        foreach (var (property, index) in properties.Select((property, index) => (property, index)))
        {
            var settings = WithNonDefault(new WadToolSettings(), property, index);
            var configuration = new Configuration();

            WadToolSettingsMapper.ToConfiguration(settings, configuration);

            string[] changed = ConfigurationDifferences(configuration, defaultConfiguration);

            Assert.IsTrue(changed.Length > 0, $"{property.Name} reaches the configuration.");

            if (property.Name == nameof(WadToolSettings.Windows))
                Assert.IsTrue(changed.All(static name => name.StartsWith("Window_FormMain_", StringComparison.Ordinal)), "One window entry moves only the properties of that window.");
            else
                Assert.AreEqual(1, changed.Length, $"{property.Name} is one property of the configuration.");

            CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(WadToolSettingsMapper.FromConfiguration(configuration), settings), $"{property.Name} comes back unchanged.");
        }
    }

    [TestMethod]
    public void TheTwoPropertiesThatAreNotMappedHaveTheirReasons()
    {
        var all = typeof(Configuration).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(static property => property.Name).ToHashSet(StringComparer.Ordinal);

        Assert.IsTrue(WadToolSettingsMapper.UnmappedProperties.Count > 0);

        foreach (var (name, reason) in WadToolSettingsMapper.UnmappedProperties)
        {
            Assert.IsTrue(all.Contains(name), $"{name} is a property of the configuration.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(reason), $"{name} has a reason.");
        }

        Assert.IsTrue(WadToolSettingsMapper.UnmappedProperties.ContainsKey(Brightness));
    }

    [TestMethod]
    public void TheBackgroundColorKeepsEveryComponent_AndANullableThemeStaysNull()
    {
        var configuration = new Configuration { RenderingItem_BackgroundColor = new Vector4(0.1f, 0.2f, 0.3f, 0.4f), UI_ColorTheme = null };
        var settings = WadToolSettingsMapper.FromConfiguration(configuration);

        Assert.AreEqual(new WadToolColor(0.1f, 0.2f, 0.3f, 0.4f), settings.RenderingItemBackgroundColor);
        Assert.IsNull(settings.ColorThemeId);

        var back = new Configuration { UI_ColorTheme = "darkui.light" };

        WadToolSettingsMapper.ToConfiguration(settings, back);

        Assert.AreEqual(new Vector4(0.1f, 0.2f, 0.3f, 0.4f), back.RenderingItem_BackgroundColor);
        Assert.IsNull(back.UI_ColorTheme, "No theme in the settings is no theme in the configuration, not the one that it had.");
    }

    [TestMethod]
    public void TheWindowThatNeverClosedHasNoPosition_AndAPositionThatIsOnlyPartlyMinusOneIsKept()
    {
        var configuration = new Configuration { Window_FormMeshEditor_Position = new Point(-1, 40), Window_FormMain_Position = new Point(-1) };
        var settings = WadToolSettingsMapper.FromConfiguration(configuration);

        Assert.AreEqual(new WadToolWindowPlacement(null, null, 1200, 700, false), settings.Windows["FormMain"]);
        Assert.AreEqual(new WadToolWindowPlacement(-1, 40, 1055, 707, false), settings.Windows["FormMeshEditor"], "A window on a monitor left of the main one has a negative place.");

        var back = new Configuration();

        WadToolSettingsMapper.ToConfiguration(settings, back);

        Assert.AreEqual(new Point(-1, 40), back.Window_FormMeshEditor_Position);
        Assert.AreEqual(new Point(-1), back.Window_FormMain_Position);
    }

    // The migration.

    [TestMethod]
    public void TheMigrationCarriesEveryValueOfTheOldConfigurationAndTheRecentFiles()
    {
        var legacy = new Configuration();

        foreach (var (property, index) in MappedConfigurationProperties().Select((property, index) => (property, index)))
            property.SetValue(legacy, NonDefaultValue(property.PropertyType, property.GetValue(new Configuration()), property.Name, index));

        legacy.UI_ColorTheme = "darkui.classic";

        var settings = WadToolSettingsMigration.FromLegacy(legacy, [@"C:\Wads\one.wad2", @"C:\Wads\two.wad2"]);

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(settings with { RecentFiles = [] }, WadToolSettingsMapper.FromConfiguration(legacy)), "Everything that the configuration held is in the settings.");
        Assert.AreEqual("darkui.classic", settings.ColorThemeId);
        Assert.AreEqual("Error", settings.LogMinLevel);
        Assert.AreEqual("Water", settings.AnimationEditorSoundPreviewType);
        CollectionAssert.AreEqual(new[] { @"C:\Wads\one.wad2", @"C:\Wads\two.wad2" }, RecentFileList.NewestFirst(settings.RecentFiles).ToArray(), "The order of the earlier versions, the newest first, is kept.");
    }

    [TestMethod]
    public void TheZeroThatTheEarlierVersionsWroteForTheOldLogs_IsTheNewDefault()
        => Assert.AreEqual(3, WadToolSettingsMigration.FromLegacy(new Configuration { Log_ArchiveN = 0 }, null).LogArchiveCount);

    [TestMethod]
    public void TheMigrationOfAFreshInstallIsTheDefaults_AndKeepsAtMostTenRecentFiles()
    {
        var settings = WadToolSettingsMigration.FromLegacy(new Configuration(), null);

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(settings, new WadToolSettings()));
        Assert.AreEqual(0, settings.RecentFiles.Count);

        string[] many = [.. Enumerable.Range(0, 15).Select(index => @"C:\Wads\" + index + ".wad2"), "  ", string.Empty];

        var migrated = RecentFileList.NewestFirst(WadToolSettingsMigration.FromLegacy(new Configuration(), many).RecentFiles);

        Assert.AreEqual(10, migrated.Count);
        Assert.AreEqual(@"C:\Wads\0.wad2", migrated[0], "The newest file of the earlier versions stays the newest, and the oldest five are dropped.");
        Assert.AreEqual(@"C:\Wads\9.wad2", migrated[^1]);
    }

    [TestMethod]
    [DataRow("60", null, "darkui.black")]
    [DataRow("90", null, null)]
    [DataRow("75", "darkui.dark", "darkui.black")]
    [DataRow("50", "darkui.classic", "darkui.classic")]
    public void TheMigrationTurnsTheOldBrightnessIntoATheme_AndDoesNotChangeItsArgument(string brightness, string? theme, string? expected)
    {
        var legacy = new Configuration { UI_FormColor_Brightness = brightness, UI_ColorTheme = theme };
        var settings = WadToolSettingsMigration.FromLegacy(legacy, null);

        Assert.AreEqual(expected, settings.ColorThemeId);
        Assert.AreEqual(brightness, legacy.UI_FormColor_Brightness, "The argument is read only.");

        // The rule is that of the method of the configuration, which stays for the tests of the options dialog.
        legacy.MigrateLegacyBrightness();

        Assert.AreEqual(expected, legacy.UI_ColorTheme);

        legacy.MigrateLegacyBrightness();

        Assert.AreEqual(expected, legacy.UI_ColorTheme, "The migration of the brightness is idempotent.");
    }

    [TestMethod]
    public void TheInstalledSettingsAreReadThroughTheLoaderOfTheXmlConfiguration()
    {
        const string Xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><Configuration><Tool_ReferenceProject>C:\\Levels\\Reference.prj2</Tool_ReferenceProject>"
            + "<UI_FormColor_Brightness>60</UI_FormColor_Brightness><Log_MinLevel>Warn</Log_MinLevel><Window_FormMain_Position><X>40</X><Y>60</Y></Window_FormMain_Position>"
            + "<Window_FormMain_Size><Width>1000</Width><Height>650</Height></Window_FormMain_Size><Window_FormMain_Maximized>true</Window_FormMain_Maximized>"
            + "<RenderingItem_BackgroundColor><X>0.5</X><Y>0.25</Y><Z>0.125</Z><W>1</W></RenderingItem_BackgroundColor></Configuration>";

        var settings = WadToolSettingsMigration.ReadInstalled(
            null,
            () =>
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Xml));

                return new Configuration().Load<Configuration>(stream);
            },
            () => [@"C:\Wads\last.wad2"]);

        Assert.AreEqual(@"C:\Levels\Reference.prj2", settings.ReferenceProject);
        Assert.AreEqual("darkui.black", settings.ColorThemeId, "The brightness of the earliest versions became a theme.");
        Assert.AreEqual("Warn", settings.LogMinLevel);
        Assert.AreEqual(new WadToolWindowPlacement(40, 60, 1000, 650, true), settings.Windows["FormMain"]);
        Assert.AreEqual(new WadToolColor(0.5f, 0.25f, 0.125f, 1.0f), settings.RenderingItemBackgroundColor);
        CollectionAssert.AreEqual(new[] { @"C:\Wads\last.wad2" }, RecentFileList.NewestFirst(settings.RecentFiles).ToArray());
    }

    [TestMethod]
    public void AnInstallFolderThatCannotBeWrittenGivesTheDefaults_AndALoggedWarning()
    {
        var startupLog = new List<LogEventInfo>();

        var settings = WadToolSettingsMigration.ReadInstalled(startupLog, static () => throw new UnauthorizedAccessException("The install folder is read only."), static () => null);

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(settings, new WadToolSettings()));
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is UnauthorizedAccessException));
    }

    [TestMethod]
    public void AnXmlConfigurationThatCannotBeParsedGivesTheDefaults_AndTheRecentFilesStillMigrate()
    {
        var startupLog = new List<LogEventInfo>();

        var settings = WadToolSettingsMigration.ReadInstalled(
            startupLog,
            static () =>
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<Configuration><Tool_ReferenceProject>"));

                return new Configuration().Load<Configuration>(stream);
            },
            static () => [@"C:\Wads\x.wad2"]);

        Assert.AreEqual(string.Empty, settings.ReferenceProject);
        CollectionAssert.AreEqual(new[] { @"C:\Wads\x.wad2" }, RecentFileList.NewestFirst(settings.RecentFiles).ToArray(), "The recent files are another source and do not depend on the XML file.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn));
    }

    [TestMethod]
    public void AListOfRecentFilesThatCannotBeReadStartsEmpty_AndTheConfigurationStillMigrates()
    {
        var startupLog = new List<LogEventInfo>();

        var settings = WadToolSettingsMigration.ReadInstalled(
            startupLog,
            static () => new Configuration { Tool_ReferenceProject = "ref.prj2" },
            static () => throw new InvalidOperationException("user.config is damaged."));

        Assert.AreEqual("ref.prj2", settings.ReferenceProject);
        Assert.AreEqual(0, settings.RecentFiles.Count);
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is InvalidOperationException));
    }

    [TestMethod]
    public void TheMigrationNeverTouchesTheOldFiles()
    {
        using var folder = new TemporaryFolder();
        string xml = Path.Combine(folder.Path, "WadToolConfiguration.xml");

        File.WriteAllText(xml, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Configuration><Tool_ReferenceProject>old</Tool_ReferenceProject></Configuration>");

        var before = File.ReadAllBytes(xml);
        var timeBefore = File.GetLastWriteTimeUtc(xml);

        var store = WadToolSettingsStore.Open(
            Path.Combine(folder.Path, "WadToolSettings.json"),
            () => WadToolSettingsMigration.FromLegacy(new Configuration().Load<Configuration>(xml), null));

        Assert.AreEqual("old", store.Current.ReferenceProject);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(xml));
        Assert.AreEqual(timeBefore, File.GetLastWriteTimeUtc(xml));
    }

    // The store.

    [TestMethod]
    public void TheStoreWritesTheMigratedFileOnceAndReadsItBack()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadTool", "WadToolSettings.json");
        int migrations = 0;

        var store = WadToolSettingsStore.Open(file, () =>
        {
            migrations++;

            return new WadToolSettings { ReferenceProject = "ref.prj2", RecentFiles = Entries("a.wad2") };
        });

        Assert.AreEqual(1, migrations);
        Assert.IsTrue(File.Exists(file), "The first file is written at once.");
        Assert.AreEqual("ref.prj2", store.Current.ReferenceProject);

        string text = File.ReadAllText(file);

        StringAssert.Contains(text, "\"version\": 1");
        StringAssert.Contains(text, "\"referenceProject\": \"ref.prj2\"");

        var reopened = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists, so nothing is migrated."));

        Assert.AreEqual("ref.prj2", reopened.Current.ReferenceProject);
        CollectionAssert.AreEqual(new[] { "a.wad2" }, RecentFileList.NewestFirst(reopened.Current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void AChangeIsWrittenAtOnce_AndTheRoundTripKeepsEveryValue()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var everything = EveryValueNonDefault();

        store.Update(_ => everything);

        var reopened = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(reopened, everything), "Every setting of the file is read back as it was written.");
        CollectionAssert.AreEqual(everything.RecentFiles.ToArray(), reopened.RecentFiles.ToArray(), "The entries of the list are kept, with their times.");
        CollectionAssert.AreEqual(new[] { "x.wad2", "y.wad2" }, RecentFileList.NewestFirst(reopened.RecentFiles).ToArray());
        Assert.AreEqual(new WadToolColor(0.1f, 0.2f, 0.3f, 0.4f), reopened.RenderingItemBackgroundColor);
        Assert.AreEqual(new WadToolWindowPlacement(11, 22, 333, 444, true), reopened.Windows["FormMain"]);
        Assert.AreEqual("Water", reopened.AnimationEditorSoundPreviewType);
    }

    [TestMethod]
    public void ANullThemeIsNotWrittenAsAValue()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        store.Update(settings => settings with { ColorThemeId = "darkui.light" });
        store.Update(settings => settings with { ColorThemeId = null });

        Assert.IsNull(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ColorThemeId);
        Assert.IsFalse(File.ReadAllText(file).Contains("darkui", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheStoreNormalizesTheValuesOfAHandEditedDocument()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        store.Update(settings => settings with
        {
            LogMinLevel = "Loud",
            LogArchiveCount = -4,
            AnimationEditorUndoDepth = 0,
            AnimationEditorSoundPreviewType = "Lava",
            AnimationEditorDockLayoutVersion = -2,
            RecentFiles = [.. Enumerable.Range(0, 14).Select(index => new RecentFileEntry("f" + (index % 12) + ".wad2", Now.AddSeconds(index)))],
            Rendering3DFontSize = 0,
            RenderingItemFieldOfView = 400.0f,
            RenderingItemNavigationSpeedMouseZoom = -3.0f,
            RenderingItemNavigationSpeedMouseRotate = float.NaN
        });

        Assert.AreEqual(1, store.Current.Rendering3DFontSize);
        Assert.AreEqual(179.0f, store.Current.RenderingItemFieldOfView, "The field of view stays in the range of the dialog.");
        Assert.AreEqual(0.0f, store.Current.RenderingItemNavigationSpeedMouseZoom, "A speed is not negative.");
        Assert.AreEqual(new WadToolSettings().RenderingItemNavigationSpeedMouseRotate, store.Current.RenderingItemNavigationSpeedMouseRotate, "A value that is not a number is the default.");

        Assert.AreEqual("Debug", store.Current.LogMinLevel, "An unknown level is the default.");
        Assert.AreEqual(0, store.Current.LogArchiveCount);
        Assert.AreEqual(1, store.Current.AnimationEditorUndoDepth);
        Assert.AreEqual("Land", store.Current.AnimationEditorSoundPreviewType, "An unknown surface is the default.");
        Assert.AreEqual(0, store.Current.AnimationEditorDockLayoutVersion);
        Assert.AreEqual(14, store.Current.RecentFiles.Count, "The store leaves the list as it is, so the file holds what the merge removes later; the list that is shown is folded and capped.");
        Assert.AreEqual(10, RecentFileList.NewestFirst(store.Current.RecentFiles).Count, "At most ten, and no file twice.");
        CollectionAssert.AreEqual(
            new[] { "f1.wad2", "f0.wad2", "f11.wad2", "f10.wad2", "f9.wad2", "f8.wad2", "f7.wad2", "f6.wad2", "f5.wad2", "f4.wad2" },
            RecentFileList.NewestFirst(store.Current.RecentFiles).ToArray(),
            "A file that is listed twice keeps its newest time, and the oldest files are dropped.");

        store.Update(settings => settings with { LogMinLevel = "warn", AnimationEditorSoundPreviewType = "underwater" });

        Assert.AreEqual("Warn", store.Current.LogMinLevel, "A known level in another case gets its spelling.");
        Assert.AreEqual("Underwater", store.Current.AnimationEditorSoundPreviewType);

        store.Update(settings => settings with { RenderingItemFieldOfView = 2.0f });

        Assert.AreEqual(10.0f, store.Current.RenderingItemFieldOfView);
    }

    [TestMethod]
    public void NullStringsAndMissingEntriesOfAHandEditedFileBecomeDefaults()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(
            file,
            "{ \"version\": 1, \"referenceProject\": null, \"logMinLevel\": null, \"animationEditorDockLayout\": null, \"animationEditorSoundPreviewType\": null, \"rendering3DFontName\": null,"
            + " \"renderingItemBackgroundColor\": null, \"recentFiles\": null, \"windows\": { \"FormMeshEditor\": { \"left\": 5, \"width\": 0, \"height\": 0 }, \"FormMain\": null } }");

        var current = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.AreEqual(string.Empty, current.ReferenceProject);
        Assert.AreEqual("Debug", current.LogMinLevel);
        Assert.AreEqual(string.Empty, current.AnimationEditorDockLayout);
        Assert.AreEqual("Land", current.AnimationEditorSoundPreviewType);
        Assert.AreEqual("Segoe UI", current.Rendering3DFontName);
        Assert.AreEqual(new WadToolSettings().RenderingItemBackgroundColor, current.RenderingItemBackgroundColor);
        Assert.AreEqual(0, current.RecentFiles.Count);
        Assert.AreEqual(new WadToolWindowPlacement(null, null, 1055, 707, false), current.Windows["FormMeshEditor"], "A place needs both coordinates, and a missing size is the default of the window.");
        Assert.AreEqual(new WadToolWindowPlacement(Width: 1200, Height: 700), current.Windows["FormMain"], "A null entry is the default of its window.");
        CollectionAssert.AreEquivalent(WadToolWindowPlacement.DefaultKeys.ToArray(), current.Windows.Keys.ToArray(), "Every window has an entry.");
    }

    [TestMethod]
    public void TheCountOfLogsThatAnEarlierBuildStoredIsNoChoiceOfTheUser()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 1, \"logArchiveCount\": 0 }");

        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        Assert.AreEqual(3, store.Current.LogArchiveCount);

        store.Update(static settings => settings with { LogArchiveCount = 0 });

        Assert.AreEqual(0, WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.LogArchiveCount, "A 0 that is set now stays.");
    }

    [TestMethod]
    public void AFileThatIsNotSettingsIsSetAsideUnderANameOfItsOwn_AndTheDefaultsApplyWithoutMigrating()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var startupLog = new List<LogEventInfo>();

        File.WriteAllText(file, "{ this is not json");

        var store = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("A damaged file is not a missing one."), startupLog);

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(store.Current, new WadToolSettings()));
        Assert.IsFalse(store.IsReadOnly);
        Assert.AreEqual(1, Directory.GetFiles(folder.Path, "WadToolSettings.json.corrupt-*").Length, "The damaged file is kept for the user.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn), "The warning waits for the log to start.");

        store.Update(settings => settings with { ReferenceProject = "again" });

        Assert.AreEqual("again", WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ReferenceProject, "The program writes its settings again.");

        // Another damaged file does not replace the first backup.
        File.WriteAllText(file, "{ and another");
        WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        string[] backups = Directory.GetFiles(folder.Path, "WadToolSettings.json.corrupt-*");

        Assert.AreEqual(2, backups.Length);
        CollectionAssert.AreEquivalent(new[] { "{ this is not json", "{ and another" }, backups.Select(File.ReadAllText).ToArray());
    }

    [TestMethod]
    public void AFileWithAWrongTypeIsSetAside()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 1, \"animationEditorUndoDepth\": \"many\" }");

        var store = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("A damaged file is not a missing one."));

        Assert.AreEqual(30, store.Current.AnimationEditorUndoDepth);
        Assert.AreEqual(1, Directory.GetFiles(folder.Path, "*.corrupt-*").Length);
    }

    [TestMethod]
    public void AFileOfANewerVersionIsLeftAlone_AndTheSessionKeepsItsChangesInMemory()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        const string Newer = "{ \"version\": 99, \"referenceProject\": \"from the future\", \"somethingNew\": 1 }";
        var startupLog = new List<LogEventInfo>();

        File.WriteAllText(file, Newer);

        var store = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."), startupLog);

        Assert.IsTrue(store.IsReadOnly);
        Assert.AreEqual(string.Empty, store.Current.ReferenceProject, "The defaults apply, not a guess at the newer file.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn));

        store.Update(settings => settings with { MakeEmptyWadAtStartup = true });

        Assert.IsTrue(store.Current.MakeEmptyWadAtStartup, "The change lives in memory.");
        Assert.AreEqual(Newer, File.ReadAllText(file), "The file is never written.");
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.corrupt*").Length, "The file is not set aside.");
    }

    [TestMethod]
    public void AFileOfANewerVersionWithAByteOrderMarkIsStillLeftAlone()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 99, \"referenceProject\": \"from the future\" }", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        byte[] before = File.ReadAllBytes(file);
        var store = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("The file exists."));

        store.Update(settings => settings with { MakeEmptyWadAtStartup = true });

        Assert.IsTrue(store.IsReadOnly);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(file), "The file is not merged into.");
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.corrupt*").Length);
    }

    [TestMethod]
    public void ADamagedFileWithAByteOrderMarkStillGoesTheCorruptFileRoute()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(file, "{ not json at all", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var store = WadToolSettingsStore.Open(file, () => throw new AssertFailedException("A damaged file is not a missing one."));

        Assert.IsFalse(store.IsReadOnly);
        Assert.AreEqual(1, Directory.GetFiles(folder.Path, "WadToolSettings.json.corrupt-*").Length);
    }

    [TestMethod]
    public void AChangeThatAnotherInstanceMadeToTheFileDoesNotLoseOurChange()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var first = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var second = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        second.Update(settings => settings with { ReferenceProject = "from the second" });
        first.Update(settings => settings with { MeshEditorDrawGrid = true });

        Assert.IsTrue(first.Current.MeshEditorDrawGrid, "Our change is in effect.");

        var third = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        Assert.IsTrue(third.Current.MeshEditorDrawGrid, "Our change reached the file.");
        Assert.AreEqual("from the second", third.Current.ReferenceProject, "The change of the other instance is merged, not overwritten.");
    }

    [TestMethod]
    public void TheWindowsThatTwoInstancesMovedAreBothKept()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var first = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var second = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        second.Update(settings => settings with { Windows = With(settings.Windows, "FormMeshEditor", new WadToolWindowPlacement(1, 2, 300, 400, false)) });
        first.Update(settings => settings with { Windows = With(settings.Windows, "FormMain", new WadToolWindowPlacement(5, 6, 700, 800, true)) });

        var merged = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.Windows;

        Assert.AreEqual(new WadToolWindowPlacement(5, 6, 700, 800, true), merged["FormMain"]);
        Assert.AreEqual(new WadToolWindowPlacement(1, 2, 300, 400, false), merged["FormMeshEditor"], "The window that the other instance moved keeps its place.");
    }

    [TestMethod]
    public void ALockedFileKeepsTheChangeInMemory_AndTheNextChangeWritesBoth()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Update(settings => settings with { ReferenceProject = "locked out" });

            Assert.AreEqual("locked out", store.Current.ReferenceProject, "The change is in effect although the write failed.");
        }

        Assert.AreEqual(string.Empty, WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ReferenceProject, "Nothing reached the file while it was locked.");

        store.Update(settings => settings with { MeshEditorWireframe = true });

        var reopened = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.AreEqual("locked out", reopened.ReferenceProject, "The document is written whole, so the earlier change arrives too.");
        Assert.IsTrue(reopened.MeshEditorWireframe);
    }

    [TestMethod]
    public void AFileThatCannotBeCreatedStillGivesTheMigratedSettingsToTheSession()
    {
        using var folder = new TemporaryFolder();
        string blocker = Path.Combine(folder.Path, "not-a-folder");

        File.WriteAllText(blocker, "a file where the folder should be");

        var store = WadToolSettingsStore.Open(Path.Combine(blocker, "WadToolSettings.json"), static () => new WadToolSettings { ReferenceProject = "migrated" });

        Assert.AreEqual("migrated", store.Current.ReferenceProject, "The write failed, and the session uses the migrated values.");

        store.Update(settings => settings with { MakeEmptyWadAtStartup = true });

        Assert.IsTrue(store.Current.MakeEmptyWadAtStartup);
        Assert.AreEqual("migrated", store.Current.ReferenceProject);
    }

    [TestMethod]
    public void AfterAMergeTheSessionHoldsWhatTheOtherInstanceChanged_AndDoesNotUndoItWithTheNextChange()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var first = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var second = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        second.Update(settings => settings with { ReferenceProject = "from the second" });
        first.Update(settings => settings with { MeshEditorDrawGrid = true });

        Assert.AreEqual("from the second", first.Current.ReferenceProject, "The merge brought the other change into the session.");

        first.Update(settings => settings with { MakeEmptyWadAtStartup = true });

        var reopened = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.AreEqual("from the second", reopened.ReferenceProject, "The next change of the first instance does not set it back.");
        Assert.IsTrue(reopened.MeshEditorDrawGrid);
        Assert.IsTrue(reopened.MakeEmptyWadAtStartup);
    }

    [TestMethod]
    public void AMigrationThatFailsInAnyWayGivesTheDefaults_AndOpenDoesNotThrow()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var startupLog = new List<LogEventInfo>();

        var store = WadToolSettingsStore.Open(file, () => throw new InvalidOperationException("The old configuration is odd."), startupLog);

        CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(store.Current, new WadToolSettings()));
        Assert.IsFalse(File.Exists(file), "Nothing is written, so the next start tries the migration again.");
        Assert.AreEqual(1, startupLog.Count(logEvent => logEvent.Level == LogLevel.Warn && logEvent.Exception is InvalidOperationException));
    }

    [TestMethod]
    public void TheStartupLogEndsWhenTheProgramSaysSo()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var startupLog = new List<LogEventInfo>();

        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings(), startupLog);

        store.EndStartupLog();

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            store.Update(settings => settings with { MakeEmptyWadAtStartup = true });

        Assert.AreEqual(0, startupLog.Count, "A warning after the end of the start goes to the log, not to the list.");
    }

    // The changes that a session carries.

    [TestMethod]
    public void OnlyTheChangedValuesAreAppliedToTheSettingsOfTheStore()
    {
        var baseline = new WadToolSettings();
        var edited = baseline with { MeshEditorDrawGrid = true, Windows = With(baseline.Windows, "FormMain", new WadToolWindowPlacement(1, 2, 3, 4, true)) };
        var current = baseline with { ReferenceProject = "from another instance", AnimationEditorShowGrid = false, Windows = With(baseline.Windows, "FormMeshEditor", new WadToolWindowPlacement(9, 9, 9, 9, false)), RecentFiles = Entries("r.wad2") };

        var result = WadToolSettingsChanges.Apply(baseline, edited, current);

        Assert.IsTrue(result.MeshEditorDrawGrid, "Our change is applied.");
        Assert.AreEqual("from another instance", result.ReferenceProject, "A value that we did not change stays as the store has it.");
        Assert.IsFalse(result.AnimationEditorShowGrid);
        Assert.AreEqual(new WadToolWindowPlacement(1, 2, 3, 4, true), result.Windows["FormMain"]);
        Assert.AreEqual(new WadToolWindowPlacement(9, 9, 9, 9, false), result.Windows["FormMeshEditor"], "The window that we did not move keeps the place that the store has.");
        CollectionAssert.AreEqual(new[] { "r.wad2" }, RecentFileList.NewestFirst(result.RecentFiles).ToArray());
        Assert.IsTrue(WadToolSettingsChanges.HasChanges(baseline, edited));
    }

    [TestMethod]
    public void NothingChangedIsNoChange()
    {
        var baseline = WadToolSettingsMapper.FromConfiguration(new Configuration());
        var current = baseline with { ReferenceProject = "x" };

        Assert.IsFalse(WadToolSettingsChanges.HasChanges(baseline, baseline with { }));
        Assert.AreSame(current, WadToolSettingsChanges.Apply(baseline, baseline with { }, current));
    }

    [TestMethod]
    public void EverySettingThatChangesIsCarriedOver()
    {
        var baseline = new WadToolSettings();

        foreach (var (property, index) in typeof(WadToolSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static property => !WadToolSettingsChanges.WithoutConfiguration.Contains(property.Name)).Select((property, index) => (property, index)))
        {
            var edited = WithNonDefault(baseline, property, index);
            var result = WadToolSettingsChanges.Apply(baseline, edited, baseline);

            CollectionAssert.AreEqual(Array.Empty<string>(), SettingsDifferences(result, edited), $"{property.Name} is carried over.");
            Assert.IsTrue(WadToolSettingsChanges.HasChanges(baseline, edited), property.Name);
        }
    }

    // The session.

    [TestMethod]
    public void ASessionFillsItsConfigurationFromTheStore_AndSavesOnlyWhatChanged()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings { ReferenceProject = "ref.prj2", AnimationEditorUndoDepth = 44 });
        var session = new WadToolSettingsSession(store);

        Assert.AreEqual("ref.prj2", session.Configuration.Tool_ReferenceProject);
        Assert.AreEqual(44, session.Configuration.AnimationEditor_UndoDepth);

        session.Configuration.MeshEditor_DrawGrid = true;
        session.Configuration.Window_FormMeshEditor_Position = new Point(10, 20);
        session.Save();

        var saved = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.IsTrue(saved.MeshEditorDrawGrid);
        Assert.AreEqual(new WadToolWindowPlacement(10, 20, 1055, 707, false), saved.Windows["FormMeshEditor"]);
        Assert.AreEqual(44, saved.AnimationEditorUndoDepth);
    }

    [TestMethod]
    public void ASessionDoesNotUndoAValueThatAnotherInstanceWrote_AndTakesItIntoItsConfiguration()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var first = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()));
        var second = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()));

        second.Configuration.UI_ColorTheme = "darkui.light";
        second.Configuration.Window_FormMain_Position = new Point(100, 200);
        second.Save();

        // The first instance knows nothing of it. It changes another value and saves, as it does when its main window closes.
        first.Configuration.MeshEditor_Wireframe = true;
        first.Save();

        var saved = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.AreEqual("darkui.light", saved.ColorThemeId, "The theme that the second instance chose is not set back to the one that the first started with.");
        Assert.AreEqual(100, saved.Windows["FormMain"].Left);
        Assert.IsTrue(saved.MeshEditorWireframe);
        Assert.AreEqual("darkui.light", first.Configuration.UI_ColorTheme, "The live configuration of the first instance has what the store holds.");
        Assert.AreEqual(new Point(100, 200), first.Configuration.Window_FormMain_Position);

        // A second save of the first instance changes nothing that the second instance owns.
        first.Configuration.MeshEditor_Bilinear = true;
        first.Save();

        Assert.AreEqual("darkui.light", WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ColorThemeId);
    }

    [TestMethod]
    public void ASessionThatChangedNothingWritesNothing()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var session = new WadToolSettingsSession(store);
        var written = File.GetLastWriteTimeUtc(file);
        int changes = 0;

        store.Changed += (_, _) => changes++;
        File.SetLastWriteTimeUtc(file, written.AddMinutes(-5));
        session.Save();

        Assert.AreEqual(0, changes);
        Assert.AreEqual(written.AddMinutes(-5), File.GetLastWriteTimeUtc(file));
    }

    [TestMethod]
    public void ASessionOverAFileOfANewerVersionKeepsItsChangesInMemoryAndWritesNothing()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        const string Newer = "{ \"version\": 99 }";

        File.WriteAllText(file, Newer);

        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()));

        session.Configuration.MeshEditor_Wireframe = true;
        session.Save();

        Assert.IsTrue(session.Store.Current.MeshEditorWireframe);
        Assert.IsTrue(session.Configuration.MeshEditor_Wireframe);
        Assert.AreEqual(Newer, File.ReadAllText(file));
    }

    [TestMethod]
    public void ASessionTakesWhatTheStoreNormalized()
    {
        var session = new WadToolSettingsSession(new InMemoryWadToolSettingsStore());

        session.Configuration.AnimationEditor_UndoDepth = 70;
        session.Save();

        Assert.AreEqual(70, session.Store.Current.AnimationEditorUndoDepth);

        using var folder = new TemporaryFolder();
        var onFile = new WadToolSettingsSession(WadToolSettingsStore.Open(Path.Combine(folder.Path, "WadToolSettings.json"), static () => new WadToolSettings()));

        onFile.Configuration.AnimationEditor_UndoDepth = 0;
        onFile.Configuration.AnimationEditor_SoundPreviewType = SoundPreviewType.Quicksand;
        onFile.Save();

        Assert.AreEqual(1, onFile.Configuration.AnimationEditor_UndoDepth, "The value that the store corrected is the value of the live configuration.");
        Assert.AreEqual(SoundPreviewType.Quicksand, onFile.Configuration.AnimationEditor_SoundPreviewType);
    }

    [TestMethod]
    public void TheThemeStoreSetsTheLiveConfigurationAndTheStore()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()));
        var themes = ConfigurationThemeStore.Create(session);

        Assert.IsNull(themes.Load());

        themes.SaveAsync("darkui.black").AsTask().GetAwaiter().GetResult();

        Assert.AreEqual("darkui.black", session.Configuration.UI_ColorTheme);
        Assert.AreEqual("darkui.black", session.Store.Current.ColorThemeId);
        Assert.AreEqual("darkui.black", WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ColorThemeId);
        Assert.AreEqual("darkui.black", themes.Load());
    }

    [TestMethod]
    public void TheRecentFilesGoToTheTopWithoutRepeats_AreCappedAtTen_AndCanBeCleared()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var clock = new StepClock();
        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        session.AddRecentFile(@"C:\Wads\a.wad2");
        clock.Step();
        session.AddRecentFile(@"C:\Wads\b.wad2");
        clock.Step();
        session.AddRecentFile(@"C:\WADS\A.wad2");

        CollectionAssert.AreEqual(new[] { @"C:\WADS\A.wad2", @"C:\Wads\b.wad2" }, session.RecentFiles.ToArray(), "A file that is in the list moves to the top, whatever its case.");

        for (int index = 0; index < 15; index++)
        {
            clock.Step();
            session.AddRecentFile(@"C:\Wads\" + index + ".wad2");
        }

        Assert.AreEqual(10, session.RecentFiles.Count);
        Assert.AreEqual(@"C:\Wads\14.wad2", session.RecentFiles[0]);
        Assert.AreEqual(@"C:\Wads\5.wad2", session.RecentFiles[^1], "The oldest are dropped.");

        CollectionAssert.AreEqual(
            session.RecentFiles.ToArray(),
            RecentFileList.NewestFirst(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.RecentFiles).ToArray(),
            "The list is written at once.");

        session.ClearRecentFiles();

        Assert.AreEqual(0, session.RecentFiles.Count);
        Assert.AreEqual(0, WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.RecentFiles.Count);
    }

    [TestMethod]
    public void ReopeningAFileMovesItToTheTop_InTheSameCase_AndTheOrderSurvivesARestart()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var clock = new StepClock();
        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        foreach (string name in new[] { "a.wad2", "b.wad2", "c.wad2" })
        {
            clock.Step();
            session.AddRecentFile(name);
        }

        clock.Step();
        session.AddRecentFile("a.wad2");

        CollectionAssert.AreEqual(new[] { "a.wad2", "c.wad2", "b.wad2" }, session.RecentFiles.ToArray());

        var restarted = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        CollectionAssert.AreEqual(new[] { "a.wad2", "c.wad2", "b.wad2" }, restarted.RecentFiles.ToArray(), "The file that was opened again is still on top after a restart.");
    }

    [TestMethod]
    public void AFileThatWasOpenedAgainSurvivesTheNextNewFileOfAFullListAfterARestart()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var clock = new StepClock();
        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        for (int index = 0; index < 10; index++)
        {
            clock.Step();
            session.AddRecentFile("f" + index + ".wad2");
        }

        clock.Step();
        session.AddRecentFile("f0.wad2");

        var restarted = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        clock.Step();
        restarted.AddRecentFile("new.wad2");

        string[] expected = ["new.wad2", "f0.wad2", "f9.wad2", "f8.wad2", "f7.wad2", "f6.wad2", "f5.wad2", "f4.wad2", "f3.wad2", "f2.wad2"];

        CollectionAssert.AreEqual(expected, restarted.RecentFiles.ToArray(), "The oldest file is dropped, not the one that was used last.");
        CollectionAssert.AreEqual(expected, RecentFileList.NewestFirst(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void TheRecentFilesOfTwoInstancesAreMergedInTheOrderOfTheirTimes()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var clock = new StepClock();
        var first = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);
        var second = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        first.AddRecentFile("a.wad2");
        clock.Step();
        second.AddRecentFile("b.wad2");
        clock.Step();
        first.AddRecentFile("c.wad2");
        clock.Step();
        second.AddRecentFile("a.wad2");

        CollectionAssert.AreEqual(
            new[] { "a.wad2", "c.wad2", "b.wad2" },
            RecentFileList.NewestFirst(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.RecentFiles).ToArray(),
            "The newest time wins for a file that both opened, and the rest is in the order of the times.");

        // A save of the configuration of an instance leaves the list alone.
        first.Configuration.MeshEditor_Wireframe = true;
        first.Save();

        CollectionAssert.AreEqual(
            new[] { "a.wad2", "c.wad2", "b.wad2" },
            RecentFileList.NewestFirst(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.RecentFiles).ToArray());
    }

    [TestMethod]
    public void TheOrderOfTheRecentFilesOfTheEarlierVersionsSurvivesTheMigrationAndARestart()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        string[] oldList = ["new.wad2", "middle.wad2", "old.wad2"];

        WadToolSettingsStore.Open(file, () => WadToolSettingsMigration.FromLegacy(new Configuration(), oldList, Now));

        var restarted = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        CollectionAssert.AreEqual(oldList, RecentFileList.NewestFirst(restarted.Current.RecentFiles).ToArray());
        Assert.IsTrue(restarted.Current.RecentFiles.Zip(restarted.Current.RecentFiles.Skip(1)).All(pair => pair.First.Opened > pair.Second.Opened), "The times fall along the old order.");
    }

    [TestMethod]
    public void AChangeThatCouldNotBeWrittenIsWrittenWhenTheSessionSavesAtTheClose()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());
        var session = new WadToolSettingsSession(store);

        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            session.Configuration.UI_ColorTheme = "darkui.light";
            session.Save();
            session.AddRecentFile("locked.wad2");

            Assert.IsTrue(store.HasUnwrittenChanges, "The write failed, and the change waits.");
        }

        Assert.IsNull(WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current.ColorThemeId);

        // Nothing else changed since; the call at the close writes it.
        session.Save();

        var onDisk = WadToolSettingsStore.Open(file, static () => new WadToolSettings()).Current;

        Assert.IsFalse(store.HasUnwrittenChanges);
        Assert.AreEqual("darkui.light", onDisk.ColorThemeId);
        CollectionAssert.AreEqual(new[] { "locked.wad2" }, RecentFileList.NewestFirst(onDisk.RecentFiles).ToArray());
    }

    [TestMethod]
    public void AStoreThatNeverWritesKeepsNoListOfUnwrittenChanges()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        File.WriteAllText(file, "{ \"version\": 99 }");

        var store = WadToolSettingsStore.Open(file, static () => new WadToolSettings());

        store.Update(settings => settings with { MeshEditorWireframe = true });
        store.Flush();

        Assert.IsTrue(store.IsReadOnly);
        Assert.IsFalse(store.HasUnwrittenChanges, "A read-only session has nothing to retry, so the list does not grow.");
        Assert.IsTrue(store.Current.MeshEditorWireframe);
    }

    [TestMethod]
    public void TheListOfRecentFilesFollowsTheTimesAndNotTheOrderOfTheEntries()
    {
        var entries = new[]
        {
            new RecentFileEntry("old.wad2", Now),
            new RecentFileEntry("NEW.wad2", Now.AddMinutes(5)),
            new RecentFileEntry("new.wad2", Now.AddMinutes(1)),
            new RecentFileEntry(" ", Now.AddHours(1)),
            new RecentFileEntry("local.wad2", DateTime.SpecifyKind(Now.AddMinutes(2), DateTimeKind.Utc))
        };

        CollectionAssert.AreEqual(new[] { "NEW.wad2", "local.wad2", "old.wad2" }, RecentFileList.NewestFirst(entries).ToArray(), "No blank path, no path twice (the newest entry stays), the newest first.");

        var opened = RecentFileList.Open(entries, "OLD.wad2", Now.AddMinutes(-30));

        Assert.AreEqual("OLD.wad2", opened[0].Path, "The spelling of the last opening is kept.");
        Assert.IsTrue(opened[0].Opened > opened[1].Opened, "A clock that went back still puts the file on top.");
        Assert.AreEqual(3, opened.Count);
        Assert.AreEqual(2, RecentFileList.Open(entries, "x.wad2", Now.AddDays(1), maxCount: 2).Count);
    }

    [TestMethod]
    public void TwoInstancesThatOpenedTheSameWadLeaveNothingThatClearCannotRemove_InTheFile()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        WadToolSettingsStore.Open(file, static () => new WadToolSettings { RecentFiles = Entries("a.wad2", "b.wad2") });

        var clock = new StepClock();
        var first = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);
        var second = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        first.AddRecentFile("a.wad2");
        clock.Step();
        second.AddRecentFile("a.wad2");

        Assert.IsTrue(RawEntries(file).Count(entry => entry.Path == "a.wad2") >= 1);

        second.ClearRecentFiles();
        first.Configuration.MeshEditor_Wireframe = true;
        first.Save();

        Assert.AreEqual(0, RawEntries(file).Count, "The file holds no entry of the list that was cleared, not even a duplicate that the two instances made.");

        var restarted = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()));

        Assert.AreEqual(0, restarted.RecentFiles.Count);
        Assert.AreEqual(0, RawEntries(file).Count);
    }

    [TestMethod]
    public void ConcurrentOpeningsOfAFullListLeaveAtMostTenEntriesInTheFileAfterTheNextOpening()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");

        WadToolSettingsStore.Open(file, static () => new WadToolSettings { RecentFiles = Entries("f0.wad2", "f1.wad2", "f2.wad2", "f3.wad2", "f4.wad2", "f5.wad2", "f6.wad2", "f7.wad2", "f8.wad2", "f9.wad2") });

        var clock = new StepClock();
        var first = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);
        var second = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        first.AddRecentFile("x.wad2");
        clock.Step();
        second.AddRecentFile("y.wad2");

        Assert.AreEqual(11, RawEntries(file).Count, "Both instances added to a full list, and the merge keeps what each added.");
        Assert.AreEqual(10, second.RecentFiles.Count, "The menu shows at most ten.");

        clock.Step();
        second.AddRecentFile("z.wad2");

        var raw = RawEntries(file);

        Assert.IsTrue(raw.Count <= WadToolSettings.MaxRecentFiles, "The next opening removes what the cap dropped, so the file is not longer than the list.");
        Assert.AreEqual("z.wad2", raw.OrderByDescending(static entry => entry.Opened).First().Path);
    }

    [TestMethod]
    public void TheEntriesInTheFileAreTheOnesTheStoreHolds_WithTheirTimesAndNoOtherOrder()
    {
        using var folder = new TemporaryFolder();
        string file = Path.Combine(folder.Path, "WadToolSettings.json");
        var clock = new StepClock();
        var session = new WadToolSettingsSession(WadToolSettingsStore.Open(file, static () => new WadToolSettings()), clock);

        foreach (string name in new[] { "a.wad2", "b.wad2", "a.wad2", "c.wad2" })
        {
            clock.Step();
            session.AddRecentFile(name);
        }

        var raw = RawEntries(file);

        CollectionAssert.AreEqual(new[] { "c.wad2", "a.wad2", "b.wad2" }, raw.OrderByDescending(static entry => entry.Opened).Select(static entry => entry.Path).ToArray());
        Assert.AreEqual(3, raw.Count, "A file that was opened again has one entry in the file.");
    }

    [TestMethod]
    public void ATimeWithoutAZoneIsUtc_AndAFarFutureTimeDoesNotPinLaterOpenings()
    {
        var unspecified = new DateTime(2026, 12, 13, 18, 0, 0, DateTimeKind.Unspecified);
        var listed = RecentFileList.Normalize([new RecentFileEntry("a.wad2", unspecified)]);

        Assert.AreEqual(DateTimeKind.Utc, listed[0].Opened.Kind);
        Assert.AreEqual(unspecified.Ticks, listed[0].Opened.Ticks, "The time is taken as UTC, not shifted as a local time.");

        var opened = RecentFileList.Open(listed, "b.wad2", DateTime.SpecifyKind(unspecified.AddHours(1), DateTimeKind.Unspecified));

        Assert.AreEqual("b.wad2", opened[0].Path);
        Assert.AreEqual(unspecified.AddHours(1).Ticks, opened[0].Opened.Ticks);
        Assert.AreEqual(unspecified.Ticks, RecentFileList.FromNewestFirst(["x.wad2"], unspecified)[0].Opened.Ticks);

        var damaged = new[] { new RecentFileEntry("future.wad2", new DateTime(9000, 1, 1, 0, 0, 0, DateTimeKind.Utc)) };
        var afterFuture = RecentFileList.Open(damaged, "now.wad2", Now);

        Assert.AreEqual("now.wad2", afterFuture[0].Path, "An entry from the far future does not keep every later opening below it.");
        Assert.IsTrue(afterFuture[1].Opened <= afterFuture[0].Opened);

        var atTheEnd = new[] { new RecentFileEntry("end.wad2", DateTime.MaxValue) };
        var saturated = RecentFileList.Open(atTheEnd, "other.wad2", DateTime.MaxValue);

        Assert.AreEqual(2, saturated.Count, "A time at the end of the range does not throw.");
        Assert.AreEqual(DateTime.MaxValue, saturated[0].Opened);
    }

    // Helpers.

    private static readonly DateTime Now = new(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

    // Entries whose order is the one of the arguments, the newest first.
    private static IReadOnlyList<RecentFileEntry> Entries(params string[] newestFirst)
        => RecentFileList.FromNewestFirst(newestFirst, Now);

    // The entries as the file holds them, read as plain JSON: nothing of the store (its parse, its normalizing) stands between the test and the bytes.
    private static List<RecentFileEntry> RawEntries(string file)
        => JsonNode.Parse(File.ReadAllText(file)) is JsonObject root && root["recentFiles"] is JsonArray list
            ? [.. list.Select(static node => new RecentFileEntry(node?["path"]?.GetValue<string>() ?? string.Empty, node?["opened"]?.GetValue<DateTime>() ?? default))]
            : [];

    // A clock that stands still until a test moves it, so the openings of a test have times that it controls.
    private sealed class StepClock : TimeProvider
    {
        private DateTimeOffset _now = new(Now);

        public void Step()
            => _now = _now.AddMinutes(1);

        public override DateTimeOffset GetUtcNow()
            => _now;
    }

    // The properties of the configuration that a setting stands for, in a fixed order.
    private static List<PropertyInfo> MappedConfigurationProperties()
        => [.. typeof(Configuration)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static property => property.GetMethod is { IsPublic: true } && property.SetMethod is { IsPublic: true })
            .Where(static property => !WadToolSettingsMapper.UnmappedProperties.ContainsKey(property.Name))
            .OrderBy(static property => property.Name, StringComparer.Ordinal)];

    // A value that is not the default and is one that the mapping must carry: a new type of property fails here, so that its mapping is looked at.
    private static object? NonDefaultValue(Type type, object? defaultValue, string name, int index)
    {
        if (type == typeof(bool))
            return !(bool)defaultValue!;

        if (type == typeof(int))
            return (int)defaultValue! + 7 + index;

        if (type == typeof(float))
            return (float)defaultValue! + 3.25f + index;

        if (type == typeof(string))
            return "value-" + name;

        if (type == typeof(LogLevel))
            return LogLevel.Error;

        if (type == typeof(SoundPreviewType))
            return SoundPreviewType.Water;

        if (type == typeof(Vector4))
            return new Vector4(0.1f + index / 1000.0f, 0.2f, 0.3f, 0.4f);

        if (type == typeof(Point))
            return new Point(21 + index, 34 + index);

        if (type == typeof(Size))
            return new Size(333 + index, 444 + index);

        throw new AssertFailedException($"The property {name} has the type {type}, which the mapping test has no value for. Map it, and teach this test the type.");
    }

    // Copies the settings with one property set to something else than its default. The record is immutable, so the copy is changed before anyone sees it.
    private static WadToolSettings WithNonDefault(WadToolSettings source, PropertyInfo property, int index)
    {
        var copy = source with { };
        object? current = property.GetValue(source);

        object? value = property.Name switch
        {
            nameof(WadToolSettings.LogMinLevel) => "Error",
            nameof(WadToolSettings.Rendering3DBackend) => "OpenGL",
            nameof(WadToolSettings.AnimationEditorSoundPreviewType) => "Water",
            nameof(WadToolSettings.RenderingItemBackgroundColor) => new WadToolColor(0.1f, 0.2f, 0.3f, 0.4f),
            nameof(WadToolSettings.Windows) => With(source.Windows, "FormMain", new WadToolWindowPlacement(11, 22, 333, 444, true)),
            _ when property.PropertyType == typeof(bool) => !(bool)current!,
            _ when property.PropertyType == typeof(int) => (int)current! + 7 + index,
            _ when property.PropertyType == typeof(float) => (float)current! + 3.25f + index,
            _ when property.PropertyType == typeof(string) => "value-" + property.Name,
            _ => throw new AssertFailedException($"The setting {property.Name} has the type {property.PropertyType}, which this test has no value for.")
        };

        property.SetValue(copy, value);

        return copy;
    }

    private static WadToolSettings EveryValueNonDefault()
    {
        var settings = new WadToolSettings();

        foreach (var (property, index) in typeof(WadToolSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(static property => !WadToolSettingsChanges.WithoutConfiguration.Contains(property.Name)).Select((property, index) => (property, index)))
            settings = WithNonDefault(settings, property, index);

        return settings with
        {
            RecentFiles = Entries("x.wad2", "y.wad2"),
            ExtensionsTurnedOn = ["someone.first", "someone.second"],
            ExtensionsHiddenInStatusBar = ["someone.second"],
            ExtensionOptions = new Dictionary<string, string> { ["someone.first/size"] = "7" },
            ExtensionWindows = new Dictionary<string, string> { ["ext:someone.first/notes/shown"] = "1" }
        };
    }

    private static IReadOnlyDictionary<string, WadToolWindowPlacement> With(IReadOnlyDictionary<string, WadToolWindowPlacement> windows, string key, WadToolWindowPlacement placement)
    {
        var copy = new Dictionary<string, WadToolWindowPlacement>(windows) { [key] = placement };

        return copy;
    }

    // The names of the settings in which two documents differ; a window entry and each list is one name.
    private static string[] SettingsDifferences(WadToolSettings first, WadToolSettings second)
    {
        var names = new List<string>();

        foreach (var property in typeof(WadToolSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            object? a = property.GetValue(first);
            object? b = property.GetValue(second);

            switch (property.Name)
            {
                case nameof(WadToolSettings.Windows):
                    var windowsA = (IReadOnlyDictionary<string, WadToolWindowPlacement>)a!;
                    var windowsB = (IReadOnlyDictionary<string, WadToolWindowPlacement>)b!;

                    foreach (string key in windowsA.Keys.Union(windowsB.Keys).OrderBy(static key => key, StringComparer.Ordinal))
                    {
                        if (!windowsA.TryGetValue(key, out var placementA) || !windowsB.TryGetValue(key, out var placementB) || placementA != placementB)
                            names.Add("Windows." + key);
                    }

                    break;

                case nameof(WadToolSettings.RecentFiles):
                    if (!((IReadOnlyList<RecentFileEntry>)a!).SequenceEqual((IReadOnlyList<RecentFileEntry>)b!))
                        names.Add(property.Name);

                    break;

                case nameof(WadToolSettings.ExtensionsTurnedOn):
                    if (!first.ExtensionsTurnedOn.SequenceEqual(second.ExtensionsTurnedOn))
                        names.Add(property.Name);

                    break;

                case nameof(WadToolSettings.ExtensionsHiddenInStatusBar):
                    if (!first.ExtensionsHiddenInStatusBar.SequenceEqual(second.ExtensionsHiddenInStatusBar))
                        names.Add(property.Name);

                    break;

                case nameof(WadToolSettings.ExtensionOptions):
                    if (!first.ExtensionOptions.OrderBy(static option => option.Key).SequenceEqual(second.ExtensionOptions.OrderBy(static option => option.Key)))
                        names.Add(property.Name);

                    break;

                case nameof(WadToolSettings.ExtensionWindows):
                    if (!first.ExtensionWindows.OrderBy(static window => window.Key).SequenceEqual(second.ExtensionWindows.OrderBy(static window => window.Key)))
                        names.Add(property.Name);

                    break;

                default:
                    if (!Equals(a, b))
                        names.Add(property.Name);

                    break;
            }
        }

        return [.. names];
    }

    // The names of the mapped properties in which two configurations differ.
    private static string[] ConfigurationDifferences(Configuration first, Configuration second)
        => [.. MappedConfigurationProperties().Where(property => !Equals(property.GetValue(first), property.GetValue(second))).Select(static property => property.Name)];

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wadtool-settings-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
            => Directory.Delete(Path, recursive: true);
    }
}
