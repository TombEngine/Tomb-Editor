using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// The V1 <c>.trproj</c> (XML) as the legacy code reads and writes it: <see cref="GameProjectBase.FromTrproj"/> reads it through <c>TrprojFile.FromFile</c> and
/// <c>FromLegacy</c>, and <see cref="IGameProject.Save"/> writes it back (target version 1.0). Plan step 0.4; the research items 2 and 16.
/// </summary>
[TestClass]
public class TrprojV1Tests
{
	private static readonly Dictionary<string, ProjectSummary> s_expected = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void ReadingAV1Project_GivesTheExpectedModel(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);

		IGameProject project = GameProjectBase.FromTrproj(fixture.TrprojPath);

		AssertSummary(s_expected[key], LegacyProjects.Summarize(fixture, project));
	}

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void SavingAV1Project_WritesTheSameModelBackUnderTheExecutableName(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);
		IGameProject project = GameProjectBase.FromTrproj(fixture.TrprojPath);

		File.Delete(fixture.TrprojPath);
		project.Save();

		// Item 16: the file is named after the engine executable, whatever the project is called.
		Assert.AreEqual(fixture.TrprojFileName, Path.GetFileName(project.GetTrprojFilePath()));
		Assert.IsTrue(File.Exists(fixture.TrprojPath));
		Assert.AreEqual(1, Directory.GetFiles(fixture.Root, "*.trproj").Length);

		IGameProject reread = GameProjectBase.FromTrproj(fixture.TrprojPath);

		AssertSummary(s_expected[key], LegacyProjects.Summarize(fixture, reread));
	}

	[TestMethod]
	public void TheV1FileIsPlainXmlWithProjectRelativePaths()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = GameProjectBase.FromTrproj(fixture.TrprojPath);

		project.Save();

		string text = File.ReadAllText(fixture.TrprojPath);

		StringAssert.Contains(text, "<Project");
		StringAssert.Contains(text, "<GameVersion>TR4</GameVersion>");
		StringAssert.Contains(text, @"<LevelsPath>$(ProjectDirectory)\Levels</LevelsPath>");
		StringAssert.Contains(text, @"<ScriptPath>$(ProjectDirectory)\Script</ScriptPath>");
		StringAssert.Contains(text, @"<LaunchFilePath>$(ProjectDirectory)\PLAY.exe</LaunchFilePath>");
		StringAssert.Contains(text, "<SpecificFile>Moss Garden.prj2</SpecificFile>");

		// A level that opens its latest .prj2 file is written with no SpecificFile element (the reader falls back to "$(LatestFile)").
		Assert.IsFalse(text.Contains("$(LatestFile)", StringComparison.Ordinal));
	}

	[TestMethod]
	public void ATr1xProjectIsStoredAsTr1()
	{
		// Item 2: the V1 file has no TR1X value for the project type; the project reports TR1.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		IGameProject project = GameProjectBase.FromTrproj(fixture.TrprojPath);

		project.Save();

		Assert.AreEqual(TRVersion.Game.TR1, project.GameVersion);
		StringAssert.Contains(File.ReadAllText(fixture.TrprojPath), "<GameVersion>TR1</GameVersion>");
	}

	[TestMethod]
	public void ReadingAV1Project_WritesAProjectTrlvlForEveryLevel()
	{
		// FromLegacy has a side effect: it writes project.trlvl into the folder of each listed level.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		string trlvl = fixture.Absolute("Levels/Salt Cellar/project.trlvl");

		File.Delete(trlvl);

		_ = GameProjectBase.FromTrproj(fixture.TrprojPath);

		Assert.IsTrue(File.Exists(trlvl));
	}

	[TestMethod]
	public void AFileThatIsNotAProjectReadsAsNull()
	{
		using var workspace = new FixtureWorkspace();
		string path = Path.Combine(workspace.Root, "broken.trproj");

		File.WriteAllText(path, "this is not xml");

		Assert.IsNull(GameProjectBase.FromTrproj(path));
	}

	[TestMethod]
	public void AV1ProjectOfAnUnknownEngineReadsAsNull()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		File.WriteAllText(fixture.TrprojPath, File.ReadAllText(fixture.TrprojPath).Replace("<GameVersion>TR4</GameVersion>", "<GameVersion>Unknown</GameVersion>"));

		// An unknown enum value cannot be deserialized, so the file reads as no project at all.
		Assert.IsNull(GameProjectBase.FromTrproj(fixture.TrprojPath));
	}

	private static void AssertSummary(ProjectSummary expected, ProjectSummary actual)
	{
		Assert.AreEqual(expected.Name, actual.Name);
		Assert.AreEqual(expected.Engine, actual.Engine);
		Assert.AreEqual(expected.LevelsDirectory, actual.LevelsDirectory);
		Assert.AreEqual(expected.ScriptDirectory, actual.ScriptDirectory);
		Assert.AreEqual(expected.PluginsDirectory, actual.PluginsDirectory);
		Assert.AreEqual(expected.DefaultLanguage, actual.DefaultLanguage);
		CollectionAssert.AreEqual(expected.Languages.ToList(), actual.Languages.ToList());
		CollectionAssert.AreEqual(expected.Levels.ToList(), actual.Levels.ToList());
	}
}
