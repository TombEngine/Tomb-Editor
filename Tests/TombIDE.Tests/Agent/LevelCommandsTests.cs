using Nickelony.Toolkit.Commands;
using TombIDE.Agent;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;

namespace TombIDE.Tests.Agent;

/// <summary>
/// The level commands of an agent that change the list: a rename, a move, the choice of the file of a level and a delete do what the Level Manager does through the same services, read
/// the list back, and refuse what the Rename Level dialog and the level details do not offer.
/// </summary>
[TestClass]
public class LevelCommandsTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;
	private CommandHost _host = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
		_host = new CommandHost();
		_ = _host.Register(new LevelCommands(_parts.Shell, DescribeOnlyService.For<ILevelCreator>(), DescribeOnlyService.For<ILevelImporter>(), _parts.LevelServices.Levels, _parts.LevelServices.Renamer, _parts.Text));
	}

	[TestCleanup]
	public void Delete()
	{
		_host.Dispose();
		_parts.Dispose();
	}

	[TestMethod]
	public async Task AMoveWritesTheNewOrder_AndAPositionOutsideOfTheListIsRefused()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		LevelListResult moved = Read<LevelListResult>(await RunAsync(AgentCommandIds.MoveLevel, new MoveLevelArguments("Harbor Vault", 0)));

		CollectionAssert.AreEqual(new[] { "Harbor Vault", "Moss Garden", "Salt Cellar" }, moved.Levels.Select(static level => level.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Harbor Vault", "Moss Garden", "Salt Cellar" }, session.Session.Project.Document.Levels.Select(static entry => entry.Name).ToArray());
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.MoveLevel, new MoveLevelArguments("Moss Garden", 3))).Outcome);
	}

	[TestMethod]
	public async Task ARenameTakesTheFolderAndTheScriptEntries_AsTheDialogSwitchesThemOn()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		string oldFolder = session.Session.Project.ListLevels().Single(static level => level.Name == "Moss Garden").Directory;

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true);

		LevelRenameAnswer renamed = Read<LevelRenameAnswer>(await RunAsync(AgentCommandIds.RenameLevel, new RenameLevelArguments("Moss Garden", "Fern Garden")));

		Assert.AreEqual("Moss Garden", renamed.OldName);
		Assert.AreEqual("Fern Garden", renamed.Level.Name);
		Assert.IsTrue(renamed.FolderRenamed);
		Assert.IsFalse(Directory.Exists(oldFolder));
		Assert.IsTrue(Directory.Exists(renamed.Level.Folder));
		Assert.IsTrue(renamed.ScriptEntriesRenamed);
		CollectionAssert.Contains(_scripts.Calls, "rename Moss Garden Fern Garden");

		// The folder of an external level is never renamed, a name in use is refused, and entries that the scripts lack cannot be renamed.
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.RenameLevel, new RenameLevelArguments("Harbor Vault", "Harbor Keep", RenameFolder: true))).Outcome);
		Assert.AreNotEqual(CommandRunOutcome.Completed, (await RunAsync(AgentCommandIds.RenameLevel, new RenameLevelArguments("Salt Cellar", "fern garden"))).Outcome);

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.RenameLevel, new RenameLevelArguments("Salt Cellar", "Salt Mine", RenameScriptEntries: true))).Outcome);

		LevelRenameAnswer kept = Read<LevelRenameAnswer>(await RunAsync(AgentCommandIds.RenameLevel, new RenameLevelArguments("Harbor Vault", "Harbor Keep")));

		Assert.IsFalse(kept.FolderRenamed, "The dialog does not offer the folder of an external level.");
		Assert.IsFalse(kept.ScriptEntriesRenamed, "The dialog does not offer entries that the scripts lack.");
		CollectionAssert.AreEquivalent(new[] { "Fern Garden", "Salt Cellar", "Harbor Keep" }, session.Session.Project.Document.Levels.Select(static entry => entry.Name).ToArray());
	}

	[TestMethod]
	public async Task ADeleteSendsTheFolderOfAnInternalLevelToTheRecycleBin_AndLeavesTheFilesOfAnExternalOne()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		string externalFolder = session.Session.Project.ListLevels().Single(static level => level.Name == "Harbor Vault").Directory;

		LevelDeleteResult salt = Read<LevelDeleteResult>(await RunAsync(AgentCommandIds.DeleteLevel, new LevelArguments("Salt Cellar")));

		Assert.IsTrue(salt.FolderRecycled);
		CollectionAssert.Contains(_parts.Recycler.Recycled, salt.Folder);

		LevelDeleteResult harbor = Read<LevelDeleteResult>(await RunAsync(AgentCommandIds.DeleteLevel, new LevelArguments("Harbor Vault")));

		Assert.IsFalse(harbor.FolderRecycled);
		Assert.IsTrue(Directory.Exists(externalFolder));
		CollectionAssert.AreEqual(new[] { "Moss Garden" }, session.Session.Project.Document.Levels.Select(static entry => entry.Name).ToArray());
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.DeleteLevel, new LevelArguments("Salt Cellar"))).Outcome, "The level is gone.");
	}

	[TestMethod]
	public async Task TheStartupFileOfALevelIsAPrj2FileOfItsFolder_OrNoneForTheFileWrittenLast()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		string folder = session.Session.Project.ListLevels().Single(static level => level.Name == "Salt Cellar").Directory;
		string mossFile = Path.Combine(session.Session.Project.ListLevels().Single(static level => level.Name == "Moss Garden").Directory, "Moss Garden.prj2");

		File.WriteAllText(Path.Combine(folder, "Second.prj2"), "level project");

		LevelStartupFileResult chosen = Read<LevelStartupFileResult>(await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar", " second.PRJ2 ")));

		Assert.IsTrue(chosen.Changed);
		Assert.IsNull(chosen.PreviousStartupFile);
		Assert.AreEqual("Second.prj2", chosen.Level.StartupFile, "The file is named as the folder spells it.");
		Assert.AreEqual(Path.Combine(folder, "Second.prj2"), chosen.Level.MainFile);
		Assert.AreEqual("Second.prj2", session.Session.Project.ListLevels().Single(static level => level.Name == "Salt Cellar").StartupFile, "The project of the session has the choice.");

		LevelStartupFileResult again = Read<LevelStartupFileResult>(await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar", Path.Combine(folder, "Second.prj2"))));

		Assert.IsFalse(again.Changed, "The file that the level has chosen already writes nothing.");

		LevelStartupFileResult latest = Read<LevelStartupFileResult>(await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar")));

		Assert.IsTrue(latest.Changed);
		Assert.AreEqual("Second.prj2", latest.PreviousStartupFile);
		Assert.IsNull(latest.Level.StartupFile);

		// A file that the folder lacks, a file of another level, a file that is no .prj2 file and a level that the project lacks are refused, and nothing changes.
		File.WriteAllText(Path.Combine(folder, "Notes.txt"), "notes");

		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar", "Missing.prj2"))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar", mossFile))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Salt Cellar", "Notes.txt"))).Outcome);
		Assert.AreEqual(CommandRunOutcome.InvalidArguments, (await RunAsync(AgentCommandIds.SetLevelStartupFile, new SetLevelStartupFileArguments("Nowhere", "Second.prj2"))).Outcome);
		Assert.IsNull(session.Session.Project.ListLevels().Single(static level => level.Name == "Salt Cellar").StartupFile);
	}

	[TestMethod]
	public async Task TheScriptEntryOfALevelIsRemovedThroughTheStudio_AlsoForALevelThatIsGone_AndARemovalWithoutEffectIsAFailure()
	{
		_ = await _parts.OpenAsync("Verdant Temple");

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);

		Assert.AreEqual(CommandRunOutcome.Unavailable, (await RunAsync(AgentCommandIds.RemoveLevelScript, new RemoveLevelScriptArguments("Moss Garden"))).Outcome, "There is nothing to remove.");

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true);

		CommandRunResult stuck = await RunAsync(AgentCommandIds.RemoveLevelScript, new RemoveLevelScriptArguments("moss garden"));

		Assert.AreEqual(CommandRunOutcome.Unavailable, stuck.Outcome);
		StringAssert.Contains(stuck.Message, "Nothing was removed");
		CollectionAssert.Contains(_scripts.Calls, "remove Moss Garden", "The scripts have the exact name of the level.");

		_scripts.RemovalStatus = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: true);

		LevelScriptResult removed = Read<LevelScriptResult>(await RunAsync(AgentCommandIds.RemoveLevelScript, new RemoveLevelScriptArguments("Deleted Level")));

		Assert.IsFalse(removed.ScriptEntryDefined);
		Assert.IsTrue(removed.StringDefined, "What is left is told.");
		CollectionAssert.Contains(_scripts.Calls, "remove Deleted Level");

		_scripts.Status = _scripts.RemovalStatus = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true);

		Assert.IsTrue(Read<LevelScriptResult>(await RunAsync(AgentCommandIds.RemoveLevelScript, new RemoveLevelScriptArguments("Moss Garden"))).ScriptEntryDefined, "A removal that was made is not answered as a failure, whatever the status says.");
	}

	[TestMethod]
	public async Task OneScriptEntryIsChangedAtATime()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		Func<Task<CommandRunResult>> add = () => RunAsync(AgentCommandIds.AddLevelScript, new AddLevelScriptArguments("Salt Cellar"));
		Func<Task<CommandRunResult>> remove = () => RunAsync(AgentCommandIds.RemoveLevelScript, new RemoveLevelScriptArguments("Salt Cellar"));

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);

		foreach ((Func<Task<CommandRunResult>> change, string call) in new[] { (add, "register Salt Cellar"), (remove, "remove Salt Cellar") })
		{
			var gate = new TaskCompletionSource();

			_scripts.ReadGate = gate.Task;
			_scripts.Calls.Clear();

			Task<CommandRunResult> first = change();

			Assert.IsTrue(session.HasOperation);

			Task<CommandRunResult> second = change();

			gate.SetResult();

			Assert.AreEqual(CommandRunOutcome.Completed, (await first).Outcome);
			Assert.AreEqual(CommandRunOutcome.Unavailable, (await second).Outcome);
			Assert.AreEqual(1, _scripts.Calls.Count(made => made == call));
			Assert.IsFalse(session.HasOperation);

			// The scripts have the level now, and give it back when it is removed.
			_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true);
			_scripts.RemovalStatus = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);
		}
	}

	[TestMethod]
	[DataRow("canceled")]
	[DataRow("write")]
	[DataRow("level")]
	public async Task AnImportThatEndsEarlyNamesTheFilesOfTheUserThatItChanged(string ending)
	{
		_ = await _parts.OpenAsync("Verdant Temple");

		string source = Path.Combine(_parts.Workspace.Root, "Elsewhere", "Tower.prj2");
		var importer = new EndingImporter(ending switch
		{
			"canceled" => new OperationCanceledException(),
			"write" => new IOException("Disk full."),
			_ => new LevelOperationException(LevelProblem.NameInUse, "Tower", "The name is taken.")
		});

		using var host = new CommandHost();

		_ = host.Register(new LevelCommands(_parts.Shell, DescribeOnlyService.For<ILevelCreator>(), importer, _parts.LevelServices.Levels, _parts.LevelServices.Renamer, _parts.Text));

		CommandRunResult kept = await host.RunAsync(CommandRunRequest.Create(AgentCommandIds.ImportLevel, new ImportLevelArguments(source, Mode: LevelImportMode.KeepInPlace, UpdateGameSettings: true)));
		CommandRunResult copied = await host.RunAsync(CommandRunRequest.Create(AgentCommandIds.ImportLevel, new ImportLevelArguments(source, Mode: LevelImportMode.CopySpecifiedFile)));

		Assert.AreEqual(CommandRunOutcome.Unavailable, kept.Outcome);
		StringAssert.EndsWith(kept.Message, "TombIDE.Shell.Extensions.Levels.LeftChanged(" + source + ")");
		Assert.IsFalse(copied.Message?.Contains("LeftChanged", StringComparison.Ordinal) ?? false, "The copies are removed.");
	}

	private Task<CommandRunResult> RunAsync<TArguments>(string id, TArguments arguments)
		=> _host.RunAsync(CommandRunRequest.Create(id, arguments));

	private static T Read<T>(CommandRunResult result)
		=> result.ReadValue<T>() ?? throw new AssertFailedException(result.Outcome + ": " + result.Message);
}
