using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The Rename Level dialog and its flow: the options that the engine and the scripts allow, the live previews, the validation, the rename
/// through the project of the session, and the request to the studio for the entries of the scripts.
/// </summary>
[TestClass]
public class LevelRenameTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page)> OpenAsync(string engineId = EngineIds.Trle)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	private static LevelRowViewModel Row(LevelManagerPageViewModel page, string name)
		=> page.List.Items.Single(row => row.Name == name);

	[TestMethod]
	public async Task RenameLevelIsAnswerableOnceThePageHasItsFlow()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		Assert.IsNotNull(page.List.RenameLevelAsync);

		page.List.SelectedRow = Row(page, "Moss Garden");

		Assert.IsTrue(page.List.RenameCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task TheDialogOpensWithTheNameOfTheLevelAndBothOptionsOn()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = Row(page, "Moss Garden");

		await page.List.RenameCommand.ExecuteAsync(null);

		LevelRenameDialogViewModel dialog = _parts.Dialogs.LevelRenameDialogs.Single();

		Assert.AreEqual("TombIDE.Shell.Rename.Level.Title", dialog.Title);
		Assert.AreEqual("Moss Garden", dialog.Name);
		Assert.IsFalse(dialog.CanAccept, "Nothing would change.");
		Assert.AreEqual("TombIDE.Shell.Rename.Level.Help", dialog.Line);
		Assert.IsTrue(dialog.RenameFolder);
		Assert.AreEqual(2, dialog.Sections.Count);
		Assert.AreEqual("status Moss Garden", _scripts.Calls.Single(), "The dialog asks the studio what the scripts hold about the level.");
	}

	[TestMethod]
	public async Task AnExternalLevelCannotRenameItsFolderAndTheDialogSaysWhy()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = Row(page, "Harbor Vault");

		await page.List.RenameCommand.ExecuteAsync(null);

		RenameOptionViewModel folder = _parts.Dialogs.LevelRenameDialogs.Single().Sections[0].Options.Single();

		Assert.IsTrue(folder.IsUnavailable);
		Assert.IsFalse(folder.IsChecked);
		Assert.AreEqual("TombIDE.Shell.Rename.Level.FolderExternal", folder.UnavailableReason);
	}

	[TestMethod]
	public async Task TheScriptOptionFollowsTheEntriesThatTheEngineKeeps()
	{
		(_, LevelManagerPageViewModel classic) = await OpenAsync(EngineIds.Trle);

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: true, StringDefined: true);
		classic.List.SelectedRow = Row(classic, "Moss Garden");

		await classic.List.RenameCommand.ExecuteAsync(null);

		LevelRenameDialogViewModel both = _parts.Dialogs.LevelRenameDialogs.Single();
		RenameOptionViewModel option = both.Sections[1].Options.Single();

		Assert.AreEqual("TombIDE.Shell.Rename.Level.ScriptOption.Both", option.Label);
		Assert.IsTrue(option.IsChecked);

		both.Name = "Moss Terrace";

		StringAssert.Contains(option.Preview, "TombIDE.Shell.Rename.Level.ScriptPreview(Moss Garden|Moss Terrace)");
		StringAssert.Contains(option.Preview, "TombIDE.Shell.Rename.Level.LanguagePreview(Moss Garden|Moss Terrace)");
	}

	[TestMethod]
	public async Task AnEngineThatKeepsOnlyTheLanguageEntryOffersOnlyThat()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync(EngineIds.Ten);

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: true);
		page.List.SelectedRow = Row(page, "Moss Garden");

		await page.List.RenameCommand.ExecuteAsync(null);

		RenameOptionViewModel option = _parts.Dialogs.LevelRenameDialogs.Single().Sections[1].Options.Single();

		Assert.AreEqual("TombIDE.Shell.Rename.Level.ScriptOption.Language", option.Label);
		Assert.IsTrue(option.IsChecked, "The language entry is there, and it is the only one that this engine keeps.");
		Assert.IsFalse(option.Preview.Contains("ScriptPreview", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task AMissingEntryDisablesTheScriptOptionWithTheReasonUnderIt()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync(EngineIds.Ten);

		_scripts.Status = new LevelScriptStatus(ScriptEntryDefined: false, StringDefined: false);
		page.List.SelectedRow = Row(page, "Moss Garden");

		await page.List.RenameCommand.ExecuteAsync(null);

		RenameOptionViewModel option = _parts.Dialogs.LevelRenameDialogs.Single().Sections[1].Options.Single();

		Assert.IsTrue(option.IsUnavailable);
		Assert.IsFalse(option.IsChecked);
		Assert.AreEqual("TombIDE.Shell.Rename.Level.LanguageMissing(Moss Garden)", option.UnavailableReason);
	}

	[TestMethod]
	public async Task TheDialogValidatesTheNameAsItIsTyped()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = Row(page, "Moss Garden");

		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "  ;[]  ";

			Assert.IsTrue(dialog.HasError, "Nothing is left of a name of characters that a script cannot hold.");
			Assert.AreEqual("TombIDE.Shell.Rename.Level.ErrorEmpty", dialog.Line);
			Assert.IsFalse(dialog.CanAccept);

			dialog.Name = "salt cellar";

			Assert.AreEqual("TombIDE.Shell.Rename.Level.ErrorNameInUse(salt cellar)", dialog.Line);
			Assert.IsFalse(dialog.CanAccept);

			dialog.Name = "Moss Garden!";

			Assert.IsFalse(dialog.HasError);
			Assert.IsFalse(dialog.CanAccept, "A name that is the same after the characters are removed changes nothing.");

			dialog.Name = "Moss Terrace";

			Assert.IsFalse(dialog.HasError);
			Assert.IsTrue(dialog.CanAccept);

			return false;
		};

		await page.List.RenameCommand.ExecuteAsync(null);
	}

	[TestMethod]
	public async Task AFolderThatExistsRefusesTheNameWhileTheFolderOptionIsOn()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_ = Directory.CreateDirectory(Path.Combine(session.Session.Project.LevelsDirectory, "Taken Folder"));

		page.List.SelectedRow = Row(page, "Moss Garden");

		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Taken Folder";

			Assert.IsTrue(dialog.HasError);
			StringAssert.StartsWith(dialog.Line, "TombIDE.Shell.Rename.Level.ErrorFolderExists(Taken Folder|");

			dialog.Sections[0].Options.Single().IsChecked = false;

			Assert.IsFalse(dialog.HasError, "Without the folder the name is free.");
			Assert.IsTrue(dialog.CanAccept);

			return false;
		};

		await page.List.RenameCommand.ExecuteAsync(null);
	}

	[TestMethod]
	public async Task TheFolderPreviewShowsTheTargetAsItFollowsTheName()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = Row(page, "Moss Garden");

		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			RenameOptionViewModel folder = dialog.Sections[0].Options.Single();

			StringAssert.StartsWith(folder.Preview, "TombIDE.Shell.Rename.Level.FolderKept(");

			dialog.Name = "Moss Terrace";

			Assert.AreEqual("TombIDE.Shell.Rename.Level.FolderPreview(" + Path.Combine("Levels", "Moss Garden") + "|" + Path.Combine("Levels", "Moss Terrace") + ")", folder.Preview);
			Assert.AreEqual("TombIDE.Shell.Rename.Level.FileLine(Moss Garden)", dialog.Sections[0].Lines.Single().Text);

			return false;
		};

		await page.List.RenameCommand.ExecuteAsync(null);
	}

	[TestMethod]
	public async Task ALevelThatTheScriptsCannotRename_HasTheNewName_AndTheUserIsTold()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_scripts.Status = new LevelScriptStatus(true, true);
		_scripts.CanRename = false;
		page.List.SelectedRow = Row(page, "Moss Garden");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Moss Terrace";

			return true;
		};

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.AreEqual("Moss Terrace", page.List.SelectedRow?.Name);
		StringAssert.Contains(_parts.Prompts.Errors.Single(), "ScriptNoPlace(Moss Garden");
	}

	[TestMethod]
	public async Task RenamingRenamesTheFolderAndTheProjectEntryAndSelectsTheLevel()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string oldFolder = Row(page, "Moss Garden").Level.Directory;

		_scripts.Status = new LevelScriptStatus(true, true);
		page.List.SelectedRow = Row(page, "Moss Garden");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Moss Terrace";

			return true;
		};

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.IsFalse(Directory.Exists(oldFolder));
		Assert.IsTrue(Directory.Exists(Path.Combine(session.Session.Project.LevelsDirectory, "Moss Terrace")));
		CollectionAssert.AreEqual(new[] { "Moss Terrace", "Salt Cellar", "Harbor Vault" }, session.Session.Project.Document.Levels.Select(static level => level.Name).ToArray());
		CollectionAssert.AreEqual(new[] { "Moss Terrace", "Salt Cellar", "Harbor Vault" }, page.List.Items.Select(static row => row.Name).ToArray());
		Assert.AreEqual("Moss Terrace", page.List.SelectedRow?.Name, "The renamed level stays selected.");
		CollectionAssert.Contains(_scripts.Calls, "rename Moss Garden Moss Terrace");
		Assert.AreEqual("TombIDE.Shell.Rename.Level.Done(Moss Garden|Moss Terrace)", _parts.StatusBar.Message);
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task TheScriptEntriesAreLeftAloneWhenTheUserTurnsTheOptionOff()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_scripts.Status = new LevelScriptStatus(true, true);
		page.List.SelectedRow = Row(page, "Salt Cellar");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Salt Chamber";
			dialog.Sections[1].Options.Single().IsChecked = false;

			return true;
		};

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("rename", StringComparison.Ordinal)));
		Assert.AreEqual("Salt Chamber", page.List.SelectedRow?.Name);
	}

	[TestMethod]
	public async Task OnlyTheNameChangesWhenTheFolderOptionIsOff()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Row(page, "Salt Cellar").Level.Directory;

		page.List.SelectedRow = Row(page, "Salt Cellar");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Salt Chamber";
			dialog.Sections[0].Options.Single().IsChecked = false;

			return true;
		};

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.IsTrue(Directory.Exists(folder), "The folder keeps its name.");
		Assert.AreEqual("Salt Chamber", session.Session.Project.ListLevels().Single(level => level.Directory == folder).Name);
	}

	[TestMethod]
	public async Task ACanceledDialogChangesNothing()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.SelectedRow = Row(page, "Moss Garden");

		await page.List.RenameCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Salt Cellar", "Harbor Vault" }, session.Session.Project.Document.Levels.Select(static level => level.Name).ToArray());
		Assert.IsFalse(_scripts.Calls.Any(static call => call.StartsWith("rename", StringComparison.Ordinal)));
	}

	[TestMethod]
	public async Task AFolderInUseLeavesTheLevelAsItWasAndTheUserIsTold()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Row(page, "Moss Garden").Level.Directory;

		page.List.SelectedRow = Row(page, "Moss Garden");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Moss Terrace";

			return true;
		};

		// A file that is open keeps the folder from moving, as a program that uses it does.
		using FileStream hold = OpenExclusively(Directory.EnumerateFiles(folder).First());

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		Assert.IsTrue(Directory.Exists(folder));
		Assert.AreEqual("Moss Garden", session.Session.Project.Document.Levels[0].Name);
	}

	[TestMethod]
	public async Task AStudioThatFailsLeavesTheRenamedLevelAndTheUserIsTold()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Studios.Configure = null;

		// The session already has its studio, so the failing requests are set on it.
		FakeStudio studio = _parts.Studios.Studios["Verdant Temple"];

		studio.ScriptRequests = new FailingRename();

		page.List.SelectedRow = Row(page, "Moss Garden");
		_parts.Dialogs.LevelRenameAnswer = dialog =>
		{
			dialog.Name = "Moss Terrace";

			return true;
		};

		await page.List.RenameCommand.ExecuteAsync(null);

		Assert.AreEqual("Moss Terrace", session.Session.Project.Document.Levels[0].Name, "The level is renamed all the same.");
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.Contains(_parts.Prompts.Errors[0], "TombIDE.Shell.Rename.Level.ScriptFailed(Moss Garden|Moss Terrace|");
	}

	// The list and the details read the files of a level in the background for a moment after they are selected.
	private static FileStream OpenExclusively(string file)
	{
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
			}
			catch (IOException) when (attempt < 40)
			{
				Thread.Sleep(50);
			}
		}
	}

	private sealed class FailingRename : TombIDE.Presentation.Shell.Studio.ISessionScriptRequests
	{
		public Task<LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult(new LevelScriptStatus(true, true));

		public Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("The studio is busy.");

		public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult((true, false));

		public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
			=> Task.FromResult(false);

		public Task AddPluginAsync(TombIDE.Core.PluginManager.PluginScriptRequest plugin, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
			=> Task.CompletedTask;

		public Task<bool> ChangeAsync(TombIDE.Core.Game.ScriptReferenceChange change, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);

		public bool CanOpenAt => true;

		public Task<bool> OpenAtAsync(TombIDE.Core.Game.ScriptLocation location, CancellationToken cancellationToken = default)
			=> Task.FromResult(true);
	}
}
