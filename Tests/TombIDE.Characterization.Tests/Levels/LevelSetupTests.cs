using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.ProjectMaster.Services.Level.Setup;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.SharedClasses;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombIDE.Characterization.Tests.Levels;

/// <summary>
/// What a new level of the legacy code gets (<see cref="LevelSetupService.CreateLevel"/>): the folder, the <c>.trlvl</c>, and a Tomb Editor project whose
/// settings depend on the engine, plus the level defaults of <see cref="GameVersionHelper"/>. Research items 43 to 45 and 48 to 50 (plan step 0.4).
/// </summary>
[TestClass]
public class LevelSetupTests
{
	private static readonly Dictionary<string, LevelSetupExpectation> s_setup = ExpectedResults.Load<Dictionary<string, LevelSetupExpectation>>("level-setup.json");
	private static readonly Dictionary<string, EngineFeatureExpectation> s_features = ExpectedResults.Load<Dictionary<string, EngineFeatureExpectation>>("engine-features.json");

	public static IEnumerable<object[]> EngineKeys
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void ANewLevelGetsTheProjectSettingsOfItsEngine(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		LevelSetupResult result = new LevelSetupService().CreateLevel(project, new LevelSetupOptions { LevelName = "Tide Pool", DataFileName = "tide_pool" });

		Assert.IsTrue(result.Success);

		string prj2 = fixture.Absolute("Levels/Tide Pool/tide_pool.prj2");
		Level level = Prj2Loader.LoadFromPrj2(prj2, null, CancellationToken.None, new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true });
		LevelSettings settings = level.Settings;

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
	}

	[TestMethod]
	public void ANewLevelHasItsFolderItsTrlvlAndItsProjectFileInTheLevelsFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		LevelSetupResult result = new LevelSetupService().CreateLevel(project, new LevelSetupOptions { LevelName = "Tide Pool", DataFileName = "tide_pool" });

		Assert.AreEqual("Levels/Tide Pool", fixture.Relative(result.CreatedLevel!.DirectoryPath));
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Tide Pool/tide_pool.prj2")));
		StringAssert.Contains(File.ReadAllText(fixture.Absolute("Levels/Tide Pool/project.trlvl")), "<Name>Tide Pool</Name>");
		Assert.IsNull(result.Registration, "No script section is generated unless it is asked for.");
	}

	[TestMethod]
	public void ARequestedScriptSectionIsReturnedAsARegistrationForTheStudio()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trng);
		IGameProject project = LegacyProjects.Open(fixture);

		LevelSetupResult result = new LevelSetupService().CreateLevel(project, new LevelSetupOptions
		{
			LevelName = "Tide Pool",
			DataFileName = "tide_pool",
			GenerateScript = true,
			AmbientSoundId = 110,
			EnableHorizon = true
		});

		Assert.IsNotNull(result.Registration);
		Assert.AreEqual("Tide Pool", result.Registration.LevelName);
		Assert.AreEqual("tide_pool", result.Registration.DataFileName);
		Assert.AreEqual(110, result.Registration.AmbientSoundId);
		Assert.IsTrue(result.Registration.Horizon);
	}

	[TestMethod]
	public void ANewLevelIsRefusedWhenItsFolderExistsAndIsNotEmpty()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		var exception = Assert.ThrowsException<ArgumentException>(()
			=> new LevelSetupService().CreateLevel(project, new LevelSetupOptions { LevelName = "Moss Garden", DataFileName = "moss" }));

		StringAssert.Contains(exception.Message, "already exists");
	}

	[TestMethod]
	[DataRow(233)]
	[DataRow(1103)]
	public void ANewLevelNameMustBePlainEnglishText(int characterCode)
	{
		// The level name has a letter outside of ASCII: an accented Latin letter, or a Cyrillic one.
		string levelName = "Cave" + (char)characterCode + " Level";

		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		var exception = Assert.ThrowsException<ArgumentException>(()
			=> new LevelSetupService().CreateLevel(project, new LevelSetupOptions { LevelName = levelName, DataFileName = "cave" }));

		StringAssert.Contains(exception.Message, "illegal characters");
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void TheLevelDefaultsDependOnTheEngine(string engineId)
	{
		// Items 43, 44 and 45: the default ambient sound, whether a script section can be generated, and whether the horizon option exists.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);

		var actual = new EngineFeatureExpectation(
			GameVersionHelper.GetDefaultAmbientSoundId(project),
			GameVersionHelper.IsHorizonSettingAvailable(project),
			GameVersionHelper.IsScriptGenerationSupported(project),
			GameVersionHelper.IsTrxProject(project));

		Assert.AreEqual(s_features[engineId], actual);
	}

	[TestMethod]
	public void ATr1xProjectReportsTheOriginalGameButIsATrxProject()
	{
		// Item 2: TR1XGameProject reports TRVersion.Game.TR1, so the project type decides, not the version alone.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		IGameProject project = LegacyProjects.Open(fixture);

		Assert.AreEqual(TRVersion.Game.TR1, project.GameVersion);
		Assert.IsTrue(GameVersionHelper.IsTrxProject(project));
	}
}
