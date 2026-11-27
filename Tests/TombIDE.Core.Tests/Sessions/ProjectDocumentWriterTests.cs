using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Sessions;

/// <summary>
/// The write gate of the project files (plan step 4.4): changes are applied to the file as it is when they have their turn, so concurrent operations cannot take back each
/// other's changes, and the services that write the project file all go through it.
/// </summary>
[TestClass]
public class ProjectDocumentWriterTests
{
	private readonly ProjectFileReader _reader = new(EngineCatalog.BuiltIn);

	private FixtureWorkspace _workspace = null!;
	private ProjectDocumentWriter _writer = null!;

	[TestInitialize]
	public void CreateWorkspace()
	{
		_workspace = new FixtureWorkspace();
		_writer = new ProjectDocumentWriter(EngineCatalog.BuiltIn);
	}

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private Project CreateProject(string engineId = EngineIds.Trle, string name = FixtureProjects.DefaultName)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId, name: name);
		Project project = Documents.ProjectOf(fixture);

		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return project;
	}

	private string[] LevelNamesInFile(Project project)
		=> [.. _reader.Read(project.FilePath).Document.Levels.Select(static level => level.Name)];

	private static ProjectDocument AddLevel(ProjectDocument document, string name)
		=> document with { Levels = [.. document.Levels, new LevelEntry(name, "Levels/" + name, null)] };

	[TestMethod]
	public async Task AChangeIsAppliedToTheFileAndTheResultIsWritten()
	{
		Project project = CreateProject();

		ProjectDocument written = await _writer.UpdateAsync(project, document => document with { Name = "Renamed" });

		Assert.AreEqual("Renamed", written.Name);
		Assert.AreEqual("Renamed", _reader.Read(project.FilePath).Document.Name);
	}

	[TestMethod]
	public async Task ConcurrentChangesFromTheSameStaleProjectAreAllKept()
	{
		Project stale = CreateProject();
		string[] names = [.. Enumerable.Range(0, 40).Select(static index => "Parallel " + index)];

		await Task.WhenAll(names.Select(name => _writer.UpdateAsync(stale, document => AddLevel(document, name))));

		string[] inFile = LevelNamesInFile(stale);

		Assert.AreEqual(stale.Document.Levels.Count + names.Length, inFile.Length);
		CollectionAssert.IsSubsetOf(names, inFile);
	}

	[TestMethod]
	public async Task TwoLevelCreationsFromOneStaleProjectBothSurviveThroughOneSharedGate()
	{
		// The phase 3 checkpoint finding: each service wrote a whole document made from its own copy of the project, so the second write took the first level back.
		Project stale = CreateProject();
		var creator = new LevelCreator(_writer);

		Task<LevelCreationResult> first = creator.CreateAsync(stale, new NewLevelRequest { Name = "Gate One", DataFileName = "gate_one" });
		Task<LevelCreationResult> second = creator.CreateAsync(stale, new NewLevelRequest { Name = "Gate Two", DataFileName = "gate_two" });

		_ = await Task.WhenAll(first, second);

		string[] inFile = LevelNamesInFile(stale);

		CollectionAssert.IsSubsetOf(new[] { "Gate One", "Gate Two" }, inFile);
		Assert.AreEqual(stale.Document.Levels.Count + 2, inFile.Length);
	}

	[TestMethod]
	public async Task TwoCreationsOfOneNameListItOnceAndTheLoserRemovesItsFolder()
	{
		Project stale = CreateProject();
		var creator = new LevelCreator(_writer);
		var request = new NewLevelRequest { Name = "Same Name", DataFileName = "same_name" };

		Task<LevelCreationResult>[] attempts = [creator.CreateAsync(stale, request), creator.CreateAsync(stale, request)];
		var outcomes = new List<Exception?>();

		foreach (Task<LevelCreationResult> attempt in attempts)
		{
			try
			{
				_ = await attempt;
				outcomes.Add(null);
			}
			catch (LevelOperationException exception)
			{
				outcomes.Add(exception);
			}
		}

		Assert.AreEqual(1, outcomes.Count(static outcome => outcome is null), "One of the two creations wins.");
		Assert.AreEqual(1, LevelNamesInFile(stale).Count(static name => name == "Same Name"));
		Assert.IsTrue(Directory.Exists(Path.Combine(stale.LevelsDirectory, "Same Name")), "The folder of the winner is there.");
	}

	[TestMethod]
	public async Task AChangeThatLeavesTheDocumentAsItIsWritesNothingAndRaisesNothing()
	{
		Project project = CreateProject();
		DateTime before = File.GetLastWriteTimeUtc(project.FilePath);
		int raised = 0;

		_writer.DocumentChanged += (_, _) => raised++;

		await Task.Delay(30);

		_ = await _writer.UpdateAsync(project, static document => document with { });

		Assert.AreEqual(before, File.GetLastWriteTimeUtc(project.FilePath));
		Assert.AreEqual(0, raised);
	}

	[TestMethod]
	public async Task AWriteRaisesTheChangeWithTheDocumentOfTheFile()
	{
		Project project = CreateProject();
		var received = new List<ProjectDocumentChangedEventArgs>();

		_writer.DocumentChanged += (_, e) => received.Add(e);

		_ = await _writer.UpdateAsync(project, document => AddLevel(document, "Announced"));

		Assert.AreEqual(1, received.Count);
		Assert.AreEqual(project.FilePath, received[0].ProjectFile);
		CollectionAssert.Contains(received[0].Document.Levels.Select(static level => level.Name).ToArray(), "Announced");
	}

	[TestMethod]
	public async Task AChangeThatThrowsWritesNothing()
	{
		Project project = CreateProject();
		string before = File.ReadAllText(project.FilePath);

		await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => _writer.UpdateAsync(project, static _ => throw new InvalidOperationException("no")));

		Assert.AreEqual(before, File.ReadAllText(project.FilePath));

		// The turn is given back: the next change runs.
		_ = await _writer.UpdateAsync(project, document => document with { Name = "After" });
		Assert.AreEqual("After", _reader.Read(project.FilePath).Document.Name);
	}

	[TestMethod]
	public async Task AnExclusiveOperationHasTheFileToItselfAndSeesTheLatestDocument()
	{
		Project stale = CreateProject();
		var entered = new TaskCompletionSource();
		var release = new TaskCompletionSource();
		var order = new List<string>();

		_ = await _writer.UpdateAsync(stale, document => AddLevel(document, "Before Exclusive"));

		Task<string[]> exclusive = _writer.RunExclusiveAsync(
			stale,
			async fresh =>
			{
				order.Add("exclusive start");
				entered.SetResult();
				await release.Task;
				order.Add("exclusive end");

				return fresh.Document.Levels.Select(static level => level.Name).ToArray();
			});

		await entered.Task;

		Task<ProjectDocument> update = _writer.UpdateAsync(stale, document =>
		{
			order.Add("update");

			return AddLevel(document, "After Exclusive");
		});

		await Task.Delay(100);

		Assert.IsFalse(update.IsCompleted, "The update waits for the exclusive operation.");

		release.SetResult();

		string[] seen = await exclusive;

		_ = await update;

		CollectionAssert.Contains(seen, "Before Exclusive", "The operation got the document that the file held, not the stale project.");
		CollectionAssert.AreEqual(new[] { "exclusive start", "exclusive end", "update" }, order);
	}

	[TestMethod]
	public async Task TheChangesOfOtherProjectsDoNotWait()
	{
		Project first = CreateProject();
		Project second = CreateProject(EngineIds.Ten, "Second Project");
		var entered = new TaskCompletionSource();
		var release = new TaskCompletionSource();

		Task<int> holding = _writer.RunExclusiveAsync(first, async _ =>
		{
			entered.SetResult();
			await release.Task;

			return 0;
		});

		await entered.Task;

		Task<ProjectDocument> other = _writer.UpdateAsync(second, document => document with { Name = "Other" });

		Assert.IsTrue(await Task.WhenAny(other, Task.Delay(TimeSpan.FromSeconds(10))) == other, "Another project has its own turn.");

		release.SetResult();
		_ = await holding;
	}

	[TestMethod]
	public async Task AWaitForTheTurnCanBeCanceled()
	{
		Project project = CreateProject();
		var entered = new TaskCompletionSource();
		var release = new TaskCompletionSource();

		Task<int> holding = _writer.RunExclusiveAsync(project, async _ =>
		{
			entered.SetResult();
			await release.Task;

			return 0;
		});

		await entered.Task;

		using var cancellation = new CancellationTokenSource(50);

		await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => _writer.UpdateAsync(project, static document => document, cancellation.Token));

		release.SetResult();
		_ = await holding;
	}

	[TestMethod]
	public async Task AFileThatIsNotThereIsWrittenFromTheProjectThatTheCallerHolds()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle);
		Project project = Documents.ProjectOf(fixture);

		Assert.IsFalse(File.Exists(project.FilePath));

		_ = await _writer.UpdateAsync(project, document => document with { Name = "Created" });

		Assert.AreEqual("Created", _reader.Read(project.FilePath).Document.Name);
	}

	[TestMethod]
	public async Task EveryServiceThatWritesTheProjectFileKeepsTheChangesOfTheOthers()
	{
		// The creator, the list service and the level renamer share one gate: a project that each of them holds in an old state still works on the file as it is.
		Project stale = CreateProject();
		var creator = new LevelCreator(_writer);
		var list = new LevelListService(new FakeRecycler(), _writer);
		var renamer = new LevelRenamer(_writer);

		_ = await creator.CreateAsync(stale, new NewLevelRequest { Name = "Written By Creator", DataFileName = "written_by_creator" });

		// Every call below gets the project as it was before the level existed.
		ProjectLevel first = stale.ListLevels()[0];

		_ = await list.MoveAsync(stale, stale.ListLevels()[1], 0);
		_ = await renamer.RenameAsync(stale, first, new LevelRenameRequest("Renamed First", RenameFolder: false, RenameScriptEntries: false));

		string[] inFile = LevelNamesInFile(stale);

		CollectionAssert.Contains(inFile, "Written By Creator");
		CollectionAssert.Contains(inFile, "Renamed First");
		Assert.AreEqual(stale.Document.Levels.Count + 1, inFile.Length);
	}

	private sealed class FakeRecycler : IFolderRecycler
	{
		public void Recycle(string folder)
			=> Directory.Delete(folder, recursive: true);

		public void RecycleFile(string file)
			=> File.Delete(file);
	}
}
