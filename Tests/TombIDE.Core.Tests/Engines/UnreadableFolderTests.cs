using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Engines;

/// <summary>
/// The detection of a project, and the lookups of a project, never throw for a folder that cannot be listed (checkpoint review of phases 0 and 1, finding 10). The folders are
/// made unreadable with an access rule that denies listing them, so the tests need no administrator rights.
/// </summary>
[TestClass]
public class UnreadableFolderTests
{
	private static readonly EngineDetector s_engines = new(EngineCatalog.BuiltIn);
	private static readonly ProjectDetector s_projects = new(EngineCatalog.BuiltIn);

	[TestMethod]
	public void AnEngineFolderThatCannotBeListedGivesNoEngineAndNoException()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		using UnreadableFolder engineFolder = UnreadableFolder.Create(fixture.Absolute("Engine"));

		EngineDetection detection = s_engines.DetectFromFolder(fixture.Root);

		Assert.AreEqual(DetectionOutcome.NotFound, detection.Outcome);
		Assert.IsNull(detection.Engine);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.AreEqual(DetectionOutcome.NotFound, detected.Engine.Outcome);
		CollectionAssert.Contains(detected.Issues.ToArray(), DetectionIssue.EngineNotFound);
	}

	[TestMethod]
	public void AProjectFolderThatCannotBeListedIsReportedAsThatAndKeepsWhatCanBeRead()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		using UnreadableFolder root = UnreadableFolder.Create(fixture.Root);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		CollectionAssert.Contains(detected.Issues.ToArray(), DetectionIssue.FolderUnreadable);
		Assert.IsNull(ProjectStructure.Read(fixture.Root).Launcher, "The launcher is in a folder that cannot be listed");
		Assert.AreEqual(EngineIds.Trle, detected.Engine.Engine, "The engine folder below it can still be read");
	}

	[TestMethod]
	public void AScriptFolderOfATrxProjectThatCannotBeListedIsReportedAsThatNotAsAMissingMainScript()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);

		using UnreadableFolder cfg = UnreadableFolder.Create(fixture.Absolute("Engine/cfg"));

		DetectedProject detected = s_projects.Detect(fixture.Root);

		// The game folder and the gameflow file cannot be read, so the level files tell the game (.phd is the first one).
		Assert.AreEqual(EngineIds.Tr1x, detected.Engine.Engine);
		Assert.AreEqual(fixture.Absolute("Engine/cfg"), detected.ScriptDirectory);
		CollectionAssert.AreEqual(new[] { DetectionIssue.FolderUnreadable }, detected.Issues.ToArray());
	}

	[TestMethod]
	public void ATrxProjectWhoseGameFilesCannotBeListedStaysAmbiguousInsteadOfThrowing()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr2x);

		using UnreadableFolder cfg = UnreadableFolder.Create(fixture.Absolute("Engine/cfg"));
		using UnreadableFolder data = UnreadableFolder.Create(fixture.Absolute("Engine/data"));

		EngineDetection detection = s_engines.DetectFromFolder(fixture.Root);

		Assert.AreEqual(DetectionOutcome.Ambiguous, detection.Outcome);
		CollectionAssert.AreEqual(new[] { EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x }, detection.Candidates.ToArray());
	}

	[TestMethod]
	public void ACustomScriptSearchInAProjectFolderThatCannotBeListedFindsNothingAndDoesNotThrow()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle, new FixtureOptions { CustomScriptFolder = "Custom Scripts" });

		using UnreadableFolder root = UnreadableFolder.Create(fixture.Root);

		DetectedProject detected = s_projects.Detect(fixture.Root);

		Assert.IsNull(detected.ScriptDirectory);
		CollectionAssert.Contains(detected.Issues.ToArray(), DetectionIssue.FolderUnreadable);
		CollectionAssert.Contains(detected.Issues.ToArray(), DetectionIssue.ScriptFolderNotFound);
	}

	[TestMethod]
	public void AScriptFolderThatCannotBeListedHasNoMainScriptWhenTheMainScriptIsFoundByAPattern()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Tr1x);
		Project project = Documents.ProjectOf(fixture);

		Assert.IsNotNull(project.FindMainScript());

		using UnreadableFolder cfg = UnreadableFolder.Create(fixture.Absolute("Engine/cfg"));

		Assert.IsNull(project.FindMainScript());
		Assert.AreEqual(ProjectProblem.MainScriptMissing, project.FindProblem());
	}

	[TestMethod]
	public void ALevelsFolderThatCannotBeListedHasOnlyTheLevelsThatTheProjectFileLists()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		Project project = Documents.ProjectOf(fixture);

		FixtureProjects.WriteText(fixture.Root, "Levels/Unlisted/project.trlvl", "<LevelProject><Name>Unlisted</Name></LevelProject>");

		string[] listed = [.. project.Document.Levels.Select(static level => level.Name)];

		CollectionAssert.Contains(project.ListLevels().Select(static level => level.Name).ToArray(), "Unlisted");

		using UnreadableFolder levels = UnreadableFolder.Create(fixture.Absolute("Levels"));

		CollectionAssert.AreEqual(listed, project.ListLevels().Select(static level => level.Name).ToArray());
	}

	[TestMethod]
	public void ALevelFolderThatCannotBeListedIsNotALevel()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);

		FixtureProjects.WriteText(fixture.Root, "Levels/Unlisted/project.trlvl", "<LevelProject><Name>Unlisted</Name></LevelProject>");

		Project project = new(fixture.Absolute("Fixture Project.trproj"), new ProjectDocument { Name = "Fixture Project", Engine = EngineIds.Trle }, EngineCatalog.BuiltIn.Get(EngineIds.Trle));

		CollectionAssert.Contains(project.ListLevels().Select(static level => level.Name).ToArray(), "Unlisted");

		using UnreadableFolder unlisted = UnreadableFolder.Create(fixture.Absolute("Levels/Unlisted"));

		CollectionAssert.DoesNotContain(project.ListLevels().Select(static level => level.Name).ToArray(), "Unlisted");
	}
}
