using Nickelony.Toolkit.AsyncCoordination.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using TombLib.Workbench.Wpf.Controls;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The Plugin Manager and its two panes (plan step 7.1, design V17, V17b): the XAML loads with the DarkUI theme on an STA thread, shows what its view models give it, and renders offscreen (the
/// pictures land in <see cref="WpfTestHost.RenderFolder"/>); the checks are the sizes and the states that the design fixes. The panes share the look of the Level Manager: the Low surface with its
/// edge, the 33 px header band, the 16 px margin.
/// </summary>
[TestClass]
public class PluginManagerViewTests
{
	private static (ProjectSessionViewModel Session, PluginManagerPageViewModel Page) OpenPlugins(ShellParts parts, Action<TombIDE.Core.Projects.Project>? prepare = null)
	{
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));

		prepare?.Invoke(session.Session.Project);

		_ = session.NavigateTo(ShellPageIds.Plugins);

		var page = (PluginManagerPageViewModel)session.CurrentPage!;

		WpfTestHost.Await(page.Loaded);

		return (session, page);
	}

	private static void WritePlugin(TombIDE.Core.Projects.Project project, string name, string? displayName = null, string? description = null)
	{
		string folder = Path.Combine(project.PluginsDirectory!, name);

		_ = FixtureProjects.WriteText(folder, name + ".dll", "library of " + name);

		if (displayName is not null)
			_ = FixtureProjects.WriteText(folder, name + ".btn", "NAME#" + displayName);

		if (description is not null)
			_ = FixtureProjects.WriteText(folder, name + ".txt", description);
	}

	[TestMethod]
	public void ThePluginManagerShowsTheHeadingWithTheLinkTheToolbarBandAndTheList()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project =>
			{
				WritePlugin(project, "plugin_zebra", "Zebra Crossing");
				WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");
			});
			var view = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-list");

			Assert.AreEqual("TombIDE.Shell.Modes.Plugins.Title", ById<TextBlock>(view, "PluginManagerHeading").Text);
			Assert.AreEqual("TombIDE.Shell.Modes.Plugins.Context(2)", ById<TextBlock>(view, "PluginManagerContext").Text);
			Assert.IsTrue(
				FindAll<TextBlock>(view).SelectMany(static block => block.Inlines.OfType<Hyperlink>()).Any(static link => AutomationId(link) == "PluginDownload"),
				"Download More Plugins is a hyperlink on the heading.");
			Assert.AreEqual(2, ById<ListBox>(view, "PluginList").Items.Count);
			Assert.IsTrue(ById<Button>(view, "PluginInstallArchive").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "PluginInstallFolder").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "PluginRefresh").IsEnabled);

			// The band of the toolbar is 33 px tall and the search box is 24 px, as in the list of levels.
			Assert.IsTrue(FindAll<Border>(view).Any(static border => border.Height == 33), "The toolbar band of the list pane is 33 px.");
			Assert.AreEqual(24, ById<TextBox>(view, "PluginSearch").ActualHeight, 0.5);
			Assert.IsTrue(ById<TextBox>(view, "PluginSearch").IsEnabled);
		});
	}

	[TestMethod]
	public void TheTwoPanesStartAndDivideOnOneLineLikeTheLevelManager()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project => WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));
			var view = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-empty-details");

			Border[] bands = [.. FindAll<Border>(view).Where(static border => border.Height == 33)];

			Assert.AreEqual(2, bands.Length, "The toolbar band of the list and the title band of the details.");
			Assert.AreEqual(bands[0].TranslatePoint(new Point(0, 0), view).Y, bands[1].TranslatePoint(new Point(0, 0), view).Y, 0.5);
			Assert.AreEqual("TombIDE.Shell.PluginManager.Details.HeaderNone", ById<TextBlock>(view, "PluginDetailsHeader").Text);
			Assert.AreEqual("No plugin selected", ById<TextBlock>(view, "PluginDetailsEmptyTitle").Text);

			// The page margin is 16 px, and the splitter is 16 px between the panes.
			Assert.AreEqual(16, FindAll<PluginListView>(view).Single().TranslatePoint(new Point(0, 0), view).X, 0.5);
			Assert.AreEqual(16, FindAll<GridSplitter>(view).Single(static splitter => splitter.ResizeDirection == GridResizeDirection.Columns).ActualWidth, 0.5);
			Assert.IsTrue(ById<ListBox>(view, "PluginList").ActualWidth >= 340, "The list has room (its minimum width is 360 px with the pane edge).");
		});
	}

	[TestMethod]
	public void ASelectedPluginShowsItsInlineButtonsItsBannerAndItsMarkdownDescription()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project =>
				WritePlugin(project, "plugin_lanterns", "Lantern Light Effects", "# Lanterns\r\n\r\nAdds **flickering** lights.\r\n\r\n- Customize command: `CUST_LANTERN`"));
			var view = new PluginManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-selected");

			// The inline buttons show on the selected row only: Open Plugin Folder and Remove from Project, 24 by 24.
			Button folder = ById<Button>(view, "RowOpenPluginFolder");
			Button remove = ById<Button>(view, "RowRemovePlugin");

			Assert.AreEqual(24, folder.ActualWidth, 0.5);
			Assert.AreEqual(24, folder.ActualHeight, 0.5);
			Assert.IsTrue(folder.IsEnabled);
			Assert.IsTrue(remove.IsEnabled);
			Assert.AreEqual(Visibility.Collapsed, ById<Button>(view, "RowInstallPlugin").Visibility, "A plugin that is deployed shows Remove, not Install.");

			// The details: the title band, the compact header and the rendered description.
			Assert.AreEqual("TombIDE.Shell.PluginManager.Details.Header(Lantern Light Effects)", ById<TextBlock>(view, "PluginDetailsHeader").Text);
			Assert.AreEqual("Lantern Light Effects", ById<TextBlock>(view, "PluginTitle").Text);
			Assert.AreEqual("plugin_lanterns.dll", ById<TextBlock>(view, "PluginDllName").Text);

			MarkdownView markdown = ById<MarkdownView>(view, "PluginDescription");

			Assert.AreEqual(Visibility.Visible, markdown.Visibility);
			Assert.IsFalse(markdown.IsPlainText);
			Assert.IsNotNull(markdown.Child, "The Markdown is rendered.");
			Assert.AreEqual(Visibility.Collapsed, ById<Image>(view, "PluginBanner").Visibility, "A plugin without an image has no banner.");
			Assert.IsFalse(FindAll<GridSplitter>(view).Any(static splitter => splitter.ResizeDirection == GridResizeDirection.Rows && splitter.Visibility == Visibility.Visible), "And no horizontal splitter.");
		});
	}

	[TestMethod]
	public void APlainTextDescriptionIsShownAsItIsAndSelectable()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project =>
				WritePlugin(project, "plugin_plain", description: "Plain text\r\nwith its own line breaks."));
			var view = new PluginManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-plain-description");

			MarkdownView text = ById<MarkdownView>(view, "PluginDescription");

			Assert.AreEqual(Visibility.Visible, text.Visibility);
			Assert.IsTrue(text.IsPlainText, "A description without Markdown marks is shown as it is, in the same selectable viewer.");
			Assert.AreEqual("Plain text\r\nwith its own line breaks.", text.Markdown);
			Assert.IsNotNull(text.Child);
			Assert.AreEqual(Visibility.Collapsed, ById<TextBlock>(view, "PluginDllName").Visibility, "A plugin without a display name has its file name as its title, and no second line.");
			Assert.AreEqual(Visibility.Collapsed, ById<TextBlock>(view, "PluginNoDescription").Visibility);
		});
	}

	[TestMethod]
	public void APluginWithABannerShowsItAboveTheHorizontalSplitter()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			string banner = Path.Combine(Path.GetTempPath(), "tombide-plugin-banner-" + Guid.NewGuid().ToString("N") + ".png");

			WritePng(banner);

			try
			{
				(_, PluginManagerPageViewModel page) = OpenPlugins(parts, project =>
				{
					WritePlugin(project, "plugin_lanterns", "Lantern Light Effects", "A lantern.");
					File.Copy(banner, Path.Combine(project.PluginsDirectory!, "plugin_lanterns", "banner.png"), overwrite: true);
				});
				var view = new PluginManagerView { DataContext = page };

				page.List.SelectedRow = page.List.Items[0];

				_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-banner");

				Image image = ById<Image>(view, "PluginBanner");

				Assert.AreEqual(Visibility.Visible, image.Visibility);
				Assert.IsNotNull(image.Source, "The image is loaded from the plugin folder.");

				GridSplitter splitter = FindAll<GridSplitter>(view).Single(static candidate => candidate.ResizeDirection == GridResizeDirection.Rows);

				Assert.AreEqual(Visibility.Visible, splitter.Visibility);
				Assert.IsTrue(splitter.TranslatePoint(new Point(0, 0), view).Y > image.TranslatePoint(new Point(0, 0), view).Y, "The splitter is under the banner.");
			}
			finally
			{
				File.Delete(banner);
			}
		});
	}

	[TestMethod]
	public void AProjectWithNoPluginsHasTheEmptyStateWithTheTilesAndNoSearch()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts);
			var view = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-no-plugins");

			Assert.AreEqual("No plugins yet", ById<TextBlock>(view, "PluginListEmptyTitle").Text);
			Assert.AreEqual(2, FindAll<Button>(view).Count(static button => AutomationId(button) is "TileInstallPluginArchive" or "TileInstallPluginFolder"));
			Assert.IsFalse(ById<TextBox>(view, "PluginSearch").IsEnabled, "The search box is disabled with no plugins.");
			Assert.IsTrue(ById<Button>(view, "PluginInstallArchive").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "PluginInstallFolder").IsEnabled);
		});
	}

	[TestMethod]
	public void AnInstallThatRunsShowsTheBarAndTheCancelButtonInItsRow()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project => WritePlugin(project, "plugin_alpha", "Alpha Plugin"));
			var view = new PluginManagerView { DataContext = page };
			var gated = new GatedPluginService(parts.Plugins.Inner);

			// The install reports from a pool thread, and the page shows it on the thread of its window, as in the application.
			parts.PluginDispatcher.Inner = UiDispatcher.FromCurrent();
			parts.Plugins.Inner = gated;
			parts.Dialogs.PickedFile = Path.Combine(parts.Workspace.Root, "zips", "plugin_lanterns.zip");

			Directory.CreateDirectory(Path.GetDirectoryName(parts.Dialogs.PickedFile)!);
			System.IO.Compression.ZipFile.CreateFromDirectory(MakeSourceFolder(parts), parts.Dialogs.PickedFile);

			Task install = page.List.InstallArchiveCommand.ExecuteAsync(null);

			WpfTestHost.Await(gated.Started.Task);
			WpfTestHost.Flush();

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-installing");

			// Every row has the bar and the button in its template, and only the row of the install shows them.
			ProgressBar bar = FindAll<ProgressBar>(view).Single(static candidate => AutomationId(candidate) == "PluginInstallProgress" && IsShown(candidate));
			Button cancel = FindAll<Button>(view).Single(static candidate => AutomationId(candidate) == "PluginCancelInstall" && IsShown(candidate));

			Assert.AreEqual(0.4, bar.Value, 0.0001);
			Assert.AreEqual(90, bar.ActualWidth, 0.5, "The slim bar is 90 px wide.");
			Assert.AreEqual(6, bar.ActualHeight, 0.5);
			Assert.IsTrue(cancel.IsEnabled);
			Assert.IsFalse(ById<Button>(view, "PluginInstallArchive").IsEnabled, "The commands that change the project wait.");
			Assert.IsFalse(ById<Button>(view, "PluginRefresh").IsEnabled);
			Assert.AreEqual("TombIDE.Shell.PluginManager.Install.Step.Copying(40)", FindAll<TextBlock>(view).Single(static candidate => AutomationId(candidate) == "PluginInstallStep" && IsShown(candidate)).Text);

			gated.Gate.SetResult();

			WpfTestHost.Await(install);
			WpfTestHost.Flush();

			Assert.IsFalse(FindAll<ProgressBar>(view).Any(static candidate => AutomationId(candidate) == "PluginInstallProgress" && IsShown(candidate)), "The bar is gone when the install is done.");
		});
	}

	[TestMethod]
	public void APluginThatIsNotDeployedShowsInstallInItsRow()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(ProjectSessionViewModel session, PluginManagerPageViewModel page) = OpenPlugins(parts, static project => WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));
			var view = new PluginManagerView { DataContext = page };
			string deployed = Path.Combine(session.Session.Project.EngineRoot, "plugin_lanterns.dll");

			// The plugin changed in its folder while the game holds the library of the engine folder.
			File.WriteAllText(Path.Combine(session.Session.Project.PluginsDirectory!, "plugin_lanterns", "plugin_lanterns.dll"), "a newer library with another size");

			using (var held = new FileStream(deployed, FileMode.Open, FileAccess.Read, FileShare.None))
			{
				WpfTestHost.Await(page.List.RefreshCommand.ExecuteAsync(null));

				page.List.SelectedRow = page.List.Items[0];

				_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-not-deployed");

				Assert.AreEqual(Visibility.Visible, ById<Button>(view, "RowInstallPlugin").Visibility);
				Assert.AreEqual(Visibility.Collapsed, ById<Button>(view, "RowRemovePlugin").Visibility, "Install takes the place of Remove.");
				GC.KeepAlive(held);
			}
		});
	}

	[TestMethod]
	public void TheDescriptionKeepsItsTextWhenTheSelectionMovesBetweenMarkdownAndPlainText()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project =>
			{
				WritePlugin(project, "plugin_lanterns", "Lantern Light Effects", "# Lanterns\r\n\r\n- Customize command: `CUST_LANTERN`");
				WritePlugin(project, "plugin_plain", description: "Plain text\r\nwith its own line breaks.");
			});
			var view = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-description-switch");

			MarkdownView description = ById<MarkdownView>(view, "PluginDescription");

			// The mode and the text of the viewer change together; the viewer is never left empty, whichever of the two the binding sets first.
			foreach (int index in new[] { 0, 1, 0, 1 })
			{
				page.List.SelectedRow = page.List.Items[index];
				WpfTestHost.Flush();

				Assert.AreEqual(page.Details.IsPlainText, description.IsPlainText);
				Assert.AreEqual(page.Details.Description, description.Markdown);
				Assert.IsNotNull(description.Child, "The description of " + page.List.Items[index].Name + " is shown.");
			}

			// A change of the mode alone shows the same text again in the other mode.
			description.IsPlainText = !description.IsPlainText;

			Assert.IsNotNull(description.Child);
		});
	}

	[TestMethod]
	public void DeleteWorksInTheListOfPluginsAndNotInItsSearchBox()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project => WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));
			var view = new PluginManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-delete-scope");

			ListBox list = ById<ListBox>(view, "PluginList");
			var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);

			// Delete is one command for the lists of every page (the registry gives a chord to one command); in the Plugin Manager it is Remove from Project.
			Assert.IsTrue(PageKeyFocus.Over(() => row).IsKeyAvailable(ShellCommandIds.DeleteSelected));
			Assert.IsFalse(PageKeyFocus.Over(() => ById<TextBox>(view, "PluginSearch")).IsKeyAvailable(ShellCommandIds.DeleteSelected), "Delete in the search box deletes text.");
			Assert.IsFalse(PageKeyFocus.Over(() => row).IsKeyAvailable(ShellCommandIds.LevelRename), "The keys of the list of levels are not the plugin list's.");
			Assert.AreSame(page.List.RemoveCommand, page.FindCommand(ShellCommandIds.DeleteSelected));
			Assert.AreEqual("Delete", page.List.RemoveShortcut, "The menu names the key that removes.");
		});
	}

	[TestMethod]
	public void ANarrowListShowsTheShortInstallLabelsWithTheFullNamesInTheTooltips()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project => WritePlugin(project, "plugin_lanterns", "Lantern Light Effects"));
			var wide = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(wide, 1280, 720, "plugin-manager-toolbar-wide");

			Assert.AreEqual(Visibility.Collapsed, ById<TextBlock>(wide, "PluginInstallArchiveShortLabel").Visibility, "The list of a wide window has room for the full labels.");
			Assert.IsFalse(ToolTipService.GetIsEnabled(ById<Button>(wide, "PluginInstallArchive")), "A full label needs no tooltip.");

			// The list at its narrower widths: the two full labels need about 430 px (design R10).
			var narrow = new PluginManagerView { DataContext = page };

			_ = WpfTestHost.Render(narrow, 960, 720, "plugin-manager-toolbar-narrow");

			Assert.IsTrue(ById<ListBox>(narrow, "PluginList").ActualWidth < 440);
			Assert.AreEqual(Visibility.Visible, ById<TextBlock>(narrow, "PluginInstallArchiveShortLabel").Visibility);
			Assert.AreEqual(Visibility.Visible, ById<TextBlock>(narrow, "PluginInstallFolderShortLabel").Visibility);
			Assert.IsTrue(ToolTipService.GetIsEnabled(ById<Button>(narrow, "PluginInstallFolder")));
			Assert.AreEqual("Install Plugin from Folder...", ById<Button>(narrow, "PluginInstallFolder").ToolTip);

			Button folder = ById<Button>(narrow, "PluginInstallFolder");
			Button refresh = ById<Button>(narrow, "PluginRefresh");

			Assert.IsTrue(folder.TranslatePoint(new Point(folder.ActualWidth, 0), narrow).X <= refresh.TranslatePoint(new Point(0, 0), narrow).X, "The labels end before the Refresh icon.");
		});
	}

	[TestMethod]
	public void ABannerThatIsNotAnImageLeavesTheBannerOut()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, PluginManagerPageViewModel page) = OpenPlugins(parts, static project =>
			{
				WritePlugin(project, "plugin_lanterns", "Lantern Light Effects");

				// The file starts like a PNG file, so the list takes it for the logo, and the rest is not an image.
				byte[] broken = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8];

				File.WriteAllBytes(Path.Combine(project.PluginsDirectory!, "plugin_lanterns", "banner.png"), broken);
			});
			var view = new PluginManagerView { DataContext = page };

			page.List.SelectedRow = page.List.Items[0];

			_ = WpfTestHost.Render(view, 1280, 720, "plugin-manager-broken-banner");

			Assert.IsTrue(page.Details.HasLogo);
			Assert.IsNull(ById<Image>(view, "PluginBanner").Source, "An image that cannot be read is no image, and the page stays up.");
		});
	}

	// Whether the element and every element above it are visible: IsVisible needs a window, and the views of these tests are laid out and rendered without one.
	private static bool IsShown(UIElement element)
	{
		for (DependencyObject? current = element; current is not null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
		{
			if (current is UIElement { Visibility: not Visibility.Visible })
				return false;
		}

		return true;
	}

	private static string MakeSourceFolder(ShellParts parts)
	{
		string folder = Path.Combine(parts.Workspace.Root, "zip-source");

		_ = FixtureProjects.WriteText(folder, "plugin_lanterns.dll", "library");
		_ = FixtureProjects.WriteText(folder, "plugin_lanterns.btn", "NAME#Lantern Light Effects");

		return folder;
	}

	// A real image, so that the banner has something to show: a 64 by 24 bitmap of one colour.
	private static void WritePng(string path)
	{
		var bitmap = new System.Windows.Media.Imaging.WriteableBitmap(64, 24, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null);
		byte[] pixels = new byte[64 * 24 * 4];

		for (int index = 0; index < pixels.Length; index += 4)
		{
			pixels[index] = 0x40;
			pixels[index + 1] = 0x70;
			pixels[index + 2] = 0xA0;
			pixels[index + 3] = 0xFF;
		}

		bitmap.WritePixels(new Int32Rect(0, 0, 64, 24), pixels, 64 * 4, 0);

		var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();

		encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));

		using FileStream stream = File.Create(path);

		encoder.Save(stream);
	}
}
