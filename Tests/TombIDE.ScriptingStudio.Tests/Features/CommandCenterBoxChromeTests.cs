using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Wpf.Palette;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The command center box looks like a text box, and a text box of the suite is square. It is drawn by one chrome with the input tokens, and its press is the pressed overlay of
/// the button of the palette (translucent on Dark, Light and Black, a gray on Classic), and not a solid block of the palette brush.
/// </summary>
[TestClass]
public class CommandCenterBoxChromeTests
{
	[TestMethod]
	public void TheCommandCenterBox_IsSquare_AndPaintsItsHoverAndPressAsOverlays() => WpfTestHost.Run(() =>
	{
		NickelonyThemeBridge.EnsureRegistered(WpfTestHost.Themes);

		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit })
			{
				ThemeManager.Apply(palette);

				var box = new CommandCenterBox("Go to file or command", static () => { }, static () => string.Empty, static () => string.Empty);

				box.ApplyTemplate();

				var chrome = (ControlChrome)box.Template.FindName("Chrome", box);

				Assert.AreEqual(default, chrome.CornerRadius, $"{palette}: the frame is square.");
				Assert.IsNull(chrome.OverlayBrush, $"{palette}: nothing is painted over the face until the box is hovered or pressed.");
				Assert.AreSame(Application.Current.FindResource("Brush_Input_Background"), chrome.Background, $"{palette}: the face is the input face.");

				Assert.AreEqual("Brush_Overlay_Hover", OverlayKey(box, UIElement.IsMouseOverProperty), $"{palette}: the hover fill.");
				Assert.AreEqual("Brush_Button_Overlay_Pressed", OverlayKey(box, ButtonBase.IsPressedProperty), $"{palette}: the press fill.");

				// The press of Classic is the gray of the button press, not opaque black, so the muted text and the glyphs of the box read on it.
				var press = (SolidColorBrush)Application.Current.FindResource("Brush_Button_Overlay_Pressed");
				var surface = ((SolidColorBrush)Application.Current.FindResource("Brush_Input_Background")).Color;
				var muted = ((SolidColorBrush)Application.Current.FindResource("Brush_Text_Muted")).Color;
				double alpha = press.Color.A / 255.0 * press.Opacity;
				var pressed = Color.FromRgb(
					(byte)((press.Color.R * alpha) + (surface.R * (1.0 - alpha))),
					(byte)((press.Color.G * alpha) + (surface.G * (1.0 - alpha))),
					(byte)((press.Color.B * alpha) + (surface.B * (1.0 - alpha))));

				if (palette == Theme.WinRoomEdit)
					Assert.IsTrue(ThemeTestKit.ContrastRatio(muted, pressed) >= 3.0, $"{palette}: the muted text of the box ({muted}) reads on the pressed face ({pressed}).");
				else
					Assert.IsTrue(press.Color.A * press.Opacity < 255.0, $"{palette}: the press fill is translucent, so the frame shows through it.");
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	// The key of the brush that the trigger of a property sets on the chrome as its overlay.
	private static string OverlayKey(CommandCenterBox box, DependencyProperty property)
	{
		var trigger = box.Template.Triggers.OfType<Trigger>().Single(candidate => candidate.Property == property);
		var setter = trigger.Setters.OfType<Setter>().Single(candidate => candidate.Property == ControlChrome.OverlayBrushProperty);

		return ((DynamicResourceExtension)setter.Value).ResourceKey as string ?? throw new InvalidOperationException("The overlay is a dynamic resource with a string key.");
	}
}
