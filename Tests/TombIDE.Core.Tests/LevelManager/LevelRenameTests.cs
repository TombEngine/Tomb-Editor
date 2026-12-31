using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManager;

/// <summary>
/// Renaming a level. The cases of the rename of the removed WinForms TombIDE hold through Core: the options of the page for
/// every engine (the shared <c>level-rename.json</c>), the external folder, the folder move, the refusals and the cleaning of the name.
/// </summary>
[TestClass]
public class LevelRenameTests
{
	private static readonly Dictionary<string, LevelRenameRule> s_expected = ExpectedResults.Load<Dictionary<string, LevelRenameRule>>("level-rename.json");

	private static readonly Dictionary<string, LevelScriptStatus> s_statuses = new()
	{
		["both"] = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true),
		["languageOnly"] = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: true),
		["scriptOnly"] = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: false),
		["neither"] = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false)
	};

	private readonly LevelRenamer _renamer = new();

	private FixtureWorkspace _workspace = null!;

	public static IEnumerable<object[]> EngineKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestInitialize]
	public void CreateWorkspace()
		=> _workspace = new FixtureWorkspace();

	[TestCleanup]
	public void DeleteWorkspace()
		=> _workspace.Dispose();

	private (FixtureProject Fixture, Project Project) CreateProject(string engineId = EngineIds.Trle)
	{
		FixtureProject fixture = _workspace.CreateProject(engineId);
		Project project = Documents.ProjectOf(fixture);

		new ProjectFileWriter().WriteAsync(project.FilePath, project.Document).GetAwaiter().GetResult();

		return (fixture, project);
	}

	private static ProjectLevel Find(Project project, string name)
		=> project.ListLevels().Single(level => level.Name == name);

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void TheScriptOptionDependsOnTheEngineAndOnWhatTheScriptsContain(string engineId)
	{
		(_, Project project) = CreateProject(engineId);
		ProjectLevel level = Find(project, "Moss Garden");
		LevelRenameRule expected = s_expected[engineId];

		foreach ((string statusKey, LevelScriptStatus status) in s_statuses)
		{
			LevelRenameChoices choices = LevelRenamePlanner.Initial(project, level, status);

			Assert.AreEqual(expected.ScriptRenameText, ScriptRenameText(choices.Entries), statusKey);
			Assert.AreEqual(expected.States[statusKey], new RenameOptionState(choices.CanRenameScript, choices.ShowScriptError, choices.ShowLanguageError), statusKey);
			Assert.AreEqual(choices.CanRenameScript, choices.ShouldRenameScript, statusKey + ": a possible script rename is on by default");
		}
	}

	// The page words the option after the entries that the engine keeps; the legacy page had these two texts.
	private static string ScriptRenameText(LevelRenameEntries entries)
		=> entries == LevelRenameEntries.Language ? "Rename language entry as well (Recommended)" : "Rename script entry as well (Recommended)";

	[TestMethod]
	public void AnExternalLevelFolderCannotBeRenamed()
	{
		(_, Project project) = CreateProject();

		LevelRenameChoices inside = LevelRenamePlanner.Initial(project, Find(project, "Moss Garden"), s_statuses["both"]);
		LevelRenameChoices outside = LevelRenamePlanner.Initial(project, Find(project, "Harbor Vault"), s_statuses["both"]);

		Assert.IsTrue(inside.CanRenameFolder);
		Assert.IsFalse(outside.CanRenameFolder);
		Assert.IsFalse(outside.ShouldRenameFolder);
	}

	[TestMethod]
	public async Task RenamingALevelWithItsFolderMovesTheFolderAndLeavesEverythingInsideAsItWas()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectLevel level = Find(project, "Moss Garden");

		LevelRenameResult result = await _renamer.RenameAsync(project, level, new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: true));

		Assert.IsTrue(result.ChangesMade);
		Assert.IsTrue(result.ScriptRenameNeeded);
		Assert.AreEqual("Moss Garden", result.OldName);
		Assert.AreEqual("Mossy Court", result.NewName);
		Assert.AreEqual("Levels/Mossy Court", fixture.Relative(result.Level.Directory));
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));

		// The folder only: the .prj2 keeps its name, and so does the compiled level.
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Mossy Court/Moss Garden.prj2")));
		Assert.AreEqual("Moss Garden.prj2", result.Level.StartupFile);
		StringAssert.Contains(File.ReadAllText(fixture.Absolute("Levels/Mossy Court/project.trlvl")), "<Name>Moss Garden</Name>", "The level file of an older release is left alone");

		ProjectDocument reread = new ProjectFileReader(EngineCatalog.BuiltIn).Read(project.FilePath).Document;

		Assert.AreEqual(result.Project.Document, reread);
		Assert.AreEqual(new LevelEntry("Mossy Court", "Levels/Mossy Court", "Moss Garden.prj2"), reread.Levels[0], "The level keeps its place in the list");
	}

	[TestMethod]
	public async Task RenamingALevelWithoutItsFolderLeavesTheFolder()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		LevelRenameResult result = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: false, RenameScriptEntries: false));

		Assert.IsTrue(result.ChangesMade);
		Assert.IsFalse(result.ScriptRenameNeeded);
		Assert.AreEqual("Mossy Court", result.Level.Name);
		Assert.AreEqual("Levels/Moss Garden", fixture.Relative(result.Level.Directory));
	}

	[TestMethod]
	public async Task RenamingALevelToItsOwnNameChangesNothing()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		string[] before = Scenarios.Snapshot(fixture.Root);

		LevelRenameResult result = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Moss Garden", RenameFolder: true, RenameScriptEntries: true));

		Assert.IsFalse(result.ChangesMade);
		Assert.IsFalse(result.ScriptRenameNeeded);
		Assert.AreSame(project, result.Project);
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(fixture.Root));
	}

	[TestMethod]
	public async Task ANameThatIsUnchangedWithAFolderThatHasAnotherNameRenamesTheFolderOnly()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		LevelRenameResult first = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: false, RenameScriptEntries: false));

		LevelRenameResult result = await _renamer.RenameAsync(first.Project, first.Level, new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: true));

		Assert.IsTrue(result.ChangesMade);
		Assert.IsFalse(result.ScriptRenameNeeded, "The name did not change, so there is nothing to rename in the scripts");
		Assert.AreEqual("Levels/Mossy Court", fixture.Relative(result.Level.Directory));
	}

	[TestMethod]
	public async Task RenamingALevelsFolderToAnExistingFolderIsRefused()
	{
		(_, Project project) = CreateProject();
		ProjectLevel level = Find(project, "Moss Garden");

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, level, new LevelRenameRequest("Salt Cellar", RenameFolder: true, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.FolderExists, exception.Problem);
		Assert.AreEqual("Moss Garden", Find(project, "Moss Garden").Name);
	}

	[TestMethod]
	public async Task TheFolderOfAnotherLevelIsNotTaken_AlsoWhenItIsMissing()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		LevelRenameResult pepper = await _renamer.RenameAsync(project, Find(project, "Salt Cellar"), new LevelRenameRequest("Pepper", RenameFolder: false, RenameScriptEntries: false));

		Directory.Delete(fixture.Absolute("Levels/Salt Cellar"), recursive: true);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(pepper.Project, Find(pepper.Project, "Moss Garden"), new LevelRenameRequest("Salt Cellar", RenameFolder: true, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.AlreadyListed, exception.Problem);
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Salt Cellar")));
	}

	[TestMethod]
	public async Task AFolderThatAnotherLevelIsInTooKeepsItsName()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectDocument document = project.Document with { Levels = [.. project.Document.Levels, new LevelEntry("Pepper", "Levels/Moss Garden/Inside", null)] };

		_ = Directory.CreateDirectory(fixture.Absolute("Levels/Moss Garden/Inside"));
		await new ProjectFileWriter().WriteAsync(project.FilePath, document);
		project = project.WithDocument(document);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: false)));

		Assert.AreEqual((LevelProblem.FolderShared, "Pepper"), (exception.Problem, exception.Detail));
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden/Inside")));
	}

	[TestMethod]
	public async Task ALevelCannotTakeTheNameOfAnotherLevelOfTheProject()
	{
		(_, Project project) = CreateProject();

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("salt cellar", RenameFolder: false, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.NameInUse, exception.Problem);
	}

	[TestMethod]
	public async Task TheFolderOfAnExternalLevelCannotBeRenamedButItsNameCan()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectLevel external = Find(project, "Harbor Vault");

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, external, new LevelRenameRequest("Harbor Vault Two", RenameFolder: true, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.ExternalFolder, exception.Problem);

		LevelRenameResult result = await _renamer.RenameAsync(project, external, new LevelRenameRequest("Harbor Vault Two", RenameFolder: false, RenameScriptEntries: false));

		Assert.AreEqual("Harbor Vault Two", result.Level.Name);
		Assert.IsTrue(Directory.Exists(Path.Combine(fixture.Parent, "External Levels", "Harbor Vault")));
	}

	[TestMethod]
	[DataRow("Plain Name", "Plain Name")]
	[DataRow("  Padded  ", "Padded")]
	[DataRow("A.B,C!D", "ABCD")]
	[DataRow("Brackets [one];two=three", "Brackets onetwothree")]
	[DataRow("Colon: Question? Star*", "Colon Question Star")]
	[DataRow("Keeps_Underscores-And-Dashes", "Keeps_Underscores-And-Dashes")]
	[DataRow("Temple !", "Temple")]
	[DataRow("[Vault] Gate", "Vault Gate")]
	[DataRow("...", null)]
	[DataRow("   ", null)]
	[DataRow("<>:\"|?*", null)]
	public void ALevelNameLosesTheCharactersThatPathsAndScriptsCannotHave(string input, string? expected)
	{
		Assert.AreEqual(expected, LevelNames.ValidateName(input));
		Assert.AreEqual(expected is not null, LevelRenamePlanner.CanApply(input));
	}

	[TestMethod]
	public async Task ANameWithNothingLeftIsRefused()
	{
		(_, Project project) = CreateProject();

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("...", RenameFolder: true, RenameScriptEntries: true)));

		Assert.AreEqual(LevelProblem.InvalidName, exception.Problem);
	}

	[TestMethod]
	public async Task ALevelThatTheProjectDoesNotListCannotBeRenamed()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		var unlisted = new ProjectLevel("Ghost", fixture.Absolute("Levels/Ghost"), null, IsExternal: false);

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(project, unlisted, new LevelRenameRequest("Spirit", RenameFolder: false, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.NotListed, exception.Problem);
	}

	[TestMethod]
	public async Task AFolderThatOnlyDiffersInCaseIsTheSameFolderAndIsRenamed()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		LevelRenameResult result = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("moss garden", RenameFolder: true, RenameScriptEntries: false));

		Assert.IsTrue(result.ChangesMade);
		CollectionAssert.Contains(Directory.GetDirectories(fixture.Absolute("Levels")).Select(Path.GetFileName).ToArray(), "moss garden", "The folder has the new case");
	}

	[TestMethod]
	public async Task AFolderThatIsInUseIsNotRenamedAndTheProjectStaysAsItWas()
	{
		(FixtureProject fixture, Project project) = CreateProject();

		using var held = new FileStream(fixture.Absolute("Levels/Moss Garden/Moss Garden.prj2"), FileMode.Open, FileAccess.Read, FileShare.Read);

		string text = File.ReadAllText(project.FilePath);

		try
		{
			_ = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: false));
		}
		catch (LevelOperationException exception)
		{
			Assert.AreEqual(LevelProblem.FolderLocked, exception.Problem);
			Assert.AreEqual(text, File.ReadAllText(project.FilePath));
			Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));

			return;
		}

		Assert.Inconclusive("This file system moves a folder that has an open file in it, so the failure cannot be made.");
	}

	[TestMethod]
	public async Task AProjectFileThatCannotBeWrittenMovesTheFolderBack()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		ProjectLevel level = Find(project, "Moss Garden");

		// The new project file would take the place of a folder, so it cannot be written.
		_ = Directory.CreateDirectory(fixture.Absolute("Blocker.trproj"));

		Project unwritable = project.WithFile(fixture.Absolute("Blocker.trproj"));

		LevelOperationException exception = await Assert.ThrowsExceptionAsync<LevelOperationException>(() => _renamer.RenameAsync(unwritable, level, new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: false)));

		Assert.AreEqual(LevelProblem.Failed, exception.Problem);
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")), "The folder is back where it was");
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Mossy Court")));
	}

	[TestMethod]
	public async Task ACanceledRenameMovesNothing()
	{
		(FixtureProject fixture, Project project) = CreateProject();
		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();

		await Cancellation.ExpectAsync(() => _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: true, RenameScriptEntries: false), cancellation.Token));

		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));
	}

	[TestMethod]
	public void TheChoicesFollowTheNameThatIsTyped()
	{
		(_, Project project) = CreateProject();
		ProjectLevel level = Find(project, "Moss Garden");
		LevelScriptStatus both = s_statuses["both"];

		// The name that the level has already: nothing to rename.
		LevelRenameChoices same = LevelRenamePlanner.ForText(project, level, both, "Moss Garden");

		Assert.IsFalse(same.CanRenameFolder);
		Assert.IsFalse(same.CanRenameScript);

		// A new name: both options are possible and on.
		LevelRenameChoices changed = LevelRenamePlanner.ForText(project, level, both, "Mossy Court");

		Assert.IsTrue(changed.CanRenameFolder);
		Assert.IsTrue(changed.ShouldRenameFolder);
		Assert.IsTrue(changed.CanRenameScript);
		Assert.IsTrue(changed.ShouldRenameScript);

		// A script entry that is missing blocks the script option and says why.
		LevelRenameChoices missing = LevelRenamePlanner.ForText(project, level, s_statuses["languageOnly"], "Mossy Court");

		Assert.IsTrue(missing.CanRenameFolder);
		Assert.IsFalse(missing.CanRenameScript);
		Assert.IsTrue(missing.ShowScriptError);
		Assert.IsFalse(missing.ShowLanguageError);
	}

	[TestMethod]
	public async Task TheFolderOptionIsOnlyPossibleWhenTheNameOfTheFolderWouldChange()
	{
		(_, Project project) = CreateProject();
		LevelRenameResult renamed = await _renamer.RenameAsync(project, Find(project, "Moss Garden"), new LevelRenameRequest("Mossy Court", RenameFolder: false, RenameScriptEntries: false));
		LevelScriptStatus both = s_statuses["both"];

		// The level is called Mossy Court and its folder Moss Garden: the typed name of the level changes nothing, but the folder can follow it.
		LevelRenameChoices onlyFolder = LevelRenamePlanner.ForText(renamed.Project, renamed.Level, both, "Mossy Court");

		Assert.IsTrue(onlyFolder.CanRenameFolder);
		Assert.IsFalse(onlyFolder.CanRenameScript);

		// The typed name is the name of the folder already: the name changes, the folder does not.
		LevelRenameChoices onlyName = LevelRenamePlanner.ForText(renamed.Project, renamed.Level, both, "Moss Garden");

		Assert.IsFalse(onlyName.CanRenameFolder);
		Assert.IsTrue(onlyName.CanRenameScript);
	}
}
