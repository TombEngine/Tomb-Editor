using DarkUI.WPF;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The column headers of the DarkUI data grid read on every palette (phase 10, visual pass; the Classic palette drew them at 2.7:1): the text of a header has at least the contrast of
/// body text (4.5:1) against the colour behind it, by the colours of its brushes and by the pixels that are drawn at 100, 150 and 200 percent. Every grid of TombIDE and Tomb Editor
/// takes this one style.
/// </summary>
[TestClass]
public class DataGridHeaderPaletteTests
{
	// The WCAG level of body text.
	private const double BodyTextContrast = 4.5;

	private static readonly double[] s_scales = [96.0, 144.0, 192.0];

	private sealed record Item(string Name, string Value);

	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	[TestMethod]
	public void TheColumnHeaders_ReadAtBodyTextContrast_OnEveryPalette() => WpfTestHost.RunAsync(() =>
	{
		var failures = new List<string>();
		var measured = new List<string>();

		try
		{
			foreach ((Theme palette, bool editorFont) in ThemeTestKit.Themes.SelectMany(static palette => new[] { (palette, false), (palette, true) }))
			{
				ThemeManager.Apply(palette);

				var grid = new DataGrid
				{
					AutoGenerateColumns = false,
					IsReadOnly = true,
					ItemsSource = new[] { new Item("Title", "ENABLED"), new Item("Language", "English") },
					Columns =
					{
						new DataGridTextColumn { Header = "Name", Binding = new System.Windows.Data.Binding(nameof(Item.Name)), Width = 140.0 },
						new DataGridTextColumn { Header = "Value", Binding = new System.Windows.Data.Binding(nameof(Item.Value)), Width = 140.0 }
					}
				};

				// The Strings Editor draws its grid in the font of the editors, whose thin strokes never reach the colour of the brush (the darkest pixel of black text on the Classic header read 2.7:1).
				if (editorFont)
				{
					grid.FontFamily = new FontFamily("Consolas");
					grid.FontSize = 12.0;
				}

				var root = new Border { Background = (Brush)Application.Current.Resources["Brush_Background"], Child = grid };
				var window = new Window { Content = root, Width = 360, Height = 160, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

				window.Show();
				WpfTestHost.Flush();
				window.UpdateLayout();

				BitmapSource[] renders = [.. s_scales.Select(dpi => ThemeTestKit.Render(root, 360, 160, "datagrid-headers", palette, dpi))];

				foreach (DataGridColumnHeader header in Descendants<DataGridColumnHeader>(grid).Where(static candidate => candidate.Content is string))
				{
					TextBlock label = Descendants<TextBlock>(header).First();
					var background = (header.Background as SolidColorBrush)?.Color ?? Colors.Transparent;
					var ink = (label.Foreground as SolidColorBrush)?.Color ?? Colors.Transparent;
					double brushes = ColorContrast.GetRatio(ink, background);

					measured.Add($"{palette}{(editorFont ? " (editor font)" : string.Empty)} header '{header.Content}' brushes {brushes:0.0}:1 ({ink} on {background})");

					if (brushes < BodyTextContrast)
						failures.Add($"{palette}{(editorFont ? " (editor font)" : string.Empty)}: the header '{header.Content}' is {brushes:0.0}:1 by its brushes ({ink} on {background}), under {BodyTextContrast}:1");

					// What is drawn: the strongest pixel of the text against the pixel behind it (thin glyphs never reach the colour of the brush).
					Rect bounds = label.TransformToAncestor(root).TransformBounds(new Rect(0, 0, label.ActualWidth, label.ActualHeight));

					foreach (BitmapSource render in renders)
					{
						double scale = render.DpiX / 96.0;
						var region = new Int32Rect((int)(bounds.X * scale), (int)(bounds.Y * scale), Math.Max(1, (int)(bounds.Width * scale)), Math.Max(1, (int)(bounds.Height * scale)));
						double drawn = ThemeTestKit.InkContrast(render, region);

						measured.Add($"{palette}{(editorFont ? " (editor font)" : string.Empty)} header '{header.Content}' drawn at {scale * 100:0}% {drawn:0.0}:1");

						if (drawn < BodyTextContrast)
							failures.Add($"{palette}{(editorFont ? " (editor font)" : string.Empty)}: the text of the header '{header.Content}' is drawn at {drawn:0.0}:1 at {scale * 100:0}%, under {BodyTextContrast}:1");
					}
				}

				window.Content = null;
				root.Child = null;
				window.Close();
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);

			Directory.CreateDirectory(ThemeTestKit.RenderFolder);
			File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "datagrid-headers-measured.txt"), measured);
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));

		return Task.CompletedTask;
	});
}
