using Nickelony.Toolkit.Settings;
using TombIDE.Core.Settings;

namespace TombIDE.Core.Tests.Settings;

/// <summary>
/// What the settings store of the IDE makes of the ways a save can end that the Toolkit tells apart. The Toolkit store reads the file back itself after a replace of unknown effect, so a
/// <see cref="JsonSettingsSaveOutcome.PublishStateUnknown"/> save is a failure whose effect is not known: the change is refused like any other write that failed.
/// </summary>
/// <remarks>
/// The tests hand the store a result, because the public <see cref="JsonSettingsStore{T}"/> has no seam that makes a real publish fail that way (only its internal constructor takes the writer).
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

	[TestMethod]
	[DataRow(JsonSettingsSaveOutcome.Saved)]
	[DataRow(JsonSettingsSaveOutcome.Merged)]
	public void ASaveThatTookEffectReturnsTheChange(JsonSettingsSaveOutcome outcome)
	{
		var store = new IdeSettingsStore(_config);
		IdeSettings change = new() { VsCodePath = "code", SidebarShortcuts = ["a", "b"] };

		Assert.AreSame(change, store.Settle(change, new JsonSettingsSaveResult(outcome), CancellationToken.None));
	}

	[TestMethod]
	public void ACanceledSaveIsACancellation()
	{
		var store = new IdeSettingsStore(_config);

		_ = Assert.ThrowsException<OperationCanceledException>(() => store.Settle(new IdeSettings(), new JsonSettingsSaveResult(JsonSettingsSaveOutcome.Canceled), CancellationToken.None));
	}

	[TestMethod]
	public void APublishOfUnknownEffectIsAnIoExceptionThatSaysSo()
	{
		var store = new IdeSettingsStore(_config);
		var cause = new IOException("The replace failed.");

		IOException failure = Assert.ThrowsException<IOException>(() => store.Settle(new IdeSettings { VsCodePath = "new" }, new JsonSettingsSaveResult(JsonSettingsSaveOutcome.PublishStateUnknown, Exception: cause), CancellationToken.None));

		StringAssert.Contains(failure.Message, "PublishStateUnknown");
		StringAssert.Contains(failure.Message, "not known");
		Assert.AreSame(cause, failure.InnerException);
	}

	[TestMethod]
	public void AFailedSaveIsAnIoExceptionWithTheCause()
	{
		var store = new IdeSettingsStore(_config);
		var cause = new IOException("The file is in use.");

		IOException failure = Assert.ThrowsException<IOException>(() => store.Settle(new IdeSettings(), new JsonSettingsSaveResult(JsonSettingsSaveOutcome.Failed, Exception: cause), CancellationToken.None));

		StringAssert.Contains(failure.Message, "Failed");
		Assert.AreSame(cause, failure.InnerException);
	}

	[TestMethod]
	public async Task AnUpdateOverAFileThatCannotBeReadNowIsAnIoExceptionAndLeavesTheFile()
	{
		var store = new IdeSettingsStore(_config);

		_ = await store.UpdateAsync(static settings => settings with { VsCodePath = "old" });

		using (new FileStream(Path.Combine(_config, IdeSettingsStore.FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
			_ = await Assert.ThrowsExceptionAsync<IOException>(() => store.UpdateAsync(static settings => settings with { VsCodePath = "new" }));

		Assert.AreEqual("old", (await store.LoadAsync()).VsCodePath, "The file holds what it held.");
	}
}
