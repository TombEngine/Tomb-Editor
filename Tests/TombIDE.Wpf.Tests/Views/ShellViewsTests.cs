using DarkUI.WPF.CustomControls;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Headings;
using TombIDE.Presentation.Shell.Loading;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Wpf.Controls;
using TombIDE.Wpf.Imaging;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;
using File = System.IO.File;
using FileStream = System.IO.FileStream;
using IoPath = System.IO.Path;
using Directory = System.IO.Directory;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The views of the new shell (plan steps 4.2 to 4.7): each loads its XAML with the DarkUI theme on an STA thread, shows what its view model gives it, and renders offscreen. The pictures land in
/// <see cref="WpfTestHost.RenderFolder"/> for a person to look at; the checks are the sizes that the design fixes.
/// </summary>
[TestClass]
public class ShellViewsTests
{
	private static ShellParts CreateParts()
		=> new(static self => self.StandardPages());

	private static T? Find<T>(DependencyObject root, Func<T, bool>? where = null)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match && (where is null || where(match)))
				return match;

			if (Find(child, where) is { } deeper)
				return deeper;
		}

		return null;
	}

	[TestMethod]
	public void TheModePageHasTheHeadingOf52PixelsOverTheEmptyState()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));
			var view = new ModePageView { DataContext = session.CurrentPage };

			_ = WpfTestHost.Render(view, 900, 300, "mode-page");

			StackPanel heading = Find<StackPanel>(view, static panel => panel.Height == 52) ?? throw new AssertFailedException("The heading is 52 px tall.");

			Assert.AreEqual(3, heading.Children.Count, "The picture, the title and the context share one line.");
			Assert.AreEqual(20, ((FrameworkElement)heading.Children[0]).Width, "The picture of the mode is 20 px.");
			Assert.AreEqual(20, ((TextBlock)heading.Children[1]).FontSize, "The title is 20 px.");
		});
	}

	[TestMethod]
	public void TheHeadingOfASubPageHasTheBackButtonAndTheBreadcrumb()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));
			var heading = new SubPageHeadingViewModel(session, parts.Text, parts.Shortcuts, ["Level Manager", "New Level"]) { Detail = "Step 1 of 2" };
			var view = new SubPageHeadingView { DataContext = heading };

			_ = WpfTestHost.Render(view, 700, 52, "sub-page-heading");

			Button back = Find<Button>(view) ?? throw new AssertFailedException("The heading has a Back button.");

			Assert.AreEqual(32, back.Width, "The hit area of Back is 32 px.");
			Assert.AreEqual(52, view.ActualHeight);
			Assert.IsFalse(back.IsEnabled, "There is nowhere to go back to.");
		});
	}

	[TestMethod]
	public void TheStatusBarIs22PixelsAndShowsTheEngineItem()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

			var view = new StatusBarView { DataContext = parts.StatusBar };

			_ = WpfTestHost.Render(view, 900, 22, "status-bar");

			Assert.AreEqual(22, view.ActualHeight);

			Button engine = Find<Button>(view) ?? throw new AssertFailedException("The engine item is a button.");

			Assert.AreEqual("Tomb Engine 1.7.2.0", parts.StatusBar.EngineText);
			Assert.IsTrue(Find<TextBlock>(engine, static block => block.Text == "Tomb Engine 1.7.2.0") is not null, "The item shows the engine and its installed version.");
		});
	}

	[TestMethod]
	public void TheSidebarIs48PixelsWideWithModeTilesOf48By50()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

			var view = new SidebarView { DataContext = parts.Sidebar };

			_ = WpfTestHost.Render(view, 48, 500, "sidebar");

			Assert.AreEqual(48, view.ActualWidth);

			ToggleButton[] tiles = [.. FindAll<ToggleButton>(view)];

			Assert.AreEqual(parts.Sidebar.Modes.Count, tiles.Length);
			Assert.IsTrue(tiles.All(static tile => tile.ActualWidth == 48 && tile.ActualHeight == 50), "Every mode tile is 48 by 50 px.");
			Assert.IsTrue(tiles.All(tile => tile.TranslatePoint(new Point(0, 0), view).X == 0), "Every mode tile is flush with the left edge of the sidebar, like the logo button.");
			Assert.AreEqual(0, tiles[0].TranslatePoint(new Point(0, 0), view).Y, "The first tile is flush with the top of the main view (design R10).");
		});
	}

	[TestMethod]
	public void TheScriptTilePulsesOnceForNewContentAndNotWhenTheSidebarIsMadeAgain()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel first = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));
			var view = new SidebarView { DataContext = parts.Sidebar };
			var window = new Window { Content = view, Width = 120, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			Border Pulse(DependencyObject root)
				=> Find<Border>(root, static border => border.Name == "AttentionPulse" && border.DataContext is TombIDE.Presentation.Shell.Sidebar.SidebarModeViewModel { Id: "script" }) ?? throw new AssertFailedException("The pulse of the Script tile.");

			try
			{
				window.Show();
				WpfTestHost.Flush();

				Assert.AreEqual(0.0, Pulse(view).Opacity, "No new content: no pulse.");

				parts.Studios.Studios["Verdant Temple"].ChangeExternalContent();
				WpfTestHost.WaitUntil(() => Pulse(view).Opacity > 0.05, "the pulse to play", 5000);

				Ellipse dot = Find<Ellipse>(view, static ellipse => System.Windows.Automation.AutomationProperties.GetAutomationId(ellipse) == "AttentionDot" && ellipse.DataContext is TombIDE.Presentation.Shell.Sidebar.SidebarModeViewModel { Id: "script" }) ?? throw new AssertFailedException("The dot.");

				Assert.AreEqual(Visibility.Visible, dot.Visibility, "The dot stays.");
				Assert.AreEqual("TombIDE.Shell.Sidebar.NewContent", System.Windows.Automation.AutomationProperties.GetItemStatus(dot), "A screen reader reads what the dot says.");
			}
			finally
			{
				window.Content = null;
				window.Close();
			}

			// The sidebar is made again (another project in front, then back): the dot is there and the tile does not pulse again.
			_ = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));
			parts.Shell.SwitchTo(first);

			var again = new SidebarView { DataContext = parts.Sidebar };
			var second = new Window { Content = again, Width = 120, Height = 400, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				second.Show();

				var watch = System.Diagnostics.Stopwatch.StartNew();

				while (watch.ElapsedMilliseconds < 700)
				{
					WpfTestHost.Flush();
					Assert.AreEqual(0.0, Pulse(again).Opacity, "The tile does not pulse again.");
					Thread.Sleep(20);
				}
			}
			finally
			{
				second.Content = null;
				second.Close();
			}
		});
	}

	[TestMethod]
	public void AModeTileThatIsToggledThroughAutomationShowsTheModeAndKeepsOneTileChecked()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

			var view = new SidebarView { DataContext = parts.Sidebar };

			_ = WpfTestHost.Render(view, 48, 500, "sidebar-toggle");

			BoundToggleButton[] tiles = [.. FindAll<BoundToggleButton>(view)];
			BoundToggleButton game = tiles.Single(static tile => System.Windows.Automation.AutomationProperties.GetAutomationId(tile) == "Mode.game");
			BoundToggleButton levels = tiles.Single(static tile => System.Windows.Automation.AutomationProperties.GetAutomationId(tile) == "Mode.levels");

			// A screen reader toggles the tile; the mode must change with it, and the tile of the mode that was shown must not stay checked.
			((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(game)).Toggle();
			((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(levels)).Toggle();
			((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(levels)).Toggle();

			Assert.AreEqual(ShellPageIds.Levels, session.Navigation.Current?.PageId);
			Assert.AreEqual(1, tiles.Count(static tile => tile.IsChecked == true), "Only the tile of the mode that is shown is checked.");
			Assert.IsTrue(levels.IsChecked == true, "Toggling the tile of the mode that is shown keeps it checked.");
		});
	}

	[TestMethod]
	public void TheTitleBarKeepsItsPartsAndTheCommandCenterStaysOnTheAxisOfTheBar()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));
			_ = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));

			var view = new TitleBarView { DataContext = parts.TitleBar };

			_ = WpfTestHost.Render(view, 1180, 40, "title-bar");

			Button box = Find<Button>(view, static button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "CommandCenter") ?? throw new AssertFailedException("The Command Center box.");
			double center = box.TranslatePoint(new Point(box.ActualWidth / 2, 0), view).X;

			Grid root = Find<Grid>(view, static grid => grid.ColumnDefinitions.Count == 3) ?? throw new AssertFailedException("The grid of the bar.");
			string widths = string.Join(", ", root.ColumnDefinitions.Select(static column => column.ActualWidth.ToString("0.#")));

			Assert.AreEqual(1180 / 2.0, center, 1.0, "The box is on the axis of the bar. Columns: " + widths);
			Assert.AreEqual(24, box.ActualHeight);
			Assert.IsTrue(box.ActualWidth <= 360, "The box is at most 360 px wide.");

			Image badge = Find<Image>(view, static image => image.Style is not null && image.Source is { Width: > 0 } && image.ToolTip is string) ?? throw new AssertFailedException("The engine badge of the project in front.");

			Assert.AreEqual(24, badge.ActualWidth, "The badge is 24 px wide, not capped at the 16 px of a toolbar icon.");
			Assert.AreEqual(18, badge.ActualHeight, "The badge is 18 px tall.");
		});
	}

	[TestMethod]
	public void ThePathColumnOfTheRecentRowsOfTheSwitcherStartsAtOneXWhateverTheNames()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			string[] names = ["Moss", "A project whose name is a good deal wider than two hundred pixels, for certain", "Salt Cellar"];

			foreach (string name in names)
				WpfTestHost.Await(parts.Recents.RecordOpenedAsync(parts.Workspace.CreateProject(EngineIds.Ten, name: name).TrprojPath));

			var view = new TitleBarView { DataContext = parts.TitleBar };
			var window = new Window { Content = view, Width = 900, Height = 500, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				window.Show();

				// The list is in a popup, which has a visual tree of its own.
				parts.Switcher.IsOpen = true;

				WpfTestHost.WaitUntil(() => parts.Switcher.Entries.OfType<TombIDE.Presentation.Shell.Switcher.SwitcherRecentViewModel>().Count() == names.Length, "the recent projects to be listed");
				WpfTestHost.Flush();

				var popup = (Popup)view.FindName("SwitcherPopup");
				var root = (FrameworkElement)popup.Child;

				root.UpdateLayout();

				TextBlock[] folders = [.. FindAll<TextBlock>(root).Where(static block => System.Windows.Automation.AutomationProperties.GetAutomationId(block) == "SwitcherRecentFolder")];
				double[] starts = [.. folders.Select(block => block.TranslatePoint(new Point(0, 0), root).X)];

				Assert.AreEqual(names.Length, folders.Length);
				Assert.IsTrue(starts.All(start => Math.Abs(start - starts[0]) < 0.5), "The path column starts at one x in every row: " + string.Join(", ", starts));
				Assert.IsTrue(folders.All(static block => block.HorizontalAlignment == HorizontalAlignment.Left && block.ToolTip is string { Length: > 0 }), "A path is at the left of its column, with the full path as its tooltip.");

				TextBlock longName = FindAll<TextBlock>(root).First(static block => block.Text.StartsWith("A project whose", StringComparison.Ordinal));

				Assert.IsTrue(longName.ActualWidth <= 200.5, "A long name is cut at 200 px: " + longName.ActualWidth);
			}
			finally
			{
				parts.Switcher.IsOpen = false;
				window.Content = null;
				window.Close();
			}
		});
	}

	[TestMethod]
	public void TheIconOfAProjectInTheListOfTheLogoButtonFollowsARenameOfItsFolder()
	{
		string program = IoPath.Combine(Environment.SystemDirectory, "notepad.exe");

		if (!File.Exists(program))
			Assert.Inconclusive("The program " + program + " is not on this machine.");

		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			// The launchers are programs that have an icon, so that the logo (which a missing program gets) can be told from it.
			TombIDE.Fixtures.FixtureProject open = parts.Workspace.CreateProject(EngineIds.Trng, name: "Sunken Vault");
			string closed = parts.Workspace.CreateProject(EngineIds.Trng, name: "Copper Mines").TrprojPath;

			File.Copy(program, open.Absolute("PLAY.exe"), overwrite: true);
			File.Copy(program, IoPath.Combine(IoPath.GetDirectoryName(closed)!, "PLAY.exe"), overwrite: true);
			WpfTestHost.Await(parts.Recents.RecordOpenedAsync(closed));

			ProjectSessionViewModel session = WpfTestHost.Await(parts.Shell.OpenProjectAsync(open.TrprojPath)).Session ?? throw new AssertFailedException("No session.");
			string oldLauncher = IoPath.Combine(session.Root, "PLAY.exe");

			var view = new TitleBarView { DataContext = parts.TitleBar };
			var window = new Window { Content = view, Width = 900, Height = 500, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				window.Show();

				parts.Switcher.IsOpen = true;

				WpfTestHost.WaitUntil(() => parts.Switcher.Entries.OfType<TombIDE.Presentation.Shell.Switcher.SwitcherRecentViewModel>().Any(), "the recent project to be listed");
				WpfTestHost.Flush();

				var popup = (Popup)view.FindName("SwitcherPopup");
				var root = (FrameworkElement)popup.Child;

				// The rows of the list are made again when the list of projects changes: the icon is looked for each time, and is not there for a moment.
				ExecutableIconImage? OpenIcon() => FindAll<ExecutableIconImage>(root).FirstOrDefault(static icon => System.Windows.Automation.AutomationProperties.GetAutomationId(icon) == "SwitcherProjectIcon");

				WpfTestHost.WaitUntil(() => OpenIcon() is { LauncherPath: { } path, Source: not null } && path == oldLauncher, "the icon of the open project");

				BitmapSource before = (BitmapSource)OpenIcon()!.Source;

				Capture(root, "switcher-before-rename");

				parts.Dialogs.RenameAnswer = dialog =>
				{
					dialog.Name = "Drowned Vault";

					return true;
				};

				Assert.IsTrue(WpfTestHost.Await(parts.Shell.RenameProjectAsync(session.ProjectFile)));

				string newLauncher = IoPath.Combine(session.Root, "PLAY.exe");

				Assert.AreNotEqual(oldLauncher, newLauncher, "The folder was renamed with the project.");

				WpfTestHost.WaitUntil(() => OpenIcon()?.LauncherPath == newLauncher, "the icon to follow the folder");
				WpfTestHost.WaitUntil(() => OpenIcon()?.Source is { } source && !ReferenceEquals(source, before), "the icon to be read from the new folder");
				WpfTestHost.Flush();

				int pixels = Math.Max(16, (int)Math.Ceiling(32 * VisualTreeHelper.GetDpi(OpenIcon()!).DpiScaleX));

				Assert.IsTrue(ExecutableIconConverter.TryGetCached(newLauncher, pixels, out BitmapSource? icon) && icon is not null, "The program in the new folder has an icon.");
				Assert.AreSame(icon, OpenIcon()?.Source, "The row shows the icon of the program, not the logo.");
				Assert.AreEqual("Drowned Vault", parts.Switcher.Entries.OfType<TombIDE.Presentation.Shell.Switcher.SwitcherProjectViewModel>().Single().Name);

				Capture(root, "switcher-after-rename-dark");
			}
			finally
			{
				parts.Switcher.IsOpen = false;
				window.Content = null;
				window.Close();
			}
		});
	}

	// The content of a popup, drawn on the surface of the theme (a popup has no window behind it in the picture).
	private static void Capture(FrameworkElement element, string name)
	{
		int width = (int)Math.Ceiling(element.ActualWidth);
		int height = (int)Math.Ceiling(element.ActualHeight);
		var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
		var backdrop = new DrawingVisual();

		using (DrawingContext context = backdrop.RenderOpen())
			context.DrawRectangle((Brush)Application.Current.FindResource("Brush_Surface"), null, new Rect(0, 0, width, height));

		bitmap.Render(backdrop);
		bitmap.Render(element);

		_ = Directory.CreateDirectory(WpfTestHost.RenderFolder);

		var encoder = new PngBitmapEncoder();

		encoder.Frames.Add(BitmapFrame.Create(bitmap));

		using FileStream stream = File.Create(IoPath.Combine(WpfTestHost.RenderFolder, name + ".png"));

		encoder.Save(stream);
	}

	[TestMethod]
	public void TheLoadingSurfaceShowsTheStepsTheProgressAndCancel()
	{
		TaskCompletionSource gate = new();

		using ShellParts parts = CreateParts();

		parts.Preparation.Gate = gate;

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));
			var view = new LoadingView { DataContext = session.Loading };

			_ = WpfTestHost.Render(view, 700, 420, "loading");

			Assert.AreEqual(session.Loading.Steps.Count, FindAll<TextBlock>(view).Count(block => session.Loading.Steps.Any(step => step.Text == block.Text)), "Each step is a line.");
			Assert.IsNotNull(Find<ProgressBar>(view));
			Assert.IsNotNull(Find<Button>(view, static button => button.Command is not null), "Cancel is a button.");
			Assert.IsNull(Find<Button>(view, button => button.Command == session.Notice?.Actions[0].Command), "The notice is not on the loading surface.");

			gate.SetResult();
		});
	}

	[TestMethod]
	public void APageOfAProjectThatWasNotConvertedShowsNoNotice()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel first = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));
			string file = first.ProjectFile;

			// The first open converted the file, so the next one finds a project of the new format.
			Assert.IsTrue(WpfTestHost.Await(parts.Shell.CloseSessionAsync(first)));

			ProjectSessionViewModel second = WpfTestHost.Await(parts.Shell.OpenProjectAsync(file)).Session ?? throw new AssertFailedException("No session.");
			var view = new ModePageView { DataContext = second.CurrentPage };

			_ = WpfTestHost.Render(view, 900, 420, "mode-page-no-notice");

			Assert.IsNull(second.Notice);
			Assert.IsNull(Find<InfoBar>(view, static bar => System.Windows.Automation.AutomationProperties.GetAutomationId(bar) == "ConversionNotice"), "No notice, no frame.");
		});
	}

	[TestMethod]
	public void ThePageShowsTheConversionNoticeUntilItIsDismissed()
	{
		using ShellParts parts = CreateParts();

		WpfTestHost.Run(() =>
		{
			ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Sunken Archive", EngineIds.Trng));
			ConversionNoticeViewModel notice = session.Notice ?? throw new AssertFailedException("The fixture is a project of the old format.");
			var view = new ModePageView { DataContext = session.CurrentPage };

			_ = WpfTestHost.Render(view, 900, 420, "mode-page-notice");

			Button showBackup = Find<Button>(view, button => button.Command == notice.Actions[0].Command) ?? throw new AssertFailedException("No Show Backup button.");
			Button dismiss = Find<Button>(view, button => button.Command == notice.DismissCommand) ?? throw new AssertFailedException("No Dismiss button.");

			InfoBar frame = Find<InfoBar>(view, static bar => System.Windows.Automation.AutomationProperties.GetAutomationId(bar) == "ConversionNotice") ?? throw new AssertFailedException("No notice frame.");

			Assert.AreEqual(Visibility.Visible, frame.Visibility);
			Assert.IsTrue(showBackup.ActualWidth > 0 && dismiss.ActualWidth > 0, "Both actions are laid out.");
			Assert.IsTrue(dismiss.IsEnabled && dismiss.Focusable, "Dismiss is a button that can be reached with the keyboard.");

			notice.DismissCommand.Execute(null);

			_ = WpfTestHost.Render(view, 900, 420, "mode-page-notice-dismissed");

			Assert.AreEqual(Visibility.Collapsed, frame.Visibility, "A dismissed notice is gone.");
		});
	}

	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T deeper in FindAll<T>(child))
				yield return deeper;
		}
	}
}
