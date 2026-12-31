using System.IO.Compression;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;
using TombIDE.Core.ProjectSetup;
using TombIDE.Core.Projects;
using TombIDE.Presentation.ProjectSetup;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The New Project page: the engine list with the packages that ship with the IDE, the offline state and Retry, Install from File, the About text, the
/// validation of step 1 and of the settings sheet of step 2, and creating a project with progress, Cancel and the opening of the project in a session.
/// </summary>
[TestClass]
public class NewProjectTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void CreateShell()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void DeleteShell()
		=> _parts.Dispose();

	// The page as the user finds it: the engines that ship with the IDE are TombEngine and TRLE, the remote source is not reachable.
	private async Task<NewProjectViewModel> OpenPageAsync(params string[] shipped)
	{
		foreach (string engineId in shipped.Length == 0 ? [EngineIds.Ten, EngineIds.Trle] : shipped)
			_parts.ShipPackage(engineId);

		_parts.Shell.ShowNewProject();

		var page = (NewProjectViewModel)(_parts.Shell.StartPage.Current ?? throw new AssertFailedException("The host shows no page."));

		await page.LoadAsync();

		return page;
	}

	private static EngineRowViewModel Row(NewProjectViewModel page, string engineId)
		=> page.Engines.Single(row => ReferenceEquals(row.Offer.Engine, EngineCatalog.BuiltIn.Get(engineId)));

	private static async Task GoToStep2Async(NewProjectViewModel page, string engineId, string name = "Verdant Temple")
	{
		page.SelectedEngine = Row(page, engineId);
		page.ProjectName = name;

		Assert.IsTrue(page.NextCommand.CanExecute(null), "Step 1 is valid.");

		page.NextCommand.Execute(null);

		await Task.CompletedTask;
	}

	[TestMethod]
	public async Task TheEngineListHasEveryOfferedEngineInListOrderWithTheStateOfItsPackage()
	{
		NewProjectViewModel page = await OpenPageAsync();

		CollectionAssert.AreEqual(
			new[] { EngineIds.Ten, EngineIds.Trngce, EngineIds.Trng, EngineIds.Tr1x, EngineIds.Tr2x, EngineIds.Tr3x, EngineIds.Trle },
			page.Engines.Select(static row => row.Offer.Engine.Id).ToArray(),
			"TR2Main and tomb3 are not offered for new projects, and TRLE comes last.");
		Assert.AreEqual("TombIDE.Shell.NewProject.EnginesHeader(7)", page.EnginesHeader);
		Assert.AreEqual("TombIDE.Shell.NewProject.State.DownloadSeparately", Row(page, EngineIds.Trngce).StateText, "Its package is not one the IDE has, offline or not.");
		Assert.AreEqual("TombIDE.Shell.NewProject.State.Bundled", Row(page, EngineIds.Ten).StateText);
		Assert.AreEqual("TombIDE.Shell.NewProject.State.Bundled", Row(page, EngineIds.Trle).StateText);
		Assert.AreEqual("TombIDE.Shell.NewProject.State.Offline", Row(page, EngineIds.Trng).StateText);
		Assert.IsTrue(Row(page, EngineIds.Trng).IsUnavailable, "The identity of a row without a package is faded.");
		Assert.IsFalse(Row(page, EngineIds.Ten).IsUnavailable);
		Assert.IsTrue(page.IsOffline);
		Assert.AreSame(Row(page, EngineIds.Ten), page.SelectedEngine, "The first engine that can be created is selected.");
		Assert.AreEqual("TombIDE.Shell.NewProject.Engines.ten.Tagline", Row(page, EngineIds.Ten).Tagline);
	}

	[TestMethod]
	public async Task AnEngineThatIsDownloadedSeparatelySaysSoWhenItIsSelected_AndCannotGoToStepTwo()
	{
		NewProjectViewModel page = await OpenPageAsync(EngineIds.Ten);

		page.ProjectName = "Salt Caverns";
		page.SelectedEngine = Row(page, EngineIds.Trngce);

		Assert.IsTrue(Row(page, EngineIds.Trngce).IsUnavailable);
		Assert.IsFalse(page.NextCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.NewProject.Summary.DownloadSeparately(TRNG Community Edition)", page.SummaryText);
	}

	[TestMethod]
	public async Task WithEveryPackageOnThisComputerTheRemoteSourceIsNeverAsked()
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
			_parts.ShipPackage(engine.Id);

		NewProjectViewModel page = await OpenPageAsync(EngineIds.Ten);

		Assert.IsFalse(page.IsOffline);
		Assert.AreEqual(0, _parts.Remote.ListCalls);
		Assert.IsTrue(page.Engines.All(static row => !row.IsUnavailable));
	}

	[TestMethod]
	public async Task RetryAsksTheSourceAgainAndAnEngineThatDownloadsShowsItsSize()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.IsTrue(page.IsOffline);
		Assert.IsTrue(page.RetryCommand.CanExecute(null));

		_parts.Remote.Online = true;
		_parts.Remote.Offers.Add(new EnginePackage
		{
			Engine = EngineIds.Trng,
			FilePath = _parts.Installation.BuildPackage(EngineIds.Trng),
			SizeBytes = 2 * 1024 * 1024,
			SourceName = "Remote"
		});

		await page.RetryCommand.ExecuteAsync(null);

		Assert.IsFalse(page.IsOffline);

		EngineRowViewModel trng = Row(page, EngineIds.Trng);

		Assert.IsTrue(trng.IsDownload);
		Assert.AreEqual("2 MB", trng.StateText);
		Assert.IsFalse(trng.IsUnavailable);
		Assert.AreEqual("TombIDE.Shell.NewProject.State.NotAvailable", Row(page, EngineIds.Tr1x).StateText, "The source was reached and has no package for it.");
		Assert.IsTrue(_parts.Remote.ListCalls >= 2, "Retry asked the source again.");
	}

	[TestMethod]
	public async Task AnEngineThatCannotBeCreatedCannotBeChosenForStepTwo()
	{
		NewProjectViewModel page = await OpenPageAsync();

		page.SelectedEngine = Row(page, EngineIds.Trng);
		page.ProjectName = "Salt Caverns";

		Assert.IsFalse(page.NextCommand.CanExecute(null), "There is no package for the engine.");
		Assert.AreEqual(string.Empty, page.SummaryText);
	}

	[TestMethod]
	public async Task InstallFromFileKeepsThePackageSelectsItsEngineAndOffersItNextTime()
	{
		NewProjectViewModel page = await OpenPageAsync();

		_parts.Dialogs.PickedFile = _parts.Installation.BuildPackage(EngineIds.Trng);

		await page.InstallFromFileCommand.ExecuteAsync(null);

		EngineRowViewModel trng = Row(page, EngineIds.Trng);

		Assert.AreEqual("TombIDE.Shell.NewProject.State.Installed", trng.StateText);
		Assert.IsFalse(trng.IsUnavailable);
		Assert.AreSame(trng, page.SelectedEngine);
		Assert.AreEqual("About trng", page.AboutMarkdown, "The text comes from the manifest of the package.");
		Assert.AreEqual("TombIDE.Shell.NewProject.InstallDialog.Done(TRNG)", _parts.StatusBar.Message);

		// Another visit to the page finds it too: the package was kept in the configuration folder.
		_parts.Shell.ShowStartPage();
		_parts.Shell.ShowNewProject();

		var again = (NewProjectViewModel)_parts.Shell.StartPage.Current!;

		await again.LoadAsync();

		Assert.AreEqual("TombIDE.Shell.NewProject.State.Installed", Row(again, EngineIds.Trng).StateText);
	}

	[TestMethod]
	public async Task AFileThatIsNotAnEnginePackageIsRefusedWithAMessageAndTheListIsUnchanged()
	{
		NewProjectViewModel page = await OpenPageAsync();
		string notZip = _parts.Workspace.PathOf("readme.zip");

		File.WriteAllText(notZip, "this is not a zip file");

		_parts.Dialogs.PickedFile = notZip;

		await page.InstallFromFileCommand.ExecuteAsync(null);

		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		Assert.AreEqual("TombIDE.Shell.Setup.Package.NotAnArchive(readme.zip)", _parts.Prompts.Errors[0]);
		Assert.AreEqual("TombIDE.Shell.NewProject.State.Offline", Row(page, EngineIds.Trng).StateText);

		string noManifest = _parts.Workspace.PathOf("plain.zip");

		using (ZipArchive archive = ZipFile.Open(noManifest, ZipArchiveMode.Create))
			_ = archive.CreateEntry("Engine/file.txt");

		_parts.Dialogs.PickedFile = noManifest;

		await page.InstallFromFileCommand.ExecuteAsync(null);

		Assert.AreEqual("TombIDE.Shell.Setup.Package.ManifestMissing(plain.zip)", _parts.Prompts.Errors[1]);
	}

	[TestMethod]
	public async Task APackageForAnEngineThatIsNotOfferedAnymoreIsRefusedAndNotKept()
	{
		NewProjectViewModel page = await OpenPageAsync();
		string package = _parts.Installation.BuildPackage(EngineIds.Tr2Main);

		_parts.Dialogs.PickedFile = package;

		await page.InstallFromFileCommand.ExecuteAsync(null);

		Assert.AreEqual("TombIDE.Shell.Setup.Package.EngineNotOffered(" + Path.GetFileName(package) + ")", _parts.Prompts.Errors.Single());
		Assert.IsFalse(Directory.Exists(Path.Combine(_parts.Workspace.Root, "config", "EnginePackages")) && Directory.EnumerateFiles(Path.Combine(_parts.Workspace.Root, "config", "EnginePackages")).Any());
	}

	[TestMethod]
	public async Task TheAboutTextIsTheOneOfTheManifestOrTheOneThatShipsWithTheIde()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.AreEqual("About ten", page.AboutMarkdown, "A package with a manifest gives its text.");

		page.SelectedEngine = Row(page, EngineIds.Trng);

		Assert.AreEqual("TombIDE.Shell.NewProject.Engines.trng.About", page.AboutMarkdown, "An engine with no package has the text that ships with the IDE.");
	}

	[TestMethod]
	public async Task NextStaysDisabledUntilTheNameTheLocationAndTheEngineAreValid()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.IsFalse(page.NextCommand.CanExecute(null), "No name yet.");
		Assert.IsFalse(page.HasNameError, "Nobody typed anything wrong yet.");

		page.ProjectName = "Engine";

		Assert.IsTrue(page.HasNameError);
		Assert.AreEqual("TombIDE.Shell.NewProject.Name.Reserved(Engine)", page.NameError);
		Assert.IsFalse(page.NextCommand.CanExecute(null));

		page.ProjectName = "Verdant Temple";

		Assert.IsFalse(page.HasNameError);
		Assert.IsTrue(page.NextCommand.CanExecute(null));

		// A folder that has files is not a place for a new project.
		string busy = _parts.Workspace.PathOf("busy");

		_ = Directory.CreateDirectory(busy);
		File.WriteAllText(Path.Combine(busy, "file.txt"), "x");

		page.ProjectLocation = busy;

		Assert.IsTrue(page.HasLocationError);
		Assert.AreEqual("TombIDE.Shell.Setup.FolderNotEmpty(" + busy + ")", page.LocationError);
		Assert.IsFalse(page.NextCommand.CanExecute(null));

		page.ProjectLocation = "relative\\path";

		Assert.AreEqual("TombIDE.Shell.Setup.FolderNotFull", page.LocationError);

		page.ProjectLocation = string.Empty;

		Assert.AreEqual("TombIDE.Shell.Setup.FolderEmpty", page.LocationError);
	}

	[TestMethod]
	public async Task TheLocationFollowsTheNameUntilTheUserTypesOneAndBrowseAddsTheNameToTheFolder()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.AreEqual(_parts.ProjectsFolder, page.ProjectLocation, "The folder that new projects go in, until a name is typed.");

		page.ProjectName = "Verdant Temple";

		Assert.AreEqual(Path.Combine(_parts.ProjectsFolder, "Verdant Temple"), page.ProjectLocation);

		page.ProjectName = "What: is this?";

		Assert.AreEqual(Path.Combine(_parts.ProjectsFolder, "What_ is this_"), page.ProjectLocation, "The folder name has the characters that a folder cannot have replaced.");

		string picked = _parts.Workspace.PathOf("elsewhere");

		_parts.Dialogs.PickedFolder = picked;

		await page.BrowseLocationCommand.ExecuteAsync(null);

		Assert.AreEqual(Path.Combine(picked, "What_ is this_"), page.ProjectLocation, "Browse adds the project name to the folder that was picked.");

		page.ProjectName = "Salt Caverns";

		Assert.AreEqual(Path.Combine(picked, "Salt Caverns"), page.ProjectLocation, "It follows the name in the new parent folder.");

		string typed = _parts.Workspace.PathOf("my own place");

		page.ProjectLocation = typed;
		page.ProjectName = "Another";

		Assert.AreEqual(typed, page.ProjectLocation, "A location that the user typed does not follow the name.");
	}

	[TestMethod]
	public async Task TheSummaryNamesWhatWillBeCreatedAndWhatDownloads()
	{
		NewProjectViewModel page = await OpenPageAsync();

		page.ProjectName = "Verdant Temple";

		Assert.AreEqual("TombIDE.Shell.NewProject.Summary.WillCreate(" + Path.Combine(_parts.ProjectsFolder, "Verdant Temple") + "|Tomb Engine)", page.SummaryText);
		Assert.AreEqual("Misc/tick", page.SummaryIconKey);

		_parts.Remote.Online = true;
		_parts.Remote.Offers.Add(new EnginePackage { Engine = EngineIds.Trng, FilePath = _parts.Installation.BuildPackage(EngineIds.Trng), SizeBytes = 2 * 1024 * 1024, SourceName = "Remote" });

		await page.RetryCommand.ExecuteAsync(null);

		page.SelectedEngine = Row(page, EngineIds.Trng);

		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.NewProject.Summary.WillCreateDownload(");
		StringAssert.EndsWith(page.SummaryText, "|TRNG|2 MB)");
		Assert.AreEqual("General/download", page.SummaryIconKey);
	}

	[TestMethod]
	[DataRow(EngineIds.Ten, false, false, true, false, false, false)]
	[DataRow(EngineIds.Trle, true, false, false, false, false, false)]
	[DataRow(EngineIds.Trng, true, true, false, true, false, false)]
	[DataRow(EngineIds.Tr1x, false, false, true, false, true, false)]
	[DataRow(EngineIds.Tr2x, false, false, true, false, true, false)]
	[DataRow(EngineIds.Tr3x, false, false, true, false, false, true)]
	public async Task StepTwoOffersOnlyTheSettingsThatTheEngineAllows(string engineId, bool script, bool plugins, bool fixedScript, bool flep, bool music, bool audio)
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
			_parts.ShipPackage(engine.Id);

		NewProjectViewModel page = await OpenPageAsync(EngineIds.Ten);

		await GoToStep2Async(page, engineId);

		NewProjectOptionsViewModel sheet = page.Sheet ?? throw new AssertFailedException("No sheet.");

		Assert.IsTrue(page.IsStep2);
		Assert.IsNotNull(sheet.Levels, "Every engine has the levels location.");
		Assert.AreEqual(script || plugins, sheet.Script is not null, "The script folder is chosen where the engine allows it.");
		Assert.AreEqual(fixedScript, sheet.HasFixedScript, "Where it is fixed, a statement says where.");
		Assert.AreEqual(plugins, sheet.Plugins is not null, "Plugins are for the engine that has them.");
		Assert.AreEqual(flep, sheet.HasFlep);
		Assert.AreEqual(music, sheet.HasMusicPack);
		Assert.AreEqual(audio, sheet.HasOriginalAudio);

		if (fixedScript)
			StringAssert.Contains(sheet.ScriptFixedText!, "/Engine/");
	}

	[TestMethod]
	public async Task StepTwoCanGoBackAndTheHeadingNamesTheProjectAndTheEngine()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.AreEqual("TombIDE.Shell.NewProject.Step1", page.Heading.Detail);

		await GoToStep2Async(page, EngineIds.Ten);

		Assert.AreEqual("TombIDE.Shell.NewProject.Step2(Verdant Temple|Tomb Engine)", page.Heading.Detail);
		Assert.IsTrue(page.BackCommand.CanExecute(null));

		page.BackCommand.Execute(null);

		Assert.IsTrue(page.IsStep1);
		Assert.AreEqual("Verdant Temple", page.ProjectName, "Nothing typed was lost.");
	}

	[TestMethod]
	public async Task ACustomFolderThatHasFilesStopsCreateAndTheDefaultNeedsNoCheck()
	{
		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		NewProjectOptionsViewModel sheet = page.Sheet!;

		Assert.IsTrue(page.CreateCommand.CanExecute(null), "The defaults are valid.");

		string busy = _parts.Workspace.PathOf("levels busy");

		_ = Directory.CreateDirectory(busy);
		File.WriteAllText(Path.Combine(busy, "a.prj2"), "x");

		sheet.Levels.UseCustom = true;
		sheet.Levels.CustomPath = busy;

		Assert.IsTrue(sheet.Levels.HasError);
		Assert.AreEqual("TombIDE.Shell.Setup.FolderNotEmpty(" + busy + ")", sheet.Levels.Error);
		Assert.IsFalse(page.CreateCommand.CanExecute(null));

		sheet.Levels.CustomPath = _parts.Workspace.PathOf("levels free");

		Assert.IsFalse(sheet.Levels.HasError);
		Assert.IsTrue(page.CreateCommand.CanExecute(null));

		sheet.Levels.CustomPath = Path.Combine(page.ProjectLocation, string.Empty);

		Assert.AreEqual("TombIDE.Shell.Setup.FolderIsProject", sheet.Levels.Error, "The levels folder cannot be the project folder itself.");

		sheet.Levels.UseDefault = true;

		Assert.IsFalse(sheet.Levels.HasError, "Choosing the default again clears the problem.");
		Assert.IsTrue(page.CreateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task ARowThatAsksForAMusicPackNeedsAZipFileOrTheChoiceToGoWithoutMusic()
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
			_parts.ShipPackage(engine.Id);

		NewProjectViewModel page = await OpenPageAsync(EngineIds.Ten);

		await GoToStep2Async(page, EngineIds.Tr1x, "Glass Observatory");

		NewProjectOptionsViewModel sheet = page.Sheet!;

		Assert.IsTrue(sheet.UseMusicPack);
		Assert.IsFalse(page.CreateCommand.CanExecute(null), "The legacy form asked for a pack or the choice to go without.");
		Assert.AreEqual("TombIDE.Shell.NewProject.Music.Choose", sheet.MusicStatus);

		sheet.InstallWithoutMusic = true;

		Assert.IsTrue(page.CreateCommand.CanExecute(null));

		sheet.UseMusicPack = true;

		string notZip = _parts.Workspace.PathOf("music.zip");

		File.WriteAllText(notZip, "not a zip");
		sheet.MusicPackPath = notZip;

		Assert.IsTrue(sheet.MusicStatusIsError);
		Assert.AreEqual("TombIDE.Shell.NewProject.Music.NotZip", sheet.MusicStatus);
		Assert.IsFalse(page.CreateCommand.CanExecute(null));

		string music = _parts.Workspace.PathOf("music-good.zip");

		using (ZipArchive archive = ZipFile.Open(music, ZipArchiveMode.Create))
		{
			_ = archive.CreateEntry("001.mp3");
			_ = archive.CreateEntry("002.mp3");
		}

		sheet.MusicPackPath = music;

		Assert.IsFalse(sheet.MusicStatusIsError);
		Assert.AreEqual("TombIDE.Shell.NewProject.Music.Valid(2)", sheet.MusicStatus);
		Assert.IsTrue(page.CreateCommand.CanExecute(null));

		var package = new EnginePackage { Engine = EngineIds.Tr1x, FilePath = "package.zip", SourceName = "test" };
		NewProjectRequest request = sheet.Apply(new NewProjectRequest { Name = "x", ProjectFolder = "y", Engine = EngineIds.Tr1x, Package = package, PackageSource = _parts.Remote });

		Assert.AreEqual(music, request.MusicPackArchive);

		sheet.InstallWithoutMusic = true;

		Assert.IsNull(sheet.Apply(request).MusicPackArchive, "Without music: no archive.");

		// The link of the row opens the address that the music downloads from.
		sheet.OpenMusicLinkCommand.Execute(null);

		Assert.AreEqual(EngineCatalog.BuiltIn.Get(EngineIds.Tr1x).MusicPackUrl, _parts.Starter.Addresses.Single());
	}

	[TestMethod]
	public async Task TheOriginalAudioFolderIsOptionalAndCheckedWhenGiven()
	{
		foreach (EngineDefinition engine in EngineCatalog.BuiltIn.Engines.Where(static engine => engine.OfferedForNewProjects))
			_parts.ShipPackage(engine.Id);

		NewProjectViewModel page = await OpenPageAsync(EngineIds.Ten);

		await GoToStep2Async(page, EngineIds.Tr3x, "Copper Mines");

		NewProjectOptionsViewModel sheet = page.Sheet!;

		Assert.IsTrue(page.CreateCommand.CanExecute(null), "The step is skipped when no folder is given.");

		string audio = _parts.Workspace.PathOf("original audio");

		_ = Directory.CreateDirectory(audio);

		sheet.OriginalAudioPath = audio;

		Assert.IsTrue(sheet.AudioStatusIsError);
		StringAssert.StartsWith(sheet.AudioStatus, "TombIDE.Shell.NewProject.Audio.Missing(");
		Assert.IsFalse(page.CreateCommand.CanExecute(null));

		foreach (string file in EngineCatalog.BuiltIn.Get(EngineIds.Tr3x).OriginalAudioFiles)
			File.WriteAllText(Path.Combine(audio, file), "sound");

		// The folder is read again when the text changes.
		sheet.OriginalAudioPath = audio + Path.DirectorySeparatorChar;

		Assert.IsFalse(sheet.AudioStatusIsError);
		Assert.IsTrue(page.CreateCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task CreatingAProjectInstallsItOpensItInASessionAndLeavesTheStartPage()
	{
		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten, "Verdant Temple");

		await page.CreateCommand.ExecuteAsync(null);

		string root = Path.Combine(_parts.ProjectsFolder, "Verdant Temple");

		Assert.IsTrue(File.Exists(Path.Combine(root, "Verdant Temple.trproj")), "The project file is named after the project.");
		Assert.IsTrue(File.Exists(Path.Combine(root, "PLAY.exe")));
		Assert.AreEqual("Verdant Temple", _parts.Shell.ActiveSession?.Name, "The new project is open in a session.");
		Assert.AreEqual(EngineCatalog.BuiltIn.Get(EngineIds.Ten).DisplayName, _parts.Shell.ActiveSession?.EngineName);
		Assert.IsFalse(_parts.Shell.IsStartPageShown);
		Assert.IsFalse(page.IsBusy);
		Assert.AreEqual("TombIDE.Shell.NewProject.Status.Created(Verdant Temple)", _parts.StatusBar.Message);
		Assert.AreEqual(1, (await _parts.Recents.LoadAsync()).Count, "The project is on the list of the start page.");
	}

	[TestMethod]
	public async Task TheFoldersAndTheComponentsOfStepTwoReachTheProject()
	{
		_parts.ShipPackage(EngineIds.Trle);

		NewProjectViewModel page = await OpenPageAsync(EngineIds.Trle);

		await GoToStep2Async(page, EngineIds.Trle, "Lantern Keep");

		string levels = _parts.Workspace.PathOf("shared levels");
		string script = _parts.Workspace.PathOf("shared script");

		page.Sheet!.Levels.UseCustom = true;
		page.Sheet.Levels.CustomPath = levels;
		page.Sheet.Script!.UseCustom = true;
		page.Sheet.Script.CustomPath = script;

		StringAssert.Contains(page.SummaryText, "TombIDE.Shell.NewProject.Summary.LevelsIn(" + levels + ")");
		StringAssert.Contains(page.SummaryText, "TombIDE.Shell.NewProject.Summary.ScriptIn(" + script + ")");

		await page.CreateCommand.ExecuteAsync(null);

		Project project = _parts.Shell.ActiveSession?.Session.Project ?? throw new AssertFailedException("The project is not open.");

		Assert.AreEqual(levels, project.LevelsDirectory);
		Assert.AreEqual(script, project.ScriptDirectory);
		Assert.IsTrue(Directory.Exists(levels));
	}

	[TestMethod]
	public async Task WhileTheProjectIsCreatedTheSheetIsBusyBackIsDisabledAndCancelStopsIt()
	{
		var gate = new GatedCreator();

		_parts.Creator = gate;

		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		Task creation = page.CreateCommand.ExecuteAsync(null);

		await gate.Started.Task;

		Assert.IsTrue(page.IsBusy);
		Assert.IsFalse(page.IsIdle, "The sheet is disabled while the project is created.");
		Assert.IsFalse(page.Heading.BackCommand.CanExecute(null), "Only Cancel is live.");
		Assert.IsFalse(page.CanLeave);
		Assert.IsFalse(_parts.Shell.NavigateBackCommand.CanExecute(null), "Alt+Left does not leave a page that works.");
		Assert.IsFalse(page.CreateCommand.CanExecute(null));
		Assert.IsFalse(page.NextCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.NewProject.Status.Creating(Verdant Temple)", _parts.StatusBar.Message);

		// A progress report of the creator reaches the bar.
		gate.Progress?.Report(new ProjectCreationProgress(ProjectCreationStep.Extracting, 0.65));

		Assert.AreEqual(0.65, page.Progress, 0.0001);
		Assert.AreEqual("TombIDE.Shell.NewProject.Progress.Extracting", page.ProgressText);

		page.CancelCommand.Execute(null);

		await creation;

		Assert.IsFalse(page.IsBusy);
		Assert.IsTrue(page.IsStep2, "The sheet is as it was: the user can try again.");
		Assert.IsFalse(page.SummaryIsError);
		Assert.AreEqual("TombIDE.Shell.NewProject.Status.Canceled(Verdant Temple)", _parts.StatusBar.Message);
		Assert.AreEqual(0, _parts.Shell.Sessions.Count, "Nothing was opened.");
		Assert.IsTrue(page.Heading.BackCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task AFolderThatCannotBeWrittenToIsExplainedWithItsPath()
	{
		_parts.Creator = new FailingCreator(new ProjectSetupException(ProjectSetupProblem.FolderNotWritable, @"C:\Program Files\Games", "log message", new UnauthorizedAccessException("denied")));

		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		await page.CreateCommand.ExecuteAsync(null);

		Assert.IsTrue(page.SummaryIsError);
		Assert.AreEqual(@"TombIDE.Shell.Setup.Error.FolderNotWritable(C:\Program Files\Games)", page.SummaryText);
	}

	[TestMethod]
	public async Task ABlockedFileIsExplainedAndNamesTheFolderToAllow()
	{
		_parts.Creator = new FailingCreator(new ProjectSetupException(ProjectSetupProblem.FileBlocked, @"C:\Games\Verdant Temple", "log message", new IOException("virus")));

		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		await page.CreateCommand.ExecuteAsync(null);

		Assert.IsTrue(page.SummaryIsError);
		Assert.AreEqual(@"TombIDE.Shell.Setup.Error.FileBlocked(C:\Games\Verdant Temple)", page.SummaryText);
		Assert.AreEqual("TombIDE.Shell.NewProject.Status.Failed(Verdant Temple)", _parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task AFailedCreationShowsTheErrorAboveTheFooterAndKeepsTheSheet()
	{
		_parts.Creator = new FailingCreator(new ProjectSetupException(ProjectSetupProblem.InstallFailed, null, "log message", new IOException("disk full")));

		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		await page.CreateCommand.ExecuteAsync(null);

		Assert.IsTrue(page.SummaryIsError);
		Assert.AreEqual("TombIDE.Shell.Setup.Error.InstallFailed(disk full)", page.SummaryText);
		Assert.AreEqual("General/severity-error", page.SummaryIconKey);
		Assert.IsTrue(page.IsStep2);
		Assert.IsFalse(page.IsBusy);
		Assert.IsTrue(page.CreateCommand.CanExecute(null), "The user can fix what is wrong and try again.");
	}

	[TestMethod]
	public async Task CancelLeavesThePageAndBackAndAltLeftGoToTheStartPage()
	{
		NewProjectViewModel page = await OpenPageAsync();

		Assert.AreEqual(StartPageKind.NewProject, _parts.Shell.StartPage.Kind);
		Assert.IsTrue(_parts.Shell.NavigateBackCommand.CanExecute(null));

		_parts.Shell.NavigateBackCommand.Execute(null);

		Assert.AreEqual(StartPageKind.Home, _parts.Shell.StartPage.Kind);
		Assert.IsFalse(_parts.Shell.NavigateBackCommand.CanExecute(null), "The start page has nowhere to go back to.");

		_parts.Shell.ShowNewProject();

		var second = (NewProjectViewModel)_parts.Shell.StartPage.Current!;

		Assert.AreNotSame(page, second, "Every visit starts a fresh page.");

		second.CancelCommand.Execute(null);

		Assert.AreEqual(StartPageKind.Home, _parts.Shell.StartPage.Kind);

		second.Heading.BackCommand.Execute(null);

		Assert.AreEqual(StartPageKind.Home, _parts.Shell.StartPage.Kind);
	}

	[TestMethod]
	public async Task APageThatCreatesAProjectIsKeptWhenTheUserShowsItAgain()
	{
		var gate = new GatedCreator();

		_parts.Creator = gate;

		NewProjectViewModel page = await OpenPageAsync();

		await GoToStep2Async(page, EngineIds.Ten);

		Task creation = page.CreateCommand.ExecuteAsync(null);

		await gate.Started.Task;

		_parts.Shell.ShowNewProject();

		Assert.AreSame(page, _parts.Shell.StartPage.Current, "The project that is being created is not forgotten.");

		page.CancelCommand.Execute(null);

		await creation;
	}

	private sealed class GatedCreator : IProjectCreator
	{
		public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public IProgress<ProjectCreationProgress>? Progress { get; private set; }

		public async Task<ProjectCreationResult> CreateAsync(NewProjectRequest request, IProgress<ProjectCreationProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			Progress = progress;
			Started.SetResult();

			await Task.Delay(Timeout.Infinite, cancellationToken);

			throw new InvalidOperationException("Unreachable.");
		}
	}

	private sealed class FailingCreator(Exception failure) : IProjectCreator
	{
		public Task<ProjectCreationResult> CreateAsync(NewProjectRequest request, IProgress<ProjectCreationProgress>? progress = null, CancellationToken cancellationToken = default)
			=> Task.FromException<ProjectCreationResult>(failure);
	}
}
