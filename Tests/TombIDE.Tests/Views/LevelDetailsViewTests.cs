using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using static TombIDE.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Tests.Views;

/// <summary>
/// The details pane of the Level Manager: the header band that lines up with the toolbar band of the list, the embedded tabs, the Settings tab with its radio
/// choice and the grid of files, the Resources tab, and the pane that disappears with the splitter while the project has no levels. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class LevelDetailsViewTests
{
	[TestMethod]
	public void WithNoLevelSelectedThePaneSaysWhatItWillShowAndItsBandLinesUpWithTheList()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-empty-details");

			Assert.AreEqual("No level selected", ById<TextBlock>(view, "LevelDetailsEmptyTitle").Text);
			Assert.AreEqual(Visibility.Collapsed, ById<TabControl>(view, "LevelDetailsTabs").Visibility);

			// The two panes start on one line, with a header band of 33 px each.
			// The Output pane of the build has the same band, and is hidden until the first build.
			Border[] bands = [.. FindAll<Border>(view).Where(border => border.Height == 33 && !FindAll<BuildOutputView>(view).Any(pane => border.IsDescendantOf(pane)))];

			Assert.AreEqual(2, bands.Length, "The toolbar band of the list and the title band of the details.");
			Assert.AreEqual(bands[0].TranslatePoint(new Point(0, 0), view).Y, bands[1].TranslatePoint(new Point(0, 0), view).Y, 0.5);
			Assert.IsTrue(ById<ListBox>(view, "LevelList").ActualWidth >= 400, "The list has room (its minimum width is 480 px with the pane edge).");
		});
	}

	[TestMethod]
	public void ASelectedLevelShowsItsNameInTheBandAndTheTwoTabs()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-details");

			Assert.AreEqual(Visibility.Visible, ById<TabControl>(view, "LevelDetailsTabs").Visibility);
			Assert.AreEqual("TombIDE.Shell.LevelManager.Details.Header(Moss Garden)", ById<TextBlock>(view, "LevelDetailsHeader").Text);
			Assert.AreEqual(2, ById<TabControl>(view, "LevelDetailsTabs").Items.Count);
		});
	}

	[TestMethod]
	public void TheSettingsTabShowsTheRadioChoiceAndTheGridOfFilesAndTheResourcesTabHasItsMessage()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-settings");

			RadioButton latest = ById<RadioButton>(view, "LevelLatestFile");
			RadioButton specific = ById<RadioButton>(view, "LevelSpecificFile");
			DataGrid files = ById<DataGrid>(view, "LevelFiles");

			Assert.IsFalse(latest.IsChecked == true, "Moss Garden names its file.");
			Assert.IsTrue(specific.IsChecked);
			Assert.IsTrue(files.IsEnabled);
			Assert.AreEqual(1, files.Items.Count);
			Assert.AreEqual(2, files.Columns.Count);

			page.List.SelectedRow = page.List.Items[1];

			Assert.IsTrue(latest.IsChecked, "Salt Cellar follows the latest file.");
			Assert.IsFalse(files.IsEnabled, "The grid waits while the level follows the latest file.");

			page.Details.IsResourcesTab = true;

			WpfTestHost.WaitUntil(() => !page.Details.IsLoadingResources, "the resources are read");

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-resources");

			Assert.AreEqual(Visibility.Visible, ById<TextBlock>(view, "LevelResourcesNone").Visibility, "The fixture level names no resources.");
		});
	}

	[TestMethod]
	public void TheMenuOfAResourceOffersTheProgramsThatTheSidebarHasNow()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);
			var view = new LevelManagerView { DataContext = page };
			string folder = page.List.Items[0].Level.Directory;
			string texture = Path.Combine(folder, "wall.png");
			var level = TombLib.LevelData.Level.CreateSimpleLevel();

			File.WriteAllText(texture, "a texture");
			level.Settings.LevelFilePath = Path.Combine(folder, "Moss Garden.prj2");
			level.Settings.Textures.Add(new TombLib.LevelData.LevelTexture(level.Settings, texture));
			TombLib.LevelData.IO.Prj2Writer.SaveToPrj2(level.Settings.LevelFilePath, level);

			page.List.SelectedRow = page.List.Items[0];
			page.Details.IsResourcesTab = true;

			WpfTestHost.WaitUntil(() => page.Details.ResourceGroups.Count == 3, "the resources are read");

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-resource-menu");

			TreeViewItem row = FindAll<TreeViewItem>(view).Single(static item => item.DataContext is LevelResourceViewModel);

			foreach (string name in (string[])["Painter", "Modeler"])
			{
				string program = Path.Combine(parts.Workspace.Root, name + ".exe");

				_ = WpfTestHost.Await(parts.Settings.UpdateAsync(current => current with { SidebarShortcuts = [program] }));

				row.RaiseEvent(MenuOpening(row));

				WpfTestHost.WaitUntil(() => row.ContextMenu.Items.OfType<MenuItem>().LastOrDefault()?.Tag is ResourceProgramViewModel entry && entry.Path == program, "the menu has the program");

				MenuItem item = row.ContextMenu.Items.OfType<MenuItem>().Single(static item => item.Tag is ResourceProgramViewModel);

				Assert.AreEqual("TombIDE.Shell.LevelManager.Resources.OpenWithProgram(" + name + ")", ((TextBlock)item.Header).Text);

				item.Command.Execute(item.CommandParameter);

				Assert.AreEqual(program, parts.Starter.Programs[^1].FileName);
				CollectionAssert.AreEqual(new[] { texture }, parts.Starter.Programs[^1].Arguments);
			}
		});
	}

	// WPF raises this event itself and gives its arguments no public constructor.
	private static ContextMenuEventArgs MenuOpening(FrameworkElement element)
		=> (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, null, [element, true], null)!;

	[TestMethod]
	public void WithNoLevelsTheDetailsPaneAndTheSplitterAreHidden()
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

			_ = WpfTestHost.Render(view, 1280, 720, "level-manager-no-levels-wide");

			Assert.AreEqual(Visibility.Collapsed, FindAll<GridSplitter>(view).Single(static splitter => splitter.ResizeDirection == GridResizeDirection.Columns).Visibility);
			Assert.AreEqual(Visibility.Collapsed, FindAll<GridSplitter>(view).Single(static splitter => splitter.ResizeDirection == GridResizeDirection.Rows).Visibility, "No output, no splitter above it.");
			Assert.AreEqual(Visibility.Collapsed, FindAll<LevelDetailsView>(view).Single().Visibility);
			Assert.IsTrue(FindAll<LevelListView>(view).Single().ActualWidth > 1100, "The empty state fills the page.");
		});
	}
}
