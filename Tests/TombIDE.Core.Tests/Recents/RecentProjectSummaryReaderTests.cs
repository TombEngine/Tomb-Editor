using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Recents;

/// <summary>
/// What a list of projects reads from a project file that is not open (plan step 4.2a): the name and the engine, with nothing written.
/// </summary>
[TestClass]
public class RecentProjectSummaryReaderTests
{
	private FixtureWorkspace _workspace = null!;
	private RecentProjectSummaryReader _reader = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_reader = new RecentProjectSummaryReader(EngineCatalog.BuiltIn);
	}

	[TestCleanup]
	public void Delete()
		=> _workspace.Dispose();

	[TestMethod]
	public void AProjectFileOfTheOldXmlFormatIsReadWithoutBeingMigrated()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trng, name: "Sunken Archive");
		string before = File.ReadAllText(fixture.TrprojPath);

		RecentProjectSummary summary = _reader.Read(fixture.TrprojPath);

		Assert.AreEqual("Sunken Archive", summary.Name);
		Assert.AreEqual(EngineIds.Trng, summary.EngineId);
		Assert.AreEqual("TRNG", summary.EngineName);
		Assert.AreEqual(EngineCatalog.BuiltIn.Get(EngineIds.Trng).LevelBadge, summary.LevelBadge);
		Assert.AreEqual(before, File.ReadAllText(fixture.TrprojPath), "Reading a summary writes nothing.");
		Assert.AreEqual(1, Directory.EnumerateFiles(fixture.Root, "*.trproj*").Count(), "No backup and no new project file.");
	}

	[TestMethod]
	public async Task AMigratedProjectFileIsReadToo()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");
		ProjectOpenResult opened = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);

		RecentProjectSummary summary = _reader.Read(opened.Project?.FilePath ?? throw new AssertFailedException("Not opened."));

		Assert.AreEqual("Verdant Temple", summary.Name);
		Assert.AreEqual(EngineIds.Ten, summary.EngineId);
	}

	[TestMethod]
	public void TheSummaryNamesTheFileWhoseIconTheListShows()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trng, name: "Sunken Archive");

		RecentProjectSummary summary = _reader.Read(fixture.TrprojPath);

		Assert.AreEqual(fixture.Absolute("PLAY.exe"), summary.LauncherPath, "The launcher of the project.");
		Assert.IsFalse(summary.IsLegacyStructure);
	}

	[TestMethod]
	public void AProjectWithNoLauncherShowsTheIconOfTheEngineAndHasTheLegacyStructure()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trle, new FixtureOptions { LegacyStructure = true }, "Old Layout");

		RecentProjectSummary summary = _reader.Read(fixture.TrprojPath);

		Assert.IsTrue(summary.IsLegacyStructure);
		Assert.AreEqual(fixture.Absolute(fixture.ExecutablePath), summary.LauncherPath, "No launcher: the executable of the engine.");
	}

	[TestMethod]
	public void AFileThatCannotBeReadGivesTheNameOfTheFile()
	{
		string path = _workspace.PathOf("Broken Project.trproj");

		File.WriteAllText(path, "this is not a project");

		RecentProjectSummary summary = _reader.Read(path);

		Assert.AreEqual("Broken Project", summary.Name);
		Assert.IsNull(summary.EngineId);
		Assert.IsNull(summary.LevelBadge);
	}

	[TestMethod]
	public void AFileThatIsGoneGivesTheNameOfTheFile()
	{
		RecentProjectSummary summary = _reader.Read(_workspace.PathOf("Gone Project.trproj"));

		Assert.AreEqual("Gone Project", summary.Name);
		Assert.IsNull(summary.EngineName);
	}

	[TestMethod]
	public void EveryEngineHasABadge()
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines)
			Assert.IsTrue(engine.LevelBadge.EndsWith("_LVL", StringComparison.Ordinal), engine.Id + " " + engine.LevelBadge);
	}
}
