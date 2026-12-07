using System.Text;
using Json.Schema;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// Reading a V1 <c>.trproj</c> and migrating it (plan step 1.5). The V1 files are the ones that the phase 0 fixtures generate in the format that the legacy code wrote,
/// in a temporary copy of a project; the expected results are the phase 0 expected files.
/// </summary>
[TestClass]
public class ProjectMigrationTests
{
	private static readonly ProjectFileReader s_reader = new(EngineCatalog.BuiltIn);
	private static readonly ProjectMigrator s_migrator = new(EngineCatalog.BuiltIn);
	private static readonly Dictionary<string, ProjectSummary> s_summaries = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");
	private static readonly JsonSchema s_schema = JsonSchema.FromText(TrprojFormat.ReadSchema());

	public static IEnumerable<object[]> ScenarioKeys
		=> s_summaries.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void ReadingAV1ProjectGivesTheExpectedModel(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.CreateFromGolden(workspace, key);

		ProjectFileContent content = s_reader.Read(fixture.TrprojPath);
		var project = new Project(fixture.TrprojPath, content.Document, EngineCatalog.BuiltIn.Get(Scenarios.EngineOf(key)));
		ProjectSummary actual = Documents.Summarize(fixture, project);
		ProjectSummary expected = s_summaries[key];

		Assert.AreEqual(ProjectFileFormat.LegacyXml, content.Format);
		Assert.AreEqual(TrprojFormat.LegacyXmlVersion, content.FormatVersion);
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
	[DynamicData(nameof(ScenarioKeys))]
	public void TheDocumentOfAV1ProjectIsTheOneThatTheFixtureDescribes(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.CreateFromGolden(workspace, key);

		Assert.AreEqual(Documents.From(fixture), s_reader.Read(fixture.TrprojPath).Document);
	}

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void ReadingAV1ProjectNeverWritesToDisk(string key)
	{
		// Supersedes TrprojV1Tests.ReadingAV1Project_WritesAProjectTrlvlForEveryLevel: the legacy read wrote project.trlvl into every listed level folder.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.CreateFromGolden(workspace, key);

		foreach (FixtureLevel level in fixture.Levels)
			File.Delete(Path.Combine(fixture.Absolute(level.Folder), "project.trlvl"));

		string[] before = Scenarios.Snapshot(workspace.Root);

		_ = s_reader.Read(fixture.TrprojPath);

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
		Assert.IsFalse(File.Exists(fixture.Absolute("Levels/Salt Cellar/project.trlvl")));
	}

	[TestMethod]
	public void TheV1ValueTr1IsTheTr1xEngineWhateverTheExecutableIs()
	{
		// Supersedes TrprojV1Tests.ATr1xProjectIsStoredAsTr1: the V1 file stores TR1; Core says tr1x, and does not look at the executable.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr2x);

		File.WriteAllText(fixture.TrprojPath, File.ReadAllText(fixture.TrprojPath).Replace("<GameVersion>TR2X</GameVersion>", "<GameVersion>TR1</GameVersion>"));

		ProjectFileContent content = s_reader.Read(fixture.TrprojPath);

		Assert.AreEqual(EngineIds.Tr1x, content.Document.Engine);
		Assert.IsTrue(content.Changes.Contains(new MigrationChange(MigrationChangeKind.EngineMapped, "TR1", EngineIds.Tr1x)));
	}

	[TestMethod]
	[DataRow("TombEngine", EngineIds.Ten)]
	[DataRow("TR4", EngineIds.Trle)]
	[DataRow("TRNG", EngineIds.Trng)]
	[DataRow("TR1", EngineIds.Tr1x)]
	[DataRow("TR2X", EngineIds.Tr2x)]
	[DataRow("TR3X", EngineIds.Tr3x)]
	[DataRow("TR2", EngineIds.Tr2Main)]
	[DataRow("TR3", EngineIds.Tomb3)]
	public void EveryV1GameVersionMapsToItsEngine(string gameVersion, string expected)
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<Project><Name>X</Name><GameVersion>" + gameVersion + "</GameVersion><LevelsPath>$(ProjectDirectory)\\Levels</LevelsPath></Project>");

		Assert.AreEqual(expected, s_reader.Read(path).Document.Engine);
	}

