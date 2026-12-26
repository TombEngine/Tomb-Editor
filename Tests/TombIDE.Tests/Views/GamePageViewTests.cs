using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.NativeIcons;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Controls;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.GamePage;
using TombIDE.Core.Tests.Support;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Views;
using TombLib.Workbench.Wpf.Controls;
using static TombIDE.Tests.Views.LevelViewTestSupport;
using ColorPicker = Nickelony.Toolkit.ColorPicker.Wpf.ColorPicker;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Views;

/// <summary>
/// The Game page: the XAML loads with the DarkUI theme on an STA thread, the sections and the jump bar are there, the slots show their previews, the chip and
/// the actions, and the splash screen has its settings. The pictures land in <see cref="WpfTestHost.RenderFolder"/>.
/// </summary>
[TestClass]
public class GamePageViewTests
{
	private static GamePageView ShowPage(GamePageHarness harness, GamePageViewModel page, double width = 1280, double height = 800, string name = "game-page")
	{
		var view = new GamePageView { DataContext = page };

		view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

		_ = WpfTestHost.Render(view, width, height, name);

		WpfTestHost.Flush();

		_ = harness;

		return view;
	}

	[TestMethod]
	public void ThePageHasItsHeadingTheJumpBarAndTheFiveSections()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			GamePageView view = ShowPage(harness, page);

			Assert.AreEqual("TombIDE.Shell.Modes.Game.Title", ById<TextBlock>(view, "GameHeading").Text);
			Assert.AreEqual("TombIDE.Shell.Game.Context", ById<TextBlock>(view, "GameContext").Text);

			string[] jump = [.. FindAll<Button>(view).Where(static button => AutomationId(button).StartsWith("Jump.", StringComparison.Ordinal)).Select(static button => AutomationId(button))];

			CollectionAssert.AreEqual(new[] { "Jump.project", "Jump.icon", "Jump.splash", "Jump.images", "Jump.notes" }, jump);

			foreach (string id in new[] { "project", "icon", "splash", "images", "notes" })
				Assert.IsNotNull(FindAll<TextBlock>(view).FirstOrDefault(block => AutomationId(block) == "SectionTitle." + id), "The title of the section " + id + ".");

