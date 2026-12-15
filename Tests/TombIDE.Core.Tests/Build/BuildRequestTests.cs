using TombIDE.Core.Build;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Build;

/// <summary>
/// The requests that Re-build Level and Re-build All Levels make (plan step 3.5): the <c>.prj2</c> file that a level opens, and every level of the project that is there, in the order of the list.
/// </summary>
[TestClass]
public class BuildRequestTests
{
	private FixtureWorkspace _workspace = null!;

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private (FixtureProject Fixture, Project Project) CreateProject()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle);

		return (fixture, Documents.ProjectOf(fixture));
	}

	private static ProjectLevel Find(Project project, string name)
		=> project.ListLevels().Single(level => level.Name == name);

	[TestMethod]
	public void ALevelIsBuiltFromTheFileItOpens()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		BuildRequest? request = BuildRequest.ForLevel(Find(project, "Moss Garden"));

		Assert.IsNotNull(request);
		CollectionAssert.AreEqual(new[] { fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2") }, request.Prj2Files.ToArray());
		Assert.IsNull(request.OutputFolder);
	}

	[TestMethod]
	public void ARequestKnowsTheLevelsThatItsFilesBelongTo_InTheSameOrder()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		BuildRequest all = BuildRequest.ForProject(project) ?? throw new AssertFailedException("The project has levels.");

		CollectionAssert.AreEqual(all.Prj2Files.ToArray(), all.Levels.Select(level => LevelFiles.ResolveMain(level)).ToArray());
		CollectionAssert.AreEqual(project.ListLevels().Select(static level => level.Name).ToArray(), all.Levels.Select(static level => level.Name).ToArray());

		FolderOperations.TryDeleteFolder(fixture.Absolute("Levels/Moss Garden"));

		BuildRequest left = BuildRequest.ForProject(project) ?? throw new AssertFailedException("Two levels are left.");

		Assert.AreEqual(left.Prj2Files.Count, left.Levels.Count, "A level that is left out is left out of both lists.");
		Assert.IsFalse(left.Levels.Any(static level => level.Name == "Moss Garden"));
		Assert.AreEqual("Salt Cellar", BuildRequest.ForLevel(Find(project, "Salt Cellar"))?.Levels.Single().Name);
	}

	[TestMethod]
	public void ALevelThatNamesNoFileIsBuiltFromTheOneChangedLast()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		string older = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Older.prj2"));
		string newer = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Newer.prj2"));
		string backup = Prj2Fixtures.Write(fixture.Absolute("Levels/Salt Cellar/Newest.backup.prj2"));

		File.SetLastWriteTimeUtc(fixture.Absolute("Levels/Salt Cellar/Salt Cellar.prj2"), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(older, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(newer, new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc));
		File.SetLastWriteTimeUtc(backup, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));

		BuildRequest? request = BuildRequest.ForLevel(Find(project, "Salt Cellar"));

		Assert.IsNotNull(request);
		Assert.AreEqual(newer, request.Prj2Files.Single());
	}

	[TestMethod]
	public void ALevelWhoseFileIsGoneHasNoRequest()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		File.Delete(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"));

		Assert.IsNull(BuildRequest.ForLevel(Find(project, "Moss Garden")));
	}

	[TestMethod]
	public void EveryLevelThatIsThereIsBuiltInTheOrderOfTheList_AndALevelThatIsMissingIsLeftOut()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		string[] all = [.. BuildRequest.ForProject(project)?.Prj2Files ?? []];

		Assert.AreEqual(project.ListLevels().Count, all.Length);
		CollectionAssert.AreEqual(project.ListLevels().Select(level => LevelFiles.ResolveMain(level)).ToArray(), all);

		FolderOperations.TryDeleteFolder(fixture.Absolute("Levels/Moss Garden"));

		string[] left = [.. BuildRequest.ForProject(project)?.Prj2Files ?? []];

		Assert.AreEqual(all.Length - 1, left.Length);
		Assert.IsFalse(left.Any(file => file.Contains("Moss Garden", StringComparison.Ordinal)));
	}

	[TestMethod]
	public void AProjectWithoutALevelThatIsThereHasNoRequest()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		foreach (ProjectLevel level in project.ListLevels())
			FolderOperations.TryDeleteFolder(level.Directory);

		Assert.IsNull(BuildRequest.ForProject(project));
		Assert.IsNotNull(fixture);
	}
}
