using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Update Engine page, the notice of the Level Manager and the engine item of the status bar (plan step 6.6, design V09, V19): the XAML loads with the DarkUI theme on an STA thread, the page
/// shows the headline, the sections and the checks, the footer changes with the state, and the notice and the item show the state of the engine. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class UpdateEngineViewTests
{
	private static EngineUpdateStatus Available(Project project)
		=> new(
			project.Engine,
			new Version(1, 9, 1, 0),
			new Version(2, 0, 2, 0),
			EngineUpdateState.Available,
			BlockReason: null,
			new EnginePackage { Engine = project.Engine.Id, Version = new Version(2, 0, 2, 0), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 7 * 1048576 },
			["Engine/Bin/", "Engine/Shaders/"]);

	private static UpdateEnginePageViewModel OpenPage(ShellParts parts, ProjectSessionViewModel session)
	{
		Assert.IsTrue(session.NavigateTo(ShellPageIds.UpdateEngine));

		var page = (UpdateEnginePageViewModel)session.CurrentPage!;

		WpfTestHost.Await(page.Loaded);

		return page;
	}

	[TestMethod]
	public void TheOfferShowsTheHeadlineTheSectionsTheChecksAndTheFooter()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		parts.EngineUpdates.Status = Available;

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, _) = OpenLevelManager(parts);
			UpdateEnginePageViewModel page = OpenPage(parts, session);
			var view = new UpdateEngineView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 800, "update-engine-available");

			FooterLayout.AssertCancelLeftAndTheOthersRight(view, "UpdateNotNow", "UpdateEngine");

			Assert.AreEqual("TombIDE.Shell.EngineUpdate.Page.Available(Tomb Engine|2.0.2.0)", ById<TextBlock>(view, "UpdateHeadline").Text);
			Assert.AreEqual(4, ById<ItemsControl>(view, "UpdateChecks").Items.Count, "The folder, the game, the files and the build of the levels.");

			Button update = ById<Button>(view, "UpdateEngine");

			Assert.IsTrue(update.IsDefault);
			Assert.IsTrue(update.IsEnabled);
			Assert.AreEqual(Visibility.Visible, update.Visibility);
			Assert.AreEqual(Visibility.Collapsed, ById<Button>(view, "UpdateCheckAgain").Visibility, "Check Again shows only while a check fails.");
			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "UpdateNotNow").Visibility);
			Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)ById<Button>(view, "UpdateDone").Parent).Visibility, "The buttons of a finished update are not shown.");
		});
	}

	[TestMethod]
	public void AFailedCheckDisablesTheUpdateAndShowsCheckAgain()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		parts.EngineUpdates.Status = Available;
		parts.EngineUpdates.Blockers.Add(new UpdateBlocker(UpdateBlockerKind.GameRunning, "TombEngine.exe"));

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, _) = OpenLevelManager(parts);
			UpdateEnginePageViewModel page = OpenPage(parts, session);
			var view = new UpdateEngineView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 800, "update-engine-blocked");

			Assert.IsFalse(ById<Button>(view, "UpdateEngine").IsEnabled);
			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "UpdateCheckAgain").Visibility);
		});
	}

	[TestMethod]
	public void WhileTheUpdateRunsTheFooterIsTheProgressBarAndCancelAndAfterwardsDone()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		parts.EngineUpdates.Status = Available;
		parts.EngineUpdates.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, _) = OpenLevelManager(parts);
			UpdateEnginePageViewModel page = OpenPage(parts, session);
			var view = new UpdateEngineView { DataContext = page };

			Task running = page.UpdateCommand.ExecuteAsync(null);

			_ = WpfTestHost.Render(view, 1280, 800, "update-engine-working");

			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "UpdateCancel").Visibility);
			Assert.AreEqual("TombIDE.Shell.EngineUpdate.Working.Headline(Tomb Engine|2.0.2.0)", ById<TextBlock>(view, "UpdateHeadline").Text);
			Assert.IsFalse(page.Heading.BackCommand.CanExecute(null));

			parts.EngineUpdates.Gate.SetResult();

			WpfTestHost.Await(running);

			_ = WpfTestHost.Render(view, 1280, 800, "update-engine-done");

			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "UpdateRebuildAll").Visibility);
			Assert.IsTrue(ById<Button>(view, "UpdateDone").IsDefault);
			Assert.AreEqual(Visibility.Visible, ById<Button>(view, "UpdateShowBackup").Visibility);
		});
	}

	[TestMethod]
	public void TheLevelManagerShowsTheNoticeOfAnOutdatedEngineAndTheStatusBarItsState()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		parts.EngineUpdates.Status = Available;

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = OpenLevelManager(parts);

			WpfTestHost.Await(parts.EngineStatus.For(session).RefreshAsync());

			var view = new LevelManagerView { DataContext = levels };
			var bar = new StatusBarView { DataContext = parts.StatusBar };

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-engine-notice");
			_ = WpfTestHost.Render(bar, 1280, 22, "status-bar-engine-state");

			Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.Available(Tomb Engine|1.9.1.0|2.0.2.0)", ById<InfoBar>(view, "EngineNotice").Message);
			Assert.IsTrue(ById<Button>(view, "EngineNoticeAction").IsEnabled);
			Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Available", ById<TextBlock>(bar, "EngineState").Text);
		});
	}
}
