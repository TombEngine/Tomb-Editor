using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Hosting;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The startup choices that the Options window writes into the settings of the IDE: a write that cannot be made is reported, and never thrown onto the thread of the window.
/// </summary>
[TestClass]
public class StartupPreferencesTests
{
	[TestMethod]
	public void TheChoice_IsWrittenAndReadBack()
	{
		using var parts = new ShellParts();
		var preferences = new StartupPreferences(parts.Settings, parts.StatusBar, parts.Text);

		Assert.IsFalse(preferences.OpenLastProjectAtStartup);

		preferences.OpenLastProjectAtStartup = true;

		Assert.IsTrue(preferences.OpenLastProjectAtStartup);
		Assert.IsTrue(parts.Settings.LoadAsync().GetAwaiter().GetResult().OpenLastProjectAtStartup);
	}

	[TestMethod]
	public void TheAutomaticCheckForUpdates_IsOnUntilTheUserSwitchesItOff()
	{
		using var parts = new ShellParts();
		var preferences = new StartupPreferences(parts.Settings, parts.StatusBar, parts.Text);

		Assert.IsTrue(preferences.CheckForUpdatesAutomatically, "A settings file without the choice checks.");

		preferences.CheckForUpdatesAutomatically = false;

		Assert.IsFalse(preferences.CheckForUpdatesAutomatically);
		Assert.IsFalse(parts.Settings.LoadAsync().GetAwaiter().GetResult().CheckForUpdatesAutomatically);
	}

	[TestMethod]
	public void AChoiceThatCannotBeSaved_IsReportedInTheStatusBar_AndNeverThrows()
	{
		using var parts = new ShellParts();

		_ = parts.Settings.UpdateAsync(static current => current with { ColorTheme = "darkui.dark" }).GetAwaiter().GetResult();

		string file = Path.Combine(parts.Workspace.Root, "config", IdeSettingsStore.FileName);
		var preferences = new StartupPreferences(parts.Settings, parts.StatusBar, parts.Text);

		// Another program has the settings file: the write cannot be made now.
		using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
			preferences.OpenLastProjectAtStartup = true;

		StringAssert.Contains(parts.StatusBar.Message, "TombIDE.Shell.Startup.SaveFailed");
		Assert.IsFalse(preferences.OpenLastProjectAtStartup, "The value that is read back is the old one, so the page still shows the change as not applied.");
	}
}
