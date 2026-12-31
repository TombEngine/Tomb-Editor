using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO.Compression;
using System.Text;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Publish;

/// <summary>
/// The release archive on generated projects: what each engine ships (the shared fixture, so that the same set of game files gives the same
/// archive as the legacy publish), the empty saves folder, the launcher, the README, the <c>.tide</c> folder that never ships, and a publish that is canceled or fails and leaves nothing behind.
/// </summary>
[TestClass]
public class PublishServiceTests
{
	private static readonly Dictionary<string, List<string>> s_expected = ExpectedResults.Load<Dictionary<string, List<string>>>("release-archive.json");

	public static IEnumerable<object[]> EngineKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	private readonly PublishService _service = new();

	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private (FixtureProject Fixture, Project Project) CreateProject(string engineId, FixtureOptions? options = null, bool gameFiles = true)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, options);

		if (gameFiles)
			FixtureContent.AddGameFiles(fixture);

		return (fixture, Documents.ProjectOf(fixture));
	}

	private string OutputPath(string name = "release.zip")
		=> _workspace.PathOf("out/" + name);

	private async Task<List<string>> PublishAsync(Project project, string? readme = null, string? output = null)
	{
		string path = output ?? OutputPath();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
		_ = await _service.PublishAsync(project, new PublishRequest(path, readme) { Replaces = true });

		using ZipArchive archive = ZipFile.OpenRead(path);

		return [.. archive.Entries.Select(static entry => entry.FullName).Order(StringComparer.Ordinal)];
	}

	[TestMethod]
	public async Task APublishThatIsGivenTheProjectOfASessionReadsItWhenItsFilesAreListed()
	{
		(_, Project stale) = CreateProject(EngineIds.Ten);

		// The project folder was renamed after the page took the project: the files are where the current project says.
		string movedRoot = _workspace.PathOf("Moved Project");

		Directory.Move(stale.Root, movedRoot);

		Project moved = stale.WithFile(Path.Combine(movedRoot, Path.GetFileName(stale.FilePath)));

		_ = Directory.CreateDirectory(_workspace.PathOf("out"));

		PublishPlan plan = await _service.PlanAsync(() => moved);
		PublishResult result = await _service.PublishAsync(() => moved, new PublishRequest(OutputPath("moved.zip")));

		Assert.IsTrue(plan.FileCount > 0);
		Assert.AreEqual(plan.FileCount, result.FileCount);

		PublishException failure = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(stale, new PublishRequest(OutputPath("stale.zip"))));

		Assert.AreEqual(PublishProblem.NothingToPublish, failure.Problem, "The project that was taken before the rename has no files any more.");
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task TheArchiveShipsTheFoldersAndFilesOfItsEngine(string engineId)
	{
		// Through the release layout of the engine record.
		(_, Project project) = CreateProject(engineId);

		List<string> entries = await PublishAsync(project);

		CollectionAssert.AreEqual(s_expected[engineId].Order(StringComparer.Ordinal).ToList(), entries);
	}

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public async Task ThePlanListsTheSameFilesAsTheArchive(string engineId)
	{
		(_, Project project) = CreateProject(engineId);

		PublishPlan plan = await _service.PlanAsync(project);

		CollectionAssert.AreEqual(s_expected[engineId].Order(StringComparer.Ordinal).ToList(), plan.Entries.Select(static entry => entry.ArchivePath).Order(StringComparer.Ordinal).ToList());
		Assert.AreEqual(plan.Entries.Count, plan.FileCount);
		Assert.AreEqual(plan.Entries.Sum(static entry => entry.Size), plan.TotalSize);
		Assert.IsTrue(plan.HasLauncher);
	}

	[TestMethod]
	public async Task TheReadmeIsAddedAtTheArchiveRootWhenTextIsGiven_AsUtf8WithoutAByteOrderMark()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);
		string zip = OutputPath();

		_ = await PublishAsync(project, "Thanks for playing. Caf\u00e9");

		using ZipArchive archive = ZipFile.OpenRead(zip);
		ZipArchiveEntry readme = archive.GetEntry("README.txt") ?? throw new AssertFailedException("The archive has no README.txt.");
		using Stream stream = readme.Open();
		using var copy = new MemoryStream();

		stream.CopyTo(copy);

		CollectionAssert.AreEqual(new UTF8Encoding(false).GetBytes("Thanks for playing. Caf\u00e9"), copy.ToArray());
	}

	[TestMethod]
	[DataRow(null)]
	[DataRow("")]
	[DataRow("   \r\n  ")]
	public async Task NoReadmeIsAddedForNoText(string? text)
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		List<string> entries = await PublishAsync(project, text);

		Assert.IsFalse(entries.Contains("README.txt"));
	}

	[TestMethod]
	public async Task OnlyTheSavesFolderOfTheTomb3EngineIsCreatedEmpty()
	{
		// Engine/saves/keep.me for tomb3, and for no other engine.
		(_, Project project) = CreateProject(EngineIds.Tomb3, gameFiles: false);

		List<string> entries = await PublishAsync(project);

		CollectionAssert.Contains(entries, "Engine/saves/keep.me");

		using ZipArchive archive = ZipFile.OpenRead(OutputPath());

		Assert.AreEqual(0, archive.GetEntry("Engine/saves/keep.me")?.Length);
	}

	[TestMethod]
	public async Task AProjectWithoutALauncherShipsItsEngineExecutableAsTheLauncher()
	{
		// With no launcher the engine executable launches the game, so it is added at the archive root as well as below Engine/. In the legacy structure the engine root is the project folder.
		(_, Project project) = CreateProject(EngineIds.Trle, new FixtureOptions { LegacyStructure = true }, gameFiles: false);

		List<string> entries = await PublishAsync(project);

		CollectionAssert.Contains(entries, "tomb4.exe");
		CollectionAssert.Contains(entries, "Engine/tomb4.exe");
		Assert.IsFalse(entries.Contains("PLAY.exe"));
	}

	[TestMethod]
	public async Task TheStateFolderOfTheStudioNeverShips_WhereverItIs()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Ten);

		foreach (string file in new[]
		{
			".tide/settings.json", "Engine/.tide/settings.json", "Engine/Scripts/.tide/state/layout.json", "Engine/Data/.TIDE/state.json", "Engine/Audio/deep/.tide/x.bin"
		})
		{
			_ = FixtureProjects.WriteText(fixture.Root, file, "state");
		}

		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Scripts/.API/TEN.lua", "api");
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Scripts/.luarc.json", "{}");
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Data/my.tide.notes.txt", "notes");
		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Data/tide/level.ten", "level");

		List<string> entries = await PublishAsync(project);

		Assert.IsFalse(entries.Any(static entry => entry.Contains("/.tide/", StringComparison.OrdinalIgnoreCase) || entry.StartsWith(".tide", StringComparison.OrdinalIgnoreCase)), string.Join(", ", entries));
		CollectionAssert.IsSubsetOf(new[] { "Engine/Scripts/.API/TEN.lua", "Engine/Scripts/.luarc.json", "Engine/Data/my.tide.notes.txt", "Engine/Data/tide/level.ten" }, entries, "The files of the language server ship as they always did, and only a folder named .tide is the state folder");
		Assert.IsFalse((await _service.PlanAsync(project)).Entries.Any(static entry => entry.ArchivePath.Contains(".tide/", StringComparison.OrdinalIgnoreCase)));
	}

	// The Objects.h of a project is a file of the script compiler, not of the game: no layout names it, so it never ships (the stock one of the program is never copied into the project either).
	[TestMethod]
	[DataRow(EngineIds.Trng)]
	[DataRow(EngineIds.Trle)]
	public async Task TheObjectsHeaderOfTheEngineFolderNeverShips(string engineId)
	{
		(FixtureProject fixture, Project project) = CreateProject(engineId);

		List<string> without = await PublishAsync(project, output: OutputPath("without.zip"));

		_ = FixtureProjects.WriteText(fixture.Root, "Engine/Objects.h", "enum object_types { LARA, MY_SLOT };");

		List<string> with = await PublishAsync(project, output: OutputPath("with.zip"));

		Assert.IsFalse(with.Any(static entry => entry.EndsWith("Objects.h", StringComparison.OrdinalIgnoreCase)), string.Join(", ", with));
		CollectionAssert.AreEqual(without, with, "The header changes nothing in the archive.");
		Assert.IsFalse((await _service.PlanAsync(project)).Entries.Any(static entry => entry.ArchivePath.EndsWith("Objects.h", StringComparison.OrdinalIgnoreCase)));
	}

	[TestMethod]
	public async Task NoFolderOfTheProjectOutsideTheEngineFolderShips()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trng);

		_ = FixtureProjects.WriteText(fixture.Root, "Plugins/plugin_a/plugin_a.dll", "plugin");
		_ = FixtureProjects.WriteText(fixture.Root, "_UPDATE_BACKUP/2026 from 1.0/Engine/x.dll", "backup");
		_ = FixtureProjects.WriteText(fixture.Root, "Levels/Level/level.prj2", "level");

		List<string> entries = await PublishAsync(project);

		Assert.IsFalse(entries.Any(static entry => entry.Contains("Plugins", StringComparison.Ordinal) || entry.Contains("_UPDATE_BACKUP", StringComparison.Ordinal) || entry.Contains("Levels", StringComparison.Ordinal)), string.Join(", ", entries));
	}

	[TestMethod]
	public async Task AnArchiveThatIsWrittenInsideAShippedFolderDoesNotContainItself()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);
		string output = fixture.Absolute("Engine/data/release.zip");

		_ = await PublishAsync(project, output: output);
		List<string> second = await PublishAsync(project, output: output);

		Assert.IsFalse(second.Contains("Engine/data/release.zip"), string.Join(", ", second));
		CollectionAssert.Contains(second, "Engine/data/level.bin");
	}

	[TestMethod]
	public async Task AnArchiveThatIsThereIsReplacedWhenTheNewOneIsDone()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);
		string zip = OutputPath();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(zip) ?? string.Empty);
		File.WriteAllText(zip, "an older archive");

		_ = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(project, new PublishRequest(zip)));
		Assert.AreEqual("an older archive", File.ReadAllText(zip), "Nobody agreed to replace it.");

		PublishResult result = await _service.PublishAsync(project, new PublishRequest(zip) { Replaces = true });

		Assert.AreEqual(Path.GetFullPath(zip), result.ArchivePath);
		Assert.AreEqual(new FileInfo(zip).Length, result.ArchiveSize);
		Assert.IsTrue(result.FileCount > 0);

		using (ZipArchive archive = ZipFile.OpenRead(zip))
			Assert.AreEqual(result.FileCount, archive.Entries.Count);

		Assert.AreEqual(0, Directory.GetFiles(Path.GetDirectoryName(zip) ?? string.Empty, "*.part-*").Length);
	}

	[TestMethod]
	public async Task ACanceledPublishDeletesThePartialArchive_AndLeavesTheArchiveThatWasThere()
	{
		(_, Project project) = CreateProject(EngineIds.Ten);
		string zip = OutputPath();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(zip) ?? string.Empty);
		File.WriteAllText(zip, "the archive of the last release");

		using var cancel = new CancellationTokenSource();
		var progress = new ImmediateProgress<PublishProgress>(step =>
		{
			if (step.Processed == 3)
				cancel.Cancel();
		});

		await Cancellation.ExpectAsync(() => _service.PublishAsync(project, new PublishRequest(zip) { Replaces = true }, progress, cancel.Token));

		Assert.AreEqual("the archive of the last release", File.ReadAllText(zip));
		Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(zip) ?? string.Empty).Length, "No partial archive is left");
	}

	[TestMethod]
	public async Task AFileThatComesWhileTheArchiveIsWrittenStays()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);
		string zip = OutputPath();

		_ = Directory.CreateDirectory(Path.GetDirectoryName(zip) ?? string.Empty);

		var progress = new ImmediateProgress<PublishProgress>(_ => File.WriteAllText(zip, "another file"));

		_ = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(project, new PublishRequest(zip), progress));
		Assert.AreEqual("another file", File.ReadAllText(zip));
		Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(zip) ?? string.Empty).Length, "No partial archive is left");
	}

	[TestMethod]
	public async Task ACancellationBeforeTheStart_WritesNothing()
	{
		(_, Project project) = CreateProject(EngineIds.Ten);
		using var cancel = new CancellationTokenSource();

		cancel.Cancel();
		_ = Directory.CreateDirectory(_workspace.PathOf("out"));

		await Cancellation.ExpectAsync(() => _service.PublishAsync(project, new PublishRequest(OutputPath()), null, cancel.Token));

		Assert.AreEqual(0, Directory.GetFiles(_workspace.PathOf("out")).Length);
	}

	[TestMethod]
	public async Task TheProgressCountsEveryFile_AndEndsAtTheTotal()
	{
		(_, Project project) = CreateProject(EngineIds.Tr1x);
		var steps = new List<PublishProgress>();

		_ = Directory.CreateDirectory(_workspace.PathOf("out"));
		PublishResult result = await _service.PublishAsync(project, new PublishRequest(OutputPath(), "readme"), new ImmediateProgress<PublishProgress>(steps.Add));

		Assert.IsNull(steps[0].CurrentFile);
		Assert.AreEqual(0, steps[0].Processed);
		Assert.AreEqual(result.FileCount, steps[0].Total);
		Assert.AreEqual(result.FileCount, steps[^1].Processed);
		Assert.AreEqual(1.0, steps[^1].Fraction);
		Assert.AreEqual("README.txt", steps[^1].CurrentFile, "The README is last");
		CollectionAssert.AreEqual(Enumerable.Range(0, result.FileCount + 1).ToArray(), steps.Select(static step => step.Processed).ToArray());
	}

	[TestMethod]
	public async Task AFolderForTheArchiveThatIsNotThere_IsRefused()
	{
		(_, Project project) = CreateProject(EngineIds.Trle);

		PublishException exception = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(project, new PublishRequest(_workspace.PathOf("nowhere/release.zip"))));

		Assert.AreEqual(PublishProblem.OutputFolderMissing, exception.Problem);
	}

	[TestMethod]
	public async Task AProjectWithNothingToShip_IsRefused_EvenWithAReadme()
	{
		(_, Project project) = CreateProject(EngineIds.Trle, gameFiles: false);

		Directory.Delete(Path.Combine(project.Root, "Engine"), recursive: true);
		_ = Directory.CreateDirectory(_workspace.PathOf("out"));

		PublishException exception = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(project, new PublishRequest(OutputPath(), "readme")));

		Assert.AreEqual(PublishProblem.NothingToPublish, exception.Problem);
		Assert.AreEqual(0, Directory.GetFiles(_workspace.PathOf("out")).Length);
		Assert.AreEqual(1, (await _service.PlanAsync(project)).FileCount, "Only the launcher is left");
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadFailsThePublish_AndLeavesNoPartialArchive()
	{
		(FixtureProject fixture, Project project) = CreateProject(EngineIds.Trle);
		_ = Directory.CreateDirectory(_workspace.PathOf("out"));

		using var locked = new FileStream(fixture.Absolute("Engine/data/level.bin"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		PublishException exception = await Assert.ThrowsExceptionAsync<PublishException>(() => _service.PublishAsync(project, new PublishRequest(OutputPath())));

		Assert.AreEqual(PublishProblem.WriteFailed, exception.Problem);
		Assert.AreEqual(0, Directory.GetFiles(_workspace.PathOf("out")).Length);
	}

	[TestMethod]
	[DataRow("My Level Pack", "My_Level_Pack.zip")]
	[DataRow("Tomb: The \"Sequel\" <1>", "Tomb_The_Sequel_1.zip")]
	[DataRow("   ", "___.zip")]
	[DataRow("CON", "_CON.zip")]
	[DataRow("nul", "_nul.zip")]
	[DataRow("Com1", "_Com1.zip")]
	[DataRow("LPT9", "_LPT9.zip")]
	[DataRow("Temple.", "Temple.zip")]
	[DataRow("???", "Project.zip")]
	public void TheSuggestedNameIsTheProjectNameWithUnderscoresAndAZipExtension(string name, string expected)
	{
		(_, Project project) = CreateProject(EngineIds.Trle, gameFiles: false);

		Project renamed = project.WithDocument(project.Document with { Name = name });

		Assert.AreEqual(expected, _service.SuggestFileName(renamed));
	}
}
