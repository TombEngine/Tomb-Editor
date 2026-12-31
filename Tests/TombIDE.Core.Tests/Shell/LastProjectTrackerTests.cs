using TombIDE.Core.Settings;
using TombIDE.Presentation.Shell;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The project that is in front when the IDE closes, remembered for the next start ("Open the last project at startup", off by default): going back to the start page forgets it, the
/// projects that close because the IDE ends do not, and a project file that is gone is never opened.
/// </summary>
[TestClass]
public class LastProjectTrackerTests
{
	private ShellParts _parts = null!;
	private LastProjectTracker _tracker = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts();
		_tracker = new LastProjectTracker(_parts.Shell, _parts.Settings);
	}

	[TestCleanup]
	public void Delete()
	{
		_tracker.Dispose();
		_parts.Dispose();
	}

	private async Task<IdeSettings> SettingsAfterAsync()
	{
		await _tracker.FlushAsync();

		return await _parts.Settings.LoadAsync();
	}

	[TestMethod]
	public void TheSettingIsOffByDefault_SoTheStartPageShows()
	{
		var settings = new IdeSettings();

		Assert.IsFalse(settings.OpenLastProjectAtStartup);
		Assert.IsNull(settings.LastProjectFile);
	}

	[TestMethod]
	public async Task TheProjectInFront_IsRemembered_WhetherOrNotTheSettingIsOn()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		IdeSettings settings = await SettingsAfterAsync();

		Assert.AreEqual(session.ProjectFile, settings.LastProjectFile);
		Assert.IsFalse(settings.OpenLastProjectAtStartup, "Remembering does not turn the setting on.");
	}

	[TestMethod]
	public async Task BackToTheStartPage_ForgetsTheProject()
	{
		_ = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		_parts.Shell.ShowStartPage();

		Assert.IsNull((await SettingsAfterAsync()).LastProjectFile);
	}

	[TestMethod]
	public async Task TheProjectsThatCloseBecauseTheIdeEnds_AreNotForgotten()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		_ = await SettingsAfterAsync();

		Assert.IsTrue(await _parts.Shell.CloseAllAsync());

		Assert.AreEqual(session.ProjectFile, (await SettingsAfterAsync()).LastProjectFile);
		Assert.IsFalse(_parts.Shell.IsClosingAll);
	}

	[TestMethod]
	public async Task ClosingTheProjectInFrontOnPurpose_ForgetsIt()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		_ = await SettingsAfterAsync();

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		Assert.IsNull((await SettingsAfterAsync()).LastProjectFile);
	}

	[TestMethod]
	public async Task AtStartup_TheRememberedProjectOpens_OnlyWhenTheSettingIsOnAndTheFileIsThere()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Ten);

		_ = await SettingsAfterAsync();

		Assert.IsNull(await LastProjectTracker.FindProjectToOpenAsync(_parts.Settings), "The setting is off: the start page shows.");

		_ = await _parts.Settings.UpdateAsync(static current => current with { OpenLastProjectAtStartup = true });

		Assert.AreEqual(session.ProjectFile, await LastProjectTracker.FindProjectToOpenAsync(_parts.Settings));

		File.Delete(session.ProjectFile);

		Assert.IsNull(await LastProjectTracker.FindProjectToOpenAsync(_parts.Settings), "The file is gone: the start page shows.");
	}
}
