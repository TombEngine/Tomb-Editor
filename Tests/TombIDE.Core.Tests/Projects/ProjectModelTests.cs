using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// The project model: where a project's files are for each engine, its levels, and the stored paths. The expected results are the expected files of the shared fixtures
/// that the legacy project classes produced.
/// </summary>
[TestClass]
public class ProjectModelTests
{
	private static readonly Dictionary<string, ProjectLayout> s_layouts = ExpectedResults.Load<Dictionary<string, ProjectLayout>>("project-layout.json");
	private static readonly Dictionary<string, ProjectSummary> s_summaries = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");

	public static IEnumerable<object[]> LayoutKeys
		=> s_layouts.Keys.Select(static key => new object[] { key });

	public static IEnumerable<object[]> SummaryKeys
		=> s_summaries.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(LayoutKeys))]
	public void AProjectResolvesItsFilesAndFoldersAsTheLegacyClassesDid(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);
		Project project = Documents.ProjectOf(fixture);
		ProjectLayout expected = s_layouts[key];

		Assert.AreEqual(expected.DataFileExtension, project.Engine.DataFileExtension);
		Assert.AreEqual(expected.EngineExecutable, fixture.Relative(project.FindEngineExecutable()!));
		Assert.AreEqual(expected.EngineExecutableFileName, Path.GetFileName(project.FindEngineExecutable()!));
		Assert.AreEqual(expected.EngineRoot, fixture.Relative(project.EngineRoot));
		Assert.AreEqual(expected.MainScript, fixture.Relative(project.FindMainScript()!));
		Assert.AreEqual(expected.DefaultLanguageFile, fixture.Relative(project.FindDefaultLanguageFile()!));
		Assert.AreEqual(expected.ScriptRoot, fixture.Relative(project.ScriptDirectory));
		Assert.AreEqual(expected.SupportsCustomScriptPaths, project.Engine.Script.AllowsCustomFolder);
		Assert.AreEqual(expected.SupportsPlugins, project.Engine.Features.SupportsPlugins);
		Assert.AreEqual(expected.Launcher, fixture.Relative(project.FindLauncher()!));
		Assert.AreEqual(expected.IsValid, project.FindProblem() is null);
		Assert.AreEqual(expected.InstalledVersion, project.ReadInstalledVersion().ToString());
	}

	[TestMethod]
	[DataRow(EngineIds.Ten)]
	[DataRow(EngineIds.Trng)]
	public void TheMainScriptIsOnlyFoundAtTheTopOfTheScriptFolder_AndItsNameIsMatchedWithoutCase(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);
		string? found = project.FindMainScript();

		Assert.IsNotNull(found, "The fixture has its main script.");

		string mainScript = found;

		File.Delete(mainScript);

		// A file of the same name below the top of the script folder is not the main script.
		_ = FixtureProjects.WriteText(project.ScriptDirectory, "sub/" + Path.GetFileName(mainScript), "-- below the top");

		Assert.IsNull(project.FindMainScript());
		Assert.AreEqual(ProjectProblem.MainScriptMissing, project.FindProblem());

		// At the top it counts, whatever the case of its name.
		string upperCase = Path.Combine(project.ScriptDirectory, Path.GetFileName(mainScript).ToUpperInvariant());

		File.WriteAllText(upperCase, "-- at the top");

		Assert.AreEqual(upperCase, project.FindMainScript(), ignoreCase: true);
		Assert.IsNull(project.FindProblem());
	}

	[TestMethod]
	[DynamicData(nameof(SummaryKeys))]
	public void AProjectOfAFixtureHasTheExpectedModel(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);

		ProjectSummary actual = Documents.Summarize(fixture, Documents.ProjectOf(fixture));
		ProjectSummary expected = s_summaries[key];

		Assert.AreEqual(expected.Name, actual.Name);
		Assert.AreEqual(expected.Engine, actual.Engine);
		Assert.AreEqual(expected.LevelsDirectory, actual.LevelsDirectory);
		Assert.AreEqual(expected.ScriptDirectory, actual.ScriptDirectory);
		Assert.AreEqual(expected.PluginsDirectory, actual.PluginsDirectory);
		Assert.AreEqual(expected.DefaultLanguage, actual.DefaultLanguage);
		CollectionAssert.AreEqual(expected.Languages.ToList(), actual.Languages.ToList());
		CollectionAssert.AreEqual(expected.Levels.ToList(), actual.Levels.ToList());
	}

	[TestMethod]
	public void TheProjectFileIsNamedAfterTheProjectAndNotAfterTheExecutable()
	{
		// Intended difference from the legacy code: the legacy file was "tomb4.trproj" whatever the project is called.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		Assert.AreEqual("tomb4.trproj", s_layouts[EngineIds.Trle].TrprojFileName);
		Assert.AreEqual("Fixture Project.trproj", Path.GetFileName(Documents.ProjectOf(fixture).FilePath));
		Assert.AreEqual(fixture.Root, Documents.ProjectOf(fixture).Root);
	}

	[TestMethod]
	public void AProjectTakesTheScriptFolderOfItsFileOnlyWhenTheEngineLetsTheUserChooseOne()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject trx = workspace.CreateProject(EngineIds.Tr1x);

		// A TRX project ignores a script folder in its file: the engine fixes it (as the legacy code did, pinned by ATrxProjectIgnoresTheScriptFolderOfItsProjectFile).
		Project project = new(trx.TrprojPath, Documents.From(trx) with { ScriptFolder = "Elsewhere" }, EngineCatalog.BuiltIn.Get(EngineIds.Tr1x));

		Assert.AreEqual("Engine/cfg", trx.Relative(project.ScriptDirectory));

		FixtureProject classic = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" }, "Classic");

		Assert.AreEqual("Custom Scripts", classic.Relative(Documents.ProjectOf(classic).ScriptDirectory));
		Assert.AreEqual("Script", classic.Relative(new Project(classic.TrprojPath, Documents.From(classic) with { ScriptFolder = null }, EngineCatalog.BuiltIn.Get(EngineIds.Trle)).ScriptDirectory));
	}

	[TestMethod]
	public void TheProjectFolderIsTheFolderOfTheProjectFile()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Ten);

		var project = new Project(fixture.Absolute("Any Name.trproj"), Documents.From(fixture), EngineCatalog.BuiltIn.Get(EngineIds.Ten));

		Assert.AreEqual(fixture.Root, project.Root);
		Assert.IsFalse(project.Structure.IsLegacy);
		Assert.AreEqual(fixture.Absolute("Engine"), project.EngineRoot);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Gameflow.lua", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Strings.lua", ProjectProblem.LanguageFileMissing)]
	[DataRow(EngineIds.Trle, "Script/Script.txt", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Trle, "Script/English.txt", ProjectProblem.LanguageFileMissing)]
	[DataRow(EngineIds.Trng, "Script/Script.txt", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Tr2Main, "Script/English.txt", ProjectProblem.LanguageFileMissing)]
	[DataRow(EngineIds.Tomb3, "Script/Script.txt", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Tr1x, "Engine/cfg/TR1X_gameflow.json5", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Tr2x, "Engine/cfg/TR2X_gameflow.json5", ProjectProblem.MainScriptMissing)]
	[DataRow(EngineIds.Tr3x, "Engine/cfg/TR3X_gameflow.json5", ProjectProblem.MainScriptMissing)]
	public void AProjectWithoutItsMainScriptOrLanguageFileHasAProblem(string engineId, string fileToDelete, ProjectProblem expected)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);

		Assert.IsNull(project.FindProblem());

		File.Delete(fixture.Absolute(fileToDelete));

		Assert.AreEqual(expected, project.FindProblem());
	}

	[TestMethod]
	public void TheGeneralProblemsComeBeforeTheEngineSpecificOnes()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		Project project = Documents.ProjectOf(fixture);

		Directory.Delete(fixture.Absolute("Levels"), recursive: true);
		Assert.AreEqual(ProjectProblem.LevelsFolderMissing, project.FindProblem());

		Directory.Delete(fixture.Absolute("Script"), recursive: true);
		Assert.AreEqual(ProjectProblem.ScriptFolderMissing, project.FindProblem());

		File.Delete(fixture.Absolute("Engine/tomb4.exe"));
		Directory.CreateDirectory(fixture.Absolute("Script"));
		Directory.CreateDirectory(fixture.Absolute("Levels"));
		Assert.AreEqual(ProjectProblem.EngineExecutableMissing, project.FindProblem());
	}

	[TestMethod]
	public void AProjectFolderCalledEngineHasAProblem()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "Engine");

		Assert.AreEqual(ProjectProblem.ProjectFolderNamedEngine, Documents.ProjectOf(fixture).FindProblem());
	}

	[TestMethod]
	public void AMissingProjectFolderHasAProblemAndNothingThrows()
	{
		using var workspace = new FixtureWorkspace();
		var project = new Project(workspace.PathOf("Gone/Gone.trproj"), new ProjectDocument { Name = "Gone", Engine = EngineIds.Ten }, EngineCatalog.BuiltIn.Get(EngineIds.Ten));

		Assert.AreEqual(ProjectProblem.ProjectFolderMissing, project.FindProblem());
		Assert.IsNull(project.FindEngineExecutable());
		Assert.IsNull(project.FindMainScript());
		Assert.IsNull(project.FindDefaultLanguageFile());
		Assert.IsNull(project.FindLauncher());
		Assert.AreEqual(InstalledVersionReader.Unknown, project.ReadInstalledVersion());
	}

	[TestMethod]
	[DataRow(EngineIds.Trle)]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Tr2Main)]
	[DataRow(EngineIds.Tomb3)]
	public void TheDefaultLanguageFileOfAClassicProjectIsNamedAfterTheLanguage(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);
		Project german = new(project.FilePath, project.Document with { DefaultLanguage = "German" }, project.Engine);

		Assert.IsNull(german.FindDefaultLanguageFile());
		Assert.AreEqual(ProjectProblem.LanguageFileMissing, german.FindProblem());

		FixtureProjects.WriteText(fixture.Root, "Script/German.txt");

		Assert.AreEqual("Script/German.txt", fixture.Relative(german.FindDefaultLanguageFile()!));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "Engine/Scripts/Strings.lua")]
	[DataRow(EngineIds.Tr1x, "Engine/cfg/TR1X_gameflow.json5")]
	public void TheDefaultLanguageFileOfAnEngineWithOneLanguageFileDoesNotDependOnTheLanguageName(string engineId, string expected)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);

		Assert.AreEqual(expected, fixture.Relative(new Project(project.FilePath, project.Document with { DefaultLanguage = "German" }, project.Engine).FindDefaultLanguageFile()!));
	}

	[TestMethod]
	public void TheMainScriptOfATrxProjectIsTheFirstGameflowFileFoundBelowTheScriptFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		Project project = Documents.ProjectOf(fixture);

		File.Delete(fixture.Absolute("Engine/cfg/TR1X_gameflow.json5"));
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/deeper/custom_gameflow.json5");

		Assert.AreEqual("Engine/cfg/deeper/custom_gameflow.json5", fixture.Relative(project.FindMainScript()!));

		// The one nearest to the script folder counts first, whatever the names are.
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/z_gameflow.json5");
		FixtureProjects.WriteText(fixture.Root, "Engine/cfg/tr1/gameflow.json5");

		Assert.AreEqual("Engine/cfg/z_gameflow.json5", fixture.Relative(project.FindMainScript()!));
	}

	[TestMethod]
	public void TheLauncherIsTheEngineExecutableWhenTheProjectHasNone()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng, new FixtureOptions { LegacyStructure = true });
		Project project = Documents.ProjectOf(fixture);

		Assert.IsTrue(project.Structure.IsLegacy);
		Assert.AreEqual(fixture.Root, project.EngineRoot);
		Assert.AreEqual(fixture.Absolute("tomb4.exe"), project.FindLauncher());
	}

	[TestMethod]
	public void ListingTheLevelsAddsTheLevelsOfTheLevelsFolderThatTheProjectDoesNotList()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		ProjectDocument document = Documents.From(fixture);

		// Unlisted: a folder with one .trlvl file. Skipped: no .trlvl, two of them, and one that is not XML.
		FixtureProjects.WriteText(fixture.Root, "Levels/Found/project.trlvl", "<LevelProject><Name>Found Level</Name><StartupFile>Found.prj2</StartupFile></LevelProject>");
		FixtureProjects.WriteText(fixture.Root, "Levels/Empty Folder/readme.txt");
		FixtureProjects.WriteText(fixture.Root, "Levels/Two/a.trlvl", "<LevelProject><Name>A</Name></LevelProject>");
		FixtureProjects.WriteText(fixture.Root, "Levels/Two/b.trlvl", "<LevelProject><Name>B</Name></LevelProject>");
		FixtureProjects.WriteText(fixture.Root, "Levels/Broken/project.trlvl", "not xml");

		var project = new Project(fixture.TrprojPath, document, EngineCatalog.BuiltIn.Get(EngineIds.Trle));
		IReadOnlyList<ProjectLevel> levels = project.ListLevels();

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault", "Found Level" }, levels.Select(static level => level.Name).ToArray());
		CollectionAssert.AreEqual(new[] { true, true, true, false }, levels.Select(static level => level.IsListed).ToArray());
		CollectionAssert.AreEqual(new[] { false, false, true, false }, levels.Select(static level => level.IsExternal).ToArray());
		Assert.AreEqual("Found.prj2", levels[3].StartupFile);
		Assert.AreEqual("Levels/Found", fixture.Relative(levels[3].Directory));
	}

	[TestMethod]
	public void AListedLevelIsNotListedTwiceAndItsFileDoesNotOverrideTheProjectFile()
	{
		// The project file wins for a level that it lists, like the legacy V1 read, which wrote its values into the level file.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Levels/Moss Garden/project.trlvl", "<LevelProject><Name>Another Name</Name></LevelProject>");

		IReadOnlyList<ProjectLevel> levels = Documents.ProjectOf(fixture).ListLevels();

		Assert.AreEqual(3, levels.Count);
		Assert.AreEqual("Moss Garden", levels[0].Name);
	}

	[TestMethod]
	public void ListingTheLevelsNeverWritesToDisk()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		string[] before = Scenarios.Snapshot(workspace.Root);

		File.Delete(fixture.Absolute("Levels/Salt Cellar/project.trlvl"));

		string[] withoutFile = Scenarios.Snapshot(workspace.Root);

		_ = Documents.ProjectOf(fixture).ListLevels();

		CollectionAssert.AreEqual(withoutFile, Scenarios.Snapshot(workspace.Root));
		Assert.AreNotEqual(before.Length, withoutFile.Length);
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels/Salt Cellar/project.trlvl")), "The legacy V1 read wrote project.trlvl into the folder of every listed level.");
	}

	[TestMethod]
	public void ALevelFileIsReadWithItsNameAndStartupFile()
	{
		using var workspace = new FixtureWorkspace();
		string path = FixtureProjects.WriteText(workspace.Root, "Some Level/project.trlvl", "<?xml version=\"1.0\"?><LevelProject FileFormatVersion=\"1.0\"><Name>Tide Pool</Name><StartupFile>Tide.prj2</StartupFile></LevelProject>");

		Assert.AreEqual(new LevelFile("Tide Pool", "Tide.prj2"), LevelFile.Read(path));

		FixtureProjects.WriteText(workspace.Root, "Some Level/project.trlvl", "<LevelProject><StartupFile> </StartupFile></LevelProject>");

		Assert.AreEqual(new LevelFile("Some Level", null), LevelFile.Read(path), "No name gives the folder name; a blank startup file is the latest file.");
	}

	[TestMethod]
	public void ALevelFileWithADocumentTypeOrAnotherRootIsRejected()
	{
		using var workspace = new FixtureWorkspace();
		string path = FixtureProjects.WriteText(workspace.Root, "L/project.trlvl", "<!DOCTYPE x [<!ENTITY e \"boom\">]><LevelProject><Name>&e;</Name></LevelProject>");

		_ = Assert.ThrowsException<System.Xml.XmlException>(() => LevelFile.Read(path));

		FixtureProjects.WriteText(workspace.Root, "L/project.trlvl", "<Project><Name>X</Name></Project>");

		_ = Assert.ThrowsException<System.Xml.XmlException>(() => LevelFile.Read(path));
	}

	[TestMethod]
	public void AStoredPathIsRelativeInsideTheProjectFolderAndAbsoluteOutsideOfIt()
	{
		using var workspace = new FixtureWorkspace();
		string root = workspace.PathOf("My Project");

		Assert.AreEqual("Levels/Moss Garden", StoredPath.From(Path.Combine(root, "Levels", "Moss Garden"), root));
		Assert.AreEqual("Levels", StoredPath.From(Path.Combine(root, "Levels") + Path.DirectorySeparatorChar, root));
		Assert.AreEqual(".", StoredPath.From(root, root));
		Assert.AreEqual("Engine/cfg", StoredPath.From(Path.Combine(root, "Engine", "..", "Engine", "cfg"), root));

		string outside = Path.GetFullPath(Path.Combine(root, "..", "External Levels", "Harbor Vault"));

		Assert.AreEqual(outside.Replace('\\', '/'), StoredPath.From(outside, root));
		Assert.AreEqual(outside.Replace('\\', '/'), StoredPath.From(Path.Combine(root, "..", "External Levels", "Harbor Vault"), root));

		// A sibling folder whose name starts with the project name is outside.
		string sibling = root + " Two" + Path.DirectorySeparatorChar + "Levels";

		Assert.AreEqual(sibling.Replace('\\', '/'), StoredPath.From(sibling, root));
	}

	[TestMethod]
	public void AStoredPathIsResolvedAgainstTheProjectFolder()
	{
		using var workspace = new FixtureWorkspace();
		string root = workspace.PathOf("My Project");
		string outside = workspace.PathOf("Elsewhere/Level One");

		Assert.AreEqual(Path.Combine(root, "Levels", "Moss Garden"), StoredPath.Resolve("Levels/Moss Garden", root));
		Assert.AreEqual(root, StoredPath.Resolve(".", root));
		Assert.AreEqual(Path.GetFullPath(outside), StoredPath.Resolve(outside.Replace('\\', '/'), root));
		Assert.AreEqual(Path.GetFullPath(outside), StoredPath.Resolve(StoredPath.From(outside, root), root));
	}

	[TestMethod]
	public void TwoDocumentsAreEqualWhenTheySayTheSame()
	{
		var first = new ProjectDocument { Name = "A", Engine = EngineIds.Ten, Levels = [new("L", "Levels/L", null)], Languages = ["English", "German"] };
		var second = new ProjectDocument { Name = "A", Engine = EngineIds.Ten, Levels = [new("L", "Levels/L", null)], Languages = ["English", "German"] };

		Assert.AreEqual(first, second);
		Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
		Assert.AreNotEqual(first, second with { Levels = [new("L", "Levels/L", "x.prj2")] });
		Assert.AreNotEqual(first, second with { Languages = ["English"] });
	}
}
