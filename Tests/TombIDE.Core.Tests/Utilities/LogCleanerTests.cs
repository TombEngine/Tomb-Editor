using System.Diagnostics;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Core.Utilities;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Utilities;

/// <summary>
/// Delete Logs and Error Dumps (plan step 6.8) on generated projects: what counts as a log comes from the engine record (the common rules for every engine, the crash files of the classic engines
/// only), a folder of logs goes whole, the state folder of the studio and the backups of an update are left alone, and everything goes into the recycle bin, an item that cannot go is left and counted.
/// </summary>
[TestClass]
public class LogCleanerTests
{
	private readonly FakeRecycler _recycler = new();

	private FixtureWorkspace _workspace = null!;

	public static IEnumerable<object[]> EngineIdRows
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private Project CreateProject(string engineId)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId);

		return Documents.ProjectOf(fixture);
	}

	private static string Write(string path, string text = "x")
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);

		File.WriteAllText(path, text);

		return path;
	}

	[TestMethod]
	[DynamicData(nameof(EngineIdRows))]
	public async Task EveryEngineHasItsLogsFoundFromItsRecordAndNothingElse(string engineId)
	{
		Project project = CreateProject(engineId);
		LogLayout layout = project.Engine.Logs;
		string root = project.EngineRoot;
		var expected = new List<string>();

		foreach (string name in layout.Files)
			expected.Add(Write(Path.Combine(root, name)));

		foreach (string glob in layout.Globs)
			expected.Add(Write(Path.Combine(root, glob.Replace("*", "sample"))));

		foreach (string glob in layout.RecursiveGlobs)
		{
			expected.Add(Write(Path.Combine(root, glob.Replace("*", "top"))));
			expected.Add(Write(Path.Combine(root, "deep", "er", glob.Replace("*", "nested"))));
		}

		string logsFolder = Path.Combine(root, layout.Folders[0]);

		_ = Write(Path.Combine(logsFolder, "today.txt"));
		_ = Write(Path.Combine(logsFolder, "old", "yesterday.log"));

		// What is not a log stays out.
		string kept = Write(Path.Combine(root, "notes.txt"));
		string keptDeep = Write(Path.Combine(root, "deep", "settings.cfg"));

		LogItems found = await new LogCleaner(_recycler).FindAsync(project);

		CollectionAssert.AreEquivalent(expected.Select(Path.GetFullPath).ToArray(), found.Files.Select(Path.GetFullPath).ToArray(), engineId);
		CollectionAssert.AreEqual(new[] { Path.GetFullPath(logsFolder) }, found.Folders.Select(Path.GetFullPath).ToArray(), "The folder of logs goes whole, and its files are not listed again.");
		Assert.AreEqual(found.Files.Count + 1, found.Count);
		Assert.IsFalse(found.Files.Contains(kept) || found.Files.Contains(keptDeep));
	}

	[TestMethod]
	public void OnlyTheClassicEnginesNameTheCrashFilesOfTheirPatchedExecutable()
	{
		string[] crash = ["DETECTED CRASH.txt", "db_patches_crash.bin", "LastExtraction.lst"];

		foreach (string engineId in new[] { EngineIds.Trle, EngineIds.Trng })
		{
			LogLayout classic = CreateProject(engineId).Engine.Logs;

			CollectionAssert.IsSubsetOf(crash, classic.Files.ToArray(), engineId);
			CollectionAssert.Contains(classic.Globs.ToArray(), "*_warm_up_log.txt");
		}

		foreach (string engineId in EngineIds.All.Where(static id => id is not (EngineIds.Trle or EngineIds.Trng)))
		{
			LogLayout other = CreateProject(engineId).Engine.Logs;

			Assert.AreEqual(0, other.Files.Count, engineId);
			Assert.AreEqual(0, other.Globs.Count, engineId);
		}
	}

	[TestMethod]
	public async Task TheStateFolderOfTheStudioAndTheBackupsOfAnUpdateAreNotLogs()
	{
		Project project = CreateProject(EngineIds.Trng);

		_ = Write(Path.Combine(project.EngineRoot, "game.log"));
		_ = Write(Path.Combine(project.EngineRoot, ".tide", "studio.log"));
		_ = Write(Path.Combine(project.EngineRoot, "_UPDATE_BACKUP", "2026", "old.log"));

		LogItems found = await new LogCleaner(_recycler).FindAsync(project);

		CollectionAssert.AreEqual(new[] { Path.Combine(project.EngineRoot, "game.log") }, found.Files.ToArray());
	}

	[TestMethod]
	public async Task AJunctionBelowTheEngineFolderIsNotFollowed()
	{
		Project project = CreateProject(EngineIds.Ten);
		string outside = Path.Combine(_workspace.Root, "Elsewhere");
		string foreign = Write(Path.Combine(outside, "foreign.log"));
		string own = Write(Path.Combine(project.EngineRoot, "own.log"));

		_ = Write(Path.Combine(outside, "logs", "x.txt"));

		if (!TryCreateJunction(Path.Combine(project.EngineRoot, "Linked"), outside) || !TryCreateJunction(Path.Combine(project.EngineRoot, "logs"), Path.Combine(outside, "logs")))
			Assert.Inconclusive("A junction could not be made here.");

		LogItems found = await new LogCleaner(_recycler).FindAsync(project);

		// The files behind a link are not the engine's (phase 6 checkpoint: the recursive pattern followed junctions out of the project).
		CollectionAssert.AreEqual(new[] { own }, found.Files.ToArray());
		Assert.AreEqual(0, found.Folders.Count, "A logs folder that is a link is left alone.");
		Assert.IsTrue(File.Exists(foreign));
	}

	private static bool TryCreateJunction(string link, string target)
	{
		using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true
		});

		process?.WaitForExit();

		return process is { ExitCode: 0 } && Directory.Exists(link);
	}

	[TestMethod]
	public async Task NothingIsFoundWhenTheEngineFolderHasNoLog()
	{
		Project project = CreateProject(EngineIds.Ten);

		LogItems found = await new LogCleaner(_recycler).FindAsync(project);

		Assert.AreEqual(0, found.Count);
	}

	[TestMethod]
	public async Task DeletingMovesFilesAndFoldersIntoTheRecycleBinAndCountsAFolderOnce()
	{
		Project project = CreateProject(EngineIds.Trng);
		string log = Write(Path.Combine(project.EngineRoot, "game.log"));
		string dump = Write(Path.Combine(project.EngineRoot, "DETECTED CRASH.txt"));
		string folder = Path.Combine(project.EngineRoot, "logs");

		_ = Write(Path.Combine(folder, "a.txt"));
		_ = Write(Path.Combine(folder, "b.txt"));

		var cleaner = new LogCleaner(_recycler);
		LogItems found = await cleaner.FindAsync(project);
		LogCleaningResult result = await cleaner.DeleteAsync(found);

		Assert.AreEqual(3, result.Removed);
		Assert.AreEqual(0, result.Failed);
		Assert.IsFalse(File.Exists(log) || File.Exists(dump) || Directory.Exists(folder));
		CollectionAssert.AreEquivalent(new[] { log, dump, folder }, _recycler.Recycled.ToArray(), "Everything went through the recycle bin, nothing was deleted for good.");
	}

	[TestMethod]
	public async Task AnItemThatCannotBeMovedIsLeftAndCountedAndTheOthersAreMoved()
	{
		Project project = CreateProject(EngineIds.Ten);
		string inUse = Write(Path.Combine(project.EngineRoot, "a.log"));
		string free = Write(Path.Combine(project.EngineRoot, "b.log"));
		var cleaner = new LogCleaner(new SelectiveRecycler(inUse));

		LogCleaningResult result = await cleaner.DeleteAsync(await cleaner.FindAsync(project));

		Assert.AreEqual(1, result.Removed);
		Assert.AreEqual(1, result.Failed);
		Assert.IsTrue(File.Exists(inUse), "The file that the game has open stays.");
		Assert.IsFalse(File.Exists(free));
	}

	[TestMethod]
	public async Task AFileThatWentAwayMeanwhileIsNotAFailure()
	{
		Project project = CreateProject(EngineIds.Ten);
		string log = Write(Path.Combine(project.EngineRoot, "a.log"));
		var cleaner = new LogCleaner(new SelectiveRecycler("nothing"));
		LogItems found = await cleaner.FindAsync(project);

		File.Delete(log);

		LogCleaningResult result = await cleaner.DeleteAsync(found);

		Assert.AreEqual(0, result.Failed);
	}

	private sealed class SelectiveRecycler(string keep) : IFolderRecycler
	{
		public void Recycle(string folder)
			=> throw new NotSupportedException();

		public void RecycleFile(string file)
		{
			if (string.Equals(file, keep, StringComparison.OrdinalIgnoreCase))
				throw new IOException("In use.");

			if (!File.Exists(file))
				throw new FileNotFoundException("Gone.", file);

			File.Delete(file);
		}
	}
}
