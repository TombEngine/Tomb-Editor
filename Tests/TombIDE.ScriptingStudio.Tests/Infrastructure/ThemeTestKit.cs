using DarkUI.WPF;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// Offscreen rendering and contrast arithmetic for the theme tests of the studio.
/// </summary>
internal static class ThemeTestKit
{
	public static readonly Theme[] Themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

	/// <summary>The contrast the tests call readable: 3:1, the WCAG level for large text and for the parts of a control (as in the workbench tests).</summary>
	public const double MinimumContrast = 3.0;

	/// <summary>The folder the renders of a run are written to, for a person to look at.</summary>
	public static string RenderFolder { get; } = Path.Combine(Path.GetTempPath(), "studio-theme-renders");

	public static double ContrastRatio(Color foreground, Color background)
	{
		double first = Luminance(foreground);
		double second = Luminance(background);

		return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
	}

	/// <summary>Renders an element in the current theme to a bitmap and, when a name is given, to a PNG for a person to look at.</summary>
	public static BitmapSource Render(FrameworkElement element, double width, double height, string? name = null, Theme? theme = null, double dpi = 96.0)
	{
		element.Measure(new Size(width, height));
		element.Arrange(new Rect(0, 0, width, height));
		element.UpdateLayout();

		// A higher dpi draws the same layout with more pixels, as a monitor at 150 or 200 percent does.
		var bitmap = new RenderTargetBitmap((int)(width * dpi / 96.0), (int)(height * dpi / 96.0), dpi, dpi, PixelFormats.Pbgra32);

		bitmap.Render(element);

		if (name is not null)
			Save(bitmap, (theme is null ? name : $"{theme}-{name}") + (dpi == 96.0 ? string.Empty : $"-{dpi / 96.0 * 100:0}pct"));

		return bitmap;
	}

	/// <summary>The greatest contrast between any pixel of a region and the colour at its corner, which is how readable ink on a background is.</summary>
	public static double InkContrast(BitmapSource bitmap, Int32Rect region)
	{
		var pixels = new byte[region.Width * region.Height * 4];

		bitmap.CopyPixels(region, pixels, region.Width * 4, 0);

		Color background = Color.FromRgb(pixels[2], pixels[1], pixels[0]);
		double best = 1.0;

		for (int i = 0; i < pixels.Length; i += 4)
			best = Math.Max(best, ContrastRatio(Color.FromRgb(pixels[i + 2], pixels[i + 1], pixels[i]), background));

		return best;
	}

	private static void Save(BitmapSource bitmap, string name)
	{
		Directory.CreateDirectory(RenderFolder);

		var encoder = new PngBitmapEncoder();

		encoder.Frames.Add(BitmapFrame.Create(bitmap));

		using FileStream stream = File.Create(Path.Combine(RenderFolder, name + ".png"));

		encoder.Save(stream);
	}

	private static double Luminance(Color color)
		=> (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

	private static double Linear(byte channel)
	{
		double value = channel / 255.0;

		return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
	}
}
