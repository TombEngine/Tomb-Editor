using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The Launcher icon section of the Game page (plan step 8.2d, design U01, U05b, U08): the images of the icon, the check of the sizes with the fix that adds the small ones, Change Icon...
/// and Reset to Default, each with Undo.
/// </summary>
[TestClass]
public class LauncherIconSectionTests
{
	private GamePageHarness _harness = null!;

	[TestInitialize]
	public void CreateHarness()
		=> _harness = new GamePageHarness();

	[TestCleanup]
	public void DisposeHarness()
		=> _harness.Dispose();

	private static RasterImage Picture(int size, byte blue)
		=> TestImages.Gradient(size, size, blue: blue);

	private static byte[] IcoBytes(params (int Size, byte Blue)[] images)
		=> IcoCodec.Encode(new IconImageSet(images.Select(image => image.Size >= 256 ? IconImage.FromPng(Picture(image.Size, image.Blue)) : IconImage.FromBitmap(Picture(image.Size, image.Blue)))));

	private async Task<LauncherIconState> ReadAsync()
		=> await new LauncherIconService(_harness.Game.Resources).ReadAsync(() => _harness.Project);

	[TestMethod]
	public async Task TheSectionShowsTheImagesOfTheIconLargestFirstAndSaysThatItIsTheDefault()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		LauncherIconSectionViewModel icon = page.Icon;

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, icon.Images.Where(static image => !image.IsOptional).Select(static image => image.Size).ToArray(), "The sizes that Windows needs, largest first.");
		Assert.IsTrue(icon.Images.All(static image => !image.IsMissing));
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Default", icon.SourceText);
		Assert.IsNull(icon.Notice);
		Assert.IsTrue(icon.ChangeCommand.CanExecute(null));
		Assert.IsFalse(icon.ResetCommand.CanExecute(null), "Reset to Default is disabled while the icon is the default.");
		Assert.AreEqual(0, icon.ProblemCount);
	}

	[TestMethod]
	public async Task TheTileIsTheLargestImageAtTheSizeThatExplorerDrawsInItsLargeIconsView()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		LauncherIconSectionViewModel icon = page.Icon;

		Assert.AreEqual(96, icon.TileSize, "Measured in Explorer at 100 % display scaling: the icon of an executable covers the 96 px cell of the Large icons view.");
		Assert.AreEqual(96, LauncherIconSizes.LargeIconsView);
		Assert.AreEqual(256, icon.TilePixels?.Width, "The tile shows the 256 px image, scaled down.");
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Tile(96)", icon.TileLabel, "It is labelled as scaled, with the size.");

		// The mosaic: 256 on the left, the scaled tile at the top of the right column and the sizes that the icon holds under it, largest first; nothing for a size that it lacks.
		Assert.AreEqual(256, icon.Largest?.Size);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Tile(96)", icon.Tile?.Label, "The tile keeps its label that says it is scaled.");
		CollectionAssert.AreEqual(new[] { 48, 32, 24, 16 }, icon.SmallImages.Select(static image => image.Size).ToArray());
	}

	[TestMethod]
	public async Task WithNo256ImageTheLargeSlotAndTheTileShowTheLargestImageAsItIsWithTheFallbackFrame()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string launcher = _harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromBitmap(Picture(48, 11)), IconImage.FromBitmap(Picture(32, 12)), IconImage.FromBitmap(Picture(16, 13))])));

		await page.Icon.RefreshAsync();

		IconSlotViewModel large = page.Icon.Largest!;

		Assert.AreEqual(256, large.Size);
		Assert.IsTrue(large.IsFallback);
		Assert.AreEqual(48, large.DrawnSize, "Not stretched: the 48 px image at its own size, centred.");

		IconTileViewModel tile = page.Icon.Tile!;

		Assert.IsTrue(tile.IsFallback, "The tile has the dashed frame too.");
		Assert.AreEqual(96, tile.Size, "The cell is the size of the tile.");
		Assert.AreEqual(48, tile.DrawnSize, "The image is not enlarged.");
		Assert.AreEqual("TombIDE.Shell.Game.Icon.TileFallback(48)", tile.Label, "It says what Windows uses, not that it is scaled.");
	}

	[TestMethod]
	public async Task AnIconThatHoldsOnlyAFewSizesKeepsItsSlotsAndFillsTheMissingOnesWithWhatWindowsDraws()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		// The service never writes an icon that lacks a size, so the test writes one with the writer of the Toolkit: 256, 48 and 16 px.
		string launcher = _harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromPng(Picture(256, 10)), IconImage.FromBitmap(Picture(48, 11)), IconImage.FromBitmap(Picture(16, 12))])));

		await page.Icon.RefreshAsync();


		Assert.AreEqual(256, page.Icon.Largest?.Size);
		CollectionAssert.AreEqual(new[] { 48, 32, 16 }, page.Icon.SmallImages.Select(static slot => slot.Size).ToArray(), "The slots do not collapse.");

		IconSlotViewModel thirtyTwo = page.Icon.SmallImages[1];

		Assert.IsTrue(thirtyTwo.IsFallback);
		Assert.AreEqual(32, thirtyTwo.DrawnSize, "The 48 px image, scaled down.");
		Assert.AreEqual("TombIDE.Shell.Game.Icon.SlotFallbackName(32|48)", thirtyTwo.AutomationName, "Its UI Automation name says that it is a fallback.");
		Assert.IsFalse(page.Icon.SmallImages[0].IsFallback);
	}

	[TestMethod]
	public async Task TheSurfaceStartsOnTheThemeAndTheChoiceIsKeptButNotSaved()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		LauncherIconSectionViewModel icon = page.Icon;
		var changed = new List<string?>();

		icon.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		Assert.IsFalse(icon.IsLightSurface, "Dark until told otherwise.");
		Assert.IsTrue(icon.IsDarkSurface);

		icon.StartOnTheme(isLight: true);

		Assert.IsTrue(icon.IsLightSurface, "The view starts the section on the theme of the application.");
		Assert.IsFalse(icon.IsDarkSurface);
		CollectionAssert.IsSubsetOf(new[] { nameof(LauncherIconSectionViewModel.IsLightSurface), nameof(LauncherIconSectionViewModel.IsDarkSurface) }, changed);

		icon.IsDarkSurface = true;
		icon.StartOnTheme(isLight: true);

		Assert.IsFalse(icon.IsLightSurface, "A choice of the user is not undone when the page is shown again.");
	}

	[TestMethod]
	public async Task AnIconFileThatCannotBeReadNamesTheFileAndNeverTheTextOfTheException()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string file = _harness.UserFile("mine.ico", IcoBytes((256, 10), (48, 11), (32, 12), (16, 13)));

		using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
		{
			await page.Icon.ChooseFileAsync(file);
		}

		Assert.AreEqual(NoticeSeverity.Error, page.Icon.Notice?.Severity);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.ReadFailed(mine.ico)", page.Icon.Notice!.Message);
	}

	[TestMethod]
	public async Task AnIconWithEverySizeIsWrittenAtOnceAndUndoBringsTheOldOneBack()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		byte[] before = File.ReadAllBytes(_harness.Project.FindProjectLauncher()!);
		string file = _harness.UserFile("mine.ico", IcoBytes((256, 10), (48, 11), (32, 12), (16, 13), (24, 14)));

		await page.Icon.ChooseFileAsync(file);

		Assert.AreEqual("TombIDE.Shell.Game.Icon.Custom", page.Icon.SourceText);
		Assert.IsTrue(page.Icon.ResetCommand.CanExecute(null));
		CollectionAssert.AreEqual(new[] { 256, 48, 32, 24, 16 }, page.Icon.Images.Select(static image => image.Size).ToArray(), "The optional size is shown when the icon has it.");
		Assert.IsTrue(page.Icon.Images.Single(static image => image.Size == 24).IsOptional);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Used", _harness.Parts.StatusBar.Message);

		await _harness.UndoAsync();

		CollectionAssert.AreEqual(before, File.ReadAllBytes(_harness.Project.FindProjectLauncher()!));
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Default", page.Icon.SourceText);
	}

	[TestMethod]
	public async Task AnIconThatIsWrittenOrTakenBackTellsTheRowsThatShowItThoughTheLauncherKeepsItsPath()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		SwitcherProjectViewModel row = _harness.Parts.Switcher.Entries.OfType<SwitcherProjectViewModel>().Single();
		string launcher = _harness.Project.FindProjectLauncher()!;

		await row.LauncherLoaded;

		Assert.AreEqual(0, row.LauncherIconVersion);

		var changed = new List<string?>();

		row.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

		await page.Icon.ChooseFileAsync(_harness.UserFile("mine.ico", IcoBytes((256, 10), (48, 11), (32, 12), (16, 13))));

		Assert.AreEqual(1, row.LauncherIconVersion);
		Assert.AreEqual(launcher, row.LauncherPath, "The path stays; the icon inside the launcher is what changed.");
		CollectionAssert.Contains(changed, nameof(SwitcherProjectViewModel.LauncherIconVersion));
		Assert.AreEqual(1, await OpenStartPageRowVersionAsync(1), "The row of the start page is made again with the new version.");

		await _harness.UndoAsync();

		Assert.AreEqual(2, row.LauncherIconVersion, "Taking the change back changes the icon again.");
		Assert.AreEqual(2, await OpenStartPageRowVersionAsync(2));
	}

	// The rows are rebuilt on a pool thread continuation, so the row with the version is waited for, and a read that meets the rebuild reads again.
	private async Task<int?> OpenStartPageRowVersionAsync(int expected)
	{
		int? version = null;

		for (int attempt = 0; attempt < 200 && version != expected; attempt++)
		{
			try
			{
				version = _harness.Parts.StartPage.Items.OfType<StartPageProjectRow>().SingleOrDefault(static candidate => candidate.IsOpen)?.LauncherIconVersion;
			}
			catch (Exception exception) when (exception is InvalidOperationException or IndexOutOfRangeException or ArgumentException)
			{
				// The list is being rebuilt.
			}

			if (version != expected)
				await Task.Delay(10);
		}

		return version;
	}

	[TestMethod]
	public async Task AnIconThatLacksTheSmallSizesWaitsAndTheFixMakesThemFromTheLargeImage()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		byte[] ico = IcoBytes((256, 10), (48, 11));
		string file = _harness.UserFile("partial.ico", ico);

		await page.Icon.ChooseFileAsync(file);

		Assert.IsTrue(page.Icon.HasPending);

		NoticeViewModel notice = page.Icon.Notice ?? throw new AssertFailedException("An icon that lacks sizes has a notice.");

		Assert.AreEqual(NoticeSeverity.Warning, notice.Severity);
		Assert.AreEqual(1, notice.Problems.Count);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.AddSizes(TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16))", notice.Problems[0].FixList[0].Label);
		Assert.AreEqual("General/plus_math", notice.Problems[0].FixList[0].IconKey, "An Add action has the small plus.");
		Assert.AreEqual(1, page.ProblemCount, "The waiting icon is one problem.");
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Default", page.Icon.SourceText, "Nothing was written.");
		CollectionAssert.AreEqual(ico, File.ReadAllBytes(file));

		notice.FooterActions[^1].Command.Execute(null);

		await WaitAsync(() => !page.Icon.HasPending && !page.Busy.IsBusy);

		LauncherIconState state = await ReadAsync();

		CollectionAssert.AreEqual(new[] { 256, 48, 32, 16 }, state.Images.Select(static image => image.Width).ToArray());
		Assert.AreEqual(0, page.ProblemCount);
		CollectionAssert.AreEqual(ico, File.ReadAllBytes(file), "The file of the user is never changed.");
	}

	[TestMethod]
	public async Task TheWarningAboutTheSizesAgreesWithHowManyThereAreAndSaysWhichCannotBeMade()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		// One size that the largest image can make: "it", with its own text.
		await page.Icon.ChooseFileAsync(_harness.UserFile("one.ico", IcoBytes((256, 10), (48, 11), (32, 12))));

		Assert.AreEqual("TombIDE.Shell.Game.Icon.LacksOne(TombIDE.Shell.Game.Icon.Sizes(16))", page.Icon.Notice!.Problems[0].Text);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.AddSizes(TombIDE.Shell.Game.Icon.Sizes(16))", page.Icon.Notice.Problems[0].FixList[0].Label);

		// Two that it can make: "them".
		await page.Icon.ChooseFileAsync(_harness.UserFile("two.ico", IcoBytes((256, 10), (48, 11))));

		Assert.AreEqual("TombIDE.Shell.Game.Icon.Lacks(TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16))", page.Icon.Notice!.Problems[0].Text);

		// One that it cannot make (nothing is made larger than the image it comes from).
		await page.Icon.ChooseFileAsync(_harness.UserFile("none-one.ico", IcoBytes((48, 11), (32, 12), (16, 13))));

		Assert.AreEqual("TombIDE.Shell.Game.Icon.LacksNoFixOne(TombIDE.Shell.Game.Icon.Sizes(256))", page.Icon.Notice!.Problems[0].Text);

		// Two that it cannot make.
		await page.Icon.ChooseFileAsync(_harness.UserFile("none-two.ico", IcoBytes((32, 12), (16, 13))));

		Assert.AreEqual("TombIDE.Shell.Game.Icon.LacksNoFix(TombIDE.Shell.Game.Icon.Sizes(256 TombIDE.Shell.Game.And 48))", page.Icon.Notice!.Problems[0].Text);

		// Some that it can make and one that it cannot: the sentence names both.
		await page.Icon.ChooseFileAsync(_harness.UserFile("mixed.ico", IcoBytes((48, 11))));

		Assert.AreEqual(
			"TombIDE.Shell.Game.Icon.LacksMixed(TombIDE.Shell.Game.Icon.Sizes(256, 32 TombIDE.Shell.Game.And 16)|TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16)|TombIDE.Shell.Game.Icon.Sizes(256))",
			page.Icon.Notice!.Problems[0].Text);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.AddSizes(TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16))", page.Icon.Notice.Problems[0].FixList[0].Label, "The fix is offered for the sizes that can be made.");
		Assert.AreEqual("TombIDE.Shell.Game.Icon.Sizes(256, 32 TombIDE.Shell.Game.And 16)", page.Problems.Single().Text, "The list of the problems of the page names all of them.");
	}

	[TestMethod]
	public async Task AMissingLargestSizeHasOnlyItsReasonAndCancelForgetsTheIcon()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		await page.Icon.ChooseFileAsync(_harness.UserFile("small.ico", IcoBytes((48, 11), (32, 12), (16, 13))));

		NoticeViewModel notice = page.Icon.Notice!;

		Assert.AreEqual(1, notice.Problems.Count);
		Assert.IsFalse(notice.Problems[0].HasFix, "An image cannot be made larger than the one it comes from.");
		CollectionAssert.AreEqual(new[] { "CancelPending" }, notice.FooterActions.Select(static action => action.AutomationId).ToArray());

		notice.FooterActions[0].Command.Execute(null);

		Assert.IsFalse(page.Icon.HasPending);
		Assert.IsNull(page.Icon.Notice);
		Assert.AreEqual(0, page.ProblemCount);
	}

	[TestMethod]
	public async Task TheIconOfTheLauncherThatLacksSizesIsAProblemWithTheFixThatWritesThem()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);
		string launcher = _harness.Project.FindProjectLauncher()!;

		File.WriteAllBytes(launcher, ExecutableIconWriter.Replace(File.ReadAllBytes(launcher), new IconImageSet([IconImage.FromPng(Picture(256, 40)), IconImage.FromBitmap(Picture(48, 41))])));

		await page.RefreshAsync();

		Assert.AreEqual(1, page.Icon.ProblemCount);
		Assert.IsTrue(page.Icon.Images.Single(static image => image.Size == 32).IsMissing);

		NoticeViewModel notice = page.Icon.Notice ?? throw new AssertFailedException("No notice.");

		Assert.AreEqual("TombIDE.Shell.Game.Icon.Lacks(TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16))", notice.Message);
		Assert.AreEqual("TombIDE.Shell.Game.Icon.AddSizes(TombIDE.Shell.Game.Icon.Sizes(32 TombIDE.Shell.Game.And 16))", notice.Actions[0].Label);

		notice.Actions[0].Command.Execute(null);

		await WaitAsync(() => page.Icon.ProblemCount == 0 && !page.Busy.IsBusy);

		Assert.IsFalse(page.Icon.Images.Any(static image => image.IsMissing));

		await _harness.UndoAsync();

		Assert.AreEqual(1, page.Icon.ProblemCount, "Undo brings back the icon that lacked the sizes.");
	}

	[TestMethod]
	public async Task AFileThatIsNoIconIsRefusedAndResetWritesTheDefaultAgain()
	{
		GamePageViewModel page = await _harness.OpenAsync(EngineIds.Trng);

		await page.Icon.ChooseFileAsync(_harness.UserFile("notes.ico", [1, 2, 3, 4]));

		Assert.AreEqual(NoticeSeverity.Error, page.Icon.Notice?.Severity);
		StringAssert.Contains(page.Icon.Notice!.Message, "TombIDE.Shell.Game.Icon.NotAnIcon");
		Assert.AreEqual(0, page.ProblemCount);

		await page.Icon.ChooseFileAsync(_harness.UserFile("mine.ico", IcoBytes((256, 10), (48, 11), (32, 12), (16, 13))));

		Assert.IsNull(page.Icon.Notice, "A good icon takes the error away.");
		Assert.IsTrue(page.Icon.ResetCommand.CanExecute(null));

		page.Icon.ResetCommand.Execute(null);

		await WaitAsync(() => page.Icon.SourceText == "TombIDE.Shell.Game.Icon.Default" && !page.Busy.IsBusy);

		Assert.AreEqual("TombIDE.Shell.Game.Icon.WasReset", _harness.Parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task AProjectOfTheLegacyStructureHasNoLauncherAndSaysWhyInsteadOfShowingADisabledForm()
	{
		GamePageViewModel page = await _harness.OpenLegacyAsync();

		Assert.IsFalse(page.Icon.HasLauncher);
		Assert.AreEqual("TombIDE.Shell.Game.Legacy", page.Icon.NoLauncherText);
		Assert.AreEqual(0, page.Icon.Images.Count);
		Assert.IsFalse(page.Icon.ChangeCommand.CanExecute(null));
		Assert.IsFalse(page.Icon.ResetCommand.CanExecute(null));
		Assert.IsFalse(page.Project.HasLauncher);
		Assert.IsFalse(page.Splash.HasLauncher);
		Assert.AreEqual("TombIDE.Shell.Game.Legacy", page.Splash.NoLauncherText);
		Assert.AreEqual(0, page.Icon.ProblemCount + page.Splash.ProblemCount, "A section that has nothing to show has no problem.");
		Assert.IsTrue(page.Images.IsVisible, "The in-game images work as for any project of the engine.");
		Assert.AreEqual("TombIDE.Shell.Game.Location.EngineIsProject", page.Project.Locations.Single(static row => row.Kind == GameLocationKind.EngineFolder).Path);
	}

	private static async Task WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The page did not get there.");
	}
}