			Assert.IsTrue(FindAll<TextBlock>(view).Single(static block => AutomationId(block) == "SectionTitle.project").Focusable, "A jump moves the keyboard focus to the title.");
		});
	}

	[TestMethod]
	public void TheNotesAreWrittenOnThePageAndAnOutsideChangeAsksInTheBox()
	{
		using var harness = new GamePageHarness();
		var dispatcher = new ManualDispatcher();

		harness.Parts.GameDispatcher.Inner = dispatcher;

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			var view = new GamePageView { DataContext = page };
			var window = new Window { Content = view, Width = 1100, Height = 800, Left = -3000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
			string file = Path.Combine(harness.Project.Root, "AGENTS.md");

			window.Show();
			WpfTestHost.Flush();

			try
			{
				AgentNotesBox box = FindAll<AgentNotesBox>(view).Single();

				Assert.IsFalse(FindAll<TextBlock>(box).Any(static text => text.IsVisible && text.Text.StartsWith("Your agent", StringComparison.Ordinal)), "The heading of the section has the line.");

				box.Editor.Document.Insert(0, "Dark.");
				dispatcher.RunPending();

				Assert.AreEqual("Dark.", File.ReadAllText(file));

				box.Editor.Document.Insert(5, " And wet.");
				File.WriteAllText(file, "From the agent.");
				WpfTestHost.WaitUntil(() => FindAll<InfoBar>(box).Any(static bar => bar.IsVisible), "the question in the box");
				dispatcher.RunPending();

				Assert.AreEqual("From the agent.", File.ReadAllText(file), "Nothing is replaced while the box asks.");

				Button load = FindAll<Button>(box).Single(static button => button.Name == "LoadFileButton");

				load.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
				WpfTestHost.Flush();

				Assert.AreEqual("From the agent.", box.Editor.Text);
				Assert.IsFalse(FindAll<InfoBar>(box).Any(static bar => bar.IsVisible));
			}
			finally
			{
				window.Close();
				WpfTestHost.Flush();
			}
		});
	}

	[TestMethod]
	public void AScreenReaderGetsTheNameOfTheDetailsButtonOfEverySectionAndTheSectionThatItIsFor()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			GamePageView view = ShowPage(harness, page);

			foreach (GameSectionViewModel section in page.VisibleSections)
			{
				AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(ById<ToggleButton>(view, "SectionDetails." + section.Id));

				Assert.AreEqual("Show the details", peer.GetName(), section.Id);
				Assert.AreEqual(section.Title, peer.GetHelpText());

				section.IsDetailsOpen = true;
				WpfTestHost.Flush();

				Assert.AreEqual("Hide the details", peer.GetName(), section.Id);
			}
		});
	}

	[TestMethod]
	public void TheNotesHaveTheFontOfTheScriptEditorsAndFollowIt()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			FakeStudio studio = harness.Parts.Studios.Studios.Values.Single();

			studio.ChangeEditorFont(new EditorFont("Courier New", 18.0));

			AgentNotesBox box = FindAll<AgentNotesBox>(ShowPage(harness, page)).Single();

			Assert.AreEqual(("Courier New", 18.0), (box.Editor.FontFamily.Source, box.Editor.FontSize));

			studio.ChangeEditorFont(new EditorFont("Consolas", 24.0));
			WpfTestHost.Flush();

			Assert.AreEqual(("Consolas", 24.0), (box.Editor.FontFamily.Source, box.Editor.FontSize));
		});
	}

	[TestMethod]
	public void TheNotesAreTheLastSectionAndTheWheelScrollsTheirTextFirstAndThenThePage()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			var view = new GamePageView { DataContext = page };
			var window = new Window { Content = view, Width = 1100, Height = 800, Left = -3000, Top = 0, ShowActivated = false, ShowInTaskbar = false };

			window.Show();
			WpfTestHost.Flush();

			try
			{
				AgentNotesBox box = FindAll<AgentNotesBox>(view).Single();
				ScrollViewer scroller = view.Scroller;

				Assert.IsTrue(box.ActualHeight >= 280.0, $"An empty box is {box.ActualHeight} high.");

				page.Notes.JumpCommand!.Execute(null);
				WpfTestHost.Flush();

				Assert.IsTrue(page.Notes.IsCurrent, "The last section is in view at the end of the page.");
				Assert.AreEqual(scroller.ScrollableHeight, scroller.VerticalOffset, 1.0);

				double end = scroller.VerticalOffset;

				Turn(box, up: true);

				Assert.IsTrue(scroller.VerticalOffset < end, "A text that has nothing to scroll leaves the wheel to the page.");

				page.Notes.Document.Text = string.Join('\n', Enumerable.Range(1, 200));
				WpfTestHost.Flush();

				Assert.IsTrue(box.ActualHeight <= scroller.ViewportHeight, $"A long text makes the box {box.ActualHeight} high, and {scroller.ViewportHeight} are in view.");

				double before = scroller.VerticalOffset;

				Turn(box, up: false);

				Assert.IsTrue(box.Editor.VerticalOffset > 0.0, "The text scrolls.");
				Assert.AreEqual(before, scroller.VerticalOffset, "The page stays.");

				box.Editor.ScrollToEnd();
				WpfTestHost.Flush();
				Turn(box, up: false);

				Assert.IsTrue(scroller.VerticalOffset > before, "At the end of the text the page goes on.");
			}
			finally
			{
				window.Close();
				WpfTestHost.Flush();
			}
		});

		static void Turn(AgentNotesBox box, bool up)
		{
			var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, up ? 120 : -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };

			box.Editor.TextArea.RaiseEvent(wheel);

			if (!wheel.Handled)
			{
				wheel.RoutedEvent = UIElement.MouseWheelEvent;
				box.Editor.TextArea.RaiseEvent(wheel);
			}

			WpfTestHost.Flush();
		}
	}

	[TestMethod]
	public void TheJumpItemOfTheSectionInViewShowsItsAccentStripAtTheBottomOfTheBar()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			GamePageView view = ShowPage(harness, page);

			Button current = ById<Button>(view, "Jump.project");
			var underline = (Border)current.Template.FindName("Underline", current);

			Assert.AreEqual(32.0, current.ActualHeight, 0.5, "The item is the whole bar; with less, the strip is cut off.");
			Assert.AreEqual(new Thickness(0, 0, 0, 2), underline.BorderThickness);
			Assert.AreEqual(Application.Current.FindResource("Brush_FocusHighlight"), underline.BorderBrush, "The section in view has the accent strip.");

			var other = (Border)ById<Button>(view, "Jump.icon").Template.FindName("Underline", ById<Button>(view, "Jump.icon"));

			Assert.AreEqual(Brushes.Transparent, other.BorderBrush, "The others have none.");
		});
	}

	[TestMethod]
	public void AnEngineWithNoSlotHasNoImagesSectionAndNoJumpItemForIt()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Tr2Main, "Old Engine"));
			GamePageView view = ShowPage(harness, page, name: "game-page-no-images");

			Assert.AreEqual(4, FindAll<Button>(view).Count(static button => AutomationId(button).StartsWith("Jump.", StringComparison.Ordinal)));
			Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)view.FindName("ImagesSection")).Visibility);
		});
	}

	[TestMethod]
	public void AJumpScrollsTheColumnToTheSectionAndTheScrollSpyFollowsIt()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Ten, "Tomb Engine"));
			GamePageView view = ShowPage(harness, page, 1280, 600, "game-page-ten-top");
			var scroller = (ScrollViewer)view.FindName("Scroller");

			Assert.IsTrue(scroller.ScrollableHeight > 600, "Four slots of the Tomb Engine make a long page.");
			Assert.IsTrue(page.Project.IsCurrent, "The section at the top is the one in view.");

			page.Images.JumpCommand!.Execute(null);

			WpfTestHost.WaitUntil(() => page.ScrollRequest is null && scroller.VerticalOffset > 100, "The view scrolls to the images.");
			WpfTestHost.WaitUntil(() => page.Images.IsCurrent || scroller.VerticalOffset >= scroller.ScrollableHeight - 1, "The scroll spy marks the images.");

			_ = WpfTestHost.Render(view, 1280, 600, "game-page-ten-images");

			Assert.IsTrue(page.Images.IsCurrent, "At the end of the page the last section is the one in view.");
			Assert.IsFalse(page.Project.IsCurrent);

			page.Icon.JumpCommand!.Execute(null);

			WpfTestHost.WaitUntil(() => page.ScrollRequest is null, "The view takes the request.");
			WpfTestHost.WaitUntil(() => page.Icon.IsCurrent, "The scroll spy follows the jump to the icon.");
		});
	}

	[TestMethod]
	public void EverySlotHasItsRowItsPreviewAndTheActionsUnderItsText()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Tr1x, "Remastered"));
			GamePageView view = ShowPage(harness, page, 1280, 2000, "game-page-tr1x");

			foreach (string slot in new[] { "legal-screen", "menu-image" })
			{
				PicturePreview preview = ById<PicturePreview>(view, "SlotPreview." + slot);

				Assert.IsNotNull(preview.Layout, "A full-screen picture is drawn with the layout of the engine.");
				Assert.AreEqual(216.0, preview.ActualHeight, 0.5, "The preview is 216 px high.");
				Assert.AreEqual(216.0 * 16.0 / 9.0, preview.ActualWidth, 1.0, "At 16:9 it is 384 px wide.");
				Assert.IsTrue(FindAll<DropDownButton>(view).Any(button => AutomationId(button) == "ShapeChip." + slot && button.Visibility == Visibility.Visible), "A full-screen picture has the chip.");
			}

			Button change = ById<Button>(view, "Slotlegal-screenChange");
			Button reset = ById<Button>(view, "Slotlegal-screenReset");

			Assert.IsTrue(change.IsEnabled);
			Assert.IsFalse(reset.IsEnabled, "Reset to Default is disabled while the picture is the default.");
			Assert.IsTrue(change.ActualHeight <= 24.5, "An action is a line of 24 px.");

			Button[] actions = [.. FindAll<Button>(view).Where(static button => AutomationId(button).StartsWith("Slotlegal-screen", StringComparison.Ordinal))];

			Assert.IsTrue(actions.Select(static action => action.ActualWidth).All(static width => width is > 0 and <= 290), "No action is wider than its column.");
		});
	}

	[TestMethod]
	public void TheCaptionStripAndTheChipMenuShowWhatTheGameDoesOnTheChosenShape()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Tr1x, "Remastered"));

			WpfTestHost.Await(page.Shape.SelectAsync(ScreenShape.FourByThree));

			GamePageView view = ShowPage(harness, page, 1280, 2000, "game-page-tr1x-43");
			TextBlock caption = ById<TextBlock>(view, "SlotCaption.legal-screen");
			PicturePreview preview = ById<PicturePreview>(view, "SlotPreview.legal-screen");

			Assert.AreEqual("TombIDE.Shell.Game.Caption.NoVersion(4:3|legal.webp|TombIDE.Shell.Game.Mode.CroppedAtSides)", caption.Text);
			Assert.AreEqual(216.0 * 4.0 / 3.0, preview.ActualWidth, 1.0, "At 4:3 the preview is 288 px wide.");
			Assert.AreEqual(PreviewMode.CroppedAtSides, preview.Layout?.Mode);

			DropDownButton chip = FindAll<DropDownButton>(view).Single(static button => AutomationId(button) == "ShapeChip.legal-screen");

			Assert.AreEqual("4:3", chip.Content);

			// The chip has a surface of its own, so that its light text reads on a white picture.
			Assert.IsTrue(chip.Parent is Border { Background: SolidColorBrush { Color.A: >= 0x99 } }, "The chip sits on a dark, mostly opaque surface.");

			// The menu is a popup that is built when it opens: the shapes and the notes are in it (in the real exe the menu came up empty, because it reached the chip by the name of an element).
			chip.IsOpen = true;

			WpfTestHost.Flush();

			Assert.IsInstanceOfType(chip.DropDownContent, typeof(ShapeMenuViewModel));

			var presenter = (ContentPresenter)chip.Template.FindName("PART_ContentPresenter", chip);
			presenter.Measure(new Size(600, 600));
			presenter.Arrange(new Rect(0, 0, 600, 600));
			presenter.UpdateLayout();

			string[] ids = [.. FindAll<Button>(presenter).Select(static button => AutomationId(button))];

			CollectionAssert.IsSubsetOf(new[] { "Shape.4:3", "Shape.16:10", "Shape.16:9", "Shape.21:9" }, ids, "The menu lists the four screen shapes.");
			Assert.IsTrue(FindAll<TextBlock>(presenter).Any(static block => block.Text.Length > 0 && block.Text.Contains(':', StringComparison.Ordinal)), "A shape names itself in the menu.");
		});
	}

	[TestMethod]
	public void TheChipMenuOpensUnderTheChipAlignedToItsRightEdgeAndItsNoteWrapsInAMenuOfAFixedWidth()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Tr1x, "Remastered"));
			GamePageView view = ShowPage(harness, page, 1280, 2000, "game-page-tr1x-menu");
			DropDownButton chip = FindAll<DropDownButton>(view).Single(static button => AutomationId(button) == "ShapeChip.legal-screen");

			Assert.AreEqual(PlacementMode.Bottom, chip.DropDownPosition, "The menu is below the chip: it was to its right, outside the window, when the chip was at the right edge.");
			Assert.AreEqual(HorizontalAlignment.Right, chip.DropDownAlignment);
			Assert.AreEqual(PlacementMode.Custom, chip.ActualPlacement, "The right edge of the menu is the right edge of the chip.");

			CustomPopupPlacement place = chip.Popup!.CustomPopupPlacementCallback(new Size(340, 200), new Size(48, 20), default).Single();

			Assert.AreEqual(48 - 340, place.Point.X, "The menu extends to the left of the chip.");
			Assert.AreEqual(20, place.Point.Y, "It starts under the chip.");

			chip.IsOpen = true;

			WpfTestHost.Flush();

			var presenter = (ContentPresenter)chip.Template.FindName("PART_ContentPresenter", chip);

			// A popup measures its content without a limit of width: the menu has a width of its own, so that the note under the shapes has a width to wrap at.
			presenter.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			presenter.Arrange(new Rect(presenter.DesiredSize));
			presenter.UpdateLayout();

			Assert.AreEqual(340, presenter.ActualWidth, 0.5, "The menu is 340 px wide.");

			TextBlock note = FindAll<TextBlock>(presenter).Single(static block => block.TextWrapping == TextWrapping.Wrap && block.Text.StartsWith("TombIDE.Shell.Game.Shape.Note", StringComparison.Ordinal));

			// The texts of the test are the keys, which are short; a long note wraps at this width.
			Assert.IsTrue(note.ActualWidth <= 340, "The note is not wider than the menu: " + note.ActualWidth);
		});
	}

	[TestMethod]
	public void AProblemRowHasItsHairlineAboveItAndNothingBelow()
	{
		WpfTestHost.Run(() =>
		{
			var row = new ProblemRow { Subject = "Size:", Text = "The picture is 1 x 1.", Style = (Style)Application.Current.FindResource(typeof(ProblemRow)) };

			_ = WpfTestHost.Render(row, 400, 60, "problem-row");

			var border = (Border)VisualTreeHelper.GetChild(row, 0);

			Assert.AreEqual(new Thickness(0, 1, 0, 0), border.BorderThickness, "The row is told apart from what is above it; the footer of a notice has the line below the last row.");
		});
	}

	[TestMethod]
	public void TheIconSectionShowsEveryImageAtItsRealSizeAndTheLargeIconTileOnOneSurface()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
			GamePageView view = ShowPage(harness, page, 1280, 1400, "game-page-icon");

			Border surface = ById<Border>(view, "IconSurface");

			Assert.IsTrue(surface.ActualWidth > 0);

			foreach (int size in new[] { 256, 48, 32, 16 })
			{
				FrameworkElement cell = FindAll<Panel>(surface).First(panel => AutomationId(panel) == "IconImage." + size);
				ScaledImage image = FindAll<ScaledImage>(cell).First(static image => image.Pixels is not null);

				Assert.IsTrue(cell.ActualWidth >= size, "The image of " + size + " px is at least that wide.");
				Assert.IsTrue(image.Pixels!.Width >= size - 1, "The element has the pixels of the image.");
			}

			Panel tile = ById<Panel>(view, "IconTile");
			ScaledImage tileImage = FindAll<ScaledImage>(tile).Single();

			Assert.AreEqual(Visibility.Visible, tile.Visibility);
			Point At(FrameworkElement element) => element.TransformToAncestor(surface).Transform(new Point(0, 0));

			FrameworkElement Cell(int size) => FindAll<Panel>(surface).First(panel => AutomationId(panel) == "IconImage." + size);

			Assert.IsTrue(At(tile).X > At(Cell(256)).X + 255, "The scaled tile is in the right column, beside the 256 px image.");
			Assert.IsTrue(At(Cell(48)).Y > At(tile).Y + 96 && Math.Abs(At(Cell(48)).X - At(tile).X) < 1, "The sizes that the icon holds are under the tile, largest first.");
			Assert.IsTrue(At(Cell(32)).X > At(Cell(48)).X && At(Cell(24)).Y > At(Cell(48)).Y, "They wrap: 48 and 32 on a row, then 24 and 16.");

			// The images of a row share their bottom edge, so the sizes under them are on one line.
			double Bottom(int size) => At(Cell(size)).Y + Cell(size).ActualHeight;
			double LabelTop(int size) => At(FindAll<TextBlock>(Cell(size)).First(static block => block.Text.Length > 0)).Y;

			Assert.AreEqual(Bottom(48), Bottom(32), 0.5, "48 and 32 px stand on one line.");
			Assert.AreEqual(LabelTop(48), LabelTop(32), 0.5, "The labels 48 and 32 are on one line.");
			Assert.AreEqual(Bottom(24), Bottom(16), 0.5, "24 and 16 px stand on one line.");
			Assert.AreEqual(LabelTop(24), LabelTop(16), 0.5, "The labels 24 and 16 are on one line.");
			Assert.AreEqual("TombIDE.Shell.Game.Icon.SlotName(256)", Cell(256).GetValue(System.Windows.Automation.AutomationProperties.NameProperty), "Each slot has a UI Automation name with its size.");
			Assert.AreEqual(96, tileImage.ActualWidth, 0.5, "The tile is the size that Explorer draws in its Large icons view.");
			Assert.AreEqual(96, tileImage.ActualHeight, 0.5);
			Assert.AreEqual(256, tileImage.Pixels!.Width, "It has the 256 px image.");
			Assert.AreEqual(96, ScaledImage.GetBitmap(tileImage.Pixels, 96, new DpiScale(1, 1))?.PixelWidth, "It is scaled down on the CPU to the 96 px that it is drawn at, so it is drawn 1:1.");
			Assert.AreEqual("TombIDE.Shell.Game.Icon.Tile(96)", FindAll<TextBlock>(tile).Single().Text, "It says what it is scaled to, and no more: it is short enough for one line.");
			Assert.AreEqual(TextWrapping.NoWrap, FindAll<TextBlock>(tile).Single().TextWrapping, "The label of the tile is on one line; the whole sentence is its tooltip.");
			Assert.AreEqual(TextTrimming.CharacterEllipsis, FindAll<TextBlock>(tile).Single().TextTrimming);
			Assert.AreEqual("TombIDE.Shell.Game.Icon.TileTooltip(256|96)", tile.ToolTip);
			Assert.IsTrue(ById<Button>(view, "ChangeIcon").IsEnabled);
			Assert.IsFalse(ById<Button>(view, "ResetIcon").IsEnabled, "The icon is the default.");
		});
	}

	[TestMethod]
	public void TheDarkAndLightPairSwitchesTheOneSurfaceAndStartsOnTheThemeOfTheApplication()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
			GamePageView view = ShowPage(harness, page, 1280, 1400, "game-page-icon-dark");
			Border surface = ById<Border>(view, "IconSurface");
			RadioButton dark = ById<RadioButton>(view, "IconSurfaceDark");
			RadioButton light = ById<RadioButton>(view, "IconSurfaceLight");

			Assert.AreEqual(1, FindAll<Border>(view).Count(static border => AutomationId(border) == "IconSurface"), "One surface, not a dark and a light one.");
			Assert.IsTrue(dark.IsChecked == true && light.IsChecked == false, "The dark application starts on the dark surface.");
			Assert.AreEqual(Color.FromRgb(0x1F, 0x1F, 0x1F), ((SolidColorBrush)surface.Background).Color);

			light.IsChecked = true;
			WpfTestHost.Flush();

			_ = WpfTestHost.Render(view, 1280, 1400, "game-page-icon-light");

			Assert.IsTrue(page.Icon.IsLightSurface, "The pair is bound to the section.");
			Assert.IsTrue(dark.IsChecked == false);
			Assert.AreEqual(Color.FromRgb(0xF3, 0xF3, 0xF3), ((SolidColorBrush)surface.Background).Color);
			Assert.AreEqual(Color.FromRgb(0x20, 0x20, 0x20), ((SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(surface)).Color);

			// The page is shown again: the choice stays.
			GamePageView again = ShowPage(harness, page, 1280, 1400, "game-page-icon-light-again");

			Assert.IsTrue(ById<RadioButton>(again, "IconSurfaceLight").IsChecked == true);
		});
	}

	// Classic is a light theme (ThemeDefinition.IsDark is false), so it starts on the light surface as Light does.
	[TestMethod]
	[DataRow(Theme.Light)]
	[DataRow(Theme.WinRoomEdit)]
	public void TheSurfaceStartsOnTheLightSurfaceWhenTheApplicationIsLight(Theme light)
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			Theme before = ThemeManager.Current.BaseTheme;

			try
			{
				ThemeManager.Apply(light);

				GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
				GamePageView view = ShowPage(harness, page, 1280, 1400, "game-page-icon-light-theme");

				Assert.IsTrue(ById<RadioButton>(view, "IconSurfaceLight").IsChecked == true, "The light application starts on the light surface.");
			}
			finally
			{
				ThemeManager.Apply(before);
			}
		});
	}

	[TestMethod]
	public void ThePopupOfAColorFieldShowsTheColorOfTheFieldAndChangesIt()
	{
		WpfTestHost.Run(() =>
		{
			var field = new ColorField { SelectedColor = Color.FromRgb(0x40, 0x40, 0x40) };

			_ = WpfTestHost.Render(field, 200, 40, "color-field");

			var drop = (DropDownButton)field.FindName("DropButton");

			drop.IsOpen = true;

			WpfTestHost.Flush();

			var presenter = (ContentPresenter)drop.Template.FindName("PART_ContentPresenter", drop);

			presenter.Measure(new Size(600, 600));
			presenter.Arrange(new Rect(0, 0, 600, 600));
			presenter.UpdateLayout();

			ColorPicker picker = FindAll<ColorPicker>(presenter).Single();

			Assert.AreEqual(ArgbColor.FromRgb(0x40, 0x40, 0x40), picker.Color, "The picker opens on the color of the field (it showed white in the real exe).");
			Assert.IsTrue(picker.IsExpanded && !picker.IsAlphaEnabled && picker.UpdateColorLive, "The popup shows the whole editor, with no alpha, and the field follows every step.");
			Assert.AreEqual("Standard colors", picker.Palettes?.Single().Name, "The standard colors are a palette of the picker.");

			picker.Color = ArgbColor.FromRgb(0x10, 0x20, 0x30);

			Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), field.SelectedColor, "A color picked in the popup is the color of the field.");
		});
	}

	[TestMethod]
	public void TheOkAndCancelOfAColorFieldPopup_KeepOrPutBackTheColor_AndCloseThePopup()
	{
		WpfTestHost.Run(() =>
		{
			foreach (bool accept in new[] { true, false })
			{
				var field = new ColorField { SelectedColor = Color.FromRgb(0x40, 0x40, 0x40) };

				_ = WpfTestHost.Render(field, 200, 40, "color-field");

				var drop = (DropDownButton)field.FindName("DropButton");

				drop.IsOpen = true;

				WpfTestHost.Flush();

				var picker = (ColorPicker)field.FindName("Picker");

				picker.Color = ArgbColor.FromRgb(0x10, 0x20, 0x30);

				if (accept)
					picker.Commit();
				else
					picker.Cancel();

				Assert.IsFalse(drop.IsOpen, "The popup closes.");
				Assert.AreEqual(accept ? Color.FromRgb(0x10, 0x20, 0x30) : Color.FromRgb(0x40, 0x40, 0x40), field.SelectedColor, accept ? "OK keeps the color." : "Cancel puts back the color of the opening.");
			}
		});
	}

	[TestMethod]
	public void TheSplashSectionHasTheEmptyStateWithItsBarsDisabledUntilThereIsAPicture()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
			GamePageView view = ShowPage(harness, page, 1280, 1800, "game-page-splash-empty");

			Assert.AreEqual(Visibility.Visible, ById<Panel>(view, "SplashEmpty").Visibility);
			Assert.IsFalse(ById<Panel>(view, "SplashBars").IsEnabled, "The bars show around a picture.");
			Assert.IsFalse(ById<Button>(view, "SplashLivePreview").IsEnabled, "Live Preview needs a picture.");
			Assert.AreEqual(5, FindAll<ColorField>(view).Count(), "The start and the end color of the two bars, and the color of the text.");

			WpfTestHost.Await(page.Splash.Picture.ChooseFileAsync(harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Gradient(512, 256, blue: 30)))));

			_ = WpfTestHost.Render(view, 1280, 1800, "game-page-splash");

			Assert.AreEqual(Visibility.Collapsed, ById<Panel>(view, "SplashEmpty").Visibility);
			Assert.IsTrue(ById<Panel>(view, "SplashBars").IsEnabled);
			Assert.IsTrue(ById<Button>(view, "SplashLivePreview").IsEnabled);

			SplashPreview preview = ById<SplashPreview>(view, "SplashPreview");

			Assert.AreEqual(512.0, preview.ActualWidth, 0.5);
			Assert.AreEqual(357.0, preview.ActualHeight, 0.5, "A 512 px picture is 256 px high and the launcher adds a bar of 26 px above it and one of 75 px below, as it does in its own window (512 x 357).");
			Assert.IsTrue(FindAll<NumericUpDown>(view).Count() >= 5, "Four opacities and the time.");
		});
	}

	[TestMethod]
	public void AChangeOfASplashSettingReachesTheViewModelAndThePreviewDrawsIt()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));

			WpfTestHost.Await(page.Splash.Picture.ChooseFileAsync(harness.UserFile("splash.bmp", TestImages.Bitmap24(TestImages.Solid(512, 256, 20, 120, 60)))));

			GamePageView view = ShowPage(harness, page, 1280, 1800, "game-page-splash-bars");
			NumericUpDown time = ById<NumericUpDown>(view, "SplashTime");

			Assert.AreEqual(1.5, time.Value, 0.001);

			time.Value = 3.0;
			page.Splash.TopBar.StartColor = new SplashColor(255, 0, 0);
			page.Splash.TopBar.StartAlpha = 255;
			page.Splash.TopBar.EndAlpha = 255;

			_ = WpfTestHost.Render(view, 1280, 1800, "game-page-splash-red");

			Assert.AreEqual(3.0, page.Splash.DisplayTimeSeconds, 0.001);

			SplashPreview preview = ById<SplashPreview>(view, "SplashPreview");
			var frame = new RenderTargetBitmap(512, 357, 96, 96, PixelFormats.Pbgra32);

			preview.Measure(new Size(512, 357));
			preview.Arrange(new Rect(0, 0, 512, 357));
			frame.Render(preview);

			byte[] pixel = new byte[4];

			frame.CopyPixels(new Int32Rect(10, 4, 1, 1), pixel, 4, 0);

			// Pbgra32: the top bar is red at the top left and the picture is green in the middle.
			Assert.IsTrue(pixel[2] > 150 && pixel[1] < 60, "The top bar is drawn red over the picture: " + string.Join(",", pixel));
		});
	}

	[TestMethod]
	public void TheProjectSectionShowsTheNameTheLauncherAndTheLocationsWithTheirButtons()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "A Very Long Name That Has To Wrap In Its Row Because It Never Ellipsizes On This Page"));
			GamePageView view = ShowPage(harness, page, 760, 1800, "game-page-narrow-project");

			Assert.AreEqual(page.Session.Name, ById<TextBlock>(view, "GameProjectName").Text);
			Assert.IsTrue(ById<TextBlock>(view, "GameProjectName").ActualHeight > 20, "A long name wraps in its row.");
			Assert.AreEqual("PLAY.exe", ById<TextBlock>(view, "GameLauncherName").Text);
			Assert.IsTrue(ById<Button>(view, "RenameProject").IsEnabled == (page.Session.RenameProjectRequest is not null));
			Assert.IsTrue(ById<Button>(view, "RenameLauncher").IsEnabled);

			Assert.IsTrue(FindAll<Button>(view).Any(static button => AutomationId(button) == "ChangeLocation.Levels" && button.Visibility == Visibility.Visible));
			Assert.IsFalse(FindAll<Button>(view).Any(static button => AutomationId(button) == "ChangeLocation.EngineFolder" && button.Visibility == Visibility.Visible), "The engine folder never changes.");
			Assert.AreEqual(5, FindAll<Button>(view).Count(static button => AutomationId(button).StartsWith("OpenLocation.", StringComparison.Ordinal)));
		});
	}

	[TestMethod]
	public void ALegacyProjectSaysWhyItHasNoLauncherInsteadOfShowingDisabledControls()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenLegacyAsync());
			GamePageView view = ShowPage(harness, page, 1280, 1800, "game-page-legacy");

			Assert.AreEqual("TombIDE.Shell.Game.Legacy", ById<TextBlock>(view, "GameNoLauncher").Text);
			Assert.AreEqual("TombIDE.Shell.Game.Legacy", ById<TextBlock>(view, "GameIconNoLauncher").Text);
			Assert.AreEqual("TombIDE.Shell.Game.Legacy", ById<TextBlock>(view, "GameSplashNoLauncher").Text);
			Assert.IsFalse(FindAll<Button>(view).Any(static button => AutomationId(button) == "ChangeIcon" && button.IsVisible), "The icon form is not shown.");
		});
	}

	[TestMethod]
	public void TheStatusBarShowsTheProblemCountOnlyWhenThereIsAProblem()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
			var bar = new StatusBarView { DataContext = harness.Parts.StatusBar };

			_ = WpfTestHost.Render(bar, 1280, 22, "status-bar-no-problems");

			Button item = ById<Button>(bar, "StatusPageProblems");

			Assert.AreEqual(Visibility.Collapsed, item.Visibility);

			WpfTestHost.Await(page.Images.Find("title-logo")!.ChooseFileAsync(harness.UserFile("logo.png", TestImages.Png(TestImages.Solid(1024, 512, 10, 120, 200, 255)))));

			_ = WpfTestHost.Render(bar, 1280, 22, "status-bar-problems");

			Assert.AreEqual(Visibility.Visible, item.Visibility);
			Assert.AreEqual("TombIDE.Shell.StatusBar.ProblemOne", FindAll<TextBlock>(item).Last().Text);
		});
	}

	[TestMethod]
	public void APendingPictureShowsItsProblemsAsRowsWithTheFixesUnderTheirTextAndTheFooterButtons()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Classic"));
			ImageSlotViewModel logo = page.Images.Find("title-logo")!;

			WpfTestHost.Await(logo.ChooseFileAsync(harness.UserFile("logo.png", TestImages.Png(TestImages.With(TestImages.Solid(600, 300, 10, 120, 200, 255), 5, 5, 255, 0, 0, 100)))));

			GamePageView view = ShowPage(harness, page, 1280, 2600, "game-page-pending-logo");
			InfoBar notice = FindAll<InfoBar>(view).Single(static bar => AutomationId(bar) == "Slottitle-logoNotice");
			ProblemRow[] rows = [.. FindAll<ProblemRow>(notice)];

			Assert.AreEqual(2, rows.Length, "One row for each problem.");
			Assert.IsTrue(rows.All(static row => row.Icon is not null));
			Assert.IsTrue(rows.All(static row => FindAll<Button>(row).Any(static button => AutomationId(button).StartsWith("Fix", StringComparison.Ordinal))), "Each problem has its fix under its own text.");

			Button[] footer = [.. FindAll<Button>(notice).Where(static button => AutomationId(button) is "CancelPending" or "FixAndUse")];

			CollectionAssert.AreEqual(new[] { "CancelPending", "FixAndUse" }, footer.Select(static button => AutomationId(button)).ToArray(), string.Join(",", FindAll<Button>(notice).Select(static b => AutomationId(b))));
			Assert.IsTrue(footer[1].IsDefault, "Fix Both and Use is the default button.");
			Assert.IsTrue(footer[0].ActualWidth >= 75 && footer[1].ActualWidth >= 75, "A button of a footer is 75 px wide at least.");
			Assert.IsTrue(footer[1].TranslatePoint(new Point(0, 0), notice).X > footer[0].TranslatePoint(new Point(0, 0), notice).X, "The default button is last.");
		});
	}

	[TestMethod]
	public void TheSplashPreviewDrawsTheBarsOutsideThePictureAtTheHeightsThatTheLauncherHasScaledWithThePicture()
	{
		WpfTestHost.Run(() =>
		{
			// Measured in the launcher (PLAY.exe -p, PrintWindow): a bar of 26 px above and one of 75 px below, whatever the size of the picture.
			Assert.AreEqual(26.0, SplashPreview.LauncherTopBarHeight);
			Assert.AreEqual(75.0, SplashPreview.LauncherBottomBarHeight);
			Assert.AreEqual(357.0, SplashPreview.GetHeight(512, 512), 0.001, "512 x 256: the window of the launcher is 512 x 357.");
			Assert.AreEqual(256.0 + (101 * 0.5), SplashPreview.GetHeight(512, 1024), 0.001, "1024 x 512 shown at 512 px: the bars are half as high (the window is 1024 x 613).");
			Assert.AreEqual(256.0, SplashPreview.GetHeight(512, null), 0.001, "No picture, no bars.");

			var green = BitmapSource.Create(1024, 512, 96, 96, PixelFormats.Bgra32, null, Enumerable.Range(0, 1024 * 512).SelectMany(static _ => new byte[] { 0, 200, 0, 255 }).ToArray(), 1024 * 4);
			var settings = SplashSettings.Default with { TopBar = SplashBar.Default with { StartColor = new SplashColor(255, 0, 0), EndColor = new SplashColor(255, 0, 0), StartAlpha = 255, EndAlpha = 255 }, BottomBar = SplashBar.Default with { StartColor = new SplashColor(0, 0, 255), EndColor = new SplashColor(0, 0, 255), StartAlpha = 255, EndAlpha = 255 } };
			var preview = new SplashPreview { Source = green, Settings = settings };

			preview.Measure(new Size(512, double.PositiveInfinity));

			Assert.AreEqual(256.0 + 50.5, preview.DesiredSize.Height, 0.5, "A picture of 1024 px shown at 512 px takes 256 px and the two bars at half height.");

			preview.Arrange(new Rect(0, 0, preview.DesiredSize.Width, preview.DesiredSize.Height));

			var frame = new RenderTargetBitmap(512, 307, 96, 96, PixelFormats.Pbgra32);

			frame.Render(preview);

			Color At(int y)
			{
				byte[] pixel = new byte[4];

				frame.CopyPixels(new Int32Rect(100, y, 1, 1), pixel, 4, 0);

				return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
			}

			Assert.AreEqual(Color.FromRgb(255, 0, 0), At(12), "The top bar is 13 px high.");
			Assert.AreEqual(Color.FromRgb(0, 200, 0), At(14), "The picture starts under it, whole.");
			Assert.AreEqual(Color.FromRgb(0, 200, 0), At(13 + 255), "The picture is 256 px high.");
			Assert.AreEqual(Color.FromRgb(0, 0, 255), At(13 + 257), "The bottom bar is below the picture, 37 or 38 px high.");
			Assert.AreEqual(Color.FromRgb(0, 0, 255), At(305));
		});
	}

	[TestMethod]
	public void ARasterImageBecomesABitmapWithTheColorsInTheRightOrder()
	{
		RasterImage pixels = TestImages.Solid(2, 2, 200, 100, 50, 128);
		BitmapSource? bitmap = TombIDE.Imaging.RasterImageConverter.ToBitmap(pixels);

		Assert.IsNotNull(bitmap);
		Assert.IsTrue(bitmap.IsFrozen);
		Assert.AreEqual(2, bitmap.PixelWidth);

		byte[] bgra = new byte[4];

		new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, 1, 1), bgra, 4, 0);

		Assert.AreEqual(50, bgra[0]);
		Assert.AreEqual(100, bgra[1]);
		Assert.AreEqual(200, bgra[2]);
		Assert.AreEqual(128, bgra[3]);
		Assert.AreSame(bitmap, TombIDE.Imaging.RasterImageConverter.ToBitmap(pixels), "The same pixels give the same bitmap.");
		Assert.IsNull(TombIDE.Imaging.RasterImageConverter.ToBitmap(null));
	}

	[TestMethod]
	public void AnIconThatTheGamePageWritesIntoTheLauncherChangesTheIconOfTheSwitcherRowAndTheStartPageRow()
	{
		using var harness = new GamePageHarness();

		WpfTestHost.Run(() =>
		{
			GamePageViewModel page = WpfTestHost.Await(harness.OpenAsync(EngineIds.Trng, "Sunken Vault"));
			var view = new TitleBarView { DataContext = harness.Parts.TitleBar };
			var startPage = new StartPageView { DataContext = harness.Parts.StartPage };
			var window = new Window { Content = view, Width = 900, Height = 500, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				window.Show();

				harness.Parts.Switcher.IsOpen = true;
				startPage.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
				_ = WpfTestHost.Render(startPage, 900, 500, "start-page-icon");

				var popup = (Popup)view.FindName("SwitcherPopup");
				var root = (FrameworkElement)popup.Child;

				ExecutableIconImage SwitcherIcon() => FindAll<ExecutableIconImage>(root).Single(static icon => AutomationId(icon) == "SwitcherProjectIcon");
				ExecutableIconImage? StartPageIcon()
				{
					// The page is not in a window: its rows are laid out here, as a window would.
					startPage.Measure(new Size(900, 500));
					startPage.Arrange(new Rect(0, 0, 900, 500));
					startPage.UpdateLayout();

					return FindAll<ExecutableIconImage>(startPage).FirstOrDefault(static icon => AutomationId(icon) == "StartPageRowIcon");
				}

				WpfTestHost.WaitUntil(() => SwitcherIcon().Source is not null && StartPageIcon()?.Source is not null, "the icons of the open project");

				byte[] switcherBefore = Pixels(SwitcherIcon());
				byte[] startPageBefore = Pixels(StartPageIcon() ?? throw new AssertFailedException("No start page icon."));

				// The launcher keeps its path; only the icon inside it changes.
				string launcher = harness.Project.FindProjectLauncher() ?? throw new AssertFailedException("No launcher.");
				string file = harness.UserFile("mine.ico", TestImages.Icon((256, 200), (48, 200), (32, 200), (16, 200)));

				WpfTestHost.Await(page.Icon.ChooseFileAsync(file));

				Assert.AreEqual(launcher, SwitcherIcon().LauncherPath, "The path is the same.");
				// The new icon is another picture, not the moment of no picture that a read in progress has, and not the logo.
				byte[] logo = Pixels(new ExecutableIconImage());

				WpfTestHost.WaitUntil(() => Pixels(SwitcherIcon()) is { Length: > 0 } now && !now.SequenceEqual(switcherBefore) && !now.SequenceEqual(logo), "the icon of the switcher row to change");
				WpfTestHost.WaitUntil(() => StartPageIcon() is { } icon && Pixels(icon) is { Length: > 0 } now && !now.SequenceEqual(startPageBefore) && !now.SequenceEqual(logo), "the icon of the start page row to change");
			}
			finally
			{
				harness.Parts.Switcher.IsOpen = false;
				window.Content = null;
				window.Close();
			}
		});
	}

	private static byte[] Pixels(Image image)
	{
		if (image.Source is not BitmapSource source)
			return [];

		var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
		byte[] bytes = new byte[converted.PixelWidth * converted.PixelHeight * 4];

		converted.CopyPixels(bytes, converted.PixelWidth * 4, 0);

		return bytes;
	}

	[TestMethod]
	public void TheScrollSpyNamesTheLastSectionWhoseTitleHasReachedTheTopAndTheLastOneAtTheBottom()
	{
		(string, double)[] sections = [("project", 0), ("icon", 400), ("splash", 900), ("images", 1500)];

		Assert.AreEqual("project", ScrollSpy.FindCurrent(sections, 0, isAtBottom: false));
		Assert.AreEqual("project", ScrollSpy.FindCurrent(sections, 340, isAtBottom: false));
		Assert.AreEqual("icon", ScrollSpy.FindCurrent(sections, 360, isAtBottom: false), "A title within the slack of the top is the one in view.");
		Assert.AreEqual("splash", ScrollSpy.FindCurrent(sections, 900, isAtBottom: false));
		Assert.AreEqual("images", ScrollSpy.FindCurrent(sections, 1000, isAtBottom: true), "A short last section is reached at the end of the page.");
		Assert.IsNull(ScrollSpy.FindCurrent([], 0, isAtBottom: false));
	}
}
