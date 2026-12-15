using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.LevelData;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// Parity pass of phase 10, menus (inventory section 1a): the Help entries that the first version of the new studio lacked (About, and Lua Basics for TombEngine) and the View entry
/// of the status bar (the Status Strip of WinForms).
/// </summary>
[TestClass]
public class HelpAndViewParityTests
{
	private static MenuItem MenuNamed(StudioHarness studio, string header)
		=> studio.View.Menu.Items.OfType<MenuItem>().Single(item => MenuHeader.Of(item.Header) == header);

	private static string[] Entries(MenuItem menu)
		=> [.. menu.Items.Cast<object>().Select(static item => item is MenuItem entry ? MenuHeader.Of(entry.Header) : "-")];

	private static Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id)).ContinueWith(static task => task.Result.Outcome, TaskScheduler.FromCurrentSynchronizationContext());

	[TestMethod]
	public void TheHelpMenu_EndsWithAbout_AfterTheManualsOfTheModule_AndTheCommandShowsTheDialog() => WpfTestHost.RunAsync(async () =>
	{
		var about = new CountingAbout();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IAboutDialog>(about));

		string[] help = Entries(MenuNamed(studio, "Help"));

		CollectionAssert.AreEqual(new[] { "Scripting Documentation...", "-", "Keyboard Shortcuts...", "-", "About..." }, help, "The manual of the language, the keyboard shortcuts, then About, each group apart.");

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.HelpAbout));
		Assert.AreEqual(1, about.Shown);
	});

	[TestMethod]
	public void ATombEngineProject_HasAHelpMenu_WithLuaBasicsThatOpensTheWiki_AndAbout() => WpfTestHost.RunAsync(async () =>
	{
		var shell = new RecordingShell();

		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio => File.WriteAllText(Path.Combine(studio.ScriptFolder, "Gameflow.lua"), "-- gameflow\r\n"),
			configure: services =>
			{
				services.AddSingleton<IFileShell>(shell);
				services.AddSingleton<IAboutDialog>(new CountingAbout());
			},
			gameVersion: TRVersion.Game.TombEngine,
			mainScriptName: "Gameflow.lua",
			hasLanguageFile: false);

		CollectionAssert.AreEqual(new[] { "Lua Basics...", "-", "Keyboard Shortcuts...", "-", "About..." }, Entries(MenuNamed(studio, "Help")));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.HelpLuaBasics));
		CollectionAssert.AreEqual(new[] { HelpCommands.LuaBasicsAddress }, shell.Opened);
	});

	[TestMethod]
	public void TheStatusBarToggle_IsInTheViewMenu_HidesAndShowsTheBar_AndTheSettingFollows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();
		MenuItem item = MenuHeader.ShownDeep(MenuNamed(studio, "View")).Single(static entry => MenuHeader.Of(entry.Header) == "Status Bar");
		var bar = (ContentPresenter)studio.View.FindName("StatusBarHost");

		Assert.IsTrue(item.IsChecked, "The status bar is on by default.");
		Assert.AreEqual(Visibility.Visible, bar.Visibility);

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewStatusBar));
		await WpfTestHost.WaitUntilAsync(() => bar.Visibility == Visibility.Collapsed && !item.IsChecked, "the bar goes and the check follows");
		Assert.IsFalse(settings.Get(StudioSettings.WorkbenchStatusBarVisible));

		Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, StudioCommandIds.ViewStatusBar));
		await WpfTestHost.WaitUntilAsync(() => bar.Visibility == Visibility.Visible && item.IsChecked, "and comes back");
	});

	private sealed class CountingAbout : IAboutDialog
	{
		public int Shown { get; private set; }

		public void Show()
			=> Shown++;
	}

	private sealed class RecordingShell : IFileShell
	{
		public List<string> Opened { get; } = [];

		public void OpenContainingFolder(string path)
			=> Opened.Add(path);

		public void Open(string path)
			=> Opened.Add(path);
	}
}
