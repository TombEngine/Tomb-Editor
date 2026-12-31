using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The page "Startup" of the Options window: the choices about how the IDE starts, which the shell keeps (<see cref="IStartupPreferences"/>). A studio that stands alone has no shell, so
/// it has no page.
/// </summary>
[TestClass]
public class StartupOptionsPageTests
{
	private sealed class Preferences : IStartupPreferences
	{
		private bool _openLastProject;
		private bool _checkForUpdates = true;

		public bool Fail { get; set; }

		public bool OpenLastProjectAtStartup
		{
			get => _openLastProject;
			set
			{
				if (Fail)
					throw new IOException("The settings file is in use.");

				_openLastProject = value;
			}
		}

		public bool CheckForUpdatesAutomatically
		{
			get => _checkForUpdates;
			set
			{
				if (Fail)
					throw new IOException("The settings file is in use.");

				_checkForUpdates = value;
			}
		}
	}

	private static async Task<OptionsViewModel> CreateModelAsync(StudioHarness studio)
	{
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		return studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
	}

	[TestMethod]
	public void TheStudioThatStandsAlone_HasNoStartupPage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();
		OptionsViewModel model = await CreateModelAsync(studio);

		Assert.IsFalse(model.AllPages.Any(static page => page.Custom is StartupOptionsPage));
	});

	[TestMethod]
	public void WithAShell_ThePageStagesTheChoiceUntilApply_AndCancelDropsIt() => WpfTestHost.RunAsync(async () =>
	{
		var preferences = new Preferences();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IStartupPreferences>(preferences));
		OptionsViewModel model = await CreateModelAsync(studio);
		StartupOptionsPage page = model.AllPages.Select(static candidate => candidate.Custom).OfType<StartupOptionsPage>().Single();

		Assert.IsFalse(page.HasChanges);

		var box = (System.Windows.Controls.CheckBox)((System.Windows.Controls.Panel)page.CreateContent(model)).Children[0];

		box.IsChecked = true;

		Assert.IsTrue(page.HasChanges);
		Assert.IsFalse(preferences.OpenLastProjectAtStartup, "Nothing is written before Apply.");

		page.Cancel();

		Assert.IsFalse(page.HasChanges);

		// The window makes the content again when the page is shown again.
		box = (System.Windows.Controls.CheckBox)((System.Windows.Controls.Panel)page.CreateContent(model)).Children[0];

		Assert.IsFalse(box.IsChecked);

		box.IsChecked = true;

		Assert.IsNull(await page.ApplyAsync(CancellationToken.None));
		Assert.IsTrue(preferences.OpenLastProjectAtStartup);
		Assert.IsFalse(page.HasChanges);
	});

	[TestMethod]
	public void ResetPutsTheChoicesBackToTheirDefaults_AndAFailedWriteIsSaidNotThrown() => WpfTestHost.RunAsync(async () =>
	{
		var preferences = new Preferences { OpenLastProjectAtStartup = true, CheckForUpdatesAutomatically = false };

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IStartupPreferences>(preferences));
		OptionsViewModel model = await CreateModelAsync(studio);
		StartupOptionsPage page = model.AllPages.Select(static candidate => candidate.Custom).OfType<StartupOptionsPage>().Single();

		preferences.Fail = true;

		Assert.AreEqual("The settings file is in use.", await page.ResetToDefaultsAsync(CancellationToken.None));

		preferences.Fail = false;

		Assert.IsNull(await page.ResetToDefaultsAsync(CancellationToken.None));
		Assert.IsFalse(preferences.OpenLastProjectAtStartup);
		Assert.IsTrue(preferences.CheckForUpdatesAutomatically, "The automatic check is on by default.");
	});
}
