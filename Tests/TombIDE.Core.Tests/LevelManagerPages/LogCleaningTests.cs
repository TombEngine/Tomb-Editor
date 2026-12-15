using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The command Delete Logs and Error Dumps of the Level Manager (plan step 6.8): nothing found says so without a question, a question with two buttons whose default is Cancel, the recycle bin, and
/// the count in the status bar, with what could not be moved.
/// </summary>
[TestClass]
public class LogCleaningTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page)> OpenAsync(string engineId = EngineIds.Trng)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	private static string Write(string path)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);

		File.WriteAllText(path, "x");

		return path;
	}

	[TestMethod]
	public async Task WithNothingToDeleteTheStatusBarSaysSoAndNothingIsAsked()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		await page.DeleteLogsCommand.ExecuteAsync(null);

		Assert.AreEqual("TombIDE.Shell.LevelManager.Logs.None", _parts.StatusBar.Message);
		Assert.AreEqual(0, _parts.Prompts.Confirmations.Count);
	}

	[TestMethod]
	public async Task TheQuestionNamesTheCountAndCancelLeavesEveryFile()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string log = Write(Path.Combine(session.Session.Project.EngineRoot, "game.log"));
		string dump = Write(Path.Combine(session.Session.Project.EngineRoot, "DETECTED CRASH.txt"));

		_parts.Prompts.ConfirmAnswer = false;

		await page.DeleteLogsCommand.ExecuteAsync(null);

		Assert.AreEqual("TombIDE.Shell.LevelManager.Logs.Confirm(2)", _parts.Prompts.Confirmations.Single());
		Assert.IsTrue(File.Exists(log) && File.Exists(dump));
		Assert.AreEqual(0, _parts.Recycler.Recycled.Count);
	}

	[TestMethod]
	public async Task ConfirmingMovesTheLogsIntoTheRecycleBinAndReportsTheCount()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string log = Write(Path.Combine(session.Session.Project.EngineRoot, "game.log"));
		string dump = Write(Path.Combine(session.Session.Project.EngineRoot, "DETECTED CRASH.txt"));
		string kept = Write(Path.Combine(session.Session.Project.EngineRoot, "settings.cfg"));

		await page.DeleteLogsCommand.ExecuteAsync(null);

		Assert.IsFalse(File.Exists(log) || File.Exists(dump));
		Assert.IsTrue(File.Exists(kept));
		CollectionAssert.AreEquivalent(new[] { log, dump }, _parts.Recycler.Recycled.ToArray());
		Assert.AreEqual("TombIDE.Shell.LevelManager.Logs.Done(2)", _parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task AFileThatCannotBeMovedIsCountedInTheStatus()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_ = Write(Path.Combine(session.Session.Project.EngineRoot, "game.log"));

		_parts.Recycler.Fail = true;

		await page.DeleteLogsCommand.ExecuteAsync(null);

		Assert.AreEqual("TombIDE.Shell.LevelManager.Logs.DonePartly(0|1)", _parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task TheCommandIsInTheRegistryAndRunsFromTheLevelManager()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_ = Write(Path.Combine(session.Session.Project.EngineRoot, "game.log"));

		ShellCommand command = _parts.Shell.Commands.Find(ShellCommandIds.LevelDeleteLogs) ?? throw new AssertFailedException("The command is in the catalog.");

		Assert.AreEqual("Levels", command.Category);
		Assert.IsTrue(command.Command.CanExecute(null));

		await page.DeleteLogsCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Recycler.Recycled.Count);
	}
}
