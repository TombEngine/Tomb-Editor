using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Shared;
using TombIDE.Shared.NewStructure;
using TombIDE.Shared.NewStructure.Implementations;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombIDE.Characterization.Tests.Projects;

/// <summary>
/// The golden V1 <c>.trproj</c> files in <c>Tests/TombIDE.Fixtures/Expected/V1</c>: what the legacy code writes, for every scenario of the fixtures (through
/// <see cref="IGameProject.Save"/>) and for the edge cases that a saved project cannot have (written through <see cref="LegacyTrprojFile"/>, which is what <c>Save</c> uses).
/// The tests of the rewrite migrate these files, so each one is regenerated here with the legacy code and compared: a golden file cannot drift from the legacy writer.
/// To update the files after a deliberate change, run the tests with the environment variable <c>TOMBIDE_UPDATE_GOLDEN</c> set to <c>1</c>.
/// </summary>
[TestClass]
public class LegacyGoldenFilesTests
{
	private static readonly Dictionary<string, ProjectSummary> s_expected = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public void TheGoldenFileOfAScenarioIsWhatSavingTheProjectWrites(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);
		IGameProject project = GameProjectBase.FromTrproj(fixture.TrprojPath);

		File.Delete(fixture.TrprojPath);
		project.Save();

		Verify(GoldenFiles.FileNameOf(key), GoldenFiles.Normalize(File.ReadAllText(fixture.TrprojPath), workspace.Root));
	}

	[TestMethod]
	public void TheGoldenFileOfTheUnusualPathsIsWhatTheLegacyWriterWrites()
	{
		// Levels that a saved project cannot have, because a saved level has a .trlvl file on disk: on another drive, on a share, in a folder that only starts like the project
		// folder (the legacy encoding does not look for a separator), and with a data file name, which the oldest files have.
		using var workspace = new FixtureWorkspace();
		string project = workspace.PathOf(FixtureProjects.DefaultName);

		var trproj = new LegacyTrprojFile
		{
			Name = FixtureProjects.DefaultName,
			GameVersion = TRVersion.Game.TR4,
			LevelsPath = project + @"\Levels",
			ScriptPath = project + @"\Custom Scripts",
			LaunchFilePath = project + @"\PLAY.exe",
			Levels =
			[
				new() { Name = "Moss Garden", DataFileName = "mossgarden", FolderPath = project + @"\Levels\Moss Garden", SpecificFile = "Moss Garden.prj2" },
				new() { Name = "Salt Cellar", FolderPath = project + @"\Levels\Salt Cellar", SpecificFile = "$(LatestFile)" },
				new() { Name = "Other Drive", FolderPath = @"D:\Elsewhere\Harbor Vault", SpecificFile = null },
				new() { Name = "Share", FolderPath = @"\\fileserver\share\Levels\Vault", SpecificFile = null },
				new() { Name = "Sibling", FolderPath = project + @"2\Levels\Sibling Level", SpecificFile = null },
				new() { Name = "Spaced", FolderPath = project + @" Assets\Cave", SpecificFile = null }
			]
		};

		Verify("unusual-paths.trproj", Write(project, trproj, workspace));
	}

	[TestMethod]
	public void TheGoldenFileOfAProjectFolderThatOccursTwiceInAValueIsWhatTheLegacyWriterWrites()
	{
		using var workspace = new FixtureWorkspace();
		string project = workspace.PathOf(FixtureProjects.DefaultName);

		var trproj = new LegacyTrprojFile
		{
			Name = FixtureProjects.DefaultName,
			GameVersion = TRVersion.Game.TR4,
			LevelsPath = project + @"\Levels",
			ScriptPath = project + @"\Script",
			LaunchFilePath = project + @"\PLAY.exe",
			Levels =
			[
				new() { Name = "Moss Garden", FolderPath = project + @"\Levels\Moss Garden", SpecificFile = null },
				new() { Name = "Twice", FolderPath = project + @"\Nested\" + project, SpecificFile = null }
			]
		};

		Verify("project-folder-twice.trproj", Write(project, trproj, workspace));
	}

	[TestMethod]
	public void TheLegacyDecodingOfTheUnusualPathsIsWhatTheRewriteHasToMatch()
	{
		// The Core tests read the same golden file and expect these folders, as stored paths. The folders are the legacy ones, after DecodeProjectPaths (no FromLegacy: it
		// would try to write a project.trlvl into a folder on a share).
		using var workspace = new FixtureWorkspace();
		string project = workspace.PathOf(FixtureProjects.DefaultName);

		Directory.CreateDirectory(project);

		string path = Path.Combine(project, "tomb4.trproj");

		File.WriteAllText(path, GoldenFiles.Read("unusual-paths.trproj", workspace.Root));

		var decoded = XmlUtils.ReadXmlFile<LegacyTrprojFile>(path);

		decoded.DecodeProjectPaths(path);

		Assert.AreEqual(project + @"\Levels", decoded.LevelsPath);
		Assert.AreEqual(project + @"\Custom Scripts", decoded.ScriptPath);

		CollectionAssert.AreEqual(
			new[]
			{
				project + @"\Levels\Moss Garden",
				project + @"\Levels\Salt Cellar",
				@"D:\Elsewhere\Harbor Vault",
				@"\\fileserver\share\Levels\Vault",
				project + @"2\Levels\Sibling Level",
				project + @" Assets\Cave"
			},
			decoded.Levels.Select(static level => level.FolderPath).ToArray());

		Assert.AreEqual("mossgarden", decoded.Levels[0].DataFileName);
		Assert.AreEqual("Moss Garden.prj2", decoded.Levels[0].SpecificFile);
	}

	private static string Write(string project, LegacyTrprojFile trproj, FixtureWorkspace workspace)
	{
		Directory.CreateDirectory(project);

		string path = Path.Combine(project, "tomb4.trproj");

		trproj.WriteToFile(path);

		return GoldenFiles.Normalize(File.ReadAllText(path), workspace.Root);
	}

	private static void Verify(string fileName, string text)
	{
		if (Environment.GetEnvironmentVariable(GoldenFiles.UpdateVariable) == "1")
		{
			string source = GoldenFiles.SourcePathOf(fileName);

			Directory.CreateDirectory(Path.GetDirectoryName(source)!);
			File.WriteAllText(source, text, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

			return;
		}

		string checkedIn = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Expected", "V1", fileName);

		Assert.IsTrue(File.Exists(checkedIn), fileName + " is not checked in. Run the tests with " + GoldenFiles.UpdateVariable + "=1 to write it.");
		Assert.AreEqual(File.ReadAllText(checkedIn).ReplaceLineEndings("\n"), text, fileName + " differs from what the legacy code writes. Run the tests with " + GoldenFiles.UpdateVariable + "=1 to update it.");
	}
}
