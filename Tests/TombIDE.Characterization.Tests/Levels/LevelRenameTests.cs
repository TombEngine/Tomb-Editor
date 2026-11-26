using TombIDE.Characterization.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.ProjectMaster.Services.Level.Rename;
using TombIDE.Shared.NewStructure;
using TombLib.Scripting.Integration;

namespace TombIDE.Characterization.Tests.Levels;

/// <summary>
/// Level rename of the legacy code: <see cref="LevelRenameService"/> renames the level (and, on request, its folder); it never touches the scripts, it only
/// reports that a script rename is needed. What the scripts must contain for that is pinned by the studio's <c>FinishingRulesTests</c>. Research item 52
/// (plan step 0.4).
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

	private readonly LevelRenameService _service = new();

	public static IEnumerable<object[]> EngineKeys
		=> s_expected.Keys.Select(static key => new object[] { key });

	[TestMethod]
	[DynamicData(nameof(EngineKeys))]
	public void TheScriptOptionDependsOnTheEngineAndOnWhatTheScriptsContain(string engineId)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(engineId);
		IGameProject project = LegacyProjects.Open(fixture);
		ILevelProject level = FindLevel(project, "Moss Garden");
		LevelRenameRule expected = s_expected[engineId];

		foreach ((string statusKey, LevelScriptStatus status) in s_statuses)
		{
			LevelRenameState state = _service.GetInitialRenameState(level, project, status);

			Assert.AreEqual(expected.ScriptRenameText, state.ScriptRenameText, statusKey);
			Assert.AreEqual(expected.States[statusKey], new RenameOptionState(state.CanRenameScript, state.ShowScriptError, state.ShowLanguageError), statusKey);
			Assert.AreEqual(state.CanRenameScript, state.ShouldRenameScript, statusKey + ": a possible script rename is on by default");
		}
	}

	[TestMethod]
	public void AnExternalLevelFolderCannotBeRenamed()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		LevelRenameState inside = _service.GetInitialRenameState(FindLevel(project, "Moss Garden"), project, s_statuses["both"]);
		LevelRenameState outside = _service.GetInitialRenameState(FindLevel(project, "Harbor Vault"), project, s_statuses["both"]);

		Assert.IsTrue(inside.CanRenameDirectory);
		Assert.IsFalse(outside.CanRenameDirectory);
		Assert.AreEqual("Can't rename external level folders", outside.DirectoryRenameText);
	}

	[TestMethod]
	public void RenamingALevelWithItsFolderMovesTheFolderAndLeavesEverythingInsideAsItWas()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);
		ILevelProject level = FindLevel(project, "Moss Garden");

		LevelRenameResult result = _service.RenameLevel(level, project, new LevelRenameOptions { NewName = "Mossy Court", RenameDirectory = true, RenameScriptEntry = true });

		Assert.IsTrue(result.Success);
		Assert.IsTrue(result.ChangesMade);
		Assert.IsTrue(result.ScriptRenameNeeded);
		Assert.AreEqual("Moss Garden", result.OldName);
		Assert.AreEqual("Mossy Court", result.NewName);

		Assert.AreEqual("Levels/Mossy Court", fixture.Relative(level.DirectoryPath));
		Assert.IsFalse(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));

		// The folder only: the .prj2 keeps its name, and the .trlvl is not rewritten until the level is saved.
		Assert.IsTrue(File.Exists(fixture.Absolute("Levels/Mossy Court/Moss Garden.prj2")));
		StringAssert.Contains(File.ReadAllText(fixture.Absolute("Levels/Mossy Court/project.trlvl")), "<Name>Moss Garden</Name>");
	}

	[TestMethod]
	public void RenamingALevelWithoutItsFolderLeavesTheFolder()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);
		ILevelProject level = FindLevel(project, "Moss Garden");

		LevelRenameResult result = _service.RenameLevel(level, project, new LevelRenameOptions { NewName = "Mossy Court", RenameDirectory = false, RenameScriptEntry = false });

		Assert.IsTrue(result.ChangesMade);
		Assert.IsFalse(result.ScriptRenameNeeded);
		Assert.AreEqual("Mossy Court", level.Name);
		Assert.AreEqual("Levels/Moss Garden", fixture.Relative(level.DirectoryPath));
	}

	[TestMethod]
	public void RenamingALevelToItsOwnNameChangesNothing()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);
		ILevelProject level = FindLevel(project, "Moss Garden");

		LevelRenameResult result = _service.RenameLevel(level, project, new LevelRenameOptions { NewName = "Moss Garden", RenameDirectory = true, RenameScriptEntry = true });

		Assert.IsTrue(result.Success);
		Assert.IsFalse(result.ChangesMade);
		Assert.IsFalse(result.ScriptRenameNeeded);
		Assert.IsTrue(Directory.Exists(fixture.Absolute("Levels/Moss Garden")));
	}

	[TestMethod]
	public void RenamingALevelsFolderToAnExistingFolderIsRefused()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);
		ILevelProject level = FindLevel(project, "Moss Garden");

		var exception = Assert.ThrowsException<ArgumentException>(()
			=> _service.RenameLevel(level, project, new LevelRenameOptions { NewName = "Salt Cellar", RenameDirectory = true }));

		Assert.AreEqual("A directory with the same name already exists in the parent directory.", exception.Message);
		Assert.AreEqual("Moss Garden", level.Name);
	}

	[TestMethod]
	[DataRow("Plain Name", "Plain Name")]
	[DataRow("  Padded  ", "Padded")]
	[DataRow("A.B,C!D", "ABCD")]
	[DataRow("Brackets [one];two=three", "Brackets onetwothree")]
	[DataRow("Colon: Question? Star*", "Colon Question Star")]
	[DataRow("Keeps_Underscores-And-Dashes", "Keeps_Underscores-And-Dashes")]
	[DataRow("...", null)]
	[DataRow("   ", null)]
	[DataRow("<>:\"|?*", null)]
	public void ALevelNameLosesTheCharactersThatPathsAndScriptsCannotHave(string input, string? expected)
	{
		Assert.AreEqual(expected, _service.ValidateName(input));
	}

	[TestMethod]
	public void ANameWithNothingLeftIsRefused()
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = workspace.CreateProject(EngineIds.Trle);
		IGameProject project = LegacyProjects.Open(fixture);

		var exception = Assert.ThrowsException<ArgumentException>(()
			=> _service.RenameLevel(FindLevel(project, "Moss Garden"), project, new LevelRenameOptions { NewName = "..." }));

		Assert.AreEqual("You must enter a valid name for the level.", exception.Message);
	}

	private static ILevelProject FindLevel(IGameProject project, string name)
		=> project.GetAllValidLevelProjects().Single(level => level.Name == name);
}