	[TestMethod]
	public void AFileThatIsNotAProjectIsRejectedWhereTheLegacyCodeReadNull()
	{
		using var workspace = new FixtureWorkspace();

		foreach (string text in new[] { "<not xml", "<Other><Name>X</Name></Other>", "<Project>", "<!DOCTYPE p [<!ENTITY e \"x\">]><Project><Name>&e;</Name></Project>" })
		{
			string path = WriteV1(workspace, text);
			ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path), text);

			Assert.AreEqual(ProjectFileProblem.InvalidContent, exception.Problem, text);
		}
	}

	[TestMethod]
	[DataRow("Unknown")]
	[DataRow("tr1")]
	[DataRow("TR1X")]
	[DataRow("TR5")]
	[DataRow("")]
	public void AV1ProjectOfAnUnknownEngineIsRejectedWithAClearError(string gameVersion)
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<Project><Name>X</Name><GameVersion>" + gameVersion + "</GameVersion></Project>");

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path));

		Assert.AreEqual(ProjectFileProblem.UnknownEngine, exception.Problem);
		StringAssert.Contains(exception.Message, "TombEngine");
	}

	[TestMethod]
	public void AnXmlProjectOfTheVersionThatWasNeverReleasedIsRejected()
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<GameProject FileFormatVersion=\"2.0\" TargetGameVersion=\"TR4\"><Name>X</Name></GameProject>");

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path));

		Assert.AreEqual(ProjectFileProblem.UnsupportedFormatVersion, exception.Problem);
		Assert.AreEqual(2, exception.FormatVersion);
	}

	[TestMethod]
	public void AV1FileIsRecognizedByItsFirstCharacterThatIsNotBlank()
	{
		using var workspace = new FixtureWorkspace();
		string xml = "<Project><Name>X</Name><GameVersion>TR4</GameVersion></Project>";
		string withBom = workspace.PathOf("bom.trproj");

		File.WriteAllText(withBom, "\r\n  \t" + xml, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

		Assert.AreEqual(ProjectFileFormat.LegacyXml, s_reader.Read(withBom).Format);
		Assert.AreEqual(ProjectFileFormat.Json, TrprojFormat.DetectFormat("  \r\n  "), "Nothing but blanks is not XML");
	}

	[TestMethod]
	public void TheFieldsOfAV1FileAreReadAndWhatIsNotKeptIsReported()
	{
		using var workspace = new FixtureWorkspace();
		string root = workspace.Root;
		string outside = Path.GetFullPath(Path.Combine(root, "..", "Elsewhere", "Cave"));
		string inside = Path.Combine(root, "Levels", "Deep Cave");

		string path = WriteV1(workspace, $"""
			<?xml version="1.0" encoding="utf-8"?>
			<Project>
				<Name>  </Name>
				<GameVersion>TR2X</GameVersion>
				<LevelsPath>$(ProjectDirectory)\Maps</LevelsPath>
				<ScriptPath>$(ProjectDirectory)\Engine\scripts</ScriptPath>
				<LaunchFilePath>$(ProjectDirectory)\Start.exe</LaunchFilePath>
				<Colour>red</Colour>
				<Levels>
					<ProjectLevel>
						<Name>Inside</Name>
						<FolderPath>$(ProjectDirectory)\Maps\Inside</FolderPath>
						<SpecificFile>$(LatestFile)</SpecificFile>
					</ProjectLevel>
					<ProjectLevel>
						<Name>Absolute Inside</Name>
						<FolderPath>{inside}</FolderPath>
						<SpecificFile>Deep.prj2</SpecificFile>
						<DataFileName>deep</DataFileName>
					</ProjectLevel>
					<ProjectLevel>
						<Name>Outside</Name>
						<FolderPath>{outside}</FolderPath>
					</ProjectLevel>
					<ProjectLevel>
						<Name>Relative</Name>
						<FolderPath>Maps\Relative</FolderPath>
						<Extra>1</Extra>
					</ProjectLevel>
					<ProjectLevel>
						<Name>No Folder</Name>
					</ProjectLevel>
					<ProjectLevel>
						<FolderPath>$(ProjectDirectory)\Maps\Unnamed</FolderPath>
					</ProjectLevel>
				</Levels>
			</Project>
			""");

		ProjectFileContent content = s_reader.Read(path);
		ProjectDocument document = content.Document;

		Assert.AreEqual(Path.GetFileName(root), document.Name, "No name gives the folder name");
		Assert.AreEqual(EngineIds.Tr2x, document.Engine);
		Assert.AreEqual("Maps", document.LevelsFolder);
		Assert.IsNull(document.ScriptFolder, "A TRX project fixes its script folder");
		Assert.IsNull(document.PluginsFolder);
		Assert.AreEqual("English", document.DefaultLanguage);
		CollectionAssert.AreEqual(new[] { "English" }, document.Languages.ToArray());

		CollectionAssert.AreEqual(
			new[]
			{
				new LevelEntry("Inside", "Maps/Inside", null),
				new LevelEntry("Absolute Inside", "Levels/Deep Cave", "Deep.prj2"),
				new LevelEntry("Outside", outside.Replace('\\', '/'), null),
				new LevelEntry("Relative", "Maps/Relative", null),
				new LevelEntry("Unnamed", "Maps/Unnamed", null)
			},
			document.Levels.ToArray());

		CollectionAssert.AreEqual(
			new[]
			{
				new MigrationChange(MigrationChangeKind.EngineMapped, "TR2X", EngineIds.Tr2x),
				new MigrationChange(MigrationChangeKind.NameTakenFromFolder, null, Path.GetFileName(root)),
				new MigrationChange(MigrationChangeKind.ScriptFolderIgnored, "Engine/scripts", null),
				new MigrationChange(MigrationChangeKind.UnknownValueIgnored, "Colour"),
				new MigrationChange(MigrationChangeKind.UnknownValueIgnored, "Extra"),
				new MigrationChange(MigrationChangeKind.LevelDropped, "No Folder")
			},
			content.Changes.ToArray());
	}

	[TestMethod]
	[DataRow(@"$(ProjectDirectory)\Levels", "Levels")]
	[DataRow("$(ProjectDirectory)/Levels", "Levels")]
	[DataRow(@"$(ProjectDirectory)\Levels\", "Levels")]
	[DataRow("$(ProjectDirectory)", ".")]
	[DataRow(@"$(ProjectDirectory) Levels", "{parent}/{name} Levels")]
	[DataRow(@"$(ProjectDirectory) Assets\Cave", "{parent}/{name} Assets/Cave")]
	[DataRow(@"$(ProjectDirectory)2\x", "{parent}/{name}2/x")]
	[DataRow(@"$(ProjectDirectory)_old", "{parent}/{name}_old")]
	public void AKeyThatIsFollowedByTextIsAPrefixOfTheFolderNameAsTheLegacyCodeDecodesIt(string value, string expected)
	{
		// The legacy writer replaced the text of the project folder by the key, so a folder that only starts like the project folder is the key and then the rest of its
		// name: it is a sibling of the project folder, not a folder inside it, so the new file stores it as an absolute path.
		using var workspace = new FixtureWorkspace();
		string name = Path.GetFileName(workspace.Root);
		string parent = Path.GetDirectoryName(workspace.Root)!.Replace('\\', '/');
		string stored = expected.Replace("{parent}", parent, StringComparison.Ordinal).Replace("{name}", name, StringComparison.Ordinal);

		ProjectDocument document = s_reader.Read(WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>TR4</GameVersion><LevelsPath>{value}</LevelsPath><Levels><ProjectLevel><Name>L</Name><FolderPath>{value}</FolderPath></ProjectLevel></Levels></Project>")).Document;

		Assert.AreEqual(stored, document.LevelsFolder);
		CollectionAssert.AreEqual(new[] { new LevelEntry("L", stored, null) }, document.Levels.ToArray());
	}

	[TestMethod]
	public void EveryKeyInAValueIsReplacedAndAValueThatThenIsNotAPathIsNotKept()
	{
		// The legacy decoding replaces all occurrences. The key twice in a value gives a second drive letter in the middle of the path, which is not a path.
		using var workspace = new FixtureWorkspace();
		const string twice = @"$(ProjectDirectory)\Nested\$(ProjectDirectory)";

		ProjectFileContent level = s_reader.Read(WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>TR4</GameVersion><Levels><ProjectLevel><Name>Twice</Name><FolderPath>{twice}</FolderPath></ProjectLevel></Levels></Project>"));

		Assert.AreEqual(0, level.Document.Levels.Count);
		CollectionAssert.Contains(level.Changes.ToArray(), new MigrationChange(MigrationChangeKind.LevelDropped, "Twice", null));

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>TR4</GameVersion><LevelsPath>{twice}</LevelsPath></Project>")));

		Assert.AreEqual(ProjectFileProblem.InvalidContent, exception.Problem);
		StringAssert.Contains(exception.Message, "not a valid path");
	}

	[TestMethod]
	public async Task TheGoldenFileWithUnusualPathsMigratesToTheFoldersThatTheLegacyCodeDecodes()
	{
		// unusual-paths.trproj is what the legacy writer wrote (the characterization tests regenerate it, and pin the folders that the legacy decoding gives): a level on
		// another drive, one on a share, one in a folder that only starts like the project folder, one in "<project folder> Assets", and a data file name.
		using var workspace = new FixtureWorkspace();
		string root = workspace.PathOf(FixtureProjects.DefaultName);
		string parent = workspace.Root.Replace('\\', '/');

		Directory.CreateDirectory(root);

		string path = Path.Combine(root, "tomb4.trproj");

		File.WriteAllText(path, GoldenFiles.Read("unusual-paths.trproj", workspace.Root));

		ProjectMigrationResult result = await s_migrator.MigrateAsync(path);

		CollectionAssert.AreEqual(
			new[]
			{
				new LevelEntry("Moss Garden", "Levels/Moss Garden", "Moss Garden.prj2"),
				new LevelEntry("Salt Cellar", "Levels/Salt Cellar", null),
				new LevelEntry("Other Drive", "D:/Elsewhere/Harbor Vault", null),
				new LevelEntry("Share", "//fileserver/share/Levels/Vault", null),
				new LevelEntry("Sibling", parent + "/Fixture Project2/Levels/Sibling Level", null),
				new LevelEntry("Spaced", parent + "/Fixture Project Assets/Cave", null)
			},
			result.Document.Levels.ToArray());

		Assert.AreEqual("Custom Scripts", result.Document.ScriptFolder);
		Assert.AreEqual("Levels", result.Document.LevelsFolder);

		// The data file name is dropped without a word: the user cannot act on it.
		CollectionAssert.AreEqual(
			new[]
			{
				new MigrationChange(MigrationChangeKind.FormatConverted, "1", "3"),
				new MigrationChange(MigrationChangeKind.FileRenamed, "tomb4.trproj", "Fixture Project.trproj"),
				new MigrationChange(MigrationChangeKind.EngineMapped, "TR4", EngineIds.Trle)
			},
			result.Changes.ToArray());

		// The paths of the new file read back, and a level that is in no folder of this machine still resolves to the path that the file says.
		ProjectDocument read = s_reader.Read(result.ProjectFilePath).Document;

		Assert.AreEqual(result.Document, read);
		Assert.AreEqual(@"\\fileserver\share\Levels\Vault", StoredPath.Resolve(read.Levels[3].Folder, root));
		Assert.AreEqual(@"D:\Elsewhere\Harbor Vault", StoredPath.Resolve(read.Levels[2].Folder, root));
		Assert.AreEqual(Path.Combine(workspace.Root, "Fixture Project2", "Levels", "Sibling Level"), StoredPath.Resolve(read.Levels[4].Folder, root));
	}

	[TestMethod]
	public async Task TheGoldenFileWhoseProjectFolderOccursTwiceInAValueDropsThatLevelAndKeepsTheRest()
	{
		using var workspace = new FixtureWorkspace();
		string root = workspace.PathOf(FixtureProjects.DefaultName);

		Directory.CreateDirectory(root);

		string path = Path.Combine(root, "tomb4.trproj");

		File.WriteAllText(path, GoldenFiles.Read("project-folder-twice.trproj", workspace.Root));

		ProjectMigrationResult result = await s_migrator.MigrateAsync(path);

		CollectionAssert.AreEqual(new[] { new LevelEntry("Moss Garden", "Levels/Moss Garden", null) }, result.Document.Levels.ToArray());
		CollectionAssert.Contains(result.Changes.ToArray(), new MigrationChange(MigrationChangeKind.LevelDropped, "Twice", null));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, @"$(ProjectDirectory)\Engine\Scripts")]
	[DataRow(EngineIds.Ten, @"$(ProjectDirectory)\Scripts")]
	[DataRow(EngineIds.Tr1x, @"$(ProjectDirectory)\Engine\cfg")]
	[DataRow(EngineIds.Tr2x, @"$(ProjectDirectory)\cfg")]
	[DataRow(EngineIds.Tr3x, @"$(ProjectDirectory)\Engine\CFG")]
	public void TheFixedScriptFolderThatTheLegacyCodeAlwaysWroteIsNotReported(string engine, string scriptPath)
	{
		using var workspace = new FixtureWorkspace();
		string gameVersion = FixtureProjects.V1GameVersion(engine);

		ProjectFileContent content = s_reader.Read(WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>{gameVersion}</GameVersion><ScriptPath>{scriptPath}</ScriptPath></Project>"));

		Assert.IsNull(content.Document.ScriptFolder);
		Assert.IsFalse(content.Changes.Any(static change => change.Kind == MigrationChangeKind.ScriptFolderIgnored));
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, @"$(ProjectDirectory)\Engine\Lua", "Engine/Lua")]
	[DataRow(EngineIds.Tr1x, @"$(ProjectDirectory)\Engine\cfg\sub", "Engine/cfg/sub")]
	[DataRow(EngineIds.Tr2x, @"$(ProjectDirectory)\Script", "Script")]
	public void AScriptFolderThatIsNotTheFixedOneIsReportedAndNotKept(string engine, string scriptPath, string reported)
	{
		using var workspace = new FixtureWorkspace();
		string gameVersion = FixtureProjects.V1GameVersion(engine);

		ProjectFileContent content = s_reader.Read(WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>{gameVersion}</GameVersion><ScriptPath>{scriptPath}</ScriptPath></Project>"));

		Assert.IsNull(content.Document.ScriptFolder);
		CollectionAssert.Contains(content.Changes.ToArray(), new MigrationChange(MigrationChangeKind.ScriptFolderIgnored, reported, null));
	}

	[TestMethod]
	public void AClassicProjectKeepsItsScriptFolderAndATrngProjectGetsItsPluginsFolder()
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<Project><Name>X</Name><GameVersion>TRNG</GameVersion><LevelsPath>$(ProjectDirectory)</LevelsPath><ScriptPath>$(ProjectDirectory)\\Custom Scripts</ScriptPath></Project>");

		ProjectDocument document = s_reader.Read(path).Document;

		Assert.AreEqual("Custom Scripts", document.ScriptFolder);
		Assert.IsNull(document.PluginsFolder, "The default plugins folder is not written");
		Assert.AreEqual(Path.Combine(workspace.Root, "Plugins"), new Project(path, document, EngineCatalog.BuiltIn.Get(EngineIds.Trng)).PluginsDirectory, "A project without the value has the default folder");
		Assert.AreEqual(".", document.LevelsFolder, "The key alone is the project folder");
		Assert.AreEqual(0, document.Levels.Count);
	}

	[TestMethod]
	[DataRow(@"sub\a.prj2", "a.prj2")]
	[DataRow("sub/a.prj2", "a.prj2")]
	[DataRow(@"C:\Levels\Moss Garden\a.prj2", "a.prj2")]
	[DataRow(@"sub\", null)]
	public async Task AStartupFileWithAFolderInItIsReducedToItsFileNameAndTheFileThatIsWrittenIsValid(string specificFile, string? expected)
	{
		// The startup file of the new format is a file in the level folder, so a hand-edited V1 value with a folder in it is normalized, and it is announced.
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, $"<Project><Name>X</Name><GameVersion>TR4</GameVersion><Levels><ProjectLevel><Name>L</Name><FolderPath>$(ProjectDirectory)\\Levels\\L</FolderPath><SpecificFile>{specificFile}</SpecificFile></ProjectLevel></Levels></Project>");

		ProjectMigrationResult result = await s_migrator.MigrateAsync(path);

		Assert.AreEqual(expected, result.Document.Levels.Single().StartupFile);
		CollectionAssert.Contains(result.Changes.ToArray(), new MigrationChange(MigrationChangeKind.LevelStartupFileNormalized, specificFile, expected));

		string json = File.ReadAllText(result.ProjectFilePath);

		Assert.IsTrue(s_schema.Evaluate(System.Text.Json.Nodes.JsonNode.Parse(json), new EvaluationOptions { OutputFormat = OutputFormat.List }).IsValid, json);
		Assert.AreEqual(result.Document, s_reader.Read(result.ProjectFilePath).Document);
	}

	[TestMethod]
	public void AProjectAndALevelWithNoNameAreNamedAfterTheirFolders()
	{
		// The name comes from the folder, and a folder with no name of its own (the root of a drive) still gives a name, so that the file that the migration writes can be read.
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<Project><GameVersion>TR4</GameVersion><Levels><ProjectLevel><FolderPath>$(ProjectDirectory)</FolderPath></ProjectLevel></Levels></Project>");

		ProjectDocument document = s_reader.Read(path).Document;

		Assert.AreEqual(Path.GetFileName(workspace.Root), document.Name);
		Assert.AreEqual(Path.GetFileName(workspace.Root), document.Levels.Single().Name);
	}

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public async Task MigratingAV1ProjectWritesTheJsonFileAndKeepsTheOriginalAsABackup(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.CreateFromGolden(workspace, key);
		byte[] original = File.ReadAllBytes(fixture.TrprojPath);
		string[] others = SnapshotWithoutProjectFiles(workspace.Root);

		ProjectMigrationResult result = await s_migrator.MigrateAsync(fixture.TrprojPath);

		string expectedBackup = fixture.TrprojPath + ".v1.bak";

		Assert.AreEqual(fixture.Absolute("Fixture Project.trproj"), result.ProjectFilePath);
		Assert.AreEqual(expectedBackup, result.BackupFilePath);
		CollectionAssert.AreEqual(original, File.ReadAllBytes(expectedBackup), "The backup is the original, byte for byte");
		Assert.IsFalse(File.Exists(fixture.TrprojPath), "The old file is the backup now");
		CollectionAssert.AreEqual(new[] { "Fixture Project.trproj", Path.GetFileName(expectedBackup) }, Directory.GetFiles(fixture.Root, "*.trproj*").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
		CollectionAssert.AreEqual(others, SnapshotWithoutProjectFiles(workspace.Root), "Nothing else is written: no level folder is touched");

		// The result is the project as the fixture describes it, and the file has it in the current format.
		Assert.AreEqual(Documents.From(fixture), result.Document);

		string json = File.ReadAllText(result.ProjectFilePath);

		Assert.IsTrue(s_schema.Evaluate(System.Text.Json.Nodes.JsonNode.Parse(json), new EvaluationOptions { OutputFormat = OutputFormat.List }).IsValid, json);
		Assert.AreEqual(result.Document, s_reader.Read(result.ProjectFilePath).Document, "V1, migrate, JSON, read back: the same model");
		Assert.AreEqual(ProjectFileFormat.Json, s_reader.Read(result.ProjectFilePath).Format);
	}

	[TestMethod]
	public async Task TheMigrationResultSaysWhatChanged()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);

		ProjectMigrationResult result = await s_migrator.MigrateAsync(fixture.TrprojPath);

		CollectionAssert.AreEqual(
			new[]
			{
				new MigrationChange(MigrationChangeKind.FormatConverted, "1", "3"),
				new MigrationChange(MigrationChangeKind.FileRenamed, "TRX.trproj", "Fixture Project.trproj"),
				new MigrationChange(MigrationChangeKind.EngineMapped, "TR1", EngineIds.Tr1x)
			},
			result.Changes.ToArray());
	}

	[TestMethod]
	public async Task AProjectWhoseFileAlreadyHasTheNameOfTheProjectIsConvertedInPlace()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "tomb4");

		ProjectMigrationResult result = await s_migrator.MigrateAsync(fixture.TrprojPath);

		Assert.AreEqual(fixture.TrprojPath, result.ProjectFilePath);
		Assert.AreEqual(ProjectFileFormat.Json, s_reader.Read(fixture.TrprojPath).Format);
		Assert.AreEqual(ProjectFileFormat.LegacyXml, s_reader.Read(result.BackupFilePath).Format);
		Assert.IsFalse(result.Changes.Any(static change => change.Kind == MigrationChangeKind.FileRenamed));
		Assert.AreEqual(1, Directory.GetFiles(fixture.Root, "*.trproj").Length);
	}

	[TestMethod]
	[DataRow("My: Game?", "My_ Game_.trproj")]
	[DataRow("CON", "_CON.trproj")]
	[DataRow("...", "Project.trproj")]
	public async Task TheFileIsNamedAfterTheSanitizedNameAndTheProjectKeepsItsNameAsTyped(string name, string expectedFileName)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "Source");

		File.WriteAllText(fixture.TrprojPath, File.ReadAllText(fixture.TrprojPath).Replace("<Name>Source</Name>", "<Name>" + System.Security.SecurityElement.Escape(name) + "</Name>"));

		ProjectMigrationResult result = await s_migrator.MigrateAsync(fixture.TrprojPath);

		Assert.AreEqual(expectedFileName, Path.GetFileName(result.ProjectFilePath));
		Assert.AreEqual(name, result.Document.Name);
		Assert.AreEqual(name, s_reader.Read(result.ProjectFilePath).Document.Name);
	}

	[TestMethod]
	public async Task AMigrationThatWouldOverwriteAnotherFileFailsAndChangesNothing()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.WriteAllText(fixture.Absolute("Fixture Project.trproj"), "someone else's file");

		string[] before = Scenarios.Snapshot(workspace.Root);

		ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(fixture.TrprojPath));

		Assert.AreEqual(ProjectFileProblem.TargetExists, exception.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
	}

	[TestMethod]
	public async Task AFailedWriteLeavesTheFolderAsItWas()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		// A folder in the way of the new file: it is not a file, so the name is free, and writing the file fails.
		Directory.CreateDirectory(fixture.Absolute("Fixture Project.trproj"));

		string[] before = Scenarios.Snapshot(workspace.Root);

		ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(fixture.TrprojPath));

		Assert.AreEqual(ProjectFileProblem.WriteFailed, exception.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root), "The backup that was copied is removed again, and the old file is still there");
		Assert.AreEqual(ProjectFileFormat.LegacyXml, s_reader.Read(fixture.TrprojPath).Format);
	}

	[TestMethod]
	public async Task ABackupThatIsTakenGetsANumber()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.WriteAllText(fixture.TrprojPath + ".v1.bak", "an earlier backup");
		File.WriteAllText(fixture.TrprojPath + ".v1.2.bak", "another one");

		ProjectMigrationResult result = await s_migrator.MigrateAsync(fixture.TrprojPath);

		Assert.AreEqual(fixture.TrprojPath + ".v1.3.bak", result.BackupFilePath);
		Assert.AreEqual("an earlier backup", File.ReadAllText(fixture.TrprojPath + ".v1.bak"));
		Assert.AreEqual("another one", File.ReadAllText(fixture.TrprojPath + ".v1.2.bak"));
	}

	[TestMethod]
	public async Task AReadOnlyOriginalThatIsRenamedIsAnnouncedAndTheNextMigrationOpensTheMigratedProject()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.SetAttributes(fixture.TrprojPath, FileAttributes.ReadOnly);

		try
		{
			ProjectMigrationResult first = await s_migrator.MigrateAsync(fixture.TrprojPath);

			Assert.IsFalse(first.IsAlreadyMigrated);
			CollectionAssert.Contains(first.Changes.ToArray(), new MigrationChange(MigrationChangeKind.OriginalNotRemoved, fixture.TrprojPath));
			Assert.IsTrue(File.Exists(fixture.TrprojPath), "The read-only file could not be removed");
			Assert.AreEqual(ProjectFileFormat.Json, s_reader.Read(first.ProjectFilePath).Format);
			Assert.IsFalse(File.GetAttributes(first.BackupFilePath!).HasFlag(FileAttributes.ReadOnly), "The backup is a new file: it is not read-only like the original");

			// The next time the user opens the old file the project file is there: the answer is that project, and nothing is written, so there is no dead end.
			string[] before = Scenarios.Snapshot(workspace.Root);

			ProjectMigrationResult second = await s_migrator.MigrateAsync(fixture.TrprojPath);

			Assert.IsTrue(second.IsAlreadyMigrated);
			Assert.AreEqual(first.ProjectFilePath, second.ProjectFilePath);
			Assert.IsNull(second.BackupFilePath);
			Assert.AreEqual(first.Document, second.Document);
			CollectionAssert.AreEqual(new[] { new MigrationChange(MigrationChangeKind.AlreadyMigrated, "tomb4.trproj", "Fixture Project.trproj") }, second.Changes.ToArray());
			CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
		}
		finally
		{
			File.SetAttributes(fixture.TrprojPath, FileAttributes.Normal);
		}
	}

	[TestMethod]
	public async Task AReadOnlyOriginalThatKeepsItsNameIsNotReplacedAndLeavesNoBackup()
	{
		// The file already has the name of the project, so the new file would replace it. A read-only file is not replaced; the user is told and the folder is as it was.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "tomb4");

		File.SetAttributes(fixture.TrprojPath, FileAttributes.ReadOnly);

		try
		{
			string[] before = Scenarios.Snapshot(workspace.Root);

			ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(fixture.TrprojPath));

			Assert.AreEqual(ProjectFileProblem.WriteFailed, exception.Problem);
			CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root), "The backup that was written is removed again");
			Assert.AreEqual(ProjectFileFormat.LegacyXml, s_reader.Read(fixture.TrprojPath).Format);
		}
		finally
		{
			File.SetAttributes(fixture.TrprojPath, FileAttributes.Normal);
		}
	}

	[TestMethod]
	public async Task AProjectFileInTheWayThatIsNotInTheCurrentFormatIsNotTreatedAsMigrated()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.WriteAllText(fixture.Absolute("Fixture Project.trproj"), "<Project><Name>X</Name><GameVersion>TR4</GameVersion></Project>");

		string[] before = Scenarios.Snapshot(workspace.Root);

		ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(fixture.TrprojPath));

		Assert.AreEqual(ProjectFileProblem.TargetExists, exception.Problem);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
	}

	[TestMethod]
	public async Task AWriteThatMayHaveTakenEffectKeepsTheBackupAndAWriteThatDidNotRemovesIt()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, name: "tomb4");
		byte[] original = File.ReadAllBytes(fixture.TrprojPath);
		string backup = fixture.TrprojPath + ".v1.bak";

		// The outcome that does not say whether the publish went through: the new file may be the one that is there now, so the backup is all that is certain to hold the
		// old content.
		var unknown = new ProjectMigrator(EngineCatalog.BuiltIn, static (path, _, _) => throw new ProjectFileException(ProjectFileProblem.WriteStateUnknown, path, "unknown"));

		ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => unknown.MigrateAsync(fixture.TrprojPath));

		Assert.AreEqual(ProjectFileProblem.WriteStateUnknown, exception.Problem);
		CollectionAssert.AreEqual(original, File.ReadAllBytes(backup));

		File.Delete(backup);

		var failed = new ProjectMigrator(EngineCatalog.BuiltIn, static (path, _, _) => throw new ProjectFileException(ProjectFileProblem.WriteFailed, path, "failed"));

		_ = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => failed.MigrateAsync(fixture.TrprojPath));

		Assert.IsFalse(File.Exists(backup));

		var canceled = new ProjectMigrator(EngineCatalog.BuiltIn, static (_, _, token) => throw new OperationCanceledException(token));

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => canceled.MigrateAsync(fixture.TrprojPath));

		Assert.IsFalse(File.Exists(backup));
	}

	[TestMethod]
	public async Task ACanceledMigrationLeavesTheFolderAsItWas()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		string[] before = Scenarios.Snapshot(workspace.Root);
		using var cancelled = new CancellationTokenSource();

		await cancelled.CancelAsync();

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => s_migrator.MigrateAsync(fixture.TrprojPath, cancelled.Token));

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
	}

	[TestMethod]
	public async Task OnlyAV1FileCanBeMigrated()
	{
		using var workspace = new FixtureWorkspace();
		string json = WriteJson(workspace, ProjectFileWriter.ToJson(new ProjectDocument { Name = "Done", Engine = EngineIds.Ten }));

		ProjectFileException exception = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(json));

		Assert.AreEqual(ProjectFileProblem.InvalidContent, exception.Problem);
		StringAssert.Contains(exception.Message, "nothing to migrate");
		Assert.AreEqual(1, Directory.GetFiles(workspace.Root).Length);
	}

	[TestMethod]
	public async Task AV1FileThatCannotBeReadIsNotMigratedAndLeavesNoBackup()
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteV1(workspace, "<Project><GameVersion>Unknown</GameVersion></Project>");

		_ = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => s_migrator.MigrateAsync(path));

		Assert.AreEqual(1, Directory.GetFiles(workspace.Root).Length);
	}

	private static string[] SnapshotWithoutProjectFiles(string root)
		=> [.. Scenarios.Snapshot(root).Where(static entry => !entry.Contains(".trproj", StringComparison.Ordinal))];

	private static string WriteV1(FixtureWorkspace workspace, string text)
	{
		string path = workspace.PathOf("Name.trproj");

		File.WriteAllText(path, text);

		return path;
	}

	private static string WriteJson(FixtureWorkspace workspace, string text)
	{
		string path = workspace.PathOf("Json.trproj");

		File.WriteAllText(path, text);

		return path;
	}
}
