using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The Import Project page: what the detection found, the name and the folders, the suggested levels folder, the backup of the <c>.prj2</c> files, the
/// conversion notice for a project file of TombIDE 1.x, importing with progress and Cancel, and the opening of the project in a session.
/// </summary>
[TestClass]
public class ImportProjectTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void CreateShell()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void DeleteShell()
		=> _parts.Dispose();

	// A game folder without a project file of the current format, with real level files, the way the legacy IDE left it.
	private FixtureProject CreateGame(string engineId = EngineIds.Ten, string name = "Amber Halls", FixtureOptions? options = null)
	{
		FixtureProject fixture = _parts.Workspace.CreateProject(engineId, options ?? new FixtureOptions { WithExternalLevel = false }, name);

		File.Delete(fixture.TrprojPath);
		Prj2Fixtures.WriteRealFilesFor(fixture);

		return fixture;
	}

	private async Task<ImportProjectViewModel> OpenPageAsync(string executable)
	{
		_parts.Dialogs.PickedFile = executable;

		await _parts.Shell.ImportProjectAsync();

		var page = (ImportProjectViewModel)(_parts.Shell.StartPage.Current ?? throw new AssertFailedException("The host shows no page."));

		// The host started the page reading the folder; the test reads it once more, so that the page is ready whichever finishes last.
		await page.LoadAsync(executable);

		return page;
	}

	private static string LauncherOf(FixtureProject fixture)
		=> fixture.Absolute("PLAY.exe");

	[TestMethod]
	[DataRow(@"C:\Games\Amber Halls\PLAY.exe", @"C:\Games\Amber Halls")]
	[DataRow(@"C:\Games\Amber Halls\Engine\Bin\x64\TombEngine.exe", @"C:\Games\Amber Halls")]
	[DataRow(@"C:\Games\Amber Halls\Engine\tomb4.exe", @"C:\Games\Amber Halls")]
	[DataRow(@"C:\Games\Amber Halls\engine\TRX.exe", @"C:\Games\Amber Halls")]
	[DataRow(@"C:\Games\Old Layout\tomb4.exe", @"C:\Games\Old Layout")]
	public void TheProjectFolderIsTheOneThatHoldsTheEngineFolderOrTheFolderOfTheProgram(string executable, string expected)
		=> Assert.AreEqual(expected, ImportFolderResolver.ProjectFolderOf(executable));

	[TestMethod]
	public async Task ThePageShowsWhatTheDetectionFoundForAFolderWithoutAProjectFile()
	{
		FixtureProject game = CreateGame();
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		Assert.AreEqual(StartPageKind.ImportProject, _parts.Shell.StartPage.Kind);
		Assert.AreEqual(Path.GetFullPath(LauncherOf(game)), page.ExecutablePath);
		Assert.AreEqual(game.Root, page.ProjectFolder);
		Assert.AreEqual(LauncherOf(game), page.LauncherPath);
		Assert.AreEqual("Amber Halls", page.ProjectName, "The name of the folder.");
		StringAssert.StartsWith(page.EngineText, "Tomb Engine");
		Assert.AreEqual("TombIDE.Shell.ImportProject.Detected(" + page.EngineText + "|" + game.Root + ")", page.Heading.Detail);
		Assert.AreEqual(Path.Combine(game.Root, "Levels"), page.LevelsFolder);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Levels.Found", page.LevelsNote);
		Assert.IsFalse(page.CanChooseScript, "The script folder of the Tomb Engine is fixed.");
		Assert.IsFalse(page.HasExistingProject);
		Assert.IsNull(page.Notice);
		Assert.IsTrue(page.HasLevelFiles);
		Assert.IsTrue(page.BackupLevels, "The backup is on by default.");
		StringAssert.StartsWith(page.BackupNote, "TombIDE.Shell.ImportProject.Backup.NoteOn(");
		Assert.AreEqual("TombIDE.Shell.ImportProject.ImportButton(Tomb Engine)", page.ImportButtonText);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Summary.Create(" + Path.Combine(game.Root, "Amber Halls.trproj") + ")", page.SummaryText);
		Assert.IsTrue(page.CanImport);
		Assert.IsFalse(page.HasIssues);
	}

	[TestMethod]
	public async Task AProgramInsideTheEngineFolderFindsTheSameProjectFolder()
	{
		FixtureProject game = CreateGame();
		ImportProjectViewModel page = await OpenPageAsync(game.Absolute(game.ExecutablePath));

		Assert.AreEqual(game.Root, page.ProjectFolder);
		Assert.AreEqual(Path.GetFullPath(game.Absolute(game.ExecutablePath)), page.ExecutablePath, "The program that was picked is shown as it is.");
	}

	[TestMethod]
	public async Task AFolderWithoutALevelsFolderGetsASuggestedOneThatIsMadeOnImport()
	{
		FixtureProject game = CreateGame(EngineIds.Trle, "Old Game");

		Directory.Delete(game.Absolute("Levels"), recursive: true);

		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		Assert.AreEqual("TombIDE.Shell.ImportProject.Levels.Suggested", page.LevelsNote);
		Assert.AreEqual(Path.Combine(game.Root, "Levels"), page.LevelsFolder);
		Assert.IsFalse(page.HasLevelFiles, "There is nothing to back up.");
		Assert.AreEqual("TombIDE.Shell.ImportProject.Backup.None", page.BackupNote);
		Assert.IsFalse(page.HasIssues, "A missing levels folder is not an issue: the page suggests one.");

		await page.ImportCommand.ExecuteAsync(null);

		Assert.IsTrue(Directory.Exists(Path.Combine(game.Root, "Levels")), "The folder is made.");
		Assert.AreEqual("Old Game", _parts.Shell.ActiveSession?.Name);
	}

	[TestMethod]
	public async Task AnEngineWhoseScriptFolderIsChosenShowsItWithTheFolderThatWasFound()
	{
		FixtureProject game = CreateGame(EngineIds.Trle, "Classic Game");
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		Assert.IsTrue(page.CanChooseScript);
		Assert.AreEqual(game.Absolute(game.ScriptFolder).TrimEnd('\\', '/'), page.ScriptFolder.TrimEnd('\\', '/'));
		Assert.AreEqual("TombIDE.Shell.ImportProject.Script.Choose", page.ScriptNote);

		page.ScriptFolder = Path.Combine(game.Root, "no such folder");

		Assert.IsTrue(page.HasScriptError);
		Assert.IsFalse(page.CanImport);

		page.ScriptFolder = string.Empty;

		Assert.AreEqual("TombIDE.Shell.ImportProject.Script.Required", page.ScriptError);

		page.ScriptFolder = game.Absolute(game.ScriptFolder);

		Assert.IsFalse(page.HasScriptError);
		Assert.IsTrue(page.CanImport);
	}

	[TestMethod]
	public async Task ImportingCreatesTheProjectChangesTheGameSettingOfTheLevelsMakesTheBackupAndOpensTheProject()
	{
		FixtureProject game = CreateGame();
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));
		string levelFile = Directory.EnumerateFiles(game.Absolute("Levels"), "*.prj2", SearchOption.AllDirectories).First();
		string before = File.ReadAllText(levelFile);

		page.ProjectName = "Amber Vault";

		Assert.AreEqual("TombIDE.Shell.ImportProject.Summary.Create(" + Path.Combine(game.Root, "Amber Vault.trproj") + ")", page.SummaryText);

		await page.ImportCommand.ExecuteAsync(null);

		Assert.IsTrue(File.Exists(Path.Combine(game.Root, "Amber Vault.trproj")), "The project file is named after the project.");
		Assert.AreEqual("Amber Vault", _parts.Shell.ActiveSession?.Name, "The project is open in a session.");
		Assert.IsFalse(_parts.Shell.IsStartPageShown);
		Assert.IsTrue(Directory.Exists(Path.Combine(game.Root, "Levels_BACKUP")), "The backup of the levels folder.");
		Assert.IsTrue(Directory.EnumerateFiles(Path.Combine(game.Root, "Levels_BACKUP"), "*.prj2", SearchOption.AllDirectories).Any());
		Assert.AreEqual(1, (await _parts.Recents.LoadAsync()).Count);
		StringAssert.StartsWith(_parts.StatusBar.Message, "TombIDE.Shell.ImportProject.Status.Imported(Amber Vault|");
		Assert.IsFalse(page.IsBusy);
		Assert.IsNotNull(before);
	}

	[TestMethod]
	public async Task ALevelThatTheImportRepairsIsToldInTheWordsOfTheLevelEditor()
	{
		FixtureProject game = CreateGame();
		string levelFile = Directory.EnumerateFiles(game.Absolute("Levels"), "*.prj2", SearchOption.AllDirectories).First();

		Prj2Fixtures.AddGhostBlockOfAnOlderVersion(levelFile);

		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		await page.ImportCommand.ExecuteAsync(null);

		string message = _parts.Prompts.Information.Single();

		StringAssert.StartsWith(message, Path.GetFileName(levelFile) + ":");
		StringAssert.Contains(message, "ghost blocks on diagonal walls");
		StringAssert.Contains(message, "[2, 3]");
	}

	[TestMethod]
	public async Task WithTheBackupOptionOffNoBackupIsMade()
	{
		FixtureProject game = CreateGame();
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		page.BackupLevels = false;

		StringAssert.StartsWith(page.BackupNote, "TombIDE.Shell.ImportProject.Backup.NoteOff(");

		await page.ImportCommand.ExecuteAsync(null);

		Assert.IsFalse(Directory.Exists(Path.Combine(game.Root, "Levels_BACKUP")));
		Assert.IsNotNull(_parts.Shell.ActiveSession);
	}

	[TestMethod]
	public async Task TheNameAndTheLevelsFolderAreCheckedInline()
	{
		FixtureProject game = CreateGame();
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		page.ProjectName = "Engine";

		Assert.IsTrue(page.HasNameError);
		Assert.AreEqual("TombIDE.Shell.NewProject.Name.Reserved(Engine)", page.NameError);
		Assert.IsFalse(page.CanImport);

		page.ProjectName = string.Empty;

		Assert.IsFalse(page.CanImport, "No name.");

		page.ProjectName = "Amber Halls";

		Assert.IsTrue(page.CanImport);

		// A levels folder that holds the project folder would make every .prj2 file below it a level of this project.
		page.LevelsFolder = Path.GetDirectoryName(game.Root)!;

		Assert.AreEqual("TombIDE.Shell.ImportProject.Levels.HoldsProject", page.LevelsError);
		Assert.IsFalse(page.CanImport);

		page.LevelsFolder = "relative";

		Assert.AreEqual("TombIDE.Shell.Setup.FolderNotFull", page.LevelsError);

		string picked = game.Absolute("Levels");

		_parts.Dialogs.PickedFolder = picked;

		await page.BrowseLevelsCommand.ExecuteAsync(null);

		Assert.AreEqual(picked, page.LevelsFolder);
		Assert.IsFalse(page.HasLevelsError);
		Assert.IsTrue(page.CanImport);
	}

	[TestMethod]
	public async Task AFolderThatHasAProjectFileOfTombIde1ShowsTheConversionNoticeAndImportOpensAndConvertsIt()
	{
		FixtureProject game = _parts.Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Amber Halls");
		string legacyFile = game.TrprojPath;
		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		Assert.IsTrue(page.HasExistingProject);
		Assert.IsNotNull(page.Notice);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Notice.Title", page.Notice.Title);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Notice.Body(" + Path.GetFileName(legacyFile) + "|" + Path.GetFileName(legacyFile) + ".v1.bak) TombIDE.Shell.ImportProject.Notice.Note", page.Notice.Message);
		Assert.IsFalse(page.CanEditProject, "The form is read only: nothing is imported, the project is opened.");
		Assert.AreEqual("TombIDE.Shell.ImportProject.OpenButton(Tomb Engine)", page.ImportButtonText);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Summary.Convert(" + Path.GetFileName(legacyFile) + ")", page.SummaryText);
		Assert.IsTrue(page.CanImport);

		await page.ImportCommand.ExecuteAsync(null);

		ProjectSessionViewModel session = _parts.Shell.ActiveSession ?? throw new AssertFailedException("The project is not open.");

		Assert.AreEqual(ProjectFileFormat.Json, new ProjectFileReader(EngineCatalog.BuiltIn).Read(session.ProjectFile).Format);
		Assert.IsTrue(File.Exists(legacyFile + ".v1.bak"), "The original is kept as .trproj.v1.bak.");
		Assert.IsNotNull(session.Notice, "The dismissible notice of the session announces the conversion.");
	}

	[TestMethod]
	public async Task AFolderThatHasAProjectFileOfThisVersionIsOpenedWithoutANotice()
	{
		FixtureProject game = _parts.Workspace.CreateProject(EngineIds.Ten, new FixtureOptions { WithExternalLevel = false }, "Amber Halls");

		// Open it once so that its file is of the current format, then close it again.
		ProjectSessionViewModel first = await _parts.OpenAsync("Other Project");

		await _parts.Shell.CloseSessionAsync(first);

		var opened = await _parts.Manager.OpenAsync(game.TrprojPath);

		await _parts.Manager.CloseAsync(opened.Session!);

		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		Assert.IsTrue(page.HasExistingProject);
		Assert.IsNull(page.Notice, "Nothing is converted.");
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.ImportProject.Summary.Open(");

		await page.ImportCommand.ExecuteAsync(null);

		Assert.AreEqual("Amber Halls", _parts.Shell.ActiveSession?.Name);
	}

	[TestMethod]
	public async Task AFolderWithNoEngineShowsTheIssueAndCannotBeImported()
	{
		string folder = _parts.Workspace.PathOf("Empty Game");

		_ = Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "game.exe"), "x");

		ImportProjectViewModel page = await OpenPageAsync(Path.Combine(folder, "game.exe"));

		Assert.IsTrue(page.HasIssues);
		CollectionAssert.Contains(page.Issues.ToList(), "TombIDE.Shell.ImportProject.Issue.EngineNotFound");
		Assert.AreEqual("TombIDE.Shell.ImportProject.Engine.None", page.EngineText);
		Assert.IsFalse(page.CanImport);
	}

	[TestMethod]
	public async Task WhenTheFilesDoNotTellTheEngineTheUserChoosesIt()
	{
		var importer = new FakeImporter(AmbiguousPlan(_parts.Workspace.PathOf("Trx Game")));

		_parts.Importer = importer;

		ImportProjectViewModel page = await OpenPageAsync(_parts.Workspace.PathOf("Trx Game/TRX.exe"));

		Assert.IsTrue(page.MustChooseEngine);
		Assert.AreEqual(3, page.EngineChoices.Count);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Engine.Choose", page.EngineText);
		Assert.IsNull(page.SelectedEngine, "None is chosen for the user.");
		Assert.IsFalse(page.CanImport, "Import waits for the choice.");

		page.SelectedEngine = page.EngineChoices.Single(static choice => choice.Id == EngineIds.Tr2x);

		Assert.IsTrue(page.CanImport);
		Assert.AreEqual("TombIDE.Shell.ImportProject.ImportButton(TR2X)", page.ImportButtonText);

		await page.ImportCommand.ExecuteAsync(null);

		Assert.AreEqual(EngineIds.Tr2x, importer.Request?.Engine, "The engine that the user chose goes with the request.");
	}

	[TestMethod]
	public async Task WhileTheProjectIsImportedOnlyCancelIsLiveAndCancelStopsIt()
	{
		FixtureProject game = CreateGame();
		var importer = new FakeImporter(new ProjectImporter(EngineCatalog.BuiltIn).Plan(game.Root)) { Wait = true };

		_parts.Importer = importer;

		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));
		Task import = page.ImportCommand.ExecuteAsync(null);

		await importer.Started.Task;

		Assert.IsTrue(page.IsBusy);
		Assert.IsFalse(page.Heading.BackCommand.CanExecute(null));
		Assert.IsFalse(page.ImportCommand.CanExecute(null));
		Assert.IsFalse(_parts.Shell.NavigateBackCommand.CanExecute(null));

		importer.Progress?.Report(new ProjectImportProgress(3, 12, "x.prj2"));

		Assert.AreEqual(0.25, page.Progress, 0.0001);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Progress(3|12)", page.ProgressText);

		page.CancelCommand.Execute(null);

		await import;

		Assert.IsFalse(page.IsBusy);
		Assert.AreEqual("TombIDE.Shell.ImportProject.Status.Canceled(Amber Halls)", _parts.StatusBar.Message);
		Assert.AreEqual(0, _parts.Shell.Sessions.Count);
	}

	[TestMethod]
	public async Task AFailedImportShowsTheErrorAboveTheFooterAndKeepsTheForm()
	{
		FixtureProject game = CreateGame();
		var importer = new FakeImporter(new ProjectImporter(EngineCatalog.BuiltIn).Plan(game.Root)) { Failure = new ProjectSetupException(ProjectSetupProblem.ProjectFileExists, game.Absolute("Amber Halls.trproj"), "log") };

		_parts.Importer = importer;

		ImportProjectViewModel page = await OpenPageAsync(LauncherOf(game));

		await page.ImportCommand.ExecuteAsync(null);

		Assert.IsTrue(page.SummaryIsError);
		Assert.AreEqual("TombIDE.Shell.Setup.Error.ProjectFileExists(Amber Halls.trproj)", page.SummaryText);
		Assert.IsTrue(page.CanImport, "The user can change the name and try again.");
		Assert.AreEqual(0, _parts.Shell.Sessions.Count);
	}

	[TestMethod]
	public async Task DroppingAProgramOnTheStartPageStartsTheImport()
	{
		FixtureProject game = CreateGame();

		await _parts.StartPage.HandleDropAsync([LauncherOf(game)]);

		Assert.AreEqual(StartPageKind.ImportProject, _parts.Shell.StartPage.Kind);
		Assert.IsInstanceOfType(_parts.Shell.StartPage.Current, typeof(ImportProjectViewModel));
	}

	[TestMethod]
	public async Task ACanceledFileDialogLeavesTheStartPage()
	{
		_parts.Dialogs.PickedFile = null;

		await _parts.Shell.ImportProjectAsync();

		Assert.AreEqual(StartPageKind.Home, _parts.Shell.StartPage.Kind);
	}

	private static ProjectImportPlan AmbiguousPlan(string folder)
		=> new(
			new DetectedProject("Trx Game", folder, new EngineDetection(DetectionOutcome.Ambiguous, null, [EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x], Path.Combine(folder, "TRX.exe")), IsLegacyStructure: false, Launcher: Path.Combine(folder, "TRX.exe"), LevelsDirectory: null, ScriptDirectory: null, ScriptFolder: null, PluginsDirectory: null, Issues: [DetectionIssue.EngineAmbiguous]),
			"Trx Game",
			[EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x],
			Path.Combine(folder, "Levels"),
			LevelsFolderIsSuggested: true,
			ScriptFolder: null,
			ScriptFolderIsFixed: true,
			Prj2FileCount: 0,
			BackupFolder: null);

	private sealed class FakeImporter(ProjectImportPlan plan) : IProjectImporter
	{
		public bool Wait { get; init; }

		public Exception? Failure { get; init; }

		public ImportProjectRequest? Request { get; private set; }

		public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IProgress<ProjectImportProgress>? Progress { get; private set; }

		public ProjectImportPlan Plan(string projectFolder)
			=> plan;

		public async Task<ProjectImportResult> ImportAsync(ImportProjectRequest request, IProgress<ProjectImportProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			Request = request;
			Progress = progress;
			Started.TrySetResult();

			if (Failure is { } failure)
				throw failure;

			if (Wait)
				await Task.Delay(Timeout.Infinite, cancellationToken);

			throw new OperationCanceledException(cancellationToken);
		}
	}
}
