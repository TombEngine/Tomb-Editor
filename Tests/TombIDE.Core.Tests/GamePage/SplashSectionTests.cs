using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core.Game;
using TombIDE.Core.Launching;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The Splash screen section of the Game page (plan step 8.2d, design U01, U04, U05): the settings of <c>splash.xml</c> are saved as they change, debounced, with Undo for Restore Defaults;
/// the picture is checked like the others; Live Preview runs the launcher.
/// </summary>
[TestClass]
public class SplashSectionTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	private async Task<SplashSettings> ReadAsync()
		=> (await new SplashSettingsStore().ReadAsync(() => _harness.Project)).Settings;

	private string SplashFile => Path.Combine(_harness.Project.EngineRoot, "splash.xml");

	// Opens the page with a change that waits to be written: the debounce is never run by itself, so the change is in the model and not in the file.
	private async Task<(GamePageViewModel Page, SplashColor Changed)> OpenWithAPendingChangeAsync(string engine = EngineIds.Trng, bool withPicture = false)
	{
		_harness.Parts.GameDispatcher.Inner = new ManualDispatcher();

		GamePageViewModel page = await _harness.OpenAsync(engine);
		var changed = new SplashColor(11, 22, 33);

		// The Game page is the page in front, as it is when the user changes a setting.
		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Game));

		if (withPicture)
			await page.Splash.Picture.ChooseFileAsync(_harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30))));

		page.Splash.FontColor = changed;

		Assert.IsTrue(page.Splash.HasPendingSave, "The change waits for its 400 ms.");
		Assert.AreNotEqual(changed, (await ReadAsync()).FontColor, "It is not in the file yet.");

		return (page, changed);
	}

	[TestMethod]
	public async Task LivePreviewWritesWhatWaitsBeforeTheLauncherReadsTheFile()
	{
		(GamePageViewModel page, SplashColor changed) = await OpenWithAPendingChangeAsync(withPicture: true);
		SplashColor? seen = null;

		_harness.Parts.Starter.OnStart = () => seen = SplashSettingsStore.Parse(File.ReadAllText(SplashFile)).FontColor;

		await page.Splash.LivePreviewCommand.ExecuteAsync(null);

		Assert.AreEqual(changed, seen, "The launcher found the new colour in the file when it started.");
		Assert.AreEqual(1, _harness.Parts.Starter.Programs.Count);
		Assert.IsFalse(page.Splash.HasPendingSave);
	}

	[TestMethod]
	public async Task LaunchGameWritesWhatWaitsBeforeTheGameStarts()
	{
		// The Tomb Engine has a game that can start without a compiled script.
		(GamePageViewModel page, SplashColor changed) = await OpenWithAPendingChangeAsync(EngineIds.Ten);
		SplashColor? seen = null;

		_harness.Parts.Starter.OnStart = () => seen = SplashSettingsStore.Parse(File.ReadAllText(SplashFile)).FontColor;

		GameLaunchDecision decision = await _harness.Session.Actions.LaunchGameAsync();

		Assert.AreEqual(GameLaunchStatus.Ready, decision.Status);
		Assert.AreEqual(changed, seen, "The launcher of the game found the new colour in the file.");
		Assert.IsFalse(page.Splash.HasPendingSave);
	}

	[TestMethod]
	public async Task LeavingThePageWritesWhatWaits()
	{
		(GamePageViewModel page, SplashColor changed) = await OpenWithAPendingChangeAsync();

		Assert.IsTrue(_harness.Session.NavigateTo(ShellPageIds.Levels));

		await WaitAsync(() => !page.Splash.HasPendingSave);

		Assert.AreEqual(changed, (await ReadAsync()).FontColor);
	}

	[TestMethod]
	public async Task ClosingTheProjectWritesWhatWaits()
	{
		(GamePageViewModel page, SplashColor changed) = await OpenWithAPendingChangeAsync();
		string file = SplashFile;

		Assert.IsTrue(await _harness.Parts.Shell.CloseSessionAsync(_harness.Session));
		Assert.IsFalse(page.Splash.HasPendingSave);
		Assert.AreEqual(changed, SplashSettingsStore.Parse(File.ReadAllText(file)).FontColor, "The change that was less than 400 ms old is not lost.");
	}

	[TestMethod]
	public async Task AFailedWriteIsToldAndLeavesNoMessageOfTheChangeThatAskedForIt()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		splash.Accent = SplashAccent.None;

		await splash.FlushAsync();

		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message);

		// Another program reads the file and does not let it be replaced: Restore Defaults is not written.
		using (var held = new FileStream(SplashFile, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			splash.RestoreDefaultsCommand.Execute(null);

			await splash.FlushAsync();

			Assert.AreEqual("TombIDE.Shell.Game.Splash.SaveFailed", splash.Notice?.Message);
			Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message, "Nothing says that the defaults were restored.");
			Assert.IsFalse(_harness.Parts.StatusBar.HasAction, "There is no Undo of a change that was not written.");
		}

		splash.TopBar.EndAlpha = 99;

		await splash.FlushAsync();

		Assert.IsNull(splash.Notice, "The next write that succeeds takes the notice away.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message, "It reports its own message, not the one of the write that failed.");
		Assert.AreEqual(99, (await ReadAsync()).TopBar.EndAlpha);
	}

	[TestMethod]
	public async Task LivePreviewDoesNotShowTheOldFileWhenTheWriteFailed()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		await page.Splash.Picture.ChooseFileAsync(_harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30))));

		page.Splash.Accent = SplashAccent.None;

		await page.Splash.FlushAsync();

		page.Splash.TopBar.EndAlpha = 42;

		using (var held = new FileStream(SplashFile, FileMode.Open, FileAccess.Read, FileShare.Read))
		{
			await page.Splash.LivePreviewCommand.ExecuteAsync(null);
		}

		Assert.AreEqual(0, _harness.Parts.Starter.Programs.Count, "The preview would have shown the file without the change.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.SaveFailed", page.Splash.Notice?.Message);
	}

	[TestMethod]
	public async Task AWriteThatTheStoreRefusesIsAFailureAndTheFileStatusIsApplied()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		splash.Accent = SplashAccent.None;

		await splash.FlushAsync();

		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message);

		// The user edits the file in another program and leaves it invalid; the page does not read it again while it stays shown.
		File.WriteAllText(SplashFile, "<Configuration><WindowAccent>DISABLED");

		Assert.IsTrue(splash.CanEditSettings, "The page has not looked at the file since.");

		splash.RestoreDefaultsCommand.Execute(null);

		await splash.FlushAsync();

		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message, "Nothing says that the defaults were restored.");
		Assert.IsFalse(_harness.Parts.StatusBar.HasAction, "There is no Undo of a change that was not written.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.FileInvalid", splash.Notice?.Message);
		Assert.IsFalse(splash.CanEditSettings, "The controls follow the file status.");
		Assert.IsFalse(splash.RestoreDefaultsCommand.CanExecute(null));
		Assert.AreEqual("<Configuration><WindowAccent>DISABLED", File.ReadAllText(SplashFile), "The file is as the user left it.");
	}

	[TestMethod]
	public async Task TheUndoOfRestoreDefaultsThatTheStoreRefusesDoesNotSayThatTheSettingsAreBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		splash.Accent = SplashAccent.None;

		await splash.FlushAsync();

		splash.RestoreDefaultsCommand.Execute(null);

		await splash.FlushAsync();

		Assert.AreEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message);

		File.WriteAllText(SplashFile, "this is not xml at all");

		_harness.Parts.StatusBar.ActionCommand.Execute(null);

		await splash.FlushAsync();

		Assert.AreEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message, "The message of the undo is not reported over a write that did not happen.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.FileInvalid", splash.Notice?.Message);
		Assert.IsFalse(splash.CanEditSettings);
	}

	[TestMethod]
	public async Task LivePreviewDoesNotRunAfterAWriteThatTheStoreRefused()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		await page.Splash.Picture.ChooseFileAsync(_harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30))));

		page.Splash.Accent = SplashAccent.None;

		await page.Splash.FlushAsync();

		File.WriteAllText(SplashFile, "this is not xml at all");

		page.Splash.TopBar.EndAlpha = 42;

		await page.Splash.LivePreviewCommand.ExecuteAsync(null);

		Assert.AreEqual(0, _harness.Parts.Starter.Programs.Count, "The preview would have shown the file without the change.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.FileInvalid", page.Splash.Notice?.Message);
	}

	// A second page on the same project, whose store of splash.xml the test can hold.
	private async Task<(SplashSectionViewModel Splash, GatedSplashStore Store)> OpenWithGatedStoreAsync()
	{
		// The debounce is never run by itself, so a change is written when the test flushes it.
		_harness.Parts.GameDispatcher.Inner = new ManualDispatcher();

		_ = await _harness.OpenAsync(EngineIds.Trng);

		GameServices real = _harness.Parts.GameServices;
		var store = new GatedSplashStore(real.Splash);
		var page = new GamePageViewModel(_harness.Session, real with { Splash = store });

		await page.Loaded;

		return (page.Splash, store);
	}

	[TestMethod]
	public async Task TheMessageOfARestoreIsNotReportedByTheSaveThatWasUnderWayWhenItWasAsked()
	{
		(SplashSectionViewModel splash, GatedSplashStore store) = await OpenWithGatedStoreAsync();

		splash.Accent = SplashAccent.None;
		store.HoldNextWrite();

		Task first = splash.FlushAsync();

		Assert.AreEqual(1, store.WritesStarted, "The first save is under way.");

		// Restore Defaults is asked while it is: its message and its Undo belong to the save that follows.
		splash.RestoreDefaultsCommand.Execute(null);
		store.Release();

		await first;

		Assert.AreNotEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message, "The defaults are not written yet.");
		Assert.IsFalse(_harness.Parts.StatusBar.HasAction);

		await splash.FlushAsync();

		Assert.AreEqual(SplashSettings.Default, await ReadAsync());
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message);
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction);
	}

	[TestMethod]
	public async Task AFailedSaveThatWasUnderWayDoesNotTakeTheUndoOfARestoreAway()
	{
		(SplashSectionViewModel splash, GatedSplashStore store) = await OpenWithGatedStoreAsync();

		splash.Accent = SplashAccent.None;

		await splash.FlushAsync();

		splash.TopBar.EndAlpha = 5;
		store.HoldNextWrite(new IOException("The file is held."));

		Task first = splash.FlushAsync();

		splash.RestoreDefaultsCommand.Execute(null);
		store.Release();

		await first;

		Assert.AreEqual("TombIDE.Shell.Game.Splash.SaveFailed", splash.Notice?.Message);

		await splash.FlushAsync();

		Assert.AreEqual(SplashSettings.Default, await ReadAsync());
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message, "The Restore that came after the failure has its own message.");
		Assert.IsTrue(_harness.Parts.StatusBar.HasAction, "And its Undo.");
		Assert.IsNull(splash.Notice);
	}

	[TestMethod]
	public async Task ASaveThatWasCancelledDoesNotStopTheSavesThatFollowIt()
	{
		(SplashSectionViewModel splash, GatedSplashStore store) = await OpenWithGatedStoreAsync();

		splash.Accent = SplashAccent.None;
		store.HoldNextWrite(new OperationCanceledException());

		Task first = splash.FlushAsync();

		store.Release();

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => first);

		splash.TopBar.EndAlpha = 99;

		await splash.FlushAsync();

		Assert.AreEqual(99, (await ReadAsync()).TopBar.EndAlpha, "The save after the cancelled one was made.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task ARefreshWaitsForTheSaveThatIsUnderWayAndKeepsWhatItWrites()
	{
		(SplashSectionViewModel splash, GatedSplashStore store) = await OpenWithGatedStoreAsync();
		int readsBefore = store.Reads;

		splash.Accent = SplashAccent.None;
		store.HoldNextWrite();

		Task save = splash.FlushAsync();
		Task refresh = splash.RefreshAsync();

		await Task.Delay(100);

		Assert.IsFalse(refresh.IsCompleted, "The refresh waits for the write.");
		Assert.AreEqual(readsBefore, store.Reads, "It has not read the old file.");

		store.Release();

		await save;
		await refresh;

		Assert.AreEqual(SplashAccent.None, splash.Accent, "The page shows what was written, not the file as it was.");
		Assert.AreEqual(SplashAccent.None, (await ReadAsync()).WindowAccent);
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadAsSettingsIsToldAndLeftAloneAndTheControlsAreOff()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;
		string file = Path.Combine(_harness.Project.EngineRoot, "splash.xml");

		Assert.IsTrue(splash.CanEditSettings);
		Assert.IsNull(splash.Notice);

		await splash.FlushAsync();

		File.WriteAllText(file, "<Configuration><WindowAccent>DISABLED");

		await splash.RefreshAsync();

		Assert.IsFalse(splash.CanEditSettings);
		Assert.IsFalse(splash.AreBarsEditable);
		Assert.IsFalse(splash.RestoreDefaultsCommand.CanExecute(null));
		Assert.AreEqual(NoticeSeverity.Error, splash.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Splash.FileInvalid", splash.Notice!.Message);

		// The controls are disabled; an edit that reaches the model all the same is not written.
		splash.Accent = SplashAccent.None;
		splash.DisplayTimeSeconds = 4.0;
		splash.TopBar.StartAlpha = 20;

		Assert.IsFalse(splash.HasPendingSave);

		await splash.FlushAsync();

		Assert.AreEqual("<Configuration><WindowAccent>DISABLED", File.ReadAllText(file), "The file is as the user left it.");

		// Mended, it can be changed again.
		File.WriteAllText(file, File.ReadAllText(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "splash.xml")));

		await splash.RefreshAsync();

		Assert.IsTrue(splash.CanEditSettings);
		Assert.IsNull(splash.Notice);
		Assert.AreEqual(splash.AreBarsEnabled, splash.AreBarsEditable, "The bars follow the picture again.");
	}

	[TestMethod]
	public async Task AFileThatAnotherProgramHoldsIsToldAsUnreadable()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;
		string file = Path.Combine(_harness.Project.EngineRoot, "splash.xml");

		await splash.FlushAsync();

		File.WriteAllText(file, File.ReadAllText(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "splash.xml")));

		byte[] before = File.ReadAllBytes(file);

		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await splash.RefreshAsync();

			Assert.IsFalse(splash.CanEditSettings);
			Assert.AreEqual("TombIDE.Shell.Game.Splash.FileUnreadable", splash.Notice?.Message);
		}

		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
	}

	[TestMethod]
	public async Task TheSettingsOfTheFileAreShownInTheControls()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		Assert.AreEqual(SplashSettings.Default, splash.Settings);
		Assert.AreEqual(SplashGradientFlow.TopToBottom, splash.TopBar.Flow);
		Assert.AreEqual(192, splash.TopBar.StartAlpha);
		Assert.AreEqual(new SplashColor(0x40, 0x40, 0x40), splash.TopBar.StartColor);
		Assert.AreEqual(SplashColor.White, splash.FontColor);
		Assert.AreEqual(SplashAccent.AcrylicBlur, splash.Accent);
		Assert.AreEqual(1.5, splash.DisplayTimeSeconds, 0.0001, "The time is shown in seconds.");
		CollectionAssert.AreEqual(new[] { SplashAccent.None, SplashAccent.AcrylicBlur }, splash.AccentChoices.Select(static choice => choice.Value).ToArray(), "The page offers the two accents that the launcher was built with.");
		CollectionAssert.AreEqual(
			new[] { SplashGradientFlow.LeftToRight, SplashGradientFlow.TopToBottom, SplashGradientFlow.RightToLeft, SplashGradientFlow.BottomToTop },
			splash.FlowChoices.Select(static choice => choice.Value).ToArray());
	}

	[TestMethod]
	public async Task AChangeIsSavedAtOnceAndTheStatusBarSaysSo()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		splash.BottomBar.EndColor = new SplashColor(1, 2, 3);
		splash.BottomBar.EndAlpha = 77;
		splash.TopBar.Flow = SplashGradientFlow.LeftToRight;
		splash.Accent = SplashAccent.None;
		splash.DisplayTimeSeconds = 2.5;
		splash.FontColor = new SplashColor(250, 240, 230);

		await splash.FlushAsync();

		SplashSettings saved = await ReadAsync();

		Assert.AreEqual(new SplashColor(1, 2, 3), saved.BottomBar.EndColor);
		Assert.AreEqual(77, saved.BottomBar.EndAlpha);
		Assert.AreEqual(SplashGradientFlow.LeftToRight, saved.TopBar.Flow);
		Assert.AreEqual(SplashAccent.None, saved.WindowAccent);
		Assert.AreEqual(2500, saved.DisplayTimeMilliseconds, "The file keeps milliseconds.");
		Assert.AreEqual(new SplashColor(250, 240, 230), saved.FontColor);
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Saved", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task ValuesOutOfTheirRangeAreBroughtIntoIt()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		page.Splash.TopBar.StartAlpha = 900;
		page.Splash.DisplayTimeSeconds = 9.0;

		await page.Splash.FlushAsync();

		Assert.AreEqual(255, page.Splash.TopBar.StartAlpha);
		Assert.AreEqual(5.0, page.Splash.DisplayTimeSeconds, 0.0001);

		SplashSettings saved = await ReadAsync();

		Assert.AreEqual(255, saved.TopBar.StartAlpha);
		Assert.AreEqual(5000, saved.DisplayTimeMilliseconds);
	}

	[TestMethod]
	public async Task ChangesThatFollowEachOtherAreOneWriteAfterTheLastOne()
	{
		var scheduler = new ManualDispatcher();

		_harness.Parts.GameDispatcher.Inner = scheduler;

		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string file = Path.Combine(_harness.Project.EngineRoot, "splash.xml");
		DateTime before = File.GetLastWriteTimeUtc(file);

		page.Splash.TopBar.StartAlpha = 10;
		page.Splash.TopBar.StartAlpha = 20;
		page.Splash.TopBar.StartAlpha = 30;

		Assert.IsTrue(page.Splash.HasPendingSave);
		Assert.AreEqual(1, scheduler.Pending, "A new change replaces the write that was waiting.");
		Assert.AreEqual(192, (await ReadAsync()).TopBar.StartAlpha, "Nothing is written before the last change settles.");
		Assert.AreEqual(before, File.GetLastWriteTimeUtc(file));

		scheduler.RunPending();

		await WaitAsync(() => !page.Splash.HasPendingSave);
		await WaitAsync(() => _harness.Parts.StatusBar.Message == "TombIDE.Shell.Game.Splash.Saved");

		Assert.AreEqual(30, (await ReadAsync()).TopBar.StartAlpha);
	}

	[TestMethod]
	public async Task RestoreDefaultsAsksNothingAndUndoPutsTheSettingsBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		splash.Accent = SplashAccent.None;
		splash.TopBar.EndAlpha = 5;

		await splash.FlushAsync();

		splash.RestoreDefaultsCommand.Execute(null);

		await splash.FlushAsync();

		Assert.AreEqual(SplashSettings.Default, await ReadAsync());
		Assert.AreEqual(SplashSettings.Default, splash.Settings);
		Assert.AreEqual("TombIDE.Shell.Game.Splash.Restored", _harness.Parts.StatusBar.Message);
		Assert.AreEqual(0, _harness.Parts.Prompts.Confirmations.Count, "Restore Defaults asks nothing.");

		_harness.Parts.StatusBar.ActionCommand.Execute(null);

		await splash.FlushAsync();

		SplashSettings back = await ReadAsync();

		Assert.AreEqual(SplashAccent.None, back.WindowAccent);
		Assert.AreEqual(5, back.TopBar.EndAlpha);
	}

	[TestMethod]
	public async Task TheBarsAreForAPictureAndTheSectionSaysSoUntilThereIsOne()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		Assert.IsFalse(splash.HasPicture);
		Assert.IsFalse(splash.AreBarsEnabled);
		Assert.AreEqual("TombIDE.Shell.Game.Status.NotSet.splash", splash.Picture.StatusText);
		Assert.IsFalse(splash.LivePreviewCommand.CanExecute(null), "Live Preview is not offered without a picture.");
		Assert.AreEqual("TombIDE.Shell.Game.Splash.LivePreview.NoPicture", splash.LivePreviewTooltip);
		Assert.AreEqual(0, page.ProblemCount, "No picture is not a problem.");
		Assert.AreEqual("TombIDE.Shell.Game.Action.ChoosePicture", splash.Picture.Actions[0].Label);

		await splash.Picture.ChooseFileAsync(_harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30))));

		Assert.IsTrue(splash.HasPicture);
		Assert.IsTrue(splash.AreBarsEnabled);
		Assert.IsTrue(File.Exists(Path.Combine(_harness.Project.EngineRoot, "splash.bmp")));
		Assert.IsTrue(splash.Picture.RemoveCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task APictureOfTheWrongShapeWaitsWithFitAndFillAndRemoveAndUndoActAtOnce()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		SplashSectionViewModel splash = page.Splash;

		await splash.Picture.ChooseFileAsync(_harness.UserFile("wide.png", TestImages.Png(TestImages.Gradient(1200, 400, blue: 30))));

		Assert.IsTrue(splash.Picture.HasPending);

		NoticeProblem problem = splash.Picture.Notice!.Problems.Single();

		Assert.AreEqual("TombIDE.Shell.Game.Problem.Size.Subject", problem.Subject);
		CollectionAssert.AreEqual(new[] { "TombIDE.Shell.Game.Fix.Fit", "TombIDE.Shell.Game.Fix.Fill" }, problem.FixList.Select(static fix => fix.Label).ToArray(), "A picture that is not 2 to 1 gets Fit or Fill.");
		Assert.AreEqual(1, page.Splash.ProblemCount);

		problem.FixList[1].Command.Execute(null);

		await WaitAsync(() => splash.HasPicture && !page.Busy.IsBusy);

		Assert.AreEqual(0, page.ProblemCount);

		splash.Picture.RemoveCommand.Execute(null);

		await WaitAsync(() => !splash.HasPicture && !page.Busy.IsBusy);

		Assert.IsFalse(File.Exists(Path.Combine(_harness.Project.EngineRoot, "splash.bmp")));
		Assert.AreEqual("TombIDE.Shell.Game.Slot.Removed(TombIDE.Game.Splash.Picture)", _harness.Parts.StatusBar.Message);

		await _harness.UndoAsync();

		Assert.IsTrue(splash.HasPicture, "Undo brings the picture back.");
	}

	[TestMethod]
	public async Task LivePreviewRunsTheLauncherWhenThereIsAPictureAndItIsTheLauncherOfTombIde()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		await page.Splash.Picture.ChooseFileAsync(_harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30))));

		Assert.IsTrue(page.Splash.LivePreviewCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.Game.Splash.LivePreview.Ready", page.Splash.LivePreviewTooltip);

		page.Splash.LivePreviewCommand.Execute(null);

		(string fileName, string[] arguments, _) = _harness.Parts.Starter.Programs.Single();

		Assert.AreEqual(_harness.Project.FindProjectLauncher(), fileName);
		CollectionAssert.AreEqual(new[] { "-p" }, arguments);
	}

	private static async Task WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The page did not get there.");
	}

	/// <summary>A dispatcher that keeps what is scheduled until a test runs it, with the latest write of a series being the only one that is waiting.</summary>
	private sealed class ManualDispatcher : IUiDispatcher
	{
		private readonly List<Action> _scheduled = [];

		public int Pending => _scheduled.Count;

		public void RunPending()
		{
			Action[] due = [.. _scheduled];

			_scheduled.Clear();

			foreach (Action action in due)
				action();
		}

		public bool CheckAccess()
			=> true;

		public void VerifyAccess()
		{ }

		public void Invoke(Action callback)
			=> callback();

		public T Invoke<T>(Func<T> callback)
			=> callback();

		public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
		{
			if (cancellationToken.IsCancellationRequested)
				return Task.FromCanceled(cancellationToken);

			callback();

			return Task.CompletedTask;
		}

		public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
			=> callback();

		public IDisposable Schedule(TimeSpan delay, Action callback)
		{
			_scheduled.Add(callback);

			return new Cancel(this, callback);
		}

		private sealed class Cancel(ManualDispatcher owner, Action callback) : IDisposable
		{
			public void Dispose()
				=> owner._scheduled.Remove(callback);
		}
	}
}
