using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombLib.LevelData;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// Creating a level. The expectations of the legacy <c>LevelSetupService</c> hold through Core: the folder, the level file, the settings of the
/// <c>.prj2</c> for every engine (the shared <c>level-setup.json</c>), the engine defaults of the script section (<c>engine-features.json</c>), and the refusals.
/// </summary>
[TestClass]
public class LevelCreationTests
{
	private static readonly Dictionary<string, LevelSetupExpectation> s_setup = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json");
	private static readonly Dictionary<string, EngineFeatureExpectation> s_features = ExpectedResults.Load<Dictionary<string, EngineFeatureExpectation>>("engine-features.json");

	private readonly LevelCreator _creator = new();

	private FixtureWorkspace _workspace = null!;

	public static IEnumerable<object[]> EngineKeys
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private (FixtureProject Fixture, Project Project) CreateProject(string engineId, FixtureOptions? options = null)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, options);
		Project project = Documents.ProjectOf(fixture);

		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return (fixture, project);
	}

	private static NewLevelRequest Request(string name = "Tide Pool", string dataFileName = "tide_pool")
		=> new() { Name = name, DataFileName = dataFileName };

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task ANewLevelGetsTheProjectSettingsOfItsEngine(string engineId)
	{
		(FixtureProject fixture, Project project) = CreateProject(engineId);

		LevelCreationResult result = await _creator.CreateAsync(project, Request());

		LevelSettings settings = Prj2Fixtures.ReadSettings(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2"));
		var actual = new LevelSetupExpectation(
			settings.GameVersion.ToString(),
			settings.AgressiveTexturePacking,
			settings.TexturePadding,
			settings.TenLuaScriptFile,
			fixture.Relative(settings.MakeAbsolute(settings.GameDirectory)),
			fixture.Relative(settings.MakeAbsolute(settings.GameExecutableFilePath)),
			fixture.Relative(settings.MakeAbsolute(settings.ScriptDirectory)),
			fixture.Relative(settings.MakeAbsolute(settings.GameLevelFilePath)));

		Assert.AreEqual(s_setup[engineId], actual);
		Assert.IsNotNull(result.Level);
	}

	[TestMethod]
	public async Task ANewLevelHasItsFolderItsLevelFileItsProjectFileAndAnEntryInTheProject()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		LevelCreationResult result = await _creator.CreateAsync(project, Request());

		Assert.AreEqual("Levels/Tide Pool", fixture.Relative(result.Level.Directory));
		Assert.IsFalse(result.Level.IsExternal);
		Assert.IsTrue(result.Level.IsListed);
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2")));
		StringAssert.Contains(File.ReadAllText(fixture.Absolute("Levels/Tide Pool/project.trlvl")), "<Name>Tide Pool</Name>");
		Assert.IsNull(result.Registration, "No script section is generated unless it is asked for");
		Assert.AreEqual(new LevelEntry("Tide Pool", "Levels/Tide Pool", null), result.Project.Document.Levels[^1]);
		Assert.AreEqual(4, result.Project.ListLevels().Count);
		Assert.AreEqual(result.Project.Document, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document, "The project file has the level");
	}

	[TestMethod]
	public async Task TheSoundsFolderOfTheProjectIsInTheSoundPathsOfTheLevel()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		_ = await _creator.CreateAsync(project, Request());

		LevelSettings settings = Prj2Fixtures.ReadSettings(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2"));

		Assert.AreEqual(@"$(LevelDirectory)\..\..\Sounds", settings.WadSoundPaths[0].Path, "The path that the legacy code wrote");
		Assert.AreEqual(fixture.Absolute("Sounds"), Path.GetFullPath(settings.MakeAbsolute(settings.WadSoundPaths[0].Path)));
	}

	[TestMethod]
	public async Task TheSoundsFolderIsFoundWhateverFolderTheLevelsAreIn()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);
		string levels = Path.GetFullPath(_workspace.PathOf("elsewhere/Deep/Levels"));

		_ = Directory.CreateDirectory(levels);

		project = project.WithDocument(project.Document with { LevelsFolder = levels.Replace('\\', '/') });

		_ = await _creator.CreateAsync(project, Request());

		LevelSettings settings = Prj2Fixtures.ReadSettings(Path.Combine(levels, "Tide Pool", "tide_pool.prj2"));

		Assert.AreEqual(fixture.Absolute("Sounds"), Path.GetFullPath(settings.MakeAbsolute(settings.WadSoundPaths[0].Path)));
	}

	[TestMethod]
	public async Task ARequestedScriptSectionIsReturnedAsARegistrationForTheStudio()
	{
		(_, Project project) = CreateProject(EngineIds.Trng);

		LevelCreationResult result = await _creator.CreateAsync(project, Request() with { GenerateScript = true, AmbientSoundId = 110, EnableHorizon = true });

		Assert.AreEqual(new ScriptRegistration("Tide Pool", "tide_pool", 110, true), result.Registration);
	}

	[TestMethod]
	public async Task AnEngineWithoutTheHorizonOptionRegistersNoHorizon()
	{
		(_, Project project) = CreateProject(EngineIds.Tr1x);

		LevelCreationResult result = await _creator.CreateAsync(project, Request() with { GenerateScript = true, AmbientSoundId = 57, EnableHorizon = true });

		Assert.AreEqual(new ScriptRegistration("Tide Pool", "tide_pool", 57, false), result.Registration);
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void TheScriptSectionOfAnEngineHasItsDefaults(string engineId)
	{
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(engineId);
		LevelScriptSection section = LevelScriptSection.For(engine);
		EngineFeatureExpectation expected = s_features[engineId];

		Assert.AreEqual(expected.AmbientSoundId, section.DefaultAmbientSoundId, "The default ambient sound.");
		Assert.AreEqual(expected.HorizonSetting, section.HasHorizon, "The horizon setting.");
		Assert.IsTrue(expected.ScriptGeneration, "Every engine registers its levels in a script");
		Assert.AreEqual(expected.IsTrxProject, section.Target == LevelScriptTarget.GameflowFile, "The checkbox of the TRX engines names the gameflow file");
	}

	[TestMethod]
	public void TheAudioFolderIsTheSameOnEveryPage()
	{
		// The new level page opens music for TRX and audio for the others; the legacy import page always opened audio.
		foreach (string engineId in EngineIds.All)
		{
			using var workspace = new FixtureWorkspace();
			Project project = Documents.ProjectOf(workspace.CreateProject(engineId));

			Assert.AreEqual(Path.Combine(project.EngineRoot, engineId is EngineIds.Tr1x or EngineIds.Tr2x or EngineIds.Tr3x ? "music" : "audio"), LevelScriptSection.AudioFolderOf(project), engineId);
		}
	}

	[TestMethod]
	public async Task ANewLevelIsRefusedWhenItsFolderExistsAndIsNotEmpty()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		// The fixture project has a level folder called Moss Garden that the project does not list in this test.
		project = project.WithDocument(project.Document with { Levels = [] });

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request("Moss Garden", "moss")));

		Assert.AreEqual(LevelProblem.FolderNotEmpty, exception.Problem);
		Assert.AreEqual(fixture.Absolute("Levels/Moss Garden"), exception.Detail);
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Moss Garden/project.trlvl")), "What is there is left alone");
	}

	[TestMethod]
	public async Task AFolderThatIsThereAndEmptyIsUsedAndStaysEmptyAfterAFailure()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		_ = Directory.CreateDirectory(fixture.Absolute("Levels/Tide Pool"));

		LevelCreationResult result = await _creator.CreateAsync(project, Request());

		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2")));
		Assert.IsNotNull(result.Level);
	}

	[TestMethod]
	[DataRow(233)]
	[DataRow(1103)]
	public async Task ANewLevelNameMustBePlainEnglishText(int characterCode)
	{
		// The level name has a letter outside of ASCII: an accented Latin letter, or a Cyrillic one.
		string levelName = "Cave" + (char)characterCode + " Level";
		(_, Project project) = CreateProject(EngineIds.Trle);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request(levelName, "cave")));

		Assert.AreEqual(LevelProblem.NameNotPlainText, exception.Problem);
	}

	[TestMethod]
	public async Task ADataFileNameMustBePlainEnglishTextToo()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request("Cave", "ca" + (char)233 + "ve")));

		Assert.AreEqual(LevelProblem.DataFileNameNotPlainText, exception.Problem);
	}

	[TestMethod]
	[DataRow("")]
	[DataRow("   ")]
	[DataRow("...")]
	[DataRow("<>:\"|?*")]
	public async Task ANameWithNothingLeftIsRefused(string name)
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request(name)));

		Assert.AreEqual(LevelProblem.InvalidName, exception.Problem);
	}

	[TestMethod]
	public async Task ADataFileNameWithNothingLeftIsRefused()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request("Cave", "  ")));

		Assert.AreEqual(LevelProblem.InvalidDataFileName, exception.Problem);
	}

	[TestMethod]
	public async Task TheCharactersOfTheScriptSyntaxAreRemovedFromTheNameAndTheDataFileNameBecomesAVariableName()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		LevelCreationResult result = await _creator.CreateAsync(project, Request("Cave; [Dark]= 1!", "my level-1"));

		Assert.AreEqual("Cave Dark 1", result.Level.Name);
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Cave Dark 1/my_level_1.prj2")));
	}

	[TestMethod]
	public async Task ALevelOfTheSameNameIsRefusedWithoutRegardToCase()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request("moss garden")));

		Assert.AreEqual(LevelProblem.NameInUse, exception.Problem);
	}

	[TestMethod]
	public async Task ALevelThatCannotBeMadeLeavesNothingBehind()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);

		File.Delete(fixture.Absolute("Engine/tomb4.exe"));

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _creator.CreateAsync(project, Request()));

		Assert.AreEqual(LevelProblem.Failed, exception.Problem);
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Tide Pool")));
		Assert.AreEqual(3, new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document.Levels.Count, "The project file is unchanged");
	}

	[TestMethod]
	public async Task ACanceledCreationLeavesNothingBehind()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _creator.CreateAsync(project, Request(), cancellation.Token));

		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Tide Pool")));
	}

	[TestMethod]
	public async Task ANewTombEngineLevelStartsWithTheDefaultWadAndTexture()
	{
		// The assets that a new Tomb Engine project gets: the real wad and texture of the level editor, copied into the project.
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Ten);

		DirectoryCopy(RepositoryResources.AssetsDirectory, fixture.Absolute("Assets"));

		_ = await _creator.CreateAsync(project, Request());

		LevelSettings settings = Prj2Fixtures.ReadSettingsOnly(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2"));

		Assert.AreEqual(1, settings.Wads.Count, "The default wad");
		Assert.AreEqual(1, settings.Textures.Count, "The default texture");
		StringAssert.StartsWith(settings.Textures[0].Path, LevelSettings.VariableCreate(VariableType.LevelDirectory), "A project that is moved keeps its texture.");
	}

	[TestMethod]
	public async Task AProjectWithoutAssetsGetsALevelWithoutWadAndTexture()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Ten);

		_ = await _creator.CreateAsync(project, Request());

		LevelSettings settings = Prj2Fixtures.ReadSettingsOnly(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2"));

		Assert.AreEqual(0, settings.Wads.Count);
		Assert.AreEqual(0, settings.Textures.Count);
	}

	[TestMethod]
	[DataRow("My Level", "My_Level")]
	[DataRow("  Spaced  ", "Spaced")]
	[DataRow("Already_Fine", "Already_Fine")]
	public void TheDataFileNameIsSuggestedFromTheLevelName(string levelName, string expected)
		=> Assert.AreEqual(expected, LevelNames.SuggestDataFileName(levelName));

	[TestMethod]
	[DataRow("my level", "my_level")]
	[DataRow("1st", "_1st")]
	[DataRow("a--b", "a_b")]
	[DataRow("a.b,c", "a_b_c")]
	[DataRow("A($)B", "A_B")]
	public void ADataFileNameBecomesAVariableName(string input, string expected)
		=> Assert.AreEqual(expected, LevelNames.ValidateDataFileName(input));

	private static void DirectoryCopy(string source, string target)
	{
		foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
			_ = Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));

		foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
			File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), overwrite: true);
	}
}
