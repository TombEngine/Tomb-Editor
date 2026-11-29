using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Output pane of the build (plan step 6.5, design V16): it is hidden until the first build, is 206 px high under the list and the details until the user drags the splitter above it (owner
/// decision, 2026-11-29), has the strip with the progress and Cancel Build while a build runs, the lines of what happened, and the Output and Problems tabs. The pictures land in
/// <see cref="WpfTestHost.RenderFolder"/>.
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
	public void TheSplitterAboveThePaneResizesItAndTheHeightGoesToTheViewModel()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			page.Build.HeightSaveDelay = TimeSpan.Zero;

			WpfTestHost.Await(page.Build.RebuildAllAsync());
			WpfTestHost.Await(page.Build.WhenIdleAsync());

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-output-splitter");

			BuildOutputView pane = FindAll<BuildOutputView>(view).Single();
			GridSplitter splitter = ById<GridSplitter>(view, "BuildOutputSplitter");

			Assert.AreEqual(Visibility.Visible, splitter.Visibility);
			Assert.AreEqual(16, splitter.ActualHeight, 0.5, "The splitter is the 16 px gap above the pane.");
			Assert.AreSame(Application.Current.FindResource("GripGridSplitterStyle"), splitter.Style, "It has the grip of the design.");
			Assert.AreEqual(206, pane.ActualHeight, 0.5);
			Assert.AreEqual(splitter.TranslatePoint(new Point(0, 0), view).Y + 16, pane.TranslatePoint(new Point(0, 0), view).Y, 0.5, "The pane is right under the splitter.");

			// Dragging up gives the pane room, dragging down takes it away; the height is the one of the view model.
			Drag(splitter, -60);
			WpfTestHost.Flush();

			Assert.AreEqual(266, pane.ActualHeight, 0.5);
			Assert.AreEqual(266, page.Build.PaneHeight, 0.5, "The view model keeps what the splitter did.");

			Drag(splitter, 100);
			WpfTestHost.Flush();

			Assert.AreEqual(166, pane.ActualHeight, 0.5);
			Assert.AreEqual(166, page.Build.PaneHeight, 0.5);

			// The least height of the pane, and the least of the list and the details above it.
			Drag(splitter, 2000);
			WpfTestHost.Flush();

			Assert.AreEqual(BuildOutputViewModel.MinimumPaneHeight, pane.ActualHeight, 0.5, "The pane keeps its least height.");

			Drag(splitter, -2000);
			WpfTestHost.Flush();

			LevelListView list = FindAll<LevelListView>(view).Single();

			Assert.AreEqual(240, list.ActualHeight, 0.5, "The list and the details keep their least height.");
			Assert.IsTrue(pane.ActualHeight > BuildOutputViewModel.MinimumPaneHeight);

			// A height from the view model reaches the pane too.
			page.Build.PaneHeight = 300;
			WpfTestHost.Flush();

			Assert.AreEqual(300, pane.ActualHeight, 0.5);
		});
	}

	[TestMethod]
	public void ThePaneTakesNoRoomAndHasNoSplitterWhileItIsHidden()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			page.Build.PaneHeight = 400;

			_ = WpfTestHost.Render(view, 1280, 800, "level-manager-output-hidden-tall");

			Assert.AreEqual(Visibility.Collapsed, ById<GridSplitter>(view, "BuildOutputSplitter").Visibility);

			LevelListView list = FindAll<LevelListView>(view).Single();
			double bottom = list.TranslatePoint(new Point(0, list.ActualHeight), view).Y;

			Assert.AreEqual(800 - 16, bottom, 1.0, "The list reaches the bottom margin of the page: the height kept for the pane is not reserved while the pane is hidden.");
		});
	}

	// Drags a splitter by a distance in pixels the way the mouse does: started, moved, completed.
	private static void Drag(GridSplitter splitter, double vertical)
	{
		splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
		splitter.RaiseEvent(new DragDeltaEventArgs(0, vertical) { RoutedEvent = Thumb.DragDeltaEvent });
		splitter.RaiseEvent(new DragCompletedEventArgs(0, vertical, canceled: false) { RoutedEvent = Thumb.DragCompletedEvent });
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
