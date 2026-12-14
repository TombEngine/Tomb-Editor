using TombIDE.Core.Engines;
using TombIDE.Core.Recents;
using TombIDE.Core.Settings;
using TombIDE.Core.Settings.LegacyImport;
using TombLib.Utils;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// The import of the project list and the settings of the old TombIDE on the first start of the new one: each source, the order of the sources, once only, nothing overwritten, a damaged
/// file skipped, and the order of the tools (the old install is removed after the first tool started).
/// </summary>
[TestClass]
public class LegacyTombIdeImporterTests
{
	private string _root = null!;
	private string _config = null!;
	private string _legacy = null!;
	private string _documents = null!;
	private string _projects = null!;

	[TestInitialize]
	public void CreateFolders()
	{
		_root = Directory.CreateTempSubdirectory("tide-import-").FullName;
		_config = Path.Combine(_root, "UserData", "TombIDE");
		_legacy = SuiteDataMigration.GetTombIdeLegacyFolder(Path.Combine(_root, "UserData"));
		_documents = Path.Combine(_root, "Documents");
		_projects = Path.Combine(_root, "Projects");

		_ = Directory.CreateDirectory(_config);
		_ = Directory.CreateDirectory(_documents);
		_ = Directory.CreateDirectory(_projects);
	}

	[TestCleanup]
	public void DeleteFolders()
		=> Directory.Delete(_root, recursive: true);

	private LegacyTombIdeImporter CreateImporter()
		=> new(new RecentProjectsStore(_config), new IdeSettingsStore(_config), _config);

