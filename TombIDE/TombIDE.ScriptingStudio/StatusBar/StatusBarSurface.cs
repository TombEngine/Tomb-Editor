using DarkUI.WPF;
using DarkUI.WPF.Extensions;
using Nickelony.CodeKit.Editor.Wpf;
using System;
using System.Windows;
using System.Windows.Media;
using WpfStatusBar = System.Windows.Controls.Primitives.StatusBar;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The colors of the status bar of the studio, which is the footer of the editor above it: the background and the text color of the editor. The bar, its buttons and its argument hint all take them from
/// here, so they cannot drift apart.
/// </summary>
internal static class StatusBarSurface
{
	/// <summary>The resource key of the background of the bar: the editor background.</summary>
	public static readonly object BackgroundKey = EditorResourceKeys.EditorSurfaceBackground;

	/// <summary>The resource key of the text color of the bar and of its buttons: the editor foreground.</summary>
	public static readonly object ForegroundKey = EditorResourceKeys.EditorSurfaceForeground;

	/// <summary>The key of the fill that a button of a status bar takes while the pointer is over it or presses it.</summary>
	public const string HoverOverlayKey = "Brush_StatusBar_Item_Overlay_Hover";

	/// <summary>The opacity of the text color that makes the hover fill: visible on a dark and on a light editor alike.</summary>
	public const double HoverOverlayOpacity = 0.15;

	/// <summary>
	/// Gets the colors that a bar is drawn in, as the user sees them: a translucent color of a theme is composited over the surface behind the bar.
	/// </summary>
	/// <param name="element">The bar, or an element in it.</param>
	/// <returns>The opaque background and text color.</returns>
	public static (Color Background, Color Foreground) Resolve(FrameworkElement element)
	{
		WpfStatusBar? bar = element.FindVisualAncestorOrSelf<WpfStatusBar>();

		Color behind = ThemeTokens.Color("Color_Surface", element);
		Color background = Composite(Solid(bar?.Background) ?? Solid(element.TryFindResource(BackgroundKey)) ?? behind, behind);
		Color foreground = Composite(Solid(bar?.Foreground) ?? Solid(element.TryFindResource(ForegroundKey)) ?? ThemeTokens.Color("Color_Text", element), background);

		return (background, foreground);
	}

	/// <summary>
	/// Makes the hover fill of the buttons: the text color of the bar at <see cref="HoverOverlayOpacity"/>. The palette fill is made for the palette text, and is invisible on a light editor under a dark palette.
	/// </summary>
	/// <param name="foreground">The text color of the bar.</param>
	/// <returns>The frozen brush.</returns>
	public static SolidColorBrush CreateHoverOverlay(Color foreground)
	{
		var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255.0 * HoverOverlayOpacity), foreground.R, foreground.G, foreground.B));

		brush.Freeze();

		return brush;
	}

	/// <summary>
	/// Composites a color over an opaque one.
	/// </summary>
	/// <param name="top">The color on top, perhaps translucent.</param>
	/// <param name="under">The opaque color below.</param>
	/// <returns>The opaque result.</returns>
	public static Color Composite(Color top, Color under)
	{
		if (top.A == 255)
			return top;

		double alpha = top.A / 255.0;

		return Color.FromRgb(Blend(top.R, under.R, alpha), Blend(top.G, under.G, alpha), Blend(top.B, under.B, alpha));
	}

	private static byte Blend(byte top, byte under, double alpha)
		=> (byte)Math.Round((top * alpha) + (under * (1.0 - alpha)));

	private static Color? Solid(object? resource)
		=> resource switch
		{
			SolidColorBrush brush => brush.Color,
			Color color => color,
			_ => null
		};
}
