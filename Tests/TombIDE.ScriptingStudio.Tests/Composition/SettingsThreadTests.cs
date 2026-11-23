using Microsoft.Extensions.DependencyInjection;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Composition;

/// <summary>
/// The thread of the setting notifications (phase 5 review #7): a write that finishes on a pool thread still notifies on the UI thread, once at the source.
/// </summary>
[TestClass]
public class SettingsThreadTests
{
	[TestMethod]
	public void ASettingWrittenOnAPoolThread_NotifiesItsHandlersOnTheUiThread() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		var settings = studio.Services.GetRequiredService<ISettings>();
		var seenOnUiThread = new List<bool>();
		var eventOnUiThread = new List<bool>();

		using IDisposable subscription = settings.Subscribe(StudioSettings.WorkbenchToolbarVisible, _ => seenOnUiThread.Add(WpfTestHost.Dispatcher.CheckAccess()));

		settings.SettingChanged += (_, _) => eventOnUiThread.Add(WpfTestHost.Dispatcher.CheckAccess());

		SettingsWriteResult result = await Task.Run(() => settings.SetAsync(StudioSettings.WorkbenchToolbarVisible, false));

		Assert.IsTrue(result.Succeeded, result.Reason);

		await WpfTestHost.WaitUntilAsync(() => seenOnUiThread.Count > 0 && eventOnUiThread.Count > 0, "the notification arrives");

		CollectionAssert.AreEqual(new[] { true }, seenOnUiThread, "The subscriber ran once, on the UI thread.");
		CollectionAssert.AreEqual(new[] { true }, eventOnUiThread);
	});
}
