using Nickelony.Toolkit.Settings;
using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// What the settings store of the IDE makes of the ways a save can end that the Toolkit tells apart: a replace that raised an error of unknown effect is settled by reading the file.
/// </summary>
/// <remarks>
/// The tests call the confirm step directly. The switch arm of UpdateAsync that hands a PublishStateUnknown save to it is reached by no test, because the public JsonSettingsStore has no seam
/// that makes a real publish fail that way (only its internal constructor takes the writer).
/// </remarks>
[TestClass]
public class IdeSettingsPublishTests
{
	private string _config = null!;

	[TestInitialize]
	public void CreateFolder()
		=> _config = Directory.CreateTempSubdirectory("tide-settings-").FullName;

	[TestCleanup]
	public void DeleteFolder()
		=> Directory.Delete(_config, recursive: true);

	private static JsonSettingsSaveResult Unknown()
		=> new(JsonSettingsSaveOutcome.PublishStateUnknown, Exception: new IOException("The replace failed."));

	[TestMethod]
	public async Task APublishOfUnknownEffectCountsAsSavedWhenTheFileHoldsTheChange()
	{
		var store = new IdeSettingsStore(_config);
		IdeSettings change = new() { VsCodePath = "code", SidebarShortcuts = ["a", "b"] };

		// Another writer put exactly this change in the file, as a replace that took effect would have.
		_ = await new IdeSettingsStore(_config).UpdateAsync(_ => change with { SidebarShortcuts = ["a", "b"] });

		IdeSettings confirmed = await store.ConfirmPublishAsync(change, Unknown(), CancellationToken.None);

		Assert.AreSame(change, confirmed);
	}

	[TestMethod]
	public async Task APublishOfUnknownEffectIsAnIoExceptionWhenTheFileStillHoldsTheOldSettings()
	{
		var store = new IdeSettingsStore(_config);

		_ = await store.UpdateAsync(static settings => settings with { VsCodePath = "old" });

		IOException failure = await Assert.ThrowsExceptionAsync<IOException>(() => store.ConfirmPublishAsync(new IdeSettings { VsCodePath = "new" }, Unknown(), CancellationToken.None));

		StringAssert.Contains(failure.Message, "PublishStateUnknown");
		Assert.AreEqual("old", (await store.LoadAsync()).VsCodePath, "The file holds what it held.");
	}

	[TestMethod]
	public async Task APublishOfUnknownEffectIsAnIoExceptionWhenTheFileCannotBeReadNow()
	{
		var store = new IdeSettingsStore(_config);

		_ = await store.UpdateAsync(static settings => settings with { VsCodePath = "old" });

		using var held = new FileStream(Path.Combine(_config, IdeSettingsStore.FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

		_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.ConfirmPublishAsync(new IdeSettings { VsCodePath = "old" }, Unknown(), CancellationToken.None));
	}
}
