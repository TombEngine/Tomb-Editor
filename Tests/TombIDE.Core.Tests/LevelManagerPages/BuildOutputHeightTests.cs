using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The height of the Output pane of the Level Manager (owner decision, 2026-11-29): the user drags the splitter above the pane, the height has a least value, and it is kept in the settings of
/// the IDE for every project, not in a project.
/// </summary>
[TestClass]
public class BuildOutputHeightTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<BuildOutputViewModel> OpenAsync(string name = "Verdant Temple")
	{
		ProjectSessionViewModel session = await _parts.OpenAsync(name, EngineIds.Ten);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;
		await page.Build.WhenHeightLoadedAsync();

		page.Build.HeightSaveDelay = TimeSpan.Zero;

		return page.Build;
	}

	[TestMethod]
	public async Task TheOutputKeepsItsDefaultHeightUntilTheUserDragsTheSplitter()
	{
		BuildOutputViewModel build = await OpenAsync();

		Assert.AreEqual(BuildOutputViewModel.DefaultPaneHeight, build.PaneHeight);
		Assert.AreEqual(206.0, BuildOutputViewModel.DefaultPaneHeight, "The height that the pane had before it could be resized.");
		Assert.IsNull((await _parts.Settings.LoadAsync()).BuildOutputHeight, "Nothing is written until the user changes the height.");
	}

	[TestMethod]
	public async Task AHeightThatTheUserChoseIsWrittenToTheSettingsOfTheIde()
	{
		BuildOutputViewModel build = await OpenAsync();

		build.PaneHeight = 320.0;

		await build.WhenHeightSavedAsync();

		Assert.AreEqual(320.0, build.PaneHeight);
		Assert.AreEqual(320.0, (await _parts.Settings.LoadAsync()).BuildOutputHeight);
	}

	[TestMethod]
	public async Task TheHeightIsHeldBetweenTheLeastAndTheGreatestValue()
	{
		BuildOutputViewModel build = await OpenAsync();

		build.PaneHeight = 10.0;

		Assert.AreEqual(BuildOutputViewModel.MinimumPaneHeight, build.PaneHeight, "The pane keeps room for its header, its strip and a few lines.");

		build.PaneHeight = 1.0e9;

		Assert.AreEqual(BuildOutputViewModel.MaximumPaneHeight, build.PaneHeight);

		build.PaneHeight = double.NaN;

		Assert.AreEqual(BuildOutputViewModel.DefaultPaneHeight, build.PaneHeight, "A value that is no number is the default.");

		await build.WhenHeightSavedAsync();
	}

	[TestMethod]
	public async Task ADragThatChangesTheHeightManyTimesIsOneWriteOfTheLastValue()
	{
		BuildOutputViewModel build = await OpenAsync();

		build.HeightSaveDelay = TimeSpan.FromMilliseconds(150);

		for (double height = 250.0; height <= 300.0; height += 10.0)
			build.PaneHeight = height;

		await build.WhenHeightSavedAsync();

		Assert.AreEqual(300.0, (await _parts.Settings.LoadAsync()).BuildOutputHeight);
	}

	[TestMethod]
	public async Task TheHeightBelongsToTheUserAndEveryProjectStartsWithIt()
	{
		BuildOutputViewModel first = await OpenAsync("Verdant Temple");

		first.PaneHeight = 333.0;

		await first.WhenHeightSavedAsync();

		BuildOutputViewModel second = await OpenAsync("Sunken Archive");

		Assert.AreEqual(333.0, second.PaneHeight, "Another project that is opened afterwards has the height of the user.");
	}

	[TestMethod]
	public async Task AHeightThatTheSettingsHoldIsReadWhenThePageIsMade()
	{
		_ = await _parts.Settings.UpdateAsync(static settings => settings with { BuildOutputHeight = 275.0 });

		BuildOutputViewModel build = await OpenAsync();

		Assert.AreEqual(275.0, build.PaneHeight);
	}

	[TestMethod]
	public async Task AHeightOfTheSettingsThatIsTooSmallIsRaisedToTheLeast()
	{
		_ = await _parts.Settings.UpdateAsync(static settings => settings with { BuildOutputHeight = 5.0 });

		BuildOutputViewModel build = await OpenAsync();

		Assert.AreEqual(BuildOutputViewModel.MinimumPaneHeight, build.PaneHeight);
	}
}
