using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Output pane of the build (plan step 6.5, design V16): it is hidden until the first build, is 206 px high under the list and the details, has the strip with the progress and Cancel
/// Build while a build runs, the lines of what happened, and the Output and Problems tabs. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class BuildOutputViewTests
{
	[TestMethod]
	public void ThePaneIsHiddenUntilTheFirstBuildAndThenShowsTheLinesAndTheTabs()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-no-build");

			BuildOutputView pane = FindAll<BuildOutputView>(view).Single();

			Assert.AreEqual(Visibility.Collapsed, pane.Visibility, "Nothing was built yet.");

			parts.Builder.FailingFiles.Add("Salt Cellar.prj2");

			WpfTestHost.Await(page.Build.RebuildAllAsync());
			WpfTestHost.Await(page.Build.WhenIdleAsync());

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-built");

			Assert.AreEqual(Visibility.Visible, pane.Visibility);
			Assert.AreEqual(206, pane.ActualHeight, 0.5);
			Assert.IsTrue(ById<TextBlock>(pane, "BuildStrip").Text.Contains("Summary.Failed", StringComparison.Ordinal));
			Assert.AreEqual(Visibility.Collapsed, ById<Button>(pane, "BuildCancel").Visibility, "Cancel Build shows while a build runs.");
			Assert.IsTrue(ById<Button>(pane, "BuildClose").IsEnabled);
			Assert.IsTrue(page.Build.Lines.Count > 3);
			Assert.IsTrue(FindAll<Button>(pane).Any(static button => AutomationId(button) == "BuildOpenInEditor"), "The failed level offers its links.");

			Assert.AreEqual(2, ById<TabControl>(pane, "BuildTabs").Items.Count);
			Assert.AreEqual(Dock.Bottom, ById<TabControl>(pane, "BuildTabs").TabStripPlacement);

			// The pane looks like the panes above it: the Low tone and edge, the 33 px header band, and the embedded tab style of the details pane.
			Assert.AreEqual(33, FindAll<Border>(pane).First(static border => border.Height == 33).Height);
			Assert.AreSame(Application.Current.FindResource("EmbeddedTabControlStyle"), ById<TabControl>(pane, "BuildTabs").Style);
			Assert.AreSame(Application.Current.FindResource("Brush_Background_Low"), ((Border)pane.Content).Background);
		});
	}

	[TestMethod]
	public void WhileABuildRunsTheStripHasTheProgressBarAndCancelBuild()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

			_ = page.Build.RebuildAllAsync();

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-building");

			BuildOutputView pane = FindAll<BuildOutputView>(view).Single();

			Assert.AreEqual(Visibility.Visible, ById<Button>(pane, "BuildCancel").Visibility);
			Assert.AreEqual(Visibility.Visible, ById<ProgressBar>(pane, "BuildProgress").Visibility);
			Assert.IsFalse(ById<Button>(view, "RebuildAllLevels").IsEnabled, "Re-build All Levels is disabled while a build runs.");
			Assert.IsFalse(ById<Button>(view, "LevelCreate").IsEnabled);
			Assert.IsFalse(ById<Button>(pane, "BuildClose").IsEnabled, "The pane cannot be closed while it builds.");

			parts.Builder.Gate.SetResult();

			WpfTestHost.Await(page.Build.WhenIdleAsync());
		});
	}
}