	private string Project(string name, bool create = true)
	{
		string file = Path.Combine(_projects, name, name + ".trproj");

		if (create)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(file)!);
			File.WriteAllText(file, "{}");
		}

		return file;
	}

	private static string ProjectsXml(params string[] files)
		=> "<?xml version=\"1.0\"?><ArrayOfString xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">"
			+ string.Concat(files.Select(static file => "<string>" + System.Security.SecurityElement.Escape(file) + "</string>")) + "</ArrayOfString>";

	// The suite writes this marker when the copy of the old files into the Legacy folder is complete.
	private void CompleteLegacy()
		=> Write(_legacy, SuiteDataMigration.MarkerFileName, "done");

	private static void Write(string folder, string name, string text)
	{
		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, name), text);
	}

	private async Task<IReadOnlyList<string>> ListedAsync()
		=> [.. (await new RecentProjectsStore(_config).LoadAsync()).Select(static entry => entry.ProjectFile)];

	private Task<IdeSettings> SettingsAsync()
		=> new IdeSettingsStore(_config).LoadAsync();

	[TestMethod]
	public async Task TheProjectsOfTheLegacyFolder_AreImportedInOrder_AndAMissingOneIsStillListed()
	{
		string first = Project("First");
		string gone = Project("Gone", create: false);
		string third = Project("Third");

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(first, gone, third));
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.AreEqual(3, result.ProjectsRead);
		Assert.AreEqual(3, result.ProjectsAdded);
		CollectionAssert.AreEqual(new[] { first, gone, third }, (await ListedAsync()).ToArray(), "The start page shows the project that is not there as not available, like any other.");
	}

	[TestMethod]
	public async Task AProjectThatTheOldListNamesTwice_IsOneEntry()
	{
		string imported = Project("Imported");

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(imported, imported));
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.AreEqual(1, result.ProjectsAdded);
		CollectionAssert.AreEqual(new[] { imported }, (await ListedAsync()).ToArray());
	}

	[TestMethod]
	public async Task AnExistingUserOfTheNewIde_GetsNothing_NoRemovedProjectComesBack_AndTheNewSettingStaysOff()
	{
		string existing = Project("Existing");
		string removedByTheUser = Project("Removed");

		_ = await new RecentProjectsStore(_config).AddAsync(existing);

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(existing, removedByTheUser));
		Write(_legacy, "TombIDEConfiguration.xml", $"<IDEConfiguration><RememberedProject>{existing}</RememberedProject><DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension></IDEConfiguration>");
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);
		IdeSettings settings = await SettingsAsync();

		Assert.IsTrue(result.NotFirstRun);
		CollectionAssert.AreEqual(new[] { existing }, (await ListedAsync()).ToArray());
		Assert.IsFalse(settings.OpenLastProjectAtStartup, "The setting is new and off: the old Remember does not switch it on for someone who uses the new IDE.");
		Assert.IsNull(settings.LastProjectFile);
		Assert.IsFalse(settings.DoNotAskToInstallLuaExtension);
		Assert.IsTrue(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)), "The decision is made once.");
		Assert.IsFalse(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.PendingFileName)));
	}

	[TestMethod]
	public async Task ASettingsFileOfTheNewIde_IsEnoughToSkipTheImport()
	{
		_ = await new IdeSettingsStore(_config).UpdateAsync(static current => current with { ColorTheme = "darkui.light" });

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(Project("Old")));
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsTrue(result.NotFirstRun);
		Assert.AreEqual(0, (await ListedAsync()).Count);
	}

	[TestMethod]
	public async Task ATrueFirstRun_MapsTheOldRememberToTheOpenLastProjectSetting()
	{
		string remembered = Project("Remembered");

		Write(_legacy, "TombIDEConfiguration.xml", $"<IDEConfiguration><RememberedProject>{remembered}</RememberedProject></IDEConfiguration>");
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);
		IdeSettings settings = await SettingsAsync();

		Assert.IsFalse(result.NotFirstRun);
		Assert.IsTrue(settings.OpenLastProjectAtStartup);
		Assert.AreEqual(remembered, settings.LastProjectFile);
	}

	[TestMethod]
	public async Task TheConfigurationIsImported_IntoTheFieldsThatTheNewIdeHas()
	{
		string tool = Path.Combine(_root, "Tool.exe");
		string code = Path.Combine(_root, "code.cmd");
		string missingTool = Path.Combine(_root, "Gone.exe");
		string remembered = Project("Remembered");

		File.WriteAllText(tool, "x");
		File.WriteAllText(code, "x");
		Write(_legacy, "TombIDEConfiguration.xml", $"""
			<?xml version="1.0"?>
			<IDEConfiguration>
			  <IDE_OpenMaximized>true</IDE_OpenMaximized>
			  <IDE_WindowSize><Width>1500</Width><Height>900</Height></IDE_WindowSize>
			  <RememberedProject>{remembered}</RememberedProject>
			  <PinnedProgramPaths><string>{tool}</string><string>{missingTool}</string></PinnedProgramPaths>
			  <VSCodePath>{code}</VSCodePath>
			  <DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension>
			  <StandardAspectRatioPreviewEnabled>true</StandardAspectRatioPreviewEnabled>
			  <ViewFullFolderPaths>true</ViewFullFolderPaths>
			</IDEConfiguration>
			""");

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);
		IdeSettings settings = await SettingsAsync();

		Assert.IsTrue(result.ConfigurationFound);
		CollectionAssert.AreEqual(new[] { tool }, settings.SidebarShortcuts!.ToArray(), "A pinned program that is gone is left out.");
		Assert.AreEqual(code, settings.VsCodePath);
		Assert.IsTrue(settings.DoNotAskToInstallLuaExtension);
		Assert.AreEqual(ScreenShape.FourByThree, settings.GamePreviewShape);
		Assert.AreEqual(new WindowPlacement(null, null, 1500, 900, true, SizeIsInPixels: true), settings.MainWindow, "The old size is in device pixels; the first restore turns it into units.");
		Assert.IsTrue(settings.OpenLastProjectAtStartup);
		Assert.AreEqual(remembered, settings.LastProjectFile);
	}

	[TestMethod]
	public async Task TheDefaultSizeOfTheOldWindow_IsNotAChoice_AndANoRememberedProjectTurnsNothingOn()
	{
		Write(_legacy, "TombIDEConfiguration.xml", "<IDEConfiguration><IDE_WindowSize><Width>1070</Width><Height>640</Height></IDE_WindowSize><RememberedProject></RememberedProject></IDEConfiguration>");

		_ = await CreateImporter().ImportAsync(_legacy, _documents);

		IdeSettings settings = await SettingsAsync();

		Assert.IsNull(settings.MainWindow);
		Assert.IsFalse(settings.OpenLastProjectAtStartup);
		Assert.IsNull(settings.LastProjectFile);
		Assert.IsNull(settings.SidebarShortcuts);
	}

	[TestMethod]
	public void TheMerge_NeverOverwritesAFieldThatHasAValue()
	{
		string code = Path.Combine(_root, "code.cmd");
		string other = Path.Combine(_root, "other.cmd");
		string tool = Path.Combine(_root, "Tool.exe");
		string mine = Path.Combine(_root, "Mine.exe");

		foreach (string file in new[] { code, other, tool, mine })
			File.WriteAllText(file, "x");

		IdeSettings current = new()
		{
			VsCodePath = other,
			SidebarShortcuts = [mine],
			GamePreviewShape = ScreenShape.SixteenByTen,
			MainWindow = new WindowPlacement(10, 20, 1300, 700, false),
			LastProjectFile = "kept.trproj"
		};
		var old = new LegacyTombIdeConfiguration
		{
			VsCodePath = code,
			PinnedProgramPaths = [tool],
			StandardAspectRatioPreviewEnabled = true,
			OpenMaximized = true,
			RememberedProject = Project("P")
		};

		IdeSettings merged = LegacyTombIdeImporter.Merge(current, old, File.Exists);

		Assert.AreEqual(current, merged);
	}

	[TestMethod]
	public async Task TheImportRunsOnce()
	{
		string first = Project("First");

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(first));
		CompleteLegacy();

		LegacyImportResult one = await CreateImporter().ImportAsync(_legacy, _documents);

		_ = await new RecentProjectsStore(_config).RemoveAsync(first);

		LegacyImportResult two = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsFalse(one.AlreadyDone);
		Assert.IsTrue(two.AlreadyDone);
		Assert.AreEqual(0, (await ListedAsync()).Count, "A project that the user removed does not come back.");
	}

	[TestMethod]
	public async Task WithoutTheLegacyFolder_TheCopyThatTheRemovalOfTheOldInstallKept_IsTheSource()
	{
		string project = Project("Backed");
		string backup = Path.Combine(_documents, OldInstallScanner.BackupFolderName, "Configs");

		Write(backup, "TombIDEProjects.xml", ProjectsXml(project));
		Write(backup, "TombIDEConfiguration.xml", "<IDEConfiguration><DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension></IDEConfiguration>");

		_ = await CreateImporter().ImportAsync(_legacy, _documents);

		CollectionAssert.AreEqual(new[] { project }, (await ListedAsync()).ToArray());
		Assert.IsTrue((await SettingsAsync()).DoNotAskToInstallLuaExtension);
	}

	[TestMethod]
	public async Task TheLegacyFolderComesBeforeTheDocuments_AndTheNewestDocumentsFolderBeforeAnOlderOne()
	{
		string inLegacy = Project("Legacy");
		string older = Project("Older");
		string newer = Project("Newer");

		Write(Path.Combine(_documents, OldInstallScanner.BackupFolderName, "Configs"), "TombIDEProjects.xml", ProjectsXml(older));
		Write(Path.Combine(_documents, OldInstallScanner.BackupFolderName + " (2)", "Configs"), "TombIDEProjects.xml", ProjectsXml(newer));

		_ = await CreateImporter().ImportAsync(_legacy, _documents);

		CollectionAssert.AreEqual(new[] { newer }, (await ListedAsync()).ToArray(), "Of two copies of the documents, the later one (2) is used.");

		// A second profile: the legacy folder wins over the documents.
		_ = Directory.CreateDirectory(Path.Combine(_root, "Second"));

		string secondConfig = Path.Combine(_root, "Second", "TombIDE");

		_ = Directory.CreateDirectory(secondConfig);

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(inLegacy));

		_ = await new LegacyTombIdeImporter(new RecentProjectsStore(secondConfig), new IdeSettingsStore(secondConfig), secondConfig).ImportAsync(_legacy, _documents);

		CollectionAssert.AreEqual(new[] { inLegacy }, (await new RecentProjectsStore(secondConfig).LoadAsync()).Select(static entry => entry.ProjectFile).ToArray());
	}

	[TestMethod]
	public async Task ADamagedFile_IsSkipped_TheOtherIsStillImported_AndTheImportIsDone()
	{
		string project = Project("Fine");

		Write(_legacy, "TombIDEProjects.xml", "<ArrayOfString><string>oops");
		CompleteLegacy();
		Write(_legacy, "TombIDEConfiguration.xml", "<IDEConfiguration><DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension></IDEConfiguration>");

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.AreEqual(0, result.ProjectsRead);
		Assert.IsTrue(result.ConfigurationFound);
		Assert.IsTrue((await SettingsAsync()).DoNotAskToInstallLuaExtension);
		Assert.IsTrue(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)), "A damaged file does not become valid by reading it again.");
		Assert.IsFalse((await ListedAsync()).Contains(project));
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadNow_LeavesTheImportForTheNextStart()
	{
		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(Project("A")));

		using (new FileStream(Path.Combine(_legacy, "TombIDEProjects.xml"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => CreateImporter().ImportAsync(_legacy, _documents));

		Assert.IsFalse(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)));

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.AreEqual(1, result.ProjectsAdded);
	}

	[TestMethod]
	public async Task NoSourceAtAll_AfterACompleteCopy_ImportsNothing_AndMarksTheImportDone()
	{
		CompleteLegacy();

		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.AreEqual(0, result.ProjectsRead);
		Assert.IsFalse(result.ConfigurationFound);
		Assert.IsFalse(result.Deferred);
		Assert.IsTrue(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)));
	}

	[TestMethod]
	public async Task NoSourceAtAll_WithoutACompleteCopy_IsNotMarkedDone_SoTheNextStartTriesAgain()
	{
		LegacyImportResult result = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsTrue(result.Deferred);
		Assert.IsFalse(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)));

		Write(_legacy, "TombIDEProjects.xml", ProjectsXml(Project("Late")));
		CompleteLegacy();

		LegacyImportResult next = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsFalse(next.AlreadyDone);
		Assert.AreEqual(1, next.ProjectsAdded);
		Assert.IsTrue(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)));
	}

	[TestMethod]
	public async Task ACopyThatStoppedHalfWay_IsImportedAsFarAsItWent_AndTheNextStartReadsTheRest()
	{
		string first = Project("First");
		string userData = Path.Combine(_root, "UserData");
		string install = Path.Combine(_root, "OldInstall");

		Write(Path.Combine(install, "Configs"), "TombIDEProjects.xml", ProjectsXml(first));
		Write(Path.Combine(install, "Configs"), "TombIDEConfiguration.xml", "<IDEConfiguration><DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension></IDEConfiguration>");

		// The configuration is locked while Tomb Editor copies: the list is copied, the configuration is not, and the folder gets no marker.
		using (new FileStream(Path.Combine(install, @"Configs\TombIDEConfiguration.xml"), FileMode.Open, FileAccess.Read, FileShare.None))
			new SuiteDataMigration(userData, [install], null).MigrateAll(SuiteUserData.TombEditor);

		LegacyImportResult one = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsTrue(one.Deferred);
		Assert.AreEqual(1, one.ProjectsAdded);
		Assert.IsFalse((await SettingsAsync()).DoNotAskToInstallLuaExtension);
		Assert.IsFalse(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)), "The import must run again.");

		// The next start of the suite copies the rest, and the import reads it.
		new SuiteDataMigration(userData, [install], null).MigrateAll(SuiteUserData.TombIDE);

		LegacyImportResult two = await CreateImporter().ImportAsync(_legacy, _documents);

		Assert.IsFalse(two.AlreadyDone);
		Assert.IsFalse(two.Deferred);
		Assert.IsTrue((await SettingsAsync()).DoNotAskToInstallLuaExtension);
		CollectionAssert.AreEqual(new[] { first }, (await ListedAsync()).ToArray());
		Assert.IsTrue(File.Exists(Path.Combine(_config, LegacyTombIdeImporter.MarkerFileName)));
	}

	[TestMethod]
	public async Task TombEditorFirst_ThenTheOldInstallIsRemoved_ThenTombIde_StillGetsItsProjectsAndSettings()
	{
		string install = Path.Combine(_root, "OldInstall");
		string project = Project("Kept");
		string userData = Path.Combine(_root, "UserData");

		Write(Path.Combine(install, "Configs"), "TombIDEProjects.xml", ProjectsXml(project));
		Write(Path.Combine(install, "Configs"), "TombIDEConfiguration.xml", "<IDEConfiguration><DoNotAskToInstallLuaExtension>true</DoNotAskToInstallLuaExtension></IDEConfiguration>");

		// Tomb Editor starts first; the migration of the suite copies every tool's files.
		new SuiteDataMigration(userData, [install], null).MigrateAll(SuiteUserData.TombEditor);

		// The user accepts the removal: the uninstaller deletes Configs.
		Directory.Delete(Path.Combine(install, "Configs"), recursive: true);

		_ = await CreateImporter().ImportAsync(SuiteDataMigration.GetTombIdeLegacyFolder(userData), null);

		CollectionAssert.AreEqual(new[] { project }, (await ListedAsync()).ToArray());
		Assert.IsTrue((await SettingsAsync()).DoNotAskToInstallLuaExtension);
	}

	[TestMethod]
	public async Task TombIdeFirst_CopiesAndImportsInOneStart()
	{
		string install = Path.Combine(_root, "OldInstall");
		string project = Project("Kept");
		string userData = Path.Combine(_root, "UserData");

		Write(Path.Combine(install, "Configs"), "TombIDEProjects.xml", ProjectsXml(project));

		new SuiteDataMigration(userData, [install], null).MigrateAll(SuiteUserData.TombIDE);

		_ = await CreateImporter().ImportAsync(SuiteDataMigration.GetTombIdeLegacyFolder(userData), null);

		CollectionAssert.AreEqual(new[] { project }, (await ListedAsync()).ToArray());
		Assert.AreEqual(0, SuiteDataMigration.FindIncompleteMigrations(userData).Count);
	}

	[TestMethod]
	public void TheMergeNeverChangesWhatItHasNoSourceFor()
	{
		IdeSettings current = new() { ColorTheme = "darkui.light", TextRendering = "Smooth", BuildOutputHeight = 120.0 };

		IdeSettings merged = LegacyTombIdeImporter.Merge(current, new LegacyTombIdeConfiguration(), static _ => true);

		Assert.AreEqual(current, merged);
	}
}
