using TombIDE.Core.LevelManager;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The New Level and Import Level pages and the Script section that they share: the name rows, the validation, the summary line, the creation and the import
/// that return to the list with the new level selected, and the request to the Scripting Studio that follows the choice of the section. The real services of Core work in a temporary folder.
/// </summary>
[TestClass]
public class LevelFormPagesTests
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

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Levels, NewLevelPageViewModel Page)> OpenNewLevelAsync(string engineId = EngineIds.Trle)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var levels = (LevelManagerPageViewModel)session.CurrentPage!;

		await levels.Loaded;

		levels.List.CreateCommand.Execute(null);

		return (session, levels, (NewLevelPageViewModel)session.CurrentPage!);
	}

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Levels, ImportLevelPageViewModel Page, string Folder)> OpenImportAsync(string engineId = EngineIds.Trle, params string[] files)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var levels = (LevelManagerPageViewModel)session.CurrentPage!;

		await levels.Loaded;

		string folder = Path.Combine(Path.GetDirectoryName(session.Session.Project.Root)!, "Elsewhere", "Glass Observatory");

		_ = Directory.CreateDirectory(folder);

		string[] names = files.Length == 0 ? ["Glass Observatory.prj2"] : files;

		foreach (string name in names)
			_ = Prj2Fixtures.Write(Path.Combine(folder, name));

		session.NavigateTo(ShellPageIds.ImportLevel, Path.Combine(folder, names[0]));

		return (session, levels, (ImportLevelPageViewModel)session.CurrentPage!, folder);
	}

	[TestMethod]
	public async Task TheCreateCommandOpensTheNewLevelPageOfTheSession()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		page.List.CreateCommand.Execute(null);

		Assert.AreEqual(ShellPageIds.NewLevel, session.Navigation.Current?.PageId);
		Assert.IsInstanceOfType(session.CurrentPage, typeof(NewLevelPageViewModel));

		// The sub-page keeps the Level Manager selected in the sidebar.
		Assert.AreEqual(ShellPageIds.Levels, session.GetModeIdOfPage(ShellPageIds.NewLevel));
	}

	[TestMethod]
	public async Task ThePickedFileOpensTheImportPageAndABackupIsRefusedBeforeAnyPage()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Path.Combine(Path.GetDirectoryName(session.Session.Project.Root)!, "Elsewhere", "Glass Observatory");

		_ = Directory.CreateDirectory(folder);

		string backup = TombIDE.Core.Tests.Support.Prj2Fixtures.Write(Path.Combine(folder, "Glass Observatory.backup.prj2"));
		string file = TombIDE.Core.Tests.Support.Prj2Fixtures.Write(Path.Combine(folder, "Glass Observatory.prj2"));

		_parts.Dialogs.PickedFile = backup;

		await page.List.ImportCommand.ExecuteAsync(null);

		Assert.AreEqual(ShellPageIds.Levels, session.Navigation.Current?.PageId);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.LevelManager.Error.BackupFile");

		_parts.Dialogs.PickedFile = file;

		await page.List.ImportCommand.ExecuteAsync(null);

		Assert.AreEqual(ShellPageIds.ImportLevel, session.Navigation.Current?.PageId);
		Assert.AreEqual(file, session.Navigation.Current?.Argument);
		Assert.IsInstanceOfType(session.CurrentPage, typeof(ImportLevelPageViewModel));
	}

	[TestMethod]
	public async Task TheNewLevelPageStartsWithANameThatIsFreeAndTheDataFileNameThatFollowsIt()
	{
		(ProjectSessionViewModel session, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		Assert.AreEqual("New Level", page.LevelName);
		Assert.AreEqual("New_Level", page.DataFileName);
		Assert.AreEqual("New_Level", page.FileNameText);
		Assert.IsTrue(page.IsFileNameDerived);
		Assert.IsTrue(page.CanSubmit);
		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.Modes.Levels.Title", "TombIDE.Shell.LevelManager.New.Title" }, page.Heading.Crumbs.ToArray());
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.LevelManager.New.Summary(");
		StringAssert.Contains(page.SummaryText, Path.Combine("Levels", "New Level", "New_Level.prj2"));

		// A second visit starts with a form of its own, and with the next free name when the first was used.
		Assert.AreEqual(ShellPageIds.NewLevel, session.Navigation.Current?.PageId);
	}

	[TestMethod]
	public async Task TheNameIsCheckedAsItIsTypedAndCreateWaitsForAValidSheet()
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "moss garden";

		Assert.IsTrue(page.HasNameError, "The project has a level of that name already, whatever the case.");
		StringAssert.StartsWith(page.NameError, "TombIDE.Shell.LevelManager.Error.NameInUse");
		Assert.IsFalse(page.CanSubmit);
		Assert.IsFalse(page.CreateCommand.CanExecute(null));

		page.LevelName = "   ";

		Assert.IsFalse(page.HasNameError, "An empty name is not an error to shout about; Create waits.");
		Assert.IsFalse(page.CanSubmit);

		page.LevelName = "Temple !";

		Assert.IsFalse(page.HasNameError);
		Assert.AreEqual("Temple", page.DataFileName, "The characters that a script cannot have are removed from the name, and so from the data file name that follows it.");
		Assert.IsTrue(page.CanSubmit);

		page.LevelName = "Za\u017c\u00f3\u0142\u0107";

		StringAssert.StartsWith(page.NameError, "TombIDE.Shell.LevelManager.Error.NameNotPlainText");
		Assert.IsFalse(page.CanSubmit);
	}

	[TestMethod]
	public async Task ACustomDataFileNameIsCheckedAndTheDerivedOneIsReadOnly()
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.FileNameText = "ignored";

		Assert.AreEqual("New_Level", page.FileNameText, "The box is read only while the name is derived.");

		page.UseCustomFileName = true;

		Assert.IsFalse(page.IsFileNameDerived);
		Assert.AreEqual("New_Level", page.CustomFileName, "The custom name starts with the derived one, which the user then edits.");

		page.FileNameText = "my 1st level";

		Assert.AreEqual("my 1st level", page.DataFileName.Trim());
		Assert.IsTrue(page.CanSubmit, "The service turns the name into a variable-style name when it creates the files.");

		page.FileNameText = "\u00e9";

		Assert.IsTrue(page.HasFileNameError);
		Assert.IsFalse(page.CanSubmit);
	}

	[TestMethod]
	public async Task CreateMakesTheLevelAddsItToTheEndOfTheListSelectsItAndGoesBack()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "Root Cellars";

		await page.CreateCommand.ExecuteAsync(null);

		string folder = Path.Combine(session.Session.Project.LevelsDirectory, "Root Cellars");

		Assert.IsTrue(File.Exists(Path.Combine(folder, "Root_Cellars.prj2")), "The level file is made from the template of the engine.");
		Assert.AreEqual("Root Cellars", session.Session.Project.Document.Levels[^1].Name, "The level is at the end of the list.");
		Assert.AreEqual(ShellPageIds.Levels, session.Navigation.Current?.PageId, "The page went back to the Level Manager.");
		Assert.AreSame(levels, session.CurrentPage);
		Assert.AreEqual("Root Cellars", levels.List.SelectedRow?.Name);
		Assert.AreEqual("Root Cellars", levels.List.Items[^1].Name);
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.LevelManager.New.Status.Created(Root Cellars)");
		Assert.IsFalse(page.IsBusy);
	}

	[TestMethod]
	public async Task TheChoiceOfTheScriptSectionBecomesTheRequestToTheStudio()
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "Root Cellars";
		page.Script.AmbientSoundText = "105";
		page.Script.EnableHorizon = false;

		Assert.AreEqual(new ScriptChoice(true, 105, false), page.Script.GetChoice());

		await page.CreateCommand.ExecuteAsync(null);

		CollectionAssert.AreEqual(new[] { "register Root Cellars", "status Root Cellars" }, _scripts.Calls);
	}

	[TestMethod]
	public async Task WithTheScriptSectionOffTheStudioIsNotAsked()
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "Root Cellars";
		page.Script.Generate = false;

		Assert.IsFalse(page.Script.OptionsEnabled);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Script.DescriptionOff", page.Script.DescriptionText);

		await page.CreateCommand.ExecuteAsync(null);

		Assert.AreEqual(0, _scripts.Calls.Count);
	}

	[TestMethod]
	public async Task ALevelThatTheStudioCannotRegisterStaysAndTheUserIsTold()
	{
		_parts.Studios.Configure = studio => studio.ScriptRequests = new ThrowingScriptRequests();

		(ProjectSessionViewModel session, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "Root Cellars";

		await page.CreateCommand.ExecuteAsync(null);

		Assert.AreEqual("Root Cellars", session.Session.Project.Document.Levels[^1].Name);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.LevelManager.Script.RegisterFailed(Root Cellars");
	}

	[TestMethod]
	[DataRow(true, "ScriptIncomplete(Root Cellars")]
	[DataRow(false, "ScriptNoPlace(Root Cellars")]
	public async Task ALevelThatTheScriptsTakeOnlyInPart_OrNotAtAll_IsThereAndTheUserIsTold(bool canRegister, string message)
	{
		(ProjectSessionViewModel session, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		_scripts.CanRegister = canRegister;
		_scripts.RegisteredStatus = new LevelScriptStatus(true, false);
		page.LevelName = "Root Cellars";
		await page.CreateCommand.ExecuteAsync(null);

		Assert.AreEqual("Root Cellars", session.Session.Project.Document.Levels[^1].Name);
		StringAssert.Contains(_parts.Prompts.Errors.Single(), message);
	}

	[TestMethod]
	public async Task AFolderThatGotFilesMeanwhileStopsTheCreationWithAnErrorAndNoPageChange()
	{
		(ProjectSessionViewModel session, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.LevelName = "Root Cellars";

		string folder = Path.Combine(session.Session.Project.LevelsDirectory, "Root Cellars");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "notes.txt"), "mine");

		await page.CreateCommand.ExecuteAsync(null);

		Assert.IsTrue(page.SummaryIsError);
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.LevelManager.Error.FolderNotEmpty");
		Assert.AreEqual(ShellPageIds.NewLevel, session.Navigation.Current?.PageId);
		Assert.IsTrue(File.Exists(Path.Combine(folder, "notes.txt")), "What the user has in a folder is never removed.");
		Assert.AreEqual(3, session.Session.Project.Document.Levels.Count);
	}

	[TestMethod]
	public async Task CancelAndBackLeaveWithoutAChange()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.CancelCommand.Execute(null);

		Assert.AreSame(levels, session.CurrentPage);
		Assert.AreEqual(3, session.Session.Project.Document.Levels.Count);

		levels.List.CreateCommand.Execute(null);

		var again = (NewLevelPageViewModel)session.CurrentPage!;

		Assert.AreNotSame(page, again, "A visit starts with a form of its own.");

		again.Heading.BackCommand.Execute(null);

		Assert.AreSame(levels, session.CurrentPage);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, true, "TombIDE.Shell.LevelManager.Script.GenerateLua", 110)]
	[DataRow(EngineIds.Trle, true, "TombIDE.Shell.LevelManager.Script.GenerateClassic(Script.txt)", 110)]
	[DataRow(EngineIds.Trng, true, "TombIDE.Shell.LevelManager.Script.GenerateClassic(Script.txt)", 110)]
	[DataRow(EngineIds.Tr2x, false, "TombIDE.Shell.LevelManager.Script.GenerateGameflow(gameflow.json5)", 29)]
	public async Task TheScriptSectionFollowsTheDataOfTheEngine(string engineId, bool hasHorizon, string generateText, int defaultSound)
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync(engineId);

		Assert.AreEqual(hasHorizon, page.Script.HasHorizon);
		Assert.AreEqual(generateText, page.Script.GenerateText);
		Assert.AreEqual(defaultSound.ToString(System.Globalization.CultureInfo.InvariantCulture), page.Script.AmbientSoundText);
		Assert.IsTrue(page.Script.Generate);
		Assert.AreEqual(hasHorizon, page.Script.GetChoice().EnableHorizon);
	}

	[TestMethod]
	public async Task AnAmbientSoundThatIsNotANumberKeepsCreateOff()
	{
		(_, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		page.Script.AmbientSoundText = "loud";

		Assert.IsFalse(page.Script.IsAmbientSoundValid);
		StringAssert.Contains(page.Script.AmbientSoundError, "AmbientInvalid");
		Assert.IsFalse(page.CanSubmit);

		page.Script.Generate = false;

		Assert.IsTrue(page.CanSubmit, "The sound does not matter when the level is not added to the scripts.");
	}

	[TestMethod]
	public async Task OpenAudioShowsTheAudioFolderOfTheEngine()
	{
		(ProjectSessionViewModel session, _, NewLevelPageViewModel page) = await OpenNewLevelAsync();

		_ = Directory.CreateDirectory(Path.Combine(session.Session.Project.EngineRoot, "audio"));

		page.Script.OpenAudioFolderCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { Path.Combine(session.Session.Project.EngineRoot, "audio") }, _parts.Starter.Folders);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Script.OpenAudio(audio)", page.Script.OpenAudioText);
	}

	[TestMethod]
	public async Task TheImportPageStartsWithTheFileThatWasPickedAndItsNameAndOneFileIsImportedAsItIs()
	{
		(_, _, ImportLevelPageViewModel page, string folder) = await OpenImportAsync();

		Assert.AreEqual("Glass Observatory", page.LevelName);
		Assert.AreEqual("Glass_Observatory", page.DataFileName);
		Assert.AreEqual(Path.Combine(folder, "Glass Observatory.prj2"), page.SourceFile);
		Assert.IsTrue(page.CopySpecifiedFile);
		Assert.IsFalse(page.CopySelectedFiles);
		Assert.IsFalse(page.IsFileListEnabled);
		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.Modes.Levels.Title", "TombIDE.Shell.LevelManager.Import.Title" }, page.Heading.Crumbs.ToArray());
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.LevelManager.Import.Summary.CopyOne(1|");
	}

	[TestMethod]
	public async Task AFolderWithSeveralFilesOffersThemAndABackupCannotBeChosen()
	{
		(_, _, ImportLevelPageViewModel page, _) = await OpenImportAsync(
			EngineIds.Trle,
			"Glass Observatory.prj2",
			"Glass Observatory night.prj2",
			"Glass Observatory.backup.prj2");

		Assert.IsTrue(page.CopySelectedFiles, "A folder with several files starts with the mode that lets the user choose.");
		Assert.IsTrue(page.IsFileListEnabled);
		Assert.AreEqual(3, page.Files.Count);

		ImportFileRowViewModel backup = page.Files.Single(static file => file.IsBackup);

		Assert.IsFalse(backup.CanSelect);
		Assert.IsFalse(backup.IsSelected);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Import.BackupCannot", backup.ModifiedText);

		backup.IsSelected = true;

		Assert.IsFalse(backup.IsSelected, "A backup stays unchecked.");
		Assert.AreEqual(2, page.Files.Count(static file => file.IsSelected));

		page.DeselectAllCommand.Execute(null);

		Assert.IsFalse(page.CanSubmit, "Nothing is chosen to be copied.");

		page.SelectAllCommand.Execute(null);

		Assert.IsTrue(page.CanSubmit);
		Assert.AreEqual(2, page.Files.Count(static file => file.IsSelected));
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.LevelManager.Import.Summary.Copy(2|");
	}

	[TestMethod]
	public async Task ImportingTheSpecifiedFileCopiesItListsTheLevelAndSelectsIt()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, ImportLevelPageViewModel page, string folder) = await OpenImportAsync(EngineIds.Trle, "Glass Observatory.prj2", "Glass Observatory night.prj2");

		page.CopySpecifiedFile = true;

		await page.ImportCommand.ExecuteAsync(null);

		string target = Path.Combine(session.Session.Project.LevelsDirectory, "Glass Observatory");

		Assert.IsTrue(File.Exists(Path.Combine(target, "Glass Observatory.prj2")));
		Assert.IsFalse(File.Exists(Path.Combine(target, "Glass Observatory night.prj2")), "Only the file that was picked is copied.");
		Assert.IsTrue(File.Exists(Path.Combine(folder, "Glass Observatory.prj2")), "The source is a copy, never a move.");
		Assert.AreEqual("Glass Observatory", session.Session.Project.Document.Levels[^1].Name);
		Assert.AreSame(levels, session.CurrentPage);
		Assert.AreEqual("Glass Observatory", levels.List.SelectedRow?.Name);
		CollectionAssert.Contains(_scripts.Calls, "register Glass Observatory");
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.LevelManager.Import.Status.Imported(Glass Observatory)");
	}

	[TestMethod]
	public async Task ALevelThatTheImportRepairsIsToldInTheWordsOfTheLevelEditor()
	{
		(_, _, ImportLevelPageViewModel page, string folder) = await OpenImportAsync(EngineIds.Trle, "Glass Observatory.prj2");

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(Path.Combine(folder, "Glass Observatory.prj2"));

		await page.ImportCommand.ExecuteAsync(null);

		string message = _parts.Prompts.Information.Single();

		StringAssert.StartsWith(message, "Glass Observatory.prj2:");
		StringAssert.Contains(message, "[2, 3]");
	}

	[TestMethod]
	public async Task ImportingTheSelectedFilesCopiesOnlyThoseAndKeepingInPlaceListsAnExternalLevel()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels, ImportLevelPageViewModel page, string folder) = await OpenImportAsync(EngineIds.Trle, "Glass Observatory.prj2", "Glass Observatory night.prj2");

		page.Files.Single(static file => file.Name == "Glass Observatory night.prj2").IsSelected = false;

		await page.ImportCommand.ExecuteAsync(null);

		string target = Path.Combine(session.Session.Project.LevelsDirectory, "Glass Observatory");

		Assert.IsTrue(File.Exists(Path.Combine(target, "Glass Observatory.prj2")));
		Assert.IsFalse(File.Exists(Path.Combine(target, "Glass Observatory night.prj2")));
		Assert.IsFalse(levels.List.Items[^1].Level.IsExternal);

		// The same folder again, kept where it is: a level of its own that lists the folder of the source.
		session.NavigateTo(ShellPageIds.ImportLevel, Path.Combine(folder, "Glass Observatory.prj2"));

		var keep = (ImportLevelPageViewModel)session.CurrentPage!;

		keep.LevelName = "Glass Observatory Outside";
		keep.KeepInPlace = true;

		Assert.IsTrue(keep.UpdateGameSettings, "The game settings are updated unless the user clears the box.");
		StringAssert.StartsWith(keep.SummaryText, "TombIDE.Shell.LevelManager.Import.Summary.Keep(Glass Observatory Outside");

		await keep.ImportCommand.ExecuteAsync(null);

		LevelRowViewModel external = levels.List.Items.Single(static row => row.Name == "Glass Observatory Outside");

		Assert.IsTrue(external.Level.IsExternal);
		Assert.AreEqual(folder, external.Level.Directory);
		Assert.IsTrue(external.DisplayName.StartsWith("TombIDE.Shell.LevelManager.ExternalPrefix", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task ANameThatIsInUseAndAFolderWithFilesAreCaughtOnTheImportPageToo()
	{
		(_, _, ImportLevelPageViewModel page, _) = await OpenImportAsync();

		page.LevelName = "Salt Cellar";

		StringAssert.StartsWith(page.NameError, "TombIDE.Shell.LevelManager.Error.NameInUse");
		Assert.IsFalse(page.CanSubmit);

		page.LevelName = "Glass Observatory";

		Assert.IsTrue(page.CanSubmit);

		page.KeepInPlace = true;
		page.LevelName = "Salt Cellar 2";

		Assert.IsFalse(page.HasNameError, "The mode that keeps the folder makes no folder, so a folder name is not in the way.");
	}

	[TestMethod]
	public async Task WhileTheFilesCopyTheFormAndBackAreOffAndOnlyCancelWorks()
	{
		(ProjectSessionViewModel session, _, ImportLevelPageViewModel opened, string folder) = await OpenImportAsync();
		var importer = new BlockingImporter();
		var page = new ImportLevelPageViewModel(session, _parts.LevelServices with { Importer = importer }, opened.SourceFile);

		Task import = page.ImportCommand.ExecuteAsync(null);

		await importer.Started.Task;

		Assert.IsTrue(page.IsBusy);
		Assert.IsFalse(page.IsIdle);
		Assert.IsFalse(page.CanSubmit);
		Assert.IsFalse(page.Heading.BackCommand.CanExecute(null), "Back is disabled while the files copy.");
		Assert.AreEqual("TombIDE.Shell.LevelManager.Import.Progress(2|5)", page.ProgressText);
		Assert.AreEqual(0.4, page.Progress, 0.0001);

		page.LeavePage();

		Assert.AreEqual(ShellPageIds.ImportLevel, session.Navigation.Current?.PageId, "Leaving is refused while the files copy.");

		page.CancelOrLeave();

		await import;

		Assert.IsFalse(page.IsBusy);
		Assert.IsTrue(page.CanSubmit, "After a cancel the form is as it was.");
		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.LevelManager.Import.Status.Canceled(Glass Observatory)");
		Assert.IsTrue(File.Exists(Path.Combine(folder, "Glass Observatory.prj2")));
	}

	[TestMethod]
	[DataRow(true, true)]
	[DataRow(true, false)]
	[DataRow(false, true)]
	[DataRow(false, false)]
	public async Task AnImportThatEndsEarlyNamesTheFilesOfTheUserThatItChanged(bool isInPlace, bool isCanceled)
	{
		(ProjectSessionViewModel session, _, ImportLevelPageViewModel opened, _) = await OpenImportAsync();
		var importer = new EndingImporter(isCanceled ? new OperationCanceledException() : new IOException("Disk full."));
		var page = new ImportLevelPageViewModel(session, _parts.LevelServices with { Importer = importer }, opened.SourceFile) { KeepInPlace = isInPlace };
		string before = page.SummaryText;
		string changed = "TombIDE.Shell.Extensions.Levels.LeftChanged(" + opened.SourceFile + ")";

		await page.ImportCommand.ExecuteAsync(null);

		Assert.IsFalse(page.IsBusy);
		Assert.AreEqual(!isCanceled, page.SummaryIsError);

		if (isInPlace)
			StringAssert.EndsWith(page.SummaryText, changed);
		else
			Assert.IsFalse(page.SummaryText.Contains(changed, StringComparison.Ordinal), "The copies are removed.");

		if (isCanceled && !isInPlace)
			Assert.AreEqual(before, page.SummaryText);
	}

	// An importer that reports two of five files and then waits for the cancel.
	private sealed class BlockingImporter : ILevelImporter
	{
		public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task<LevelImportResult> ImportAsync(TombIDE.Core.Projects.Project project, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
			=> ImportAsync(() => project, request, progress, cancellationToken);

		public async Task<LevelImportResult> ImportAsync(Func<TombIDE.Core.Projects.Project> currentProject, ImportLevelRequest request, IProgress<LevelImportProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			progress?.Report(new LevelImportProgress(2, 5, "Glass Observatory.prj2"));

			Started.SetResult();

			await Task.Delay(Timeout.Infinite, cancellationToken);

			throw new InvalidOperationException("The wait ends with the cancel.");
		}
	}

	private sealed class ThrowingScriptRequests : TombIDE.Presentation.Shell.Studio.ISessionScriptRequests
	{
		public Task<TombIDE.Core.LevelManager.LevelScriptStatus> GetLevelStatusAsync(string levelName, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task<bool> RegisterLevelAsync(ScriptRegistration registration, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("The studio is not ready.");

		public Task<bool> RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task<(bool CanRename, bool CanRemove)> CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task<bool> RemoveLevelAsync(string levelName, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task AddPluginAsync(TombIDE.Core.PluginManager.PluginScriptRequest plugin, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task PluginsChangedAsync(CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public Task<bool> ChangeAsync(TombIDE.Core.Game.ScriptReferenceChange change, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");

		public bool CanOpenAt => true;

		public Task<bool> OpenAtAsync(TombIDE.Core.Game.ScriptLocation location, CancellationToken cancellationToken = default)
			=> throw new InvalidOperationException("no studio");
	}
}
