using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// Renaming the launcher (ported from the old Special Functions): illegal characters are left out, a name that is taken, unchanged or the engine's own is refused, and the
/// launcher stays the launcher of the project under its new name.
/// </summary>
[TestClass]
public class LauncherRenamerTests
{
	private readonly LauncherRenamer _renamer = new();

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), new ProjectDocumentWriter(EngineCatalog.BuiltIn));
	}

	[TestCleanup]
	public void Delete()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private (Project Project, FixtureProject Fixture) CreateProject(string engine = EngineIds.Trng, FixtureOptions? options = null, string name = "Rename Project")
	{
		FixtureProject fixture = _workspace.CreateProject(engine, options ?? new FixtureOptions { WithExternalLevel = false }, name);

		return (Support.Documents.ProjectOf(fixture), fixture);
	}

	[TestMethod]
	public void ANewNameIsAcceptedAndShownWithItsExtension()
	{
		(Project project, _) = CreateProject();

		LauncherNameCheck check = _renamer.Check(project, "Observatory");

		Assert.AreEqual(LauncherNameStatus.Ok, check.Status);
		Assert.IsTrue(check.IsOk);
		Assert.AreEqual("Observatory", check.Name);
		Assert.AreEqual("Observatory.exe", check.FileName);
		Assert.AreEqual("PLAY", check.CurrentName);
	}

	[TestMethod]
	public void CharactersThatAFileNameCannotHaveAreLeftOutAndTheBlanksAtItsEndsToo()
	{
		(Project project, _) = CreateProject();

		LauncherNameCheck check = _renamer.Check(project, "  My: Tomb*? \\Game/<1>|  ");

		Assert.AreEqual("My Tomb Game1", check.Name);
		Assert.AreEqual(LauncherNameStatus.Ok, check.Status);
		Assert.AreEqual("My Tomb Game1.exe", check.FileName);
	}

	[TestMethod]
	[DataRow("", LauncherNameStatus.Empty)]
	[DataRow("   ", LauncherNameStatus.Empty)]
	[DataRow("*?<>", LauncherNameStatus.Empty)]
	[DataRow("PLAY", LauncherNameStatus.Unchanged)]
	[DataRow("tomb4", LauncherNameStatus.EngineExecutable)]
	[DataRow("TOMB4", LauncherNameStatus.EngineExecutable)]
	[DataRow("CON", LauncherNameStatus.Invalid)]
	[DataRow("nul", LauncherNameStatus.Invalid)]
	[DataRow("Dots...", LauncherNameStatus.Ok)]
	public void ANameThatCannotBeUsedHasItsReason(string typed, LauncherNameStatus expected)
	{
		(Project project, _) = CreateProject();

		Assert.AreEqual(expected, _renamer.Check(project, typed).Status);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, "TombEngine")]
	[DataRow(EngineIds.Tr1x, "TRX")]
	[DataRow(EngineIds.Tr1x, "TR1X")]
	[DataRow(EngineIds.Tr2x, "TR2X")]
	[DataRow(EngineIds.Tr3x, "TRX")]
	public void TheExecutableNamesOfTheEngineAreRefused(string engine, string name)
	{
		(Project project, _) = CreateProject(engine);

		Assert.AreEqual(LauncherNameStatus.EngineExecutable, _renamer.Check(project, name).Status);
	}

	[TestMethod]
	public void ANameOfAFileOrAFolderOfTheProjectFolderIsTaken()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		File.WriteAllText(fixture.Absolute("Other.exe"), "x");

		Assert.AreEqual(LauncherNameStatus.Taken, _renamer.Check(project, "Other").Status);
		Assert.AreEqual(LauncherNameStatus.Taken, _renamer.Check(project, "Other.exe").Status, "The extension that the user typed is the extension that the launcher gets.");
		Assert.AreEqual("other", _renamer.Check(project, "other.EXE").Name);
		Assert.AreEqual(LauncherNameStatus.Ok, _renamer.Check(project, "Other 2").Status);
	}

	[TestMethod]
	public void AProjectWithoutALauncherCannotRenameIt()
	{
		(Project project, _) = CreateProject(options: new FixtureOptions { LegacyStructure = true, WithExternalLevel = false });

		Assert.AreEqual(LauncherNameStatus.NoLauncher, _renamer.Check(project, "Anything").Status);
		Assert.IsNull(_renamer.Check(project, "Anything").CurrentName);
	}

	[TestMethod]
	public async Task TheLauncherIsRenamedAndStaysTheLauncherOfTheProject()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		LauncherRenameResult result = await _renamer.RenameAsync(() => project, "Observatory");

		Assert.AreEqual(fixture.Absolute("PLAY.exe"), result.OldPath, ignoreCase: true);
		Assert.AreEqual(fixture.Absolute("Observatory.exe"), result.NewPath, ignoreCase: true);
		Assert.IsFalse(File.Exists(fixture.Absolute("PLAY.exe")));
		Assert.IsTrue(File.Exists(fixture.Absolute("Observatory.exe")));

		// The project that was made before the rename finds the launcher where it is now, by its original file name.
		Assert.AreEqual(fixture.Absolute("Observatory.exe"), project.FindProjectLauncher(), ignoreCase: true);
		Assert.AreEqual(fixture.Absolute("Observatory.exe"), project.FindLauncher(), ignoreCase: true);
		Assert.AreEqual("launch.exe", new WindowsLauncherFiles().GetOriginalFileName(project.FindProjectLauncher()!));

		GameLaunchDecision launch = new GameLauncher(new FakeGameProbe(), new FakeProgramStarter()).Evaluate(project);

		Assert.AreEqual(fixture.Absolute("Observatory.exe"), launch.LauncherPath, ignoreCase: true, "Launch Game starts the launcher under its new name.");
		Assert.AreEqual(LauncherNameStatus.Unchanged, _renamer.Check(project, "Observatory").Status);
	}

	[TestMethod]
	public async Task ACaseOnlyRenameChangesTheSpellingOfTheFile()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		_ = await _renamer.RenameAsync(() => project, "play");

		Assert.IsTrue(Directory.GetFiles(fixture.Root, "*.exe").Select(Path.GetFileName).Contains("play.exe"), "The name on the disk is the new spelling.");
		Assert.AreEqual(0, Directory.GetFiles(fixture.Root, "*renaming*").Length);
	}

	[TestMethod]
	public async Task ARefusedNameChangesNothingAndTheErrorSaysWhy()
	{
		(Project project, FixtureProject fixture) = CreateProject();
		string[] before = Support.Scenarios.Snapshot(fixture.Root);

		LauncherRenameException error = await Assert.ThrowsExceptionAsync<LauncherRenameException>(() => _renamer.RenameAsync(() => project, "tomb4"));

		Assert.AreEqual(LauncherNameStatus.EngineExecutable, error.Status);
		CollectionAssert.AreEqual(before, Support.Scenarios.Snapshot(fixture.Root));
	}

	[TestMethod]
	public async Task ALauncherThatIsRunningIsNotRenamedAndTheLauncherStaysWhereItIs()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		using (var held = new FileStream(fixture.Absolute("PLAY.exe"), FileMode.Open, FileAccess.Read, FileShare.None))
		{
			LauncherRenameException error = await Assert.ThrowsExceptionAsync<LauncherRenameException>(() => _renamer.RenameAsync(() => project, "Observatory"));

			Assert.AreEqual(LauncherNameStatus.Failed, error.Status, "The name was fine; the file system refused. A failure is not the status of a name that is fine.");
		}

		Assert.IsTrue(File.Exists(fixture.Absolute("PLAY.exe")));
		Assert.IsFalse(File.Exists(fixture.Absolute("Observatory.exe")));
	}

	[TestMethod]
	[DataRow("Observatory")]
	[DataRow("play")]
	public async Task ALauncherThatIsReadForAMomentIsRenamedWhenItIsFreeAgain(string name)
	{
		(Project project, FixtureProject fixture) = CreateProject();
		Task<LauncherRenameResult> rename;

		// The way the Game page reads the launcher for its icon, moments after a rename and so at the time of a quick Undo.
		using (var reader = new FileStream(fixture.Absolute("PLAY.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			rename = _renamer.RenameAsync(() => project, name);

			await Task.Delay(200);
		}

		LauncherRenameResult result = await rename;

		Assert.AreEqual(name + ".exe", Path.GetFileName(result.NewPath));
		CollectionAssert.Contains(Directory.GetFiles(fixture.Root, "*.exe").Select(Path.GetFileName).ToArray(), name + ".exe");
		Assert.AreEqual(0, Directory.GetFiles(fixture.Root, "*renaming*").Length);
	}

	[TestMethod]
	public async Task ARenameThatLookedAtTheProjectBeforeARenameOfItsFolderGoesToTheRenamedFolder()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Trng, new FixtureOptions { WithExternalLevel = false }, "Before Rename");
		SessionOpenResult opened = await _manager.OpenAsync(fixture.TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
		Project stale = session.Project;

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		LauncherRenameResult result = await _renamer.RenameAsync(() => session.Project, "Observatory");

		Assert.IsFalse(Directory.Exists(stale.Root), "The write did not bring the old folder back.");
		Assert.AreEqual(Path.Combine(session.Project.Root, "Observatory.exe"), result.NewPath, ignoreCase: true);
		Assert.IsTrue(File.Exists(result.NewPath));
	}

	[TestMethod]
	public async Task TheLauncherUpdateStillKnowsTheRenamedLauncherForOneOfTheIde()
	{
		(Project project, FixtureProject fixture) = CreateProject();

		_ = await _renamer.RenameAsync(() => project, "Observatory");

		var files = new WindowsLauncherFiles();

		Assert.AreEqual("launch.exe", files.GetOriginalFileName(fixture.Absolute("Observatory.exe")));
		Assert.AreEqual(fixture.Absolute("Observatory.exe"), ProjectStructure.Read(fixture.Root).Launcher, ignoreCase: true);
	}
}
