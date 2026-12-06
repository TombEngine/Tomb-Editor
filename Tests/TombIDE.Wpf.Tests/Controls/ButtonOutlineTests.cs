using CommunityToolkit.Mvvm.Input;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.Presentation.Shell.Notices;
using TombIDE.Wpf.Tests.Infrastructure;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Controls;

/// <summary>
/// The outline button of DarkUI.WPF (<c>ButtonOutline</c>, owner decision 2026-11-29): a 1 px border in the control-border brush and no fill at rest, the fills of the normal button on hover
/// and press, the standard focus visual, a disabled state, an optional icon, and a width that fits the content. The notices use it for their actions and for the fixes of their problems.
/// </summary>
[TestClass]
public class ButtonOutlineTests
{
	private static readonly Color s_surface = Color.FromRgb(0x30, 0x50, 0x70);

	private static Style OutlineStyle
		=> (Style)Application.Current.FindResource("ButtonOutline");

	private static Button Create(string label = "Fix", bool withIcon = false)
	{
		object content = label;

		if (withIcon)
		{
			content = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Children =
				{
					new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0), Source = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 255, 255, 255, 255 }, 4) },
					new TextBlock { Text = label }
				}
			};
		}

		return new Button { Content = content, Style = OutlineStyle };
	}

	// The button on a coloured surface, so that "no fill" shows as the colour of the surface.
	private static Border OnSurface(UIElement child)
		=> new() { Background = new SolidColorBrush(s_surface), Padding = new Thickness(0), Child = child, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

	private static Color PixelAt(BitmapSource bitmap, int x, int y)
	{
		byte[] bgra = new byte[4];

		bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), bgra, 4, 0);

		return Color.FromArgb(bgra[3], bgra[2], bgra[1], bgra[0]);
	}

	private static void SetState(Button button, string propertyKeyField, bool value)
	{
		FieldInfo key = (propertyKeyField == "IsPressedPropertyKey" ? typeof(ButtonBase) : typeof(UIElement)).GetField(propertyKeyField, BindingFlags.NonPublic | BindingFlags.Static)
			?? throw new AssertFailedException("WPF has no " + propertyKeyField + ".");

		button.SetValue((DependencyPropertyKey)key.GetValue(null)!, value);
	}

	private static Color BrushColor(string key)
		=> ((SolidColorBrush)Application.Current.FindResource(key)).Color;

	[TestMethod]
	public void AtRestItHasTheControlBorderAndNoFillSoItTakesTheColourOfItsSurface()
	{
		WpfTestHost.Run(() =>
		{
			Button button = Create();
			Border host = OnSurface(button);

			BitmapSource bitmap = WpfTestHost.Render(host, 120, 40, "button-outline-rest");

			Assert.AreEqual(Brushes.Transparent.ToString(), button.Background.ToString(), "The style gives no fill.");
			Assert.AreEqual(BrushColor("Brush_Border"), PixelAt(bitmap, 0, (int)button.ActualHeight / 2), "A 1 px border in the control-border brush.");
			Assert.AreEqual(s_surface, PixelAt(bitmap, 3, 3), "Inside the border the surface shows through.");
			Assert.AreEqual(new Thickness(1), button.BorderThickness);
		});
	}

	[TestMethod]
	public void OnHoverAndPressItGetsTheFillsOfTheNormalButton()
	{
		WpfTestHost.Run(() =>
		{
			Button button = Create();
			Border host = OnSurface(button);

			_ = WpfTestHost.Render(host, 120, 40, "button-outline-prepare");

			var frame = (Border)button.Template.FindName("frame", button);
			var stateLayer = (Border)button.Template.FindName("StateLayer", button);

			SetState(button, "IsMouseOverPropertyKey", true);

			BitmapSource hovered = WpfTestHost.Render(host, 120, 40, "button-outline-hover");

			Assert.AreEqual(1.0, stateLayer.Opacity);
			Assert.AreEqual(Application.Current.FindResource("Brush_Button_Overlay_Hover"), stateLayer.Background);
			Assert.AreEqual(Application.Current.FindResource("Brush_Background_ClickableControl"), frame.Background);
			Assert.AreNotEqual(s_surface, PixelAt(hovered, 3, 3), "The inside is filled.");

			SetState(button, "IsPressedPropertyKey", true);

			_ = WpfTestHost.Render(host, 120, 40, "button-outline-press");

			Assert.AreEqual(1.0, stateLayer.Opacity);
			Assert.AreEqual(Application.Current.FindResource("Brush_Button_Overlay_Pressed"), stateLayer.Background);
			Assert.AreEqual(Application.Current.FindResource("Brush_Background_ClickableControl"), frame.Background);

			SetState(button, "IsPressedPropertyKey", false);
			SetState(button, "IsMouseOverPropertyKey", false);

			Assert.AreEqual(0.0, stateLayer.Opacity, "It goes back to the outline.");
		});
	}

	[TestMethod]
	public void ItKeepsTheStandardFocusVisualAndTheFocusBorder()
	{
		WpfTestHost.Run(() =>
		{
			Button button = Create();

			Assert.AreSame(Application.Current.FindResource("ControlFocusVisualStyle"), button.FocusVisualStyle, "The focus visual of the normal button, which follows the Control corner radius.");

			Border host = OnSurface(button);

			_ = WpfTestHost.Render(host, 120, 40, "button-outline-focus-prepare");

			SetState(button, "IsKeyboardFocusedPropertyKey", true);
			_ = WpfTestHost.Render(host, 120, 40, "button-outline-focus");
		});
	}

	[TestMethod]
	public void ADisabledOneIsDimmedBorderAndContent()
	{
		WpfTestHost.Run(() =>
		{
			Button button = Create();
			Border host = OnSurface(button);

			button.IsEnabled = false;
			BitmapSource bitmap = WpfTestHost.Render(host, 120, 40, "button-outline-disabled");

			var frame = (Border)button.Template.FindName("frame", button);
			var content = (ContentPresenter)button.Template.FindName("contentPresenter", button);
			double dimmed = (double)Application.Current.FindResource("Opacity_DisabledContent");

			Assert.AreEqual(dimmed, frame.Opacity);
			Assert.AreEqual(dimmed, content.Opacity);
			Assert.AreNotEqual(BrushColor("Brush_Border"), PixelAt(bitmap, 0, (int)button.ActualHeight / 2), "The border is dimmed over the surface.");
		});
	}

	[TestMethod]
	public void ItFitsItsContentAndStaysAtTheLeftOfAVerticalList()
	{
		WpfTestHost.Run(() =>
		{
			Button short1 = Create("Fix");
			Button long1 = Create("Fix both and use the picture");
			var list = new StackPanel { Width = 400, Children = { short1, long1 } };

			_ = WpfTestHost.Render(list, 400, 80, "button-outline-vertical");

			Assert.IsTrue(short1.ActualWidth < 100, "A short label is a short button: " + short1.ActualWidth);
			Assert.IsTrue(long1.ActualWidth < 300 && long1.ActualWidth > short1.ActualWidth, "A long label is a longer one, not the column: " + long1.ActualWidth);
			Assert.AreEqual(0, short1.TranslatePoint(new Point(0, 0), list).X, 0.5, "Left-aligned.");
			Assert.AreEqual(0, long1.TranslatePoint(new Point(0, 0), list).X, 0.5);
			Assert.AreEqual(24, short1.ActualHeight, 0.5, "24 px high like every input control.");
		});
	}

	[TestMethod]
	public void ItTakesAnIconBeforeTheTextAndTheTextAloneIsFine()
	{
		WpfTestHost.Run(() =>
		{
			Button plain = Create("Add the missing sizes");
			Button icon = Create("Add the missing sizes", withIcon: true);
			var list = new StackPanel { Width = 400, Children = { plain, icon } };

			_ = WpfTestHost.Render(list, 400, 80, "button-outline-icon");

			Assert.AreEqual(plain.ActualWidth + 16 + 6, icon.ActualWidth, 1.5, "The icon adds its own width and its gap.");
		});
	}

	[TestMethod]
	public void TheNoticeActionsAndTheFixesOfTheProblemsAreOutlineButtons()
	{
		WpfTestHost.Run(() =>
		{
			var fix = new NoticeAction("Fix", new RelayCommand(static () => { }), AutomationId: "FixOne");
			var notice = new NoticeViewModel(NoticeSeverity.Warning, "The picture has a problem.")
			{
				Actions = [new NoticeAction("Update Engine...", new RelayCommand(static () => { }), IconKey: "General/Open", AutomationId: "Update")],
				Problems = [new NoticeProblem("Size", "It is too big.", NoticeSeverity.Warning, [fix])],
				FooterActions = [new NoticeAction("Cancel", new RelayCommand(static () => { }), AutomationId: "Cancel")]
			};
			var host = new ContentControl { Content = notice, Width = 900 };

			_ = WpfTestHost.Render(host, 900, 260, "button-outline-notice");

			Button[] buttons = [.. FindAll<Button>(host)];
			Button action = buttons.Single(static button => AutomationId(button) == "Update");
			Button fixButton = buttons.Single(static button => AutomationId(button) == "FixOne");
			Button cancel = buttons.Single(static button => AutomationId(button) == "Cancel");

			Assert.AreSame(OutlineStyle, action.Style, "An action of the notice.");
			Assert.AreSame(OutlineStyle, fixButton.Style, "The fix of a problem row.");
			Assert.AreNotSame(OutlineStyle, cancel.Style, "A button of the footer stays a normal button.");
			Assert.IsTrue(fixButton.ActualWidth < 100, "The fix fits its label.");

			var row = FindAll<TombIDE.Wpf.Controls.ProblemRow>(host).Single();
			var text = FindAll<TextBlock>(row).First();

			Assert.AreEqual(text.TranslatePoint(new Point(0, 0), row).X, fixButton.TranslatePoint(new Point(0, 0), row).X, 0.5, "The border of the fix lines up with the text above it.");
		});
	}
}
