using System.IO.Compression;
using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.ProjectMaster.Services.ArchiveCreation;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Characterization.Tests.Archive;

/// <summary>
/// What the release archive of each engine ships: the folders, the files and globs, the empty saves folder, and the launcher. The same set of game files is
/// written into every fixture project (<see cref="FixtureContent.GameFiles"/>), so each engine's list shows exactly what its rules take. Research items 53 to 55
/// (plan step 0.4). That <c>.tide</c> never ships is pinned in the studio tests (<c>ReleaseArchiveTests</c>).
/// </summary>
[TestClass]
public class ReleaseArchiveRulesTests
{
	private static readonly Dictionary<string, List<string>> s_expected = ExpectedResults.Load<Dictionary<string, List<string>>>("release-archive.json");

	public static IEnumerable<object[]> EngineKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task TheArchiveShipsTheFoldersAndFilesOfItsEngine(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		FixtureContent.AddGameFiles(fixture);
		IGameProject project = LegacyProjects.Open(fixture);

		List<string> entries = await ArchiveAsync(workspace, project);

		CollectionAssert.AreEqual(s_expected[engineId].Order(StringComparer.Ordinal).ToList(), entries);
	}

	[TestMethod]
	public async Task TheReadmeIsAddedAtTheArchiveRootWhenTextIsGiven()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		FixtureContent.AddGameFiles(fixture);
		IGameProject project = LegacyProjects.Open(fixture);
		string zipPath = workspace.PathOf("release.zip");

		await new GameArchiveServiceFactory().GetArchiveService(project.GameVersion).CreateGameArchiveAsync(project, zipPath, "Thanks for playing.");

		using ZipArchive archive = ZipFile.OpenRead(zipPath);
		ZipArchiveEntry readme = archive.GetEntry("README.txt")!;

		Assert.IsNotNull(readme);
		using var reader = new StreamReader(readme.Open());
		Assert.AreEqual("Thanks for playing.", reader.ReadToEnd());
	}

	[TestMethod]
	public async Task OnlyTheSavesFolderOfTheTomb3EngineIsCreatedEmpty()
	{
		// Item 55: Engine/saves/keep.me for tomb3, and no saves folder for the others (the kitchen-sink "Saves" folder is not in any rule).
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tomb3);
		IGameProject project = LegacyProjects.Open(fixture);

		List<string> entries = await ArchiveAsync(workspace, project);

		CollectionAssert.Contains(entries, "Engine/saves/keep.me");
	}

	[TestMethod]
	public async Task AProjectWithoutALauncherShipsItsEngineExecutableAsTheLauncher()
	{
		// With no launcher the engine executable launches the game, so it is added at the archive root as well as below Engine/. In the legacy structure
		// the engine root is the project folder.
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { LegacyStructure = true });
		IGameProject project = LegacyProjects.Open(fixture);

		List<string> entries = await ArchiveAsync(workspace, project);

		CollectionAssert.Contains(entries, "tomb4.exe");
		CollectionAssert.Contains(entries, "Engine/tomb4.exe");
		Assert.IsFalse(entries.Contains("PLAY.exe"));
	}

	[TestMethod]
	[DataRow(TRVersion.Game.TR1)]
	[DataRow(TRVersion.Game.TR1X)]
	[DataRow(TRVersion.Game.TR2X)]
	[DataRow(TRVersion.Game.TR3X)]
	public void TheTrxEnginesShareOneArchiveService(TRVersion.Game game)
	{
		Assert.IsInstanceOfType(new GameArchiveServiceFactory().GetArchiveService(game), typeof(TRXArchiveService));
	}

	[TestMethod]
	public void AnArchiveServiceRefusesAProjectOfAnotherEngine()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tomb3);
		IGameProject project = LegacyProjects.Open(fixture);

		_ = Assert.ThrowsExceptionAsync<InvalidOperationException>(()
			=> new TR2ArchiveService().CreateGameArchiveAsync(project, workspace.PathOf("release.zip"))).GetAwaiter().GetResult();
	}

	private static async Task<List<string>> ArchiveAsync(FixtureWorkspace workspace, IGameProject project)
	{
		string zipPath = workspace.PathOf("release.zip");

		await new GameArchiveServiceFactory().GetArchiveService(project.GameVersion).CreateGameArchiveAsync(project, zipPath);

		using ZipArchive archive = ZipFile.OpenRead(zipPath);

		return [.. archive.Entries.Select(static entry => entry.FullName).Order(StringComparer.Ordinal)];
	}
}
