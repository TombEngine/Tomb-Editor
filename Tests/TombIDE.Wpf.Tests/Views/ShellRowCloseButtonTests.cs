using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using TombLib.WPF.Theming;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The close button of a row (<c>ShellRowCloseButton</c>) presses with the pressed overlay of the DarkUI button, which is a gray on Classic (review 5, S1): the plain pressed overlay of
/// Classic is opaque black, under dark glyphs that the black hides.
/// </summary>
[TestClass]
public class ShellRowCloseButtonTests
{
	// The key of the brush that the trigger of a property sets on the chrome of the template as its overlay.
	private static string OverlayKey(Style style, DependencyProperty property)
	{
		var template = (ControlTemplate)style.Setters.OfType<Setter>().Single(static setter => setter.Property == Control.TemplateProperty).Value;
		var trigger = template.Triggers.OfType<Trigger>().Single(candidate => candidate.Property == property);
		var setter = trigger.Setters.OfType<Setter>().Single(static candidate => candidate.Property.Name == "OverlayBrush");

		return ((DynamicResourceExtension)setter.Value).ResourceKey as string ?? string.Empty;
	}

	[TestMethod]
	public void ThePressOfTheRowCloseButton_IsThePressedOverlayOfTheButton_AndTheGlyphReadsOnItOnEveryPalette()
	{
		WpfTestHost.Run(() =>
		{
			var view = new ModePageView();
			var style = (Style)view.FindResource("ShellRowCloseButton");

			Assert.AreEqual("Brush_Button_Overlay_Pressed", OverlayKey(style, ButtonBase.IsPressedProperty));

			try
			{
				foreach (Theme palette in new[] { Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit })
				{
					ThemeManager.Apply(palette);

					var press = (SolidColorBrush)Application.Current.FindResource("Brush_Button_Overlay_Pressed");
					var surface = ((SolidColorBrush)Application.Current.FindResource("Brush_Surface")).Color;
					var glyph = ((SolidColorBrush)Application.Current.FindResource("Brush_Text")).Color;
					double alpha = press.Color.A / 255.0 * press.Opacity;
					var pressed = Color.FromRgb(
						(byte)((press.Color.R * alpha) + (surface.R * (1.0 - alpha))),
						(byte)((press.Color.G * alpha) + (surface.G * (1.0 - alpha))),
						(byte)((press.Color.B * alpha) + (surface.B * (1.0 - alpha))));

					Assert.IsTrue(ColorContrast.GetRatio(glyph, pressed) >= 3.0, $"{palette}: the glyph ({glyph}) reads on the pressed face ({pressed}).");
				}
			}
			finally
			{
				ThemeManager.Apply(Theme.Dark);
			}
		});
	}
}
