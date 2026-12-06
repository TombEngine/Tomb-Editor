using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Level Manager and its list pane (plan step 6.1, design V09, V10, V12): the XAML loads with the DarkUI theme on an STA thread, shows what its view model gives it, and renders offscreen (the
/// pictures land in <see cref="WpfTestHost.RenderFolder"/>); the checks are the sizes and the states that the design fixes. The keys of the list work only while the focus is in the list.
/// </summary>
[TestClass]
public class LevelManagerViewTests
{
	[TestMethod]
	public void TheLevelManagerShowsTheHeadingWithItsCommandsAndTheList()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-list");

			Assert.AreEqual("TombIDE.Shell.Modes.Levels.Title", ById<TextBlock>(view, "LevelManagerHeading").Text);
			Assert.AreEqual("TombIDE.Shell.Modes.Levels.Context(3)", ById<TextBlock>(view, "LevelManagerContext").Text);
			Assert.AreEqual(3, ById<ListBox>(view, "LevelList").Items.Count);
			Assert.IsTrue(ById<Button>(view, "RebuildAllLevels").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "PublishProject").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "DeleteLogs").IsEnabled, "Delete Logs is on the heading after Publish.");
			Assert.IsTrue(ById<Button>(view, "LevelCreate").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "LevelImport").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "LevelRefresh").IsEnabled);

			// The band of the toolbar is 33 px tall and the search box is 24 px.
			Assert.IsTrue(FindAll<Border>(view).Any(static border => border.Height == 33), "The toolbar band of the list pane is 33 px.");
			Assert.AreEqual(24, ById<TextBox>(view, "LevelSearch").ActualHeight, 0.5);

			// The search box is the DarkUI one: the hint is its watermark, and its clear button has a name for a screen reader.
			SearchBox search = ById<SearchBox>(view, "LevelSearch");

			Assert.AreEqual("TombIDE.Shell.LevelManager.Search.Hint", search.Watermark);
			Assert.AreEqual("TombIDE.Search.Clear", search.ClearButtonToolTip);
		});
	}

	[TestMethod]
	public void ASelectedLevelShowsItsInlineButtonsTheActionRowAndTheHint()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-selected");

			// The inline buttons show on the selected row only.
			Button rename = ById<Button>(view, "RowRenameLevel");
			Button folder = ById<Button>(view, "RowOpenLevelFolder");

			Assert.AreEqual(24, folder.ActualWidth, 0.5, "The inline buttons are 24 by 24.");
			Assert.AreEqual(24, folder.ActualHeight, 0.5);
			Assert.IsTrue(rename.IsEnabled, "Rename Level works (step 6.4).");
			Assert.IsTrue(folder.IsEnabled);

			// The action row: the hint, Re-build Level and Open in Tomb Editor, which is the default button.
			Button open = ById<Button>(view, "LevelOpenInEditor");

			Assert.IsTrue(open.IsDefault);
			Assert.IsTrue(open.IsEnabled);
			Assert.IsTrue(ById<Button>(view, "LevelRebuild").IsEnabled);
			Assert.AreEqual("TombIDE.Shell.LevelManager.Hint.Reorder(Alt+Up|Alt+Down)", ById<TextBlock>(view, "LevelListHint").Text);

			page.List.SearchText = "moss";

			Assert.AreEqual("TombIDE.Shell.LevelManager.Hint.Filtered", ById<TextBlock>(view, "LevelListHint").Text);
			Assert.AreEqual("TombIDE.Shell.LevelManager.SearchCount(1|3)", ById<SearchBox>(view, "LevelSearch").StatusText);
		});
	}

	[TestMethod]
	public void AProjectWithNoLevelsHasTheEmptyStateWithTilesAndNoSearch()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			foreach (LevelRowViewModel row in page.List.Items.ToArray())
			{
				page.List.SelectedRow = row;

				WpfTestHost.Await(page.List.DeleteCommand.ExecuteAsync(null));
			}

			WpfTestHost.WaitUntil(() => page.List.IsEmpty, "the list is empty");

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-no-levels");

			Assert.AreEqual("No levels yet", ById<TextBlock>(view, "LevelListEmptyTitle").Text);
			Assert.AreEqual(2, FindAll<Button>(view).Count(static button => AutomationId(button) is "TileCreateLevel" or "TileImportLevel"));
			Assert.IsFalse(ById<TextBox>(view, "LevelSearch").IsEnabled, "The search box is disabled with no levels.");
			Assert.IsTrue(ById<Button>(view, "LevelCreate").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "LevelImport").IsEnabled);
			Assert.IsFalse(ById<Button>(view, "RebuildAllLevels").IsEnabled);
			Assert.IsFalse(ById<Button>(view, "PublishProject").IsEnabled);
		});
	}

	[TestMethod]
	public void TheKeyOfAListCommandWorksOnlyWhileTheFocusIsInTheList()
	{
		WpfTestHost.Run(() =>
		{
			var list = new ListBox();
			var search = new TextBox();
			var panel = new StackPanel();

			PageKeyScope.SetScope(list, "levels.list");
			panel.Children.Add(list);
			panel.Children.Add(search);

			var item = new ListBoxItem();

			list.Items.Add(item);

			Assert.IsTrue(PageKeyFocus.Over(() => item).IsKeyAvailable(ShellCommandIds.LevelRename), "A row of the list.");
			Assert.IsTrue(PageKeyFocus.Over(() => list).IsKeyAvailable(ShellCommandIds.LevelDelete));
			Assert.IsFalse(PageKeyFocus.Over(() => search).IsKeyAvailable(ShellCommandIds.LevelDelete), "Delete in the search box deletes text.");
			Assert.IsFalse(PageKeyFocus.Over(() => null).IsKeyAvailable(ShellCommandIds.LevelMoveUp));
			Assert.IsTrue(PageKeyFocus.Over(() => search).IsKeyAvailable(ShellCommandIds.LaunchGame), "A command that is not a page command works anywhere.");
		});
	}
}
