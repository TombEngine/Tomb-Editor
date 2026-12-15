using DarkUI.WPF.CustomControls;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using TombIDE.Wpf.Tests.Infrastructure;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Controls;

/// <summary>
/// The drop-down button of DarkUI.WPF takes its height from the control (24 px unless it says otherwise), so that the text of the screen shape chip of the Game page (20 px) is in the middle and
/// not on the baseline (owner report 2026-11-29), and the link button that the status bar uses for Undo (owner decision 2026-11-29).
/// </summary>
[TestClass]
public class DropDownButtonTests
{
	private static double CenterOfText(DropDownButton button)
	{
		TextBlock text = FindAll<TextBlock>(button).First(static block => block.Text.Length > 0);

		return text.TranslatePoint(new Point(0, text.ActualHeight / 2), button).Y;
	}

	[TestMethod]
	public void TheTextOfAChipOf20PixelsIsInTheMiddleOfItsHeight()
	{
		WpfTestHost.Run(() =>
		{
			var chip = new DropDownButton { Height = 20, Padding = new Thickness(6, 0, 6, 0), Content = "16:9", HorizontalAlignment = HorizontalAlignment.Left };

			_ = WpfTestHost.Render(chip, 120, 40, "dropdown-chip-20");

			Assert.AreEqual(20, chip.ActualHeight, 0.5);
			Assert.AreEqual(20, FindAll<ToggleButton>(chip).First().ActualHeight, 0.5, "The toggle button inside is as high as the chip, not 24 px (its text hung below the middle), and the chip has no vertical padding: 20 px less the frame and 3 px of padding on each side left 12 px for a 15 px line.");
			Assert.AreEqual(10, CenterOfText(chip), 1.0, "The text is centred on the chip.");
		});
	}

	[TestMethod]
	public void ThereIsTheGapOfTheComboBoxBetweenTheTextAndTheArrow()
	{
		WpfTestHost.Run(() =>
		{
			var chip = new DropDownButton { Height = 20, Padding = new Thickness(6, 0, 6, 0), Content = "16:9", HorizontalAlignment = HorizontalAlignment.Left };

			_ = WpfTestHost.Render(chip, 120, 40, "dropdown-chip-gap");

			TextBlock text = FindAll<TextBlock>(chip).First(static block => block.Text.Length > 0);
			System.Windows.Shapes.Path arrow = FindAll<System.Windows.Shapes.Path>(chip).First();
			double textRight = text.TranslatePoint(new Point(text.ActualWidth, 0), chip).X;
			double arrowLeft = arrow.TranslatePoint(new Point(0, 0), chip).X;

			Assert.AreEqual(new Thickness(0, 0, 3, 0), DarkUI.WPF.Defaults.ToolBar_DropDownButtonContentMargin, "The padding that the ComboBox keeps around its text, on the side of the arrow.");
			Assert.IsTrue(arrowLeft - textRight >= 5, "The gap between the text and the arrow is the margin of the content and the margin of the arrow: " + (arrowLeft - textRight));
		});
	}

	[TestMethod]
	public void TheDropDownLinesUpWithTheRightEdgeOfTheButtonOnlyWhenItIsToOpenBelowOrAboveAndAskedToDoSo()
	{
		WpfTestHost.Run(() =>
		{
			var button = new DropDownButton { Content = "16:9" };

			Assert.AreEqual(HorizontalAlignment.Left, button.DropDownAlignment, "Left is the default.");
			Assert.AreEqual(PlacementMode.Bottom, button.ActualPlacement, "The popup is placed below the button as it always was.");

			button.DropDownAlignment = HorizontalAlignment.Right;

			Assert.AreEqual(PlacementMode.Custom, button.ActualPlacement);

			_ = WpfTestHost.Render(button, 100, 30, "dropdown-right");

			Assert.IsNotNull(button.Popup?.CustomPopupPlacementCallback, "The popup has the callback that lines it up.");
			Assert.AreEqual(PlacementMode.Custom, button.Popup!.Placement, "The template places the popup as the control says.");

			CustomPopupPlacement below = button.Popup.CustomPopupPlacementCallback(new Size(200, 80), new Size(60, 24), default).Single();

			Assert.AreEqual(new Point(60 - 200, 24), below.Point);

			button.DropDownPosition = PlacementMode.Top;

			CustomPopupPlacement above = button.Popup.CustomPopupPlacementCallback(new Size(200, 80), new Size(60, 24), default).Single();

			Assert.AreEqual(new Point(60 - 200, -80), above.Point, "Above the button, the popup ends where the button begins.");

			button.DropDownPosition = PlacementMode.Right;

			Assert.AreEqual(PlacementMode.Right, button.ActualPlacement, "A popup beside the button keeps its own placement.");

			button.DropDownAlignment = HorizontalAlignment.Left;
			button.DropDownPosition = PlacementMode.Bottom;

			Assert.AreEqual(PlacementMode.Bottom, button.ActualPlacement);
		});
	}

	[TestMethod]
	public void ADropDownButtonWithNoHeightIsStill24PixelsHighAndCentered()
	{
		WpfTestHost.Run(() =>
		{
			var button = new DropDownButton { Content = "Option", HorizontalAlignment = HorizontalAlignment.Left };

			_ = WpfTestHost.Render(button, 160, 40, "dropdown-default");

			Assert.AreEqual(24, button.ActualHeight, 0.5);
			Assert.AreEqual(12, CenterOfText(button), 1.0);
		});
	}

	[TestMethod]
	public void TheLinkButtonIsAccentTextWithAnUnderlineOnHoverAndTheHeightItIsGiven()
	{
		WpfTestHost.Run(() =>
		{
			var button = new Button { Content = "Undo", Height = 22, Padding = new Thickness(6, 0, 6, 0), Style = (Style)Application.Current.FindResource("ButtonLink"), HorizontalAlignment = HorizontalAlignment.Left };

			_ = WpfTestHost.Render(button, 100, 30, "button-link-rest");

			var underline = (FrameworkElement)button.Template.FindName("underline", button);

			Assert.AreEqual(22, button.ActualHeight, 0.5, "It is as high as the bar that holds it, so the hit target is the whole height.");
			Assert.AreEqual(Application.Current.FindResource("Brush_Text_Link"), button.Foreground, "The accent colour.");
			Assert.AreEqual(Visibility.Hidden, underline.Visibility);

			FieldInfo key = typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.NonPublic | BindingFlags.Static)!;

			button.SetValue((DependencyPropertyKey)key.GetValue(null)!, true);

			_ = WpfTestHost.Render(button, 100, 30, "button-link-hover");

			Assert.AreEqual(Visibility.Visible, underline.Visibility, "Underlined on hover.");
			Assert.AreEqual(Application.Current.FindResource("Brush_Button_Overlay_Hover"), ((ControlChrome)button.Template.FindName("Chrome", button)).OverlayBrush);
		});
	}
}
