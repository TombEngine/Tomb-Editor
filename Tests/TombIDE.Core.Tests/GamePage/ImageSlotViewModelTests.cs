using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Game;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The slots of the Game page (plan step 8.2d, design U02, U03, U05, U09, U16, U17): a picture of the user is checked before it is written, fixed on the copy, and written at once when the
/// game can use it; Use Blank, Reset to Default and Remove act at once and offer Undo in the status bar; the screen shape preview draws what the game does.
/// </summary>
[TestClass]
public class ImageSlotViewModelTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	[TestMethod]
	public async Task EveryEngineShowsTheSlotsOfItsData()
	{
		GamePageViewModel trng = await _harness.OpenAsync(EngineIds.Trng, "Classic");

		CollectionAssert.AreEqual(new[] { "loading-screen", "title-logo" }, trng.Images.Slots.Select(static slot => slot.Id).ToArray());

		GamePageViewModel tr1x = await _harness.OpenAsync(EngineIds.Tr1x, "Remastered");

		CollectionAssert.AreEqual(new[] { "legal-screen", "menu-image" }, tr1x.Images.Slots.Select(static slot => slot.Id).ToArray());

		GamePageViewModel ten = await _harness.OpenAsync(EngineIds.Ten, "Tomb Engine");

		CollectionAssert.AreEqual(new[] { "loading-screen", "title-loading-screen", "intro-image", "title-logo" }, ten.Images.Slots.Select(static slot => slot.Id).ToArray());

		GamePageViewModel old = await _harness.OpenAsync(EngineIds.Tr2Main, "Old Engine");

		Assert.IsFalse(old.Images.IsVisible, "An engine that has no slot has no section.");
		CollectionAssert.AreEqual(new[] { GameSectionIds.Project, GameSectionIds.Icon, GameSectionIds.Splash }, old.VisibleSections.Select(static section => section.Id).ToArray());
	}

	[TestMethod]
	public async Task TheSlotNamesItsFileAndItsStateTheWayTheDesignSays()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		Assert.AreEqual("TombIDE.Game.Slot.LoadingScreen", loading.Label);
		Assert.AreEqual("load.bmp", loading.FileLine);
		Assert.IsTrue(loading.HasPicture);
		StringAssert.Contains(loading.StatusText, "TombIDE.Shell.Game.Status.Default", "The status line ends with the state of the picture.");
		StringAssert.StartsWith(loading.StatusText, "64 x 48", "It starts with the size.");
		Assert.IsNull(loading.Notice);
		Assert.AreEqual(0, page.ProblemCount);

		string[] actions = [.. loading.Actions.Select(static action => action.Label)];

		CollectionAssert.AreEqual(
			new[] { "TombIDE.Shell.Game.Action.ChangePicture", "TombIDE.Shell.Game.Action.UseBlank", "TombIDE.Shell.Game.Action.Reset", "TombIDE.Shell.Game.Action.ShowInExplorer" },
			actions,
			"The primary action first, then Use Blank, Reset to Default and Show in Explorer.");
		Assert.IsFalse(loading.ResetCommand.CanExecute(null), "Reset to Default is disabled while the picture is the default.");
		Assert.IsTrue(loading.UseBlankCommand.CanExecute(null));

		Assert.AreEqual("TombIDE.Shell.Game.Action.ChangeLogo", _harness.Slot("title-logo").Actions[0].Label, "A logo has Change Logo.");
	}

	[TestMethod]
	public async Task APictureThatTheGameCanUseIsWrittenAtOnceAndUndoBringsTheOldOneBack()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		byte[] before = File.ReadAllBytes(_harness.EngineFile("load.bmp"));
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));
		string file = _harness.UserFile("my loading.bmp", picture);

		await loading.ChooseFileAsync(file);

		CollectionAssert.AreEqual(picture, File.ReadAllBytes(_harness.EngineFile("load.bmp")), "A 24-bit bitmap is copied as it is.");
		Assert.IsNull(loading.Notice);
		StringAssert.Contains(loading.StatusText, "TombIDE.Shell.Game.Status.Custom");
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Used(TombIDE.Game.Slot.LoadingScreen)", _harness.Parts.StatusBar.Message);
		Assert.IsTrue(loading.ResetCommand.CanExecute(null), "A custom picture can be reset.");
		CollectionAssert.AreEqual(picture, File.ReadAllBytes(file), "The file of the user is never changed.");

		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(_harness.EngineFile("load.bmp")));
		StringAssert.Contains(loading.StatusText, "TombIDE.Shell.Game.Status.Default");
	}

	[TestMethod]
	public async Task APictureOfAnotherTypeIsConvertedWithoutAsking()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		await loading.ChooseFileAsync(_harness.UserFile("sky.png", TestImages.Png(TestImages.Gradient(100, 50))));

		Assert.IsNull(loading.Notice, "A PNG becomes a 24-bit bitmap at once.");

		RasterImage written = new ImageDecoder().Decode(File.ReadAllBytes(_harness.EngineFile("load.bmp"))).Pixels;

		Assert.AreEqual(100, written.Width);
	}

	[TestMethod]
	public async Task ALogoThatNeedsFixesWaitsWithEachProblemOnItsOwnRowAndFixBothAndUseWritesIt()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel logo = _harness.Slot("title-logo");
		byte[] pak = File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak"));

		// A PNG of 600 x 300 pixels with a translucent pixel: the size and the transparency are both wrong for the game.
		RasterImage picture = TestImages.With(TestImages.Solid(600, 300, 10, 120, 200, 255), 5, 5, 255, 0, 0, 100);

		await logo.ChooseFileAsync(_harness.UserFile("logo.png", TestImages.Png(picture)));

		Assert.IsTrue(logo.HasPending);
		CollectionAssert.AreEqual(pak, File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak")), "Nothing is written while the picture waits.");

		NoticeViewModel notice = logo.Notice ?? throw new AssertFailedException("A picture that needs a fix has a notice.");

		Assert.AreEqual(2, notice.Problems.Count, "The size and the transparency.");
		Assert.AreEqual("TombIDE.Shell.Game.Problem.Size.Subject", notice.Problems[0].Subject);
		Assert.AreEqual("TombIDE.Shell.Game.Problem.PartialAlpha.Subject", notice.Problems[1].Subject);
		Assert.IsTrue(notice.Problems.All(static problem => problem.HasFix), "Each problem has its fix under its own text.");
		Assert.AreEqual(2, logo.Problems.Count, "The problems of the waiting picture count.");
		Assert.AreEqual(2, page.ProblemCount);
		Assert.AreEqual(2, page.Images.ProblemCount, "The jump bar shows the number of the section.");
		CollectionAssert.AreEqual(new[] { "CancelPending", "FixAndUse" }, notice.FooterActions.Select(static action => action.AutomationId).ToArray());
		Assert.IsTrue(notice.FooterActions[1].IsDefault);
		Assert.AreEqual("TombIDE.Shell.Game.FixBothAndUse", notice.FooterActions[1].Label);

		notice.FooterActions[1].Command.Execute(null);

		await WaitAsync(() => !logo.HasPending && !_harness.Page.Busy.IsBusy);

		Assert.IsNull(logo.Notice);
		Assert.AreEqual(0, page.ProblemCount);

		RasterImage written = UkLogoPak.RawToPixels(UkLogoPak.Unpack(File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak"))));

		Assert.AreEqual(512, written.Width, "The logo is fitted into 512 x 256.");
	}

	[TestMethod]
	public async Task OneFixAppliedToAPendingPictureWritesItWhenNothingElseIsWrong()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel logo = _harness.Slot("title-logo");

		await logo.ChooseFileAsync(_harness.UserFile("logo.png", TestImages.Png(TestImages.Solid(1024, 512, 10, 120, 200, 255))));

		NoticeViewModel notice = logo.Notice ?? throw new AssertFailedException("No notice.");

		Assert.AreEqual(1, notice.Problems.Count);

		notice.Problems[0].FixList[0].Command.Execute(null);

		await WaitAsync(() => !logo.HasPending && !_harness.Page.Busy.IsBusy);

		Assert.AreEqual(0, logo.Problems.Count);
		Assert.AreEqual(512, UkLogoPak.RawToPixels(UkLogoPak.Unpack(File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak")))).Width);
	}

	[TestMethod]
	public async Task CancelForgetsAPendingPictureAndWritesNothing()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel logo = _harness.Slot("title-logo");
		byte[] pak = File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak"));

		await logo.ChooseFileAsync(_harness.UserFile("logo.png", TestImages.Png(TestImages.Solid(1024, 512, 10, 120, 200, 255))));

		logo.Notice!.FooterActions[0].Command.Execute(null);

		Assert.IsFalse(logo.HasPending);
		Assert.IsNull(logo.Notice);
		Assert.AreEqual(0, _harness.Page.ProblemCount);
		CollectionAssert.AreEqual(pak, File.ReadAllBytes(_harness.EngineFile("data/uklogo.pak")));
	}

	[TestMethod]
	public async Task AFileThatIsNotAPictureIsRefusedWithItsReason()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		await loading.ChooseFileAsync(_harness.UserFile("notes.bmp", [1, 2, 3, 4]));

		Assert.AreEqual(NoticeSeverity.Error, loading.Notice?.Severity);
		StringAssert.Contains(loading.Notice!.Message, "TombIDE.Shell.Game.Slot.NotAPicture");
		Assert.AreEqual(0, _harness.Page.ProblemCount, "A file that was refused is not a problem of the project.");
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadOrWrittenNamesTheFileOrTheSlotAndNeverTheTextOfTheException()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		string chosen = _harness.UserFile("mine.bmp", TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200)));

		// A file of the user that another program holds.
		using (var held = new FileStream(chosen, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await loading.ChooseFileAsync(chosen);
		}

		Assert.AreEqual("TombIDE.Shell.Game.Slot.ReadFailed(mine.bmp)", loading.Notice?.Message);

		// A file of the project that another program reads and does not let be replaced.
		using (var held = new FileStream(_harness.EngineFile("load.bmp"), FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			await loading.ChooseFileAsync(chosen);
		}

		Assert.AreEqual(NoticeSeverity.Error, loading.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Error.WriteFailed(load.bmp)", loading.Notice!.Message);
		Assert.IsTrue(_harness.Page.Busy.IsIdle);
	}

	[TestMethod]
	public async Task AnExceptionThatNobodyExpectedIsToldInWordsAndNeverAsTheTextOfTheException()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		// A path with a null character is refused by the file API with an ArgumentException, which no check of the page expects.
		await loading.ChooseFileAsync(@"C:\pictures\bad" + (char)0 + "name.bmp");

		Assert.AreEqual(NoticeSeverity.Error, loading.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Unexpected(TombIDE.Game.Slot.LoadingScreen)", loading.Notice!.Message);
		Assert.IsTrue(loading.ChangeCommand.CanExecute(null), "The slot is usable again.");
	}

	[TestMethod]
	public async Task APictureChangeWhileTheScriptHasUnsavedChangesIsRefusedWithTheNameOfTheScript()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");
		string[] before = Scenarios.Snapshot(_harness.Project.EngineRoot);
		string file = _harness.UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90)));

		// The script is open in the studio and its text is not saved.
		requests.UnsavedFiles.Add("gameflow.json5");

		await legal.ChooseFileAsync(file);

		Assert.AreEqual(NoticeSeverity.Error, legal.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Error.ScriptUnsaved(gameflow.json5)", legal.Notice!.Message);
		Assert.AreEqual(0, requests.ReferenceChanges.Count, "The script was not touched.");
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_harness.Project.EngineRoot), "No file was written.");
		Assert.IsFalse(_harness.Parts.StatusBar.HasAction, "There is nothing to undo.");
		Assert.IsTrue(_harness.Page.Busy.IsIdle);

		// The user saves the script, and tries again.
		requests.UnsavedFiles.Clear();

		await legal.ChooseFileAsync(file);

		Assert.IsNull(legal.Notice);
		Assert.AreEqual(1, requests.ReferenceChanges.Count);
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);
	}

	[TestMethod]
	public async Task AFileThatCannotBeShownInExplorerIsToldWithItsNameAndNeverWithTheTextOfTheException()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		loading.ShowInExplorerCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { _harness.EngineFile("load.bmp") }, _harness.Parts.Starter.Revealed);

		_harness.Parts.Starter.Failure = new IOException("no explorer");

		loading.ShowInExplorerCommand.Execute(null);

		Assert.AreEqual("TombIDE.Shell.Game.ShowFailed(" + _harness.EngineFile("load.bmp") + ")", _harness.Parts.Prompts.Errors.Single());
	}

	[TestMethod]
	public async Task AFixOfAPictureThatTheProjectHasEndsAtTheBoundaryOfTheSlotWhenTheCheckFailsUnexpectedly()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameServices real = _harness.Parts.GameServices;
		var images = new FailingImageStore(real.Images)
		{
			CheckFailure = new NotSupportedException("A picture of a kind that nobody thought of."),
			ChangeRead = state => state.Slot.Id == "loading-screen" ? state with { Problems = [new ImageProblem(ImageProblemKind.Size, [ImageFixKind.Fit])] } : state
		};
		var page = new GamePageViewModel(_harness.Session, real with { Images = images });

		await page.Loaded;

		ImageSlotViewModel loading = page.Images.Find("loading-screen")!;
		NoticeAction fix = loading.Notice!.Problems.Single().FixList.Single();

		await ((IAsyncRelayCommand)fix.Command).ExecuteAsync(null);

		Assert.AreEqual(NoticeSeverity.Error, loading.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Unexpected(TombIDE.Game.Slot.LoadingScreen)", loading.Notice!.Message);
		Assert.IsTrue(page.Busy.IsIdle);
	}

	[TestMethod]
	public async Task APictureChangeThatNeedsANameInAScriptThatIsNotUtf8SaysWhyAndTakesTheFilesBack()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		string gameflow = _harness.EngineFile("cfg/tr1/gameflow.json5");

		File.WriteAllText(gameflow, "// caf" + (char)0xE9 + "\r\n" + File.ReadAllText(gameflow), System.Text.Encoding.Latin1);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");
		string[] before = Scenarios.Contents(_harness.Project.EngineRoot);

		await legal.ChooseFileAsync(_harness.UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(NoticeSeverity.Error, legal.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Error.ScriptEncoding(gameflow.json5)", legal.Notice!.Message, "The reason is the encoding, not 'names another picture'.");
		CollectionAssert.AreEqual(before, Scenarios.Contents(_harness.Project.EngineRoot));
		Assert.IsFalse(_harness.Parts.StatusBar.HasAction);
	}

	[TestMethod]
	public async Task APictureOfTheSameTypeIsUsedWhileTheScriptHasUnsavedChanges()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		requests.UnsavedFiles.Add("gameflow.json5");

		// The picture of the package is a WebP, and so is this one: the name in the script stays as it is.
		await legal.ChooseFileAsync(_harness.UserFile("m.webp", TestImages.Webp(TestImages.Gradient(160, 90))));

		Assert.IsNull(legal.Notice);
		Assert.AreEqual(0, requests.ReferenceChanges.Count, "The script was not touched.");
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);
		StringAssert.Contains(legal.StatusText, "TombIDE.Shell.Game.Status.Custom");
	}

	[TestMethod]
	public async Task AnUndoThatWouldEditAScriptWithUnsavedChangesIsRefusedWithTheNameOfTheScript()
	{
		var requests = new RecordingScriptRequests();

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		await legal.ChooseFileAsync(_harness.UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(1, requests.ReferenceChanges.Count);
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);

		string[] used = Scenarios.Contents(_harness.Project.EngineRoot);

		// The user types in the script and does not save, and then asks for the Undo.
		requests.UnsavedFiles.Add("gameflow.json5");

		_harness.Parts.StatusBar.ActionCommand.Execute(null);

		await WaitAsync(() => legal.Notice is not null);

		Assert.AreEqual(NoticeSeverity.Error, legal.Notice!.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Error.ScriptUnsaved(gameflow.json5)", legal.Notice.Message);
		Assert.AreEqual(1, requests.ReferenceChanges.Count, "The script was not asked to change back.");
		CollectionAssert.AreEqual(used, Scenarios.Contents(_harness.Project.EngineRoot), "No file was put back.");

		await WaitAsync(() => _harness.Page.Busy.IsIdle);

		Assert.IsTrue(_harness.Parts.StatusBar.HasAction, "The Undo is offered again.");
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Error.ScriptUnsaved(gameflow.json5)", _harness.Parts.StatusBar.Message);

		// The user saves the script, and asks again.
		requests.UnsavedFiles.Clear();

		await _harness.UndoAsync();

		Assert.AreEqual(2, requests.ReferenceChanges.Count, "The script was asked to change back.");
		Assert.IsNull(legal.Notice);
	}

	[TestMethod]
	public async Task AChangeThatTheStudioCancelsLeavesTheFilesAsTheyWereAndTheSlotQuiet()
	{
		var requests = new RecordingScriptRequests { ChangeThrows = new TaskCanceledException("The studio stopped.") };

		_harness.Parts.Studios.Configure = studio => studio.ScriptRequests = requests;

		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");
		string[] before = Scenarios.Snapshot(_harness.Project.EngineRoot);

		// A PNG is another type than the name in the script says, so the script is asked to name it.
		await legal.ChooseFileAsync(_harness.UserFile("m.png", TestImages.Png(TestImages.Gradient(160, 90))));

		Assert.AreEqual(1, requests.ReferenceChanges.Count, "The script was asked.");
		CollectionAssert.AreEqual(before, Scenarios.Snapshot(_harness.Project.EngineRoot), "The files are as they were.");
		Assert.IsNull(legal.Notice, "A cancelled change is not told to the user: the project is closing.");
		Assert.IsFalse(legal.IsWorking);
		Assert.IsTrue(_harness.Page.Busy.IsIdle);
		Assert.IsFalse(_harness.Parts.StatusBar.HasAction, "There is nothing to undo.");
	}

	[TestMethod]
	public async Task AnUndoThatCannotPutAFileBackSaysSoAndOffersTheUndoAgainForANewTry()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		string file = _harness.EngineFile("load.bmp");
		byte[] before = File.ReadAllBytes(file);
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));

		await loading.ChooseFileAsync(_harness.UserFile("my loading.bmp", picture));

		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);

		// A program has the picture open and does not let it be replaced.
		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			_harness.Parts.StatusBar.ActionCommand.Execute(null);

			await WaitAsync(() => loading.Notice is not null);

			Assert.AreEqual(NoticeSeverity.Error, loading.Notice!.Severity);
			Assert.AreEqual("TombIDE.Shell.Game.UndoFailed(TombIDE.Game.Slot.LoadingScreen)", loading.Notice.Message);
			Assert.IsFalse(_harness.Parts.StatusBar.Message.StartsWith("TombIDE.Shell.Game.Undone", StringComparison.Ordinal), "It does not say that the picture is back.");

			await WaitAsync(() => _harness.Page.Busy.IsIdle);

			Assert.IsTrue(_harness.Parts.StatusBar.HasAction, "The Undo is offered again, with the reason that it failed.");
			Assert.AreEqual("TombIDE.Shell.Game.UndoFailed(TombIDE.Game.Slot.LoadingScreen)", _harness.Parts.StatusBar.Message);
			StringAssert.Contains(loading.StatusText, "TombIDE.Shell.Game.Status.Custom", "The slot was read while the file was held: it keeps what it showed, and does not say that the file is corrupt.");
		}

		CollectionAssert.AreEqual(picture, File.ReadAllBytes(file), "The picture of the user is still the one in the project.");

		// The program lets go, and a click on Undo tries again.
		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(file), "The picture of the project is back.");
		Assert.IsNull(loading.Notice);
	}

	[TestMethod]
	public async Task AFileThatAnotherProgramHoldsKeepsTheStateOfTheSlotWhenItIsReadAgain()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		string file = _harness.EngineFile("load.bmp");

		await loading.ChooseFileAsync(_harness.UserFile("my loading.bmp", TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200))));

		Assert.IsTrue(loading.ResetCommand.CanExecute(null));

		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await loading.RefreshAsync();

			StringAssert.Contains(loading.StatusText, "TombIDE.Shell.Game.Status.Custom");
			Assert.IsTrue(loading.HasPicture, "The picture that was read before is still shown.");
			Assert.IsNull(loading.Notice, "A locked file is not a problem of the picture.");
		}
	}

	[TestMethod]
	public async Task ASlotThatCannotReadItsFileTheFirstTimeSaysSoAndOffersNoFix()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		string file = _harness.EngineFile("load.bmp");

		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			var page = new GamePageViewModel(_harness.Session, _harness.Parts.GameServices);

			await page.Loaded;

			ImageSlotViewModel loading = page.Images.Find("loading-screen")!;

			Assert.AreEqual("TombIDE.Shell.Game.Status.Unreadable", loading.StatusText);
			Assert.IsFalse(loading.HasPicture);
			Assert.IsFalse(loading.Notice!.Problems.Any(static problem => problem.FixList.Count > 0), "Reset to Default is not offered for a picture that is only locked.");
		}
	}

	[TestMethod]
	public async Task TheUndoOfAProjectIsHiddenWhileAnotherProjectIsInFrontAndNeverTouchesIt()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		string file = _harness.EngineFile("load.bmp");
		byte[] before = File.ReadAllBytes(file);
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));
		ProjectSessionViewModel first = _harness.Session;
		ProjectSessionViewModel other = await _harness.Parts.OpenAsync("Another Project", EngineIds.Trle);

		_harness.Parts.Shell.SwitchTo(first);

		await loading.ChooseFileAsync(_harness.UserFile("my loading.bmp", picture));

		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);

		_harness.Parts.Shell.SwitchTo(other);

		Assert.IsFalse(_harness.Parts.StatusBar.HasAction, "The other project is in front.");

		_harness.Parts.StatusBar.ActionCommand.Execute(null);

		CollectionAssert.AreEqual(picture, File.ReadAllBytes(file), "The Undo of the first project did nothing.");

		_harness.Parts.Shell.SwitchTo(first);

		Assert.IsTrue(_harness.Parts.StatusBar.HasAction, "It is back with its project.");

		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
	}

	[TestMethod]
	public async Task TheUndoWaitsWhileThePageWritesAndStaysOffered()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		string file = _harness.EngineFile("load.bmp");
		byte[] before = File.ReadAllBytes(file);
		byte[] picture = TestImages.Bitmap24(TestImages.Gradient(80, 60, blue: 200));

		await loading.ChooseFileAsync(_harness.UserFile("my loading.bmp", picture));

		using (IDisposable write = _harness.Page.Busy.Begin())
		{
			_harness.Parts.StatusBar.ActionCommand.Execute(null);

			await Task.Delay(100);

			CollectionAssert.AreEqual(picture, File.ReadAllBytes(file), "Nothing was undone while another write runs.");
			Assert.IsTrue(_harness.Parts.StatusBar.HasAction, "The offer stays.");
		}

		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
	}

	[TestMethod]
	public async Task UseBlankAndResetToDefaultActAtOnceAndOfferUndo()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		byte[] before = File.ReadAllBytes(_harness.EngineFile("load.bmp"));

		loading.UseBlankCommand.Execute(null);

		await WaitAsync(() => loading.IsBlank);

		Assert.AreEqual("TombIDE.Shell.Game.Status.Blank.BlackPixel", loading.StatusText);
		Assert.IsFalse(loading.HasPicture, "A blank is not a picture to preview.");
		Assert.IsFalse(loading.UseBlankCommand.CanExecute(null), "The blank is written already.");
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);

		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(_harness.EngineFile("load.bmp")));

		await loading.ChooseFileAsync(_harness.UserFile("other.bmp", TestImages.Bitmap24(TestImages.Gradient(40, 30, blue: 7))));

		Assert.IsTrue(loading.ResetCommand.CanExecute(null));

		loading.ResetCommand.Execute(null);

		await WaitAsync(() => !_harness.Page.Busy.IsBusy && !loading.ResetCommand.CanExecute(null));

		CollectionAssert.AreEqual(before, File.ReadAllBytes(_harness.EngineFile("load.bmp")), "Reset brings back the picture of the package.");
	}

	[TestMethod]
	public async Task ARefusedWriteShowsItsReasonInTheSlotAndLeavesTheFilesAlone()
	{
		_ = await _harness.OpenAsync(EngineIds.Trng);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");
		byte[] before = File.ReadAllBytes(_harness.EngineFile("load.bmp"));

		// The package picture is gone from the templates, so Reset to Default cannot be done.
		File.Delete(Path.Combine(_harness.Game.TemplatesDirectory, "Defaults", "TR4 Resources", "load.bmp"));

		await loading.ChooseFileAsync(_harness.UserFile("other.bmp", TestImages.Bitmap24(TestImages.Gradient(40, 30, blue: 7))));

		loading.ResetCommand.Execute(null);

		await WaitAsync(() => loading.Notice is not null);

		Assert.AreEqual(NoticeSeverity.Error, loading.Notice!.Severity);
		StringAssert.Contains(loading.Notice.Message, "TombIDE.Shell.Game.Slot.Error.DefaultMissing");
		Assert.IsFalse(CollectionEquals(before, File.ReadAllBytes(_harness.EngineFile("load.bmp"))), "The custom picture is still there.");

		loading.Notice.FooterActions[0].Command.Execute(null);

		Assert.IsNull(loading.Notice);
	}

	[TestMethod]
	public async Task TheIntroImageOfTheTombEngineIsAnInformationAndNotAProblem()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Ten);

		ImageSlotViewModel intro = _harness.Slot("intro-image");

		Assert.AreEqual(NoticeSeverity.Information, intro.StatusSeverity, "The template names a picture that no package ships.");
		Assert.AreEqual(0, intro.Problems.Count);
		Assert.AreEqual(0, page.ProblemCount);
		Assert.IsFalse(intro.HasShapeChip, "A slot without a picture has no screen shape chip.");
		Assert.AreEqual("TombIDE.Shell.Game.Action.ChoosePicture", intro.Actions[0].Label);
		Assert.AreEqual("TombIDE.Shell.Game.Action.ScriptLink(Gameflow.lua)", intro.Actions.Single(static action => action.AutomationId.EndsWith("ScriptLink", StringComparison.Ordinal)).Label);
	}

	[TestMethod]
	public async Task TheScreenShapePreviewDrawsWhatTheGameDoesAndTheCaptionSaysSo()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		Assert.IsTrue(legal.HasShapeChip);
		Assert.AreEqual(ScreenShape.SixteenByNine, _harness.Page.Shape.Selected, "The page starts on 16:9.");
		Assert.AreEqual(PreviewMode.Fills, legal.PreviewLayout?.Mode);
		Assert.IsFalse(legal.HasCaption, "No caption strip when the picture simply fills the screen.");

		await _harness.Page.Shape.SelectAsync(ScreenShape.FourByThree);

		Assert.AreEqual(PreviewMode.CroppedAtSides, legal.PreviewLayout?.Mode, "TRX crops a 16:9 picture at the sides on a 4:3 screen.");
		Assert.AreEqual("TombIDE.Shell.Game.Caption.NoVersion(4:3|legal.webp|TombIDE.Shell.Game.Mode.CroppedAtSides)", legal.Caption);
		Assert.AreEqual(4.0 / 3.0, legal.FrameRatio, 0.001);

		await _harness.Page.Shape.SelectAsync(ScreenShape.TwentyOneByNine);

		Assert.AreEqual(PreviewMode.SideBars, legal.PreviewLayout?.Mode, "A narrower picture keeps its shape and gets bars at its sides.");

		ShapeMenuViewModel menu = legal.ShapeMenu ?? throw new AssertFailedException("The chip has a menu.");

		CollectionAssert.AreEqual(new[] { "4:3", "16:10", "16:9", "21:9" }, menu.Items.Select(static item => item.Name).ToArray());
		Assert.IsTrue(menu.Items.Single(static item => item.Shape == ScreenShape.TwentyOneByNine).IsChosen);
		Assert.IsFalse(menu.HasAddVersion, "21:9 is not a shape that TRX has versions for.");
	}

	[TestMethod]
	public async Task ThePageShapeIsRememberedPerUser()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		await _harness.Page.Shape.SelectAsync(ScreenShape.TwentyOneByNine);

		Assert.AreEqual(ScreenShape.TwentyOneByNine, (await _harness.Parts.Settings.LoadAsync()).GamePreviewShape);

		var shape = new ScreenShapeSelection(_harness.Parts.Settings);

		await shape.LoadAsync();

		Assert.AreEqual(ScreenShape.TwentyOneByNine, shape.Selected);
	}

	[TestMethod]
	public async Task AVersionForAShapeIsAddedReplacedAndRemovedFromTheMenuWithUndo()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		await _harness.Page.Shape.SelectAsync(ScreenShape.FourByThree);

		ShapeMenuViewModel menu = legal.ShapeMenu!;

		Assert.AreEqual("TombIDE.Shell.Game.Shape.Add(4:3)", menu.AddVersionText);
		Assert.IsFalse(menu.HasRemoveVersion);

		// A version has the file name of the picture, so a WEBP picture has a WEBP version.
		await legal.ChooseVersionFileAsync(ScreenShape.FourByThree, _harness.UserFile("legal.webp", TestImages.Webp(TestImages.Gradient(120, 90, blue: 99))));

		Assert.IsFalse(legal.HasPending, "A good version is written at once.");
		Assert.IsTrue(File.Exists(_harness.EngineFile("data/images/4x3/legal.webp")));
		StringAssert.Contains(legal.StatusText, "TombIDE.Shell.Game.Status.WithVersion(4:3)");
		Assert.AreEqual(PreviewMode.Fills, legal.PreviewLayout?.Mode, "The 4:3 version fills a 4:3 screen.");
		Assert.IsFalse(legal.HasCaption);
		Assert.AreEqual("TombIDE.Shell.Game.Shape.Replace(4:3)", legal.ShapeMenu!.AddVersionText);
		Assert.AreEqual("TombIDE.Shell.Game.Shape.Remove(4:3)", legal.ShapeMenu.RemoveVersionText);
		Assert.AreEqual("4x3\\legal.webp", legal.ShapeMenu.Items.Single(static item => item.Shape == ScreenShape.FourByThree).Detail);

		legal.ShapeMenu.RemoveVersionCommand.Execute(null);

		await WaitAsync(() => !File.Exists(_harness.EngineFile("data/images/4x3/legal.webp")) && !_harness.Page.Busy.IsBusy);

		Assert.IsFalse(legal.ShapeMenu!.HasRemoveVersion);

		await _harness.UndoAsync();

		Assert.IsTrue(File.Exists(_harness.EngineFile("data/images/4x3/legal.webp")), "Undo brings the version back.");
	}

	[TestMethod]
	public async Task AVersionOfAnotherTypeOffersToSaveBothAsPng()
	{
		_ = await _harness.OpenAsync(EngineIds.Tr1x);

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		await _harness.Page.Shape.SelectAsync(ScreenShape.FourByThree);
		await legal.ChooseVersionFileAsync(ScreenShape.FourByThree, _harness.UserFile("legal.png", TestImages.Png(TestImages.Gradient(120, 90, blue: 99))));

		Assert.IsTrue(legal.HasPending);

		NoticeViewModel notice = legal.Notice ?? throw new AssertFailedException("No notice.");

		Assert.AreEqual("TombIDE.Shell.Game.Problem.VersionFileName.Subject", notice.Problems[0].Subject);
		Assert.AreEqual("TombIDE.Shell.Game.Problem.VersionFileName.Text(legal.webp|WEBP)", notice.Problems[0].Text, "The text names the file of the main picture and its type, not only an extension.");
		Assert.AreEqual("TombIDE.Shell.Game.Fix.SaveBothAsPng", notice.Problems[0].FixList[0].Label);

		notice.FooterActions[^1].Command.Execute(null);

		await WaitAsync(() => !legal.HasPending && !_harness.Page.Busy.IsBusy);

		Assert.IsTrue(File.Exists(_harness.EngineFile("data/images/legal.png")), "The picture is saved as PNG.");
		Assert.IsTrue(File.Exists(_harness.EngineFile("data/images/4x3/legal.png")), "So is its version.");
		StringAssert.Contains(legal.FileLine, "legal.png");
		Assert.IsTrue(legal.ShapeMenu!.RemoveVersionCommand.CanExecute(null), "The menu was made while the write held the page busy; its commands look again when the page is idle (real exe, 8.2f).");
		Assert.IsTrue(legal.ShapeMenu.AddVersionCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task ThePictureOfATombEngineFillsTheScreenAndTheCaptionNamesTheCrop()
	{
		_ = await _harness.OpenAsync(EngineIds.Ten);

		ImageSlotViewModel loading = _harness.Slot("loading-screen");

		await _harness.Page.Shape.SelectAsync(ScreenShape.FourByThree);

		Assert.AreEqual(PreviewMode.CroppedAtSides, loading.PreviewLayout?.Mode);
		Assert.AreEqual("TombIDE.Shell.Game.Caption.Plain(loading.png|TombIDE.Shell.Game.Mode.CroppedAtSides)", loading.Caption);
		Assert.IsFalse(loading.ShapeMenu!.HasAddVersion, "The Tomb Engine has no versions of pictures.");
		Assert.AreEqual("TombIDE.Shell.Game.Shape.Note.Cover", loading.ShapeMenu.Note);

		Assert.IsFalse(_harness.Slot("title-logo").HasShapeChip, "A logo has no chip.");
	}

	[TestMethod]
	public async Task APictureThatTheScriptNamesAndTheProjectLacksIsAProblemWithItsFix()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Tr1x);

		File.Delete(_harness.EngineFile("data/images/legal.webp"));

		await page.RefreshAsync();

		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		Assert.AreEqual(1, page.ProblemCount, "A missing file counts.");
		Assert.AreEqual(1, page.Images.ProblemCount);
		Assert.AreEqual(NoticeSeverity.Warning, legal.StatusSeverity);
		Assert.AreEqual("TombIDE.Shell.Game.Status.Missing(legal.webp)", legal.StatusText);

		NoticeProblem problem = legal.Notice!.Problems.Single();

		Assert.AreEqual("TombIDE.Shell.Game.Problem.Missing.Subject", problem.Subject);
		Assert.AreEqual("TombIDE.Shell.Game.Fix.ResetToDefault", problem.FixList[0].Label);

		problem.FixList[0].Command.Execute(null);

		await WaitAsync(() => page.ProblemCount == 0 && !page.Busy.IsBusy);

		Assert.IsTrue(File.Exists(_harness.EngineFile("data/images/legal.webp")), "Reset to Default restores the file that the script names.");
	}

	[TestMethod]
	public async Task TheNoticeOfASlotSaysAProblemForOneAndProblemsForMore()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Tr1x);
		ImageSlotViewModel legal = _harness.Slot("legal-screen");

		// A version of a shape that is far from the shape of its folder is a problem of the slot; one version, one problem.
		string four3 = _harness.EngineFile("data/images/4x3/legal.webp");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(four3)!);

		File.WriteAllBytes(four3, TestImages.Webp(TestImages.Gradient(100, 20)));

		await page.RefreshAsync();

		Assert.AreEqual(1, legal.Problems.Count);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.HasProblemsOne(TombIDE.Game.Slot.LegalScreen)", legal.Notice!.Message);

		string sixteen10 = _harness.EngineFile("data/images/16x10/legal.webp");

		_ = Directory.CreateDirectory(Path.GetDirectoryName(sixteen10)!);

		File.WriteAllBytes(sixteen10, TestImages.Webp(TestImages.Gradient(100, 20)));

		await page.RefreshAsync();

		Assert.AreEqual(2, legal.Problems.Count);
		Assert.AreEqual("TombIDE.Shell.Game.Slot.HasProblems(TombIDE.Game.Slot.LegalScreen)", legal.Notice!.Message, "More than one problem is not 'a problem'.");
	}

	[TestMethod]
	public void TheSentenceAboutTheFileNamesOfTheVersionsAgreesWithHowManyThereAre()
	{
		var text = new ImageProblemText(EchoLocalizer.Create());
		var problem = new ImageProblem(ImageProblemKind.VersionFileName, [ImageFixKind.SaveBothAsPng]) { FileName = ".webp" };

		Assert.AreEqual("TombIDE.Shell.Game.Problem.VersionFileName.PictureTextOne(WEBP)", text.Sentence(problem, "legal.png", versionCount: 1));
		Assert.AreEqual("TombIDE.Shell.Game.Problem.VersionFileName.PictureText(WEBP)", text.Sentence(problem, "legal.png", versionCount: 2));
		Assert.AreEqual("TombIDE.Shell.Game.Problem.VersionFileName.PictureText(WEBP)", text.Sentence(problem, "legal.png"), "Without a count the plural is the safe one.");
	}

	private static bool CollectionEquals(byte[] first, byte[] second)
		=> first.AsSpan().SequenceEqual(second);

	private static async Task WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The page did not get there.");
	}
}
