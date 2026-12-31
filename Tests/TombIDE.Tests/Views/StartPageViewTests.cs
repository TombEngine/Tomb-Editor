using DarkUI.WPF;
using DarkUI.WPF.Extensions;
using System.Collections.Specialized;
using DarkUI.WPF.CustomControls;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using TombIDE.Controls;
using TestSupport;
using TombIDE.Core.Recents;
using TombIDE.Core.Tests.Shell;
using TombIDE.Imaging;
using TombIDE.Presentation.StartPage;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using static TombIDE.Tests.Infrastructure.VisualTree;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Views;

/// <summary>
/// The start page: the XAML loads with the DarkUI theme, the sizes that the design fixes hold (the 300 px column of tiles, tiles of 64 px with a 32 px picture,
/// rows of 52 px, the 24 by 18 badge), the buttons of the selected and of the missing row show, and the first-run page replaces the list. The pictures land in
/// <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class StartPageViewTests
{
	private static string AutomationId(DependencyObject element)
		=> System.Windows.Automation.AutomationProperties.GetAutomationId(element);

	private static async Task<string> AddAsync(ShellParts parts, string name, DateTime openedUtc, string engineId = EngineIds.Ten)
	{
		string file = parts.Workspace.CreateProject(engineId, name: name).TrprojPath;
		string timesFile = Path.Combine(parts.Workspace.Root, "config", RecentProjectsStore.TimesFileName);

		_ = await parts.Recents.AddAsync(file);

		Dictionary<string, string> times = File.Exists(timesFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(timesFile)) ?? [] : [];

		times[file] = openedUtc.ToString("O");
		File.WriteAllText(timesFile, JsonSerializer.Serialize(times));

		return file;
	}

	[TestMethod]
	public void TheTextsOfTheViewComeFromTheLanguageFile_NotTheLastPartOfTheKey()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-texts");

			string[] texts = [.. FindAll<TextBlock>(view).Select(static block => block.Text)];

			CollectionAssert.Contains(texts, "Start Page", "The heading is the text of Shell.StartPage.Title (the markup extension of the Toolkit reads Localizer.Default).");
			Assert.IsFalse(texts.Contains("Title"), "A key that the file does not have shows as its last part.");
		});
	}

	[TestMethod]
	public void TheListTheTilesAndTheHeadingHaveTheSizesOfTheDesign()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(AddAsync(parts, "Sunken Archive", parts.Clock.Now.UtcDateTime.AddDays(-1), EngineIds.Trng));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page");

			Button[] tiles = [.. FindAll<Button>(view).Where(static button => AutomationId(button).StartsWith("Tile", StringComparison.Ordinal))];

			Assert.AreEqual(6, tiles.Length, "Three tiles beside the list, and the three of the first-run page, which is collapsed.");

			Button[] shownTiles = [.. tiles.Where(static tile => tile.IsVisible || tile.ActualWidth > 0)];

			Assert.IsTrue(shownTiles.Any(static tile => tile.ActualWidth == 300), "The column of tiles is 300 px wide.");

			Button first = tiles.First(static tile => tile.ActualWidth == 300);

			Assert.IsTrue(first.ActualHeight >= 64, "A tile is at least 64 px tall: " + first.ActualHeight);

			Image picture = FindAll<Image>(first).First();

			Assert.AreEqual(32, picture.Width, "The picture of a tile is 32 px.");
			Assert.IsNotNull(picture.Source, "The picture is loaded.");

			TextBox search = FindAll<TextBox>(view).Single();

			Assert.AreEqual(24, search.ActualHeight, "The search box is 24 px tall.");

			ListBox list = FindAll<ListBox>(view).Single();

			Assert.AreEqual(4, list.Items.Count, "Two headings and two projects.");

			// The first tile is level with the top of the list pane: the search box is 24 px and 8 px, so the tiles start 32 px under the heading.
			Assert.AreEqual(search.TranslatePoint(new Point(0, 0), view).Y + 32, first.TranslatePoint(new Point(0, 0), view).Y, 1.0, "The tiles line up with the top of the list pane.");
		});
	}

	[TestMethod]
	public void TheIconOfAGameIsNotDrawnOverTheLogoAndTheLogoShowsOnlyWhenTheGameHasNoIcon()
	{
		string program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			// A Tomb Engine project whose PLAY.exe has an icon (the program of a machine stands in for it), and one whose folder is gone, so that it has no launcher at all.
			string withIcon = WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));

			File.Copy(program, Path.Combine(Path.GetDirectoryName(withIcon) ?? string.Empty, "PLAY.exe"), overwrite: true);

			string gone = WpfTestHost.Await(AddAsync(parts, "Lost Temple", parts.Clock.Now.UtcDateTime.AddDays(-1)));

			Directory.Delete(Path.GetDirectoryName(gone) ?? string.Empty, recursive: true);
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-icons");

			ExecutableIconImage[] icons = [.. FindAll<ExecutableIconImage>(view).Where(static icon => AutomationId(icon) == "StartPageRowIcon")];

			Assert.AreEqual(2, icons.Length, "One icon for each project.");

			WpfTestHost.WaitUntil(() => icons.All(static icon => icon.Source is not null), "the icons to be read");

			ImageSource logo = ShellImageConverter.Load(ShellImageKind.Icon, ShellImageConverter.LogoKey) ?? throw new AssertFailedException("The logo is not there.");
			ExecutableIconImage real = icons.Single(static icon => icon.LauncherPath is not null);
			ExecutableIconImage none = icons.Single(static icon => icon.LauncherPath is null);

			Assert.AreNotSame(logo, real.Source, "The game has an icon: it is shown.");
			Assert.AreSame(logo, none.Source, "A project with no launcher shows the logo.");
			Assert.AreEqual(1, FindAll<Image>((DependencyObject)real.Parent).Count(), "Nothing is drawn under the icon of the game: its transparent parts show the row, not the logo.");
			Assert.AreEqual(32.0, real.Width);
		});
	}

	[TestMethod]
	public void ActivatingTheWindowWithNoChangeKeepsTheRowsAndAChangeKeepsTheSelectionAndTheFocus()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(AddAsync(parts, "Sunken Archive", parts.Clock.Now.UtcDateTime.AddDays(-1), EngineIds.Trng));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };
			var window = new Window { Content = view, Width = 1200, Height = 700, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = true };

			try
			{
				window.Show();

				// The refreshes that the additions to the list started are answered by this one, which is the newest, and the rows stay as they are for a while after it.
				WpfTestHost.Await(parts.StartPage.RefreshAsync());

				int changes = 0;

				((INotifyCollectionChanged)parts.StartPage.Items).CollectionChanged += (_, _) => changes++;

				for (int quiet = 0; quiet < 8;)
				{
					int seen = changes;

					WpfTestHost.Flush();
					Thread.Sleep(50);

					quiet = changes == seen ? quiet + 1 : 0;
				}

				ListBox list = FindAll<ListBox>(view).Single();
				StartPageProjectRow second = parts.StartPage.Items.OfType<StartPageProjectRow>().Last();

				parts.StartPage.SelectedProject = second;
				WpfTestHost.Flush();

				var container = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(second);

				Assert.IsTrue(container.Focus(), "The selected row has the keyboard focus.");

				// The window comes to the front twice and nothing changed: no row, no container is made again, and the focus stays.
				WpfTestHost.Await(parts.Shell.NotifyWindowActivatedAsync());
				WpfTestHost.Await(parts.Shell.NotifyWindowActivatedAsync());
				WpfTestHost.Flush();

				Assert.AreSame(container, list.ItemContainerGenerator.ContainerFromItem(second), "The container of the row is the same.");
				Assert.IsTrue(container.IsKeyboardFocused);

				// Another TombIDE adds a project: the rows are built again, the same project stays selected and the focus is back on its row.
				var other = new RecentProjectsStore(Path.Combine(parts.Workspace.Root, "config"));

				WpfTestHost.Await(other.RecordOpenedAsync(parts.Workspace.CreateProject(EngineIds.Ten, name: "Copper Mines").TrprojPath));
				WpfTestHost.Await(parts.Shell.NotifyWindowActivatedAsync());
				WpfTestHost.Flush();
				WpfTestHost.WaitUntil(() => list.SelectedItem is StartPageProjectRow row && row.Name == "Sunken Archive" && list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListBoxItem { IsKeyboardFocused: true }, "the focus to be back on the selected row", 3000);

				Assert.AreEqual(5, list.Items.Count, "Two headings and three projects.");
			}
			finally
			{
				window.Content = null;
				window.Close();
			}
		});
	}

	[TestMethod]
	public void TheTilesShowVectorIconsThatFollowAThemeSwitch()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			Theme before = ThemeManager.Current.BaseTheme;
			var window = new Window { Width = 1200, Height = 700, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				ThemeManager.Apply(Theme.Dark);
				WpfTestHost.Await(parts.StartPage.RefreshAsync());

				var view = new StartPageView { DataContext = parts.StartPage };

				window.Content = view;
				window.Show();
				WpfTestHost.Flush();

				_ = WpfTestHost.Render(view, 1200, 700, "start-page-tiles-dark");

				ShellIconImage[] pictures = [.. FindAll<ShellIconImage>(view).Where(static picture => picture.IsVisible)];

				CollectionAssert.AreEqual(new[] { "General/plus_math", "General/folder", "General/Import" }, pictures.Select(static picture => picture.IconKey).ToArray());
				Assert.IsTrue(pictures.All(static picture => picture.Source is DrawingImage && picture.Width == 32 && picture.Height == 32), "A tile draws a vector icon at 32 px.");

				// The image follows the theme by taking another drawing, so the drawings are what is compared.
				Drawing[] dark = [.. pictures.Select(static picture => ((DrawingImage)picture.Source).Drawing)];

				ThemeManager.Apply(Theme.Light);
				WpfTestHost.Flush();

				_ = WpfTestHost.Render(view, 1200, 700, "start-page-tiles-light");

				for (int index = 0; index < pictures.Length; index++)
					Assert.AreNotSame(dark[index], ((DrawingImage)pictures[index].Source).Drawing, "The icon is drawn again for the light palette: " + pictures[index].IconKey);
			}
			finally
			{
				window.Close();
				ThemeManager.Apply(before);
			}
		});
	}

	[TestMethod]
	public void ARowIs52PixelsTallWithABadgeOf24By18AndTheButtonsShowOnTheSelectedRow()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(AddAsync(parts, "Sunken Archive", parts.Clock.Now.UtcDateTime.AddHours(-1), EngineIds.Trng));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-rows");

			ListBoxItem[] rows = [.. FindAll<ListBoxItem>(view).Where(static item => item.DataContext is StartPageProjectRow)];

			Assert.AreEqual(2, rows.Length);
			Assert.IsTrue(rows.All(static row => row.ActualHeight == 52), "A row is 52 px tall: " + string.Join(", ", rows.Select(static row => row.ActualHeight)));

			Image badge = FindAll<Image>(rows[0]).First(static image => image.Style is not null && image.ToolTip is not null);

			Assert.AreEqual(24, badge.ActualWidth);
			Assert.AreEqual(18, badge.ActualHeight);

			// The first row is selected: Rename, Open Folder and Remove from List show on it, and not on the other row.
			Assert.IsTrue(rows[0].IsSelected, "The first row is selected.");

			string[] selectedIds = [.. FindAll<Button>(rows[0]).Where(static button => button.ActualWidth > 0).Select(AutomationId).Where(static id => id.StartsWith("Row", StringComparison.Ordinal))];
			string[] otherIds = [.. FindAll<Button>(rows[1]).Where(static button => button.ActualWidth > 0).Select(AutomationId).Where(static id => id.StartsWith("Row", StringComparison.Ordinal))];

			CollectionAssert.AreEquivalent(new[] { "RowRename", "RowOpenFolder", "RowRemove" }, selectedIds);
			Assert.AreEqual(0, otherIds.Length, "The buttons show on the selected row only.");
			Assert.IsTrue(FindAll<Button>(rows[0]).Where(static button => AutomationId(button).StartsWith("Row", StringComparison.Ordinal) && button.ActualWidth > 0).All(static button => button.ActualWidth >= 24 && button.ActualHeight >= 24), "The buttons are at least 24 by 24 px.");

			// The detail line is MutedText: it takes the color of its row while the row is selected, and is muted in the other row.
			var mutedStyle = (Style)Application.Current.FindResource("MutedText");
			TextBlock selectedDetail = FindAll<TextBlock>(rows[0]).First(block => ReferenceEquals(block.Style, mutedStyle));
			TextBlock otherDetail = FindAll<TextBlock>(rows[1]).First(block => ReferenceEquals(block.Style, mutedStyle));

			Assert.AreEqual(((SolidColorBrush)rows[0].Foreground).Color, ((SolidColorBrush)selectedDetail.Foreground).Color, "The detail of the selected row follows the row.");
			Assert.AreEqual(((SolidColorBrush)Application.Current.FindResource("Brush_Text_Muted")).Color, ((SolidColorBrush)otherDetail.Foreground).Color, "The detail of the other row stays muted.");
		});
	}

	[TestMethod]
	public void AMissingRowShowsItsThreeButtonsAndTheChipAtFullStrengthWhileItsIdentityFades()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			string file = WpfTestHost.Await(AddAsync(parts, "Lantern Keep", parts.Clock.Now.UtcDateTime.AddDays(-30), EngineIds.Trle));
			string second = WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));

			Directory.Delete(Path.GetDirectoryName(file)!, recursive: true);

			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-missing");

			ListBoxItem missing = FindAll<ListBoxItem>(view).Single(static item => item.DataContext is StartPageProjectRow { IsMissing: true });
			ListBoxItem[] visibleButtonsRows = [.. FindAll<ListBoxItem>(view).Where(static item => item.DataContext is StartPageProjectRow)];

			string[] ids = [.. FindAll<Button>(missing).Where(static button => button.ActualWidth > 0).Select(AutomationId).Where(static id => id.StartsWith("Row", StringComparison.Ordinal))];

			CollectionAssert.AreEquivalent(new[] { "RowBrowse", "RowOpenFolder", "RowRemove" }, ids, "A missing project offers Browse, Open Folder and Remove from List, and no Rename.");
			Assert.AreEqual(2, visibleButtonsRows.Length);

			// The project file is gone, so the row has the name of the file.
			TextBlock name = FindAll<TextBlock>(missing).First(static block => block.FontWeight == FontWeights.SemiBold);

			Assert.IsTrue(name.Opacity < 1.0, "The identity of the missing project is faded.");

			Border chip = FindAll<Border>(missing).Single(static border => border.CornerRadius.TopLeft == 3 && border.ActualWidth > 0);

			Assert.AreEqual(1.0, chip.Opacity, "The chip keeps its full strength.");
			Assert.AreEqual(16, chip.ActualHeight);
			Assert.IsNotNull(second);
		});
	}

	[TestMethod]
	public void EnterInTheSearchBox_OnlyFilters_AndDownPassesOverTheHeadingToTheFirstProject()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(AddAsync(parts, "Lantern Keep", parts.Clock.Now.UtcDateTime));
			_ = WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };
			var window = new Window { Width = 1200, Height = 700, Content = view, WindowStyle = WindowStyle.None };

			window.Show();

			try
			{
				_ = window.Activate();
				WpfTestHost.Flush();

				SearchBox search = FindAll<SearchBox>(view).Single();

				parts.StartPage.SelectedProject = null;
				_ = Keyboard.Focus(search);
				search.SetCurrentValue(TextBox.TextProperty, "verdant");

				Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Enter), "The key does not go on to Open Selected Project, the default button.");
				WpfTestHost.Await(parts.StartPage.Refreshed);
				Assert.AreEqual("Verdant Temple", parts.StartPage.Items.OfType<StartPageProjectRow>().Single().Name);

				parts.StartPage.SelectedProject = null;
				Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Down));
				Assert.AreEqual("Verdant Temple", parts.StartPage.SelectedProject?.Name);
			}
			finally
			{
				window.Close();
			}
		});
	}

	[TestMethod]
	public void TheFirstRunPageHasNoListAndNoSearchBoxAndTheFirstTileHasTheKeyboardFocus()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var window = new Window { Width = 1200, Height = 700, Content = new StartPageView { DataContext = parts.StartPage }, ShowActivated = false, WindowStyle = WindowStyle.None };

			window.Show();

			try
			{
				WpfTestHost.Flush();
				WpfTestHost.Flush();

				var view = (StartPageView)window.Content;
				Button[] tiles = [.. FindAll<Button>(view).Where(static button => AutomationId(button).StartsWith("Tile", StringComparison.Ordinal))];
				Button[] shown = [.. tiles.Where(static tile => tile.IsVisible)];

				Assert.AreEqual(3, shown.Length, "Only the tiles of the first-run page are shown.");
				Assert.IsTrue(shown.All(static tile => tile.ActualWidth == 280), "The tiles of the first-run page are 280 px wide.");
				Assert.IsFalse(FindAll<ListBox>(view).Any(static list => list.IsVisible), "There is no list.");
				Assert.IsFalse(FindAll<TextBox>(view).Any(static box => box.IsVisible), "There is no search box.");
				Assert.IsTrue(shown[0].IsKeyboardFocused || shown[0].IsFocused, "The first tile has the keyboard focus.");

				_ = WpfTestHost.Render(view, 1200, 700, "start-page-first-run");
			}
			finally
			{
				window.Close();
			}
		});
	}

	[TestMethod]
	public void TheContextMenuOfARowHasTheCommandsOfTheDesign()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-menu");

			ListBoxItem row = FindAll<ListBoxItem>(view).Single(static item => item.DataContext is StartPageProjectRow);

			Assert.IsNotNull(row.ContextMenu, "A row has a context menu.");

			string[] headers = [.. row.ContextMenu.Items.OfType<MenuItem>().Select(static item => item.Header?.ToString() ?? string.Empty)];

			// The first and the last item get their text from the row, which the menu reads when it opens; the others are fixed texts.
			Assert.AreEqual(4, headers.Length);
			CollectionAssert.AreEqual(new[] { "Rename Project...", "Open Project Folder" }, headers.Skip(1).Take(2).ToArray());

			MenuItem remove = row.ContextMenu.Items.OfType<MenuItem>().Last();

			Assert.AreEqual(nameof(StartPageProjectRow.RemoveMenuText), BindingOperations.GetBinding(remove, HeaderedItemsControl.HeaderProperty)?.Path.Path, "The last item follows the row: Remove from List, or Close Project.");
			Assert.AreEqual("TombIDE.Shell.StartPage.Menu.Remove", ((StartPageProjectRow)row.DataContext).RemoveMenuText);
			Assert.AreEqual(FontWeights.SemiBold, row.ContextMenu.Items.OfType<MenuItem>().First().FontWeight, "The default command is bold.");
			Assert.AreEqual(2, row.ContextMenu.Items.OfType<Separator>().Count(), "Two separators: after Open, and before Remove from List.");
		});
	}

	// The menu and the button of a row remove the same thing under one name, so they show one picture: the list-remove glyph for Remove from List and the X for Close Project (the menu showed the X for both).
	[TestMethod]
	public void TheRemoveItemOfTheRowMenu_ShowsThePictureOfTheRemoveButtonOfTheRow()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-menu-icons");

			ListBoxItem row = FindAll<ListBoxItem>(view).Single(static item => item.DataContext is StartPageProjectRow);
			MenuItem[] items = [.. row.ContextMenu.Items.OfType<MenuItem>()];

			Assert.AreEqual(nameof(StartPageProjectRow.RemoveIconKey), BindingOperations.GetBinding((Image)items[^1].Icon, Image.SourceProperty)?.Path.Path, "The last item takes the picture of the row, as the button does.");
			Assert.AreEqual("General/list-remove", StartPageProjectRow.RemoveFromListIconKey);
			Assert.AreEqual("General/close", StartPageProjectRow.CloseProjectIconKey);

			// Rename and Open Folder show the pictures that mean the same in the Level Manager and the Plugin Manager.
			Assert.IsNotNull(items[1].Icon, "Rename Project has an icon.");
			Assert.IsNotNull(items[2].Icon, "Open Project Folder has an icon.");
		});
	}

	// The double click of a ListBox is a direct event of the list itself: the list raises it with the element that was clicked as its original source.
	private static void DoubleClick(StartPageView view, UIElement clicked)
	{
		var list = (ListBox)view.FindName("ProjectList");
		var arguments = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = clicked };

		list.RaiseEvent(arguments);
	}

	[TestMethod]
	public void ADoubleClickOnTheButtonOfARowOpensNothing()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(AddAsync(parts, "Sunken Archive", parts.Clock.Now.UtcDateTime.AddHours(-1), EngineIds.Trng));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-double-click-button");

			ListBoxItem[] rows = [.. FindAll<ListBoxItem>(view).Where(static item => item.DataContext is StartPageProjectRow)];
			StartPageProjectRow? selectedBefore = parts.StartPage.SelectedProject;

			// The button of the selected row, then the button of a row that is not selected: neither opens a project, and neither changes the selection.
			foreach (ListBoxItem row in rows)
			{
				DoubleClick(view, FindAll<Button>(row).First(static candidate => AutomationId(candidate) == "RowOpenFolder"));

				Assert.IsFalse(parts.StartPage.OpenSelectedCommand.IsRunning, "The double click on a button of a row does not start opening a project.");
				Assert.AreSame(selectedBefore, parts.StartPage.SelectedProject, "The double click on a button of a row does not change the selection.");
			}

			WpfTestHost.Flush();

			Assert.AreEqual(0, parts.Shell.Sessions.Count, "The double click on a button of a row does not open the project.");
		});
	}

	[TestMethod]
	public void ADoubleClickOnARowOpensThatRowAndNotTheSelectedOne()
	{
		using var parts = new ShellParts();

		WpfTestHost.Run(() =>
		{
			WpfTestHost.Await(AddAsync(parts, "Verdant Temple", parts.Clock.Now.UtcDateTime));
			WpfTestHost.Await(AddAsync(parts, "Sunken Archive", parts.Clock.Now.UtcDateTime.AddHours(-1), EngineIds.Trng));
			WpfTestHost.Await(parts.StartPage.RefreshAsync());

			var view = new StartPageView { DataContext = parts.StartPage };

			_ = WpfTestHost.Render(view, 1200, 700, "start-page-double-click-row");

			ListBoxItem[] rows = [.. FindAll<ListBoxItem>(view).Where(static item => item.DataContext is StartPageProjectRow)];

			Assert.IsTrue(rows[0].IsSelected, "The first row is selected.");

			var other = (StartPageProjectRow)rows[1].DataContext;

			TextBlock probe = FindAll<TextBlock>(rows[1]).First(static block => block.Text.Length > 0 && block.FindAncestor<ButtonBase>() is null);

			DoubleClick(view, probe);

			Assert.AreEqual(other.Name, parts.StartPage.SelectedProject?.Name, "The row under the pointer is selected first.");

			WpfTestHost.WaitUntil(() => parts.Shell.Sessions.Count == 1, "the project of the double clicked row opens");

			Assert.AreEqual(other.Name, parts.Shell.Sessions[0].Name, "The row under the pointer opens, not the selected row.");
		});
	}
}
