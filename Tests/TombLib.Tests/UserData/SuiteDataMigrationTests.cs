using TombLib.Utils;

namespace TombLib.Test.UserData;

/// <summary>
/// The user data of the suite lives in <c>%AppData%\TombEditor</c>, and the first start of each tool copies the settings of an old install there.
/// </summary>
[TestClass]
public class SuiteDataMigrationTests
{
    private string _scratch = string.Empty;

    [TestInitialize]
    public void CreateScratch()
        => _scratch = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"SuiteDataMigration-{Guid.NewGuid():N}")).FullName;

    [TestCleanup]
    public void DeleteScratch()
    {
        if (Directory.Exists(_scratch))
            Directory.Delete(_scratch, recursive: true);
    }

    [TestMethod]
    public void TheRootIsTheFolderOfTheSuiteInTheApplicationData_UnlessTheEnvironmentNamesOne()
    {
        Assert.AreEqual(@"C:\Users\A\AppData\Roaming\TombEditor", SuiteUserData.ResolveRoot(null, @"C:\Users\A\AppData\Roaming"));
        Assert.AreEqual(@"C:\Users\A\AppData\Roaming\TombEditor", SuiteUserData.ResolveRoot("  ", @"C:\Users\A\AppData\Roaming"));
        Assert.AreEqual(@"D:\Scratch\Data", SuiteUserData.ResolveRoot("\"D:\\Scratch\\Data\" ", @"C:\Users\A\AppData\Roaming"));
        Assert.AreEqual(@"C:\Users\A\AppData\Roaming\TombEditor", SuiteUserData.ResolveRoot(@"relative\data", @"C:\Users\A\AppData\Roaming"), "A relative folder depends on the current directory, so it is ignored.");
        Assert.AreEqual(Path.Combine(Path.GetTempPath(), "TombEditor"), SuiteUserData.ResolveRoot(null, string.Empty), "A user without a roaming folder still gets a fixed folder.");
    }

    [TestMethod]
    public void TheToolOfAnEntryAssembly_JoinsBothTombIdeShells()
    {
        Assert.AreEqual(SuiteUserData.TombIDE, SuiteUserData.GetToolOfAssembly("TombIDE.Wpf"));
        Assert.AreEqual(SuiteUserData.TombIDE, SuiteUserData.GetToolOfAssembly("TombIDE"));
        Assert.AreEqual("WadTool", SuiteUserData.GetToolOfAssembly("WadTool"));
        Assert.AreEqual("TombLib", SuiteUserData.GetToolOfAssembly(null));
    }

    [TestMethod]
    public void TheToolNameOfAConfiguration_IsItsFileNameWithoutTheSuffix()
    {
        Assert.AreEqual("TombEditor", new NamedConfiguration("TombEditorConfiguration.xml").ToolName);
        Assert.AreEqual("Other", new NamedConfiguration("Other.xml").ToolName);
    }

    [TestMethod]
    public void TheDefaultPathOfAConfiguration_IsInTheFolderOfItsToolBelowTheUserData()
    {
        string root = Path.Combine(_scratch, "UserData");
        string? previousRoot = Environment.GetEnvironmentVariable(SuiteUserData.EnvironmentVariable);
        string? previousInstall = Environment.GetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable);

        try
        {
            // The old install is an empty scratch folder, so the test never reads a real one.
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, root);
            Environment.SetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable, CreateInstall("NoInstall"));

            string path = new NamedConfiguration("ProbeToolConfiguration.xml").GetDefaultPath();

            Assert.AreEqual(Path.Combine(root, "ProbeTool", "ProbeToolConfiguration.xml"), path);
            Assert.IsTrue(Directory.Exists(Path.Combine(root, "ProbeTool")), "The folder is created, so a save can write the file.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(SuiteUserData.EnvironmentVariable, previousRoot);
            Environment.SetEnvironmentVariable(SuiteDataMigration.LegacyInstallEnvironmentVariable, previousInstall);
        }
    }

    [TestMethod]
    public void TheFirstStartOfATool_CopiesItsConfigurationFromTheConfigsFolderOfAnOldInstall()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombEditorConfiguration.xml", "configs");
        WriteFile(install, "TombEditorConfiguration.xml", "before 1.3");
        string root = Path.Combine(_scratch, "UserData");

        IReadOnlyList<string> copied = new SuiteDataMigration(root, [install], null).MigrateTool("TombEditor");

        string copy = Path.Combine(root, "TombEditor", "TombEditorConfiguration.xml");
        CollectionAssert.AreEqual(new[] { copy }, copied.ToArray());
        Assert.AreEqual("configs", File.ReadAllText(copy), "The Configs folder (since 1.3) wins over the file beside the executable.");
        Assert.IsTrue(File.Exists(Path.Combine(install, @"Configs\TombEditorConfiguration.xml")), "The old file stays: it is copied, never moved.");
    }

    [TestMethod]
    public void AnInstallFromBeforeVersion13_IsMigratedFromTheFileBesideTheExecutable()
    {
        string install = CreateInstall("Install");
        WriteFile(install, "WadToolConfiguration.xml", "before 1.3");
        string root = Path.Combine(_scratch, "UserData");

        _ = new SuiteDataMigration(root, [install], null).MigrateTool("WadTool");

        Assert.AreEqual("before 1.3", File.ReadAllText(Path.Combine(root, "WadTool", "WadToolConfiguration.xml")));
    }

    [TestMethod]
    public void TheFoldersAreTriedInOrder_AndALaterOneFillsWhatAnEarlierOneLacks()
    {
        string program = CreateInstall("Program");
        string nsis = CreateInstall("Nsis");
        WriteFile(nsis, @"Configs\SoundToolConfiguration.xml", "nsis");
        string root = Path.Combine(_scratch, "UserData");

        _ = new SuiteDataMigration(root, [program, nsis], null).MigrateTool("SoundTool");

        Assert.AreEqual("nsis", File.ReadAllText(Path.Combine(root, "SoundTool", "SoundToolConfiguration.xml")));
    }

    [TestMethod]
    public void AToolIsMigratedOnce_SoAFileThatTheUserDeletesDoesNotComeBack()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombEditorConfiguration.xml", "old");
        string root = Path.Combine(_scratch, "UserData");
        var migration = new SuiteDataMigration(root, [install], null);

        _ = migration.MigrateTool("TombEditor");
        File.Delete(Path.Combine(root, "TombEditor", "TombEditorConfiguration.xml"));

        Assert.AreEqual(0, migration.MigrateTool("TombEditor").Count);
        Assert.IsFalse(File.Exists(Path.Combine(root, "TombEditor", "TombEditorConfiguration.xml")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "TombEditor", SuiteDataMigration.MarkerFileName)));
    }

    [TestMethod]
    public void AFileThatIsAlreadyThere_IsNeverWrittenOver()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombEditorConfiguration.xml", "old");
        string root = Path.Combine(_scratch, "UserData");
        WriteFile(root, @"TombEditor\TombEditorConfiguration.xml", "new");

        _ = new SuiteDataMigration(root, [install], null).MigrateTool("TombEditor");

        Assert.AreEqual("new", File.ReadAllText(Path.Combine(root, "TombEditor", "TombEditorConfiguration.xml")));
    }

    [TestMethod]
    public void TheSharedFolder_TakesTheSuiteThemeTheUserThemesAndTheGeometryPresets()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\SuiteTheme.json", "{}");
        WriteFile(install, @"Configs\Themes\Mine.json", "theme");
        WriteFile(install, @"Configs\Themes\Sub\Other.json", "other");
        WriteFile(install, @"Configs\GeometryIO\Import.xml", "preset");
        WriteFile(install, @"Configs\Languages\Lua\lua.tmLanguage.json", "shipped");
        string root = Path.Combine(_scratch, "UserData");

        IReadOnlyList<string> copied = new SuiteDataMigration(root, [install], null).MigrateShared();

        string shared = Path.Combine(root, SuiteUserData.SharedFolderName);
        Assert.AreEqual(4, copied.Count);
        Assert.AreEqual("{}", File.ReadAllText(Path.Combine(shared, "SuiteTheme.json")));
        Assert.AreEqual("theme", File.ReadAllText(Path.Combine(shared, "Themes", "Mine.json")));
        Assert.AreEqual("other", File.ReadAllText(Path.Combine(shared, "Themes", "Sub", "Other.json")));
        Assert.AreEqual("preset", File.ReadAllText(Path.Combine(shared, "GeometryIO", "Import.xml")));
        Assert.IsFalse(Directory.Exists(Path.Combine(shared, "Languages")), "What the install ships stays in the install.");
    }

    [TestMethod]
    public void TombIde_TakesTheFolderOfThePreview_WithItsThemesSharedAndWithoutItsCache()
    {
        string preview = Path.Combine(_scratch, "WpfPreview");
        WriteFile(preview, "RecentProjects.json", "[]");
        WriteFile(preview, @"drafts\a.lua", "draft");
        WriteFile(preview, @"Themes\Mine.json", "theme");
        WriteFile(preview, @"Cache\ThemeExtensions\x\a.json", "cache");
        string root = Path.Combine(_scratch, "UserData");

        _ = new SuiteDataMigration(root, [], preview).MigrateTool(SuiteUserData.TombIDE);

        Assert.AreEqual("[]", File.ReadAllText(Path.Combine(root, "TombIDE", "RecentProjects.json")));
        Assert.AreEqual("draft", File.ReadAllText(Path.Combine(root, "TombIDE", "drafts", "a.lua")));
        Assert.AreEqual("theme", File.ReadAllText(Path.Combine(root, SuiteUserData.SharedFolderName, "Themes", "Mine.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "TombIDE", "Themes")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "TombIDE", "Cache")));
    }

    [TestMethod]
    public void AFileThatCannotBeCopied_KeepsTheMarkerAway_SoTheNextStartTriesAgain()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\SuiteTheme.json", "{}");
        WriteFile(install, @"Configs\Themes\Locked.json", "locked");
        string root = Path.Combine(_scratch, "UserData");
        var migration = new SuiteDataMigration(root, [install], null);

        using (new FileStream(Path.Combine(install, @"Configs\Themes\Locked.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.ThrowsException<IOException>(() => migration.MigrateShared());

        Assert.IsTrue(File.Exists(Path.Combine(root, SuiteUserData.SharedFolderName, "SuiteTheme.json")), "What could be copied is kept.");
        Assert.IsFalse(File.Exists(Path.Combine(root, SuiteUserData.SharedFolderName, SuiteDataMigration.MarkerFileName)));

        _ = migration.MigrateShared();

        Assert.AreEqual("locked", File.ReadAllText(Path.Combine(root, SuiteUserData.SharedFolderName, "Themes", "Locked.json")));
        Assert.IsTrue(File.Exists(Path.Combine(root, SuiteUserData.SharedFolderName, SuiteDataMigration.MarkerFileName)));
    }

    [TestMethod]
    public void AnEmptyFolderOfAnEarlierInstall_DoesNotHideTheFilesOfALaterOne()
    {
        string program = CreateInstall("Program");
        Directory.CreateDirectory(Path.Combine(program, @"Configs\Themes"));
        string nsis = CreateInstall("Nsis");
        WriteFile(nsis, @"Configs\Themes\Mine.json", "theme");
        string root = Path.Combine(_scratch, "UserData");

        _ = new SuiteDataMigration(root, [program, nsis], null).MigrateShared();

        Assert.AreEqual("theme", File.ReadAllText(Path.Combine(root, SuiteUserData.SharedFolderName, "Themes", "Mine.json")));
    }

    [TestMethod]
    public void NoOldInstall_StillMarksTheFolderAsMigrated()
    {
        string root = Path.Combine(_scratch, "UserData");

        Assert.AreEqual(0, new SuiteDataMigration(root, [], null).MigrateTool("TombEditor").Count);
        Assert.IsTrue(File.Exists(Path.Combine(root, "TombEditor", SuiteDataMigration.MarkerFileName)));
    }

    [TestMethod]
    public void TheOldInstallFolders_AreTheProgramFolderTheNsisFolderAndTheDefaultFolder_InThatOrder()
    {
        string program = CreateInstall("Program");
        string nsis = CreateInstall("Nsis");
        string fallback = CreateInstall("Default");

        IReadOnlyList<string> found = LegacyInstallLocator.Find(program, "\"" + Path.Combine(nsis, "uninstall.exe") + "\"", fallback, Directory.Exists);

        CollectionAssert.AreEqual(new[] { program, nsis, fallback }, found.ToArray());
    }

    [TestMethod]
    public void TheOldInstallFolders_SkipWhatIsMissingAndRepeated()
    {
        string program = CreateInstall("Program");

        IReadOnlyList<string> found = LegacyInstallLocator.Find(program, Path.Combine(program.ToUpperInvariant(), "uninstall.exe"), Path.Combine(_scratch, "Missing"), Directory.Exists);

        CollectionAssert.AreEqual(new[] { program }, found.ToArray());
    }

    [TestMethod]
    public void TheFolderOfTheUninstaller_IsReadQuotedOrNot()
    {
        Assert.AreEqual(@"C:\Tomb Editor", LegacyInstallLocator.GetFolderOfUninstaller("\"C:\\Tomb Editor\\uninstall.exe\""));
        Assert.AreEqual(@"D:\TE", LegacyInstallLocator.GetFolderOfUninstaller(@"D:\TE\uninstall.exe"));
        Assert.IsNull(LegacyInstallLocator.GetFolderOfUninstaller("uninstall.exe"));
        Assert.IsNull(LegacyInstallLocator.GetFolderOfUninstaller(null));
    }

    [TestMethod]
    public void TheSettingsFilesOfTheOldTombIde_AreCopiedRawIntoTheLegacyFolder_FromTheFirstInstallThatHasThem()
    {
        string program = CreateInstall("Program");
        WriteFile(program, @"Configs\TombIDEProjects.xml", "program projects");
        string nsis = CreateInstall("Nsis");
        WriteFile(nsis, @"Configs\TombIDEProjects.xml", "nsis projects");
        WriteFile(nsis, @"Configs\TombIDEConfiguration.xml", "nsis configuration");
        string root = Path.Combine(_scratch, "UserData");

        IReadOnlyList<string> copied = new SuiteDataMigration(root, [program, nsis], null).MigrateTombIdeLegacy();

        string legacy = SuiteDataMigration.GetTombIdeLegacyFolder(root);

        Assert.AreEqual(2, copied.Count);
        Assert.AreEqual("program projects", File.ReadAllText(Path.Combine(legacy, "TombIDEProjects.xml")), "The folder of the program comes first.");
        Assert.AreEqual("nsis configuration", File.ReadAllText(Path.Combine(legacy, "TombIDEConfiguration.xml")), "A file that the first folder lacks comes from the next one.");
        Assert.IsTrue(File.Exists(Path.Combine(legacy, SuiteDataMigration.MarkerFileName)));
    }

    [TestMethod]
    public void TheSettingsFilesOfTheOldTombIde_AreCopiedOnce_AndNeverWrittenOver()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombIDEProjects.xml", "first");
        string root = Path.Combine(_scratch, "UserData");
        var migration = new SuiteDataMigration(root, [install], null);

        _ = migration.MigrateTombIdeLegacy();

        string copy = Path.Combine(SuiteDataMigration.GetTombIdeLegacyFolder(root), "TombIDEProjects.xml");

        File.Delete(copy);
        WriteFile(install, @"Configs\TombIDEProjects.xml", "second");

        Assert.AreEqual(0, migration.MigrateTombIdeLegacy().Count, "The marker says it was done: a file that was deleted does not come back.");
        Assert.IsFalse(File.Exists(copy));
    }

    [TestMethod]
    public void TheToolThatStartsFirst_MigratesEveryTool_SoTheRemovalOfTheOldInstallLosesNothing()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombEditorConfiguration.xml", "editor");
        WriteFile(install, @"Configs\WadToolConfiguration.xml", "wad");
        WriteFile(install, @"Configs\SoundToolConfiguration.xml", "sound");
        WriteFile(install, @"Configs\TombIDEProjects.xml", "projects");
        WriteFile(install, @"Configs\TombIDEConfiguration.xml", "configuration");
        string root = Path.Combine(_scratch, "UserData");

        Assert.AreEqual(6, SuiteDataMigration.FindIncompleteMigrations(root).Count, "Nothing is migrated yet: the shared folder, the four tools and the files of TombIDE.");

        new SuiteDataMigration(root, [install], null).MigrateAll(SuiteUserData.TombEditor);

        // The uninstaller of the old install deletes its Configs folder.
        Directory.Delete(Path.Combine(install, "Configs"), recursive: true);

        Assert.AreEqual(0, SuiteDataMigration.FindIncompleteMigrations(root).Count);
        Assert.AreEqual("wad", File.ReadAllText(Path.Combine(root, "WadTool", "WadToolConfiguration.xml")));
        Assert.AreEqual("sound", File.ReadAllText(Path.Combine(root, "SoundTool", "SoundToolConfiguration.xml")));
        Assert.AreEqual("projects", File.ReadAllText(Path.Combine(SuiteDataMigration.GetTombIdeLegacyFolder(root), "TombIDEProjects.xml")));
        Assert.AreEqual("configuration", File.ReadAllText(Path.Combine(SuiteDataMigration.GetTombIdeLegacyFolder(root), "TombIDEConfiguration.xml")));
    }

    [TestMethod]
    public void AMigrationThatFailedForOneFile_LeavesTheRemovalNotOffered_UntilTheNextStartCopiesIt()
    {
        string install = CreateInstall("Install");
        WriteFile(install, @"Configs\TombIDEProjects.xml", "projects");
        string root = Path.Combine(_scratch, "UserData");
        var migration = new SuiteDataMigration(root, [install], null);

        using (new FileStream(Path.Combine(install, @"Configs\TombIDEProjects.xml"), FileMode.Open, FileAccess.Read, FileShare.None))
            migration.MigrateAll(SuiteUserData.TombEditor);

        CollectionAssert.AreEqual(new[] { Path.Combine("TombIDE", "Legacy") }, SuiteDataMigration.FindIncompleteMigrations(root).ToArray(), "Only the folder that failed is incomplete: the removal is not offered.");

        migration.MigrateAll(SuiteUserData.TombEditor);

        Assert.AreEqual(0, SuiteDataMigration.FindIncompleteMigrations(root).Count);
        Assert.AreEqual("projects", File.ReadAllText(Path.Combine(SuiteDataMigration.GetTombIdeLegacyFolder(root), "TombIDEProjects.xml")));
    }

    private string CreateInstall(string name)
        => Directory.CreateDirectory(Path.Combine(_scratch, name)).FullName;

    private static void WriteFile(string folder, string relativePath, string text)
    {
        string path = Path.Combine(folder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? folder);
        File.WriteAllText(path, text);
    }

    private sealed class NamedConfiguration : ConfigurationBase
    {
        private readonly string _configName;

        public NamedConfiguration()
            : this("NamedConfiguration.xml") { }

        public NamedConfiguration(string configName)
            => _configName = configName;

        public override string ConfigName => _configName;
    }
}
