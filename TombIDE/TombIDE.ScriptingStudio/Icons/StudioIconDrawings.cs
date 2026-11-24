using System;
using System.Windows;
using System.Windows.Media;

namespace TombIDE.ScriptingStudio.Icons;

/// <summary>
/// Draws the <see cref="StudioIcon"/> images on a 16 by 16 grid in the colours that a palette lookup gives, so an icon is never a fixed colour.
/// </summary>
internal static class StudioIconDrawings
{
	private const double Size = 16.0;
	private const double Stroke = 1.25;

	/// <summary>
	/// Draws an icon.
	/// </summary>
	/// <param name="icon">The icon.</param>
	/// <param name="color">Gives the colour of a palette key such as <c>Color_Text_Error</c>.</param>
	/// <returns>The frozen image.</returns>
	public static DrawingImage Create(StudioIcon icon, Func<string, Color> color)
	{
		var group = new DrawingGroup { ClipGeometry = new RectangleGeometry(new Rect(0.0, 0.0, Size, Size)) };

		// A transparent square gives every icon the same size, whatever it draws.
		group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0.0, 0.0, Size, Size))));

		foreach (Drawing drawing in Draw(icon, color))
			group.Children.Add(drawing);

		var image = new DrawingImage(group);

		image.Freeze();

		return image;
	}

	private static Drawing[] Draw(StudioIcon icon, Func<string, Color> color)
		=> icon switch
		{
			StudioIcon.Error => [Filled(color("Color_Text_Error"), Cutout(new EllipseGeometry(new Point(8.0, 8.0), 6.5, 6.5), Widen("M5.5,5.5 L10.5,10.5 M10.5,5.5 L5.5,10.5", 1.6)))],
			StudioIcon.Warning => [Filled(color("Color_Text_Warning"), Cutout(Geometry.Parse("M8,1.8 L15,14 L1,14 Z"), Exclamation()))],
			StudioIcon.Information => [Filled(color("Color_Text_Info"), Cutout(new EllipseGeometry(new Point(8.0, 8.0), 6.5, 6.5), Info()))],
			StudioIcon.Hint => [Outlined(color("Color_Text_Muted"), "M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z"), Filled(color("Color_Text_Muted"), new EllipseGeometry(new Point(8.0, 8.0), 1.4, 1.4))],
			StudioIcon.Callable => [Outlined(color("Color_Text_Info"), "M8,1.5 L13.5,4.5 L13.5,11.5 L8,14.5 L2.5,11.5 L2.5,4.5 Z M2.5,4.5 L8,7.5 L13.5,4.5 M8,7.5 L8,14.5")],
			StudioIcon.Variable => [Outlined(color("Color_Text"), "M5,2.5 H3 V13.5 H5 M11,2.5 H13 V13.5 H11"), Filled(color("Color_Text"), new EllipseGeometry(new Point(8.0, 8.0), 1.4, 1.4))],
			StudioIcon.Constant => [Outlined(color("Color_Text_Info"), "M3,3 H13 V13 H3 Z M5.5,6.6 H10.5 M5.5,9.4 H10.5")],
			StudioIcon.Type => [Outlined(color("Color_Text_Warning"), "M8,2.5 A5.5,5.5 0 1 1 7.99,2.5 Z M5,8 H11")],
			StudioIcon.Module => [Outlined(color("Color_Text_Muted"), "M6,2.5 Q4.5,2.5 4.5,4.5 V6.5 Q4.5,8 3,8 Q4.5,8 4.5,9.5 V11.5 Q4.5,13.5 6,13.5 M10,2.5 Q11.5,2.5 11.5,4.5 V6.5 Q11.5,8 13,8 Q11.5,8 11.5,9.5 V11.5 Q11.5,13.5 10,13.5")],
			StudioIcon.Keyword => [Outlined(color("Color_Text_Muted"), "M4,12.5 L8,3.5 L12,12.5 M5.7,9.5 H10.3")],
			StudioIcon.Snippet => [Outlined(color("Color_Text_Info"), "M3,3 H13 V13 H3 Z", dashed: true)],
			StudioIcon.File => [Outlined(color("Color_Text_Muted"), "M4,1.8 H9.5 L12.5,4.8 V14.2 H4 Z M9.5,1.8 V4.8 H12.5")],
			_ => [Outlined(color("Color_Text_Muted"), "M3,4 H13 M3,8 H13 M3,12 H9")]
		};

	private static GeometryDrawing Filled(Color color, Geometry geometry)
	{
		var brush = new SolidColorBrush(color);

		brush.Freeze();
		geometry.Freeze();

		return new GeometryDrawing(brush, null, geometry);
	}

	private static GeometryDrawing Outlined(Color color, string path, bool dashed = false)
	{
		var brush = new SolidColorBrush(color);
		var pen = new Pen(brush, Stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

		if (dashed)
			pen.DashStyle = new DashStyle([2.0, 1.5], 0.0);

		Geometry geometry = Geometry.Parse(path);

		brush.Freeze();
		pen.Freeze();
		geometry.Freeze();

		return new GeometryDrawing(Brushes.Transparent, pen, geometry);
	}

	// The glyph is cut out of the shape, so the background shows through and no second colour is needed.
	private static Geometry Cutout(Geometry shape, Geometry glyph)
		=> Geometry.Combine(shape, glyph, GeometryCombineMode.Exclude, null);

	private static Geometry Widen(string path, double thickness)
		=> Geometry.Parse(path).GetWidenedPathGeometry(new Pen(Brushes.Black, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

	private static Geometry Exclamation()
	{
		var glyph = new GeometryGroup();

		glyph.Children.Add(new RectangleGeometry(new Rect(7.2, 5.8, 1.6, 4.4), 0.8, 0.8));
		glyph.Children.Add(new EllipseGeometry(new Point(8.0, 12.0), 1.0, 1.0));

		return glyph;
	}

	private static Geometry Info()
	{
		var glyph = new GeometryGroup();

		glyph.Children.Add(new EllipseGeometry(new Point(8.0, 5.0), 1.0, 1.0));
		glyph.Children.Add(new RectangleGeometry(new Rect(7.2, 7.0, 1.6, 4.8), 0.8, 0.8));

		return glyph;
	}
}
