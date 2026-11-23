using System.Windows;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Navigation;

/// <summary>
/// The round arrow icons of the back and forward buttons (plan T14): a filled circle with a white chevron, drawn as vectors so they stay sharp
/// at every scale. The disabled button is greyed by the DarkUI icon style, like every icon of the toolbar.
/// </summary>
internal static class NavigationIcons
{
	/// <summary>The icon key of the back button.</summary>
	public const string Back = "studio/NavigateBack";

	/// <summary>The icon key of the forward button.</summary>
	public const string Forward = "studio/NavigateForward";

	private static readonly ImageSource s_back = Create(forward: false);
	private static readonly ImageSource s_forward = Create(forward: true);

	/// <summary>
	/// Resolves the key of one of these icons, for the icon factory of the workbench.
	/// </summary>
	/// <param name="key">The icon key.</param>
	/// <returns>The icon, or <see langword="null"/> when the key is not one of these.</returns>
	public static ImageSource? Resolve(string key)
		=> key switch
		{
			Back => s_back,
			Forward => s_forward,
			_ => null
		};

	private static DrawingImage Create(bool forward)
	{
		var circle = new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x3C, 0x6E, 0xB4)), null, new EllipseGeometry(new Point(8, 8), 7.5, 7.5));

		// The chevron points left for back and right for forward, centred in the circle.
		PathGeometry chevron = PathGeometry.CreateFromGeometry(Geometry.Parse(forward ? "M 6.5,4.5 L 10.5,8 L 6.5,11.5" : "M 9.5,4.5 L 5.5,8 L 9.5,11.5"));
		var arrow = new GeometryDrawing(null, new Pen(Brushes.White, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, chevron);

		var group = new DrawingGroup();

		group.Children.Add(circle);
		group.Children.Add(arrow);

		var image = new DrawingImage(group);

		image.Freeze();

		return image;
	}
}
