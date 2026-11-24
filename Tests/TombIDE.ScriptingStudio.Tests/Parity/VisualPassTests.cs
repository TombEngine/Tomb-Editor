using DarkUI.WPF;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AvalonDock.Controls;
using AvalonDock.Layout;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Parity;

/// <summary>
/// The visual pass of phase 10 on the whole studio, on the four palettes and at 100, 150 and 200 percent: the pieces that the pass found wrong are pinned here, the renders are
/// written to <see cref="ThemeTestKit.RenderFolder"/> for a person to look at.
/// </summary>
[TestClass]
public class VisualPassTests
{
	private static readonly double[] s_scales = [96.0, 144.0, 192.0];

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

	// The colour behind the text of a rectangle: the one that most of its pixels have.
	private static Color BackgroundOf(BitmapSource bitmap, Rect bounds, double scale)
	{
		var region = new Int32Rect((int)(bounds.X * scale), (int)(bounds.Y * scale), Math.Max(1, (int)(bounds.Width * scale)), Math.Max(1, (int)(bounds.Height * scale)));
		var pixels = new byte[region.Width * region.Height * 4];

		bitmap.CopyPixels(region, pixels, region.Width * 4, 0);

		return pixels.Chunk(4).GroupBy(static pixel => (pixel[2], pixel[1], pixel[0])).OrderByDescending(static group => group.Count()).Select(static group => Color.FromRgb(group.Key.Item1, group.Key.Item2, group.Key.Item3)).First();
	}

	[TestMethod]
	public void TheSelectedTabOfADockGroup_CanBeToldFromTheOthers_OnEveryPalette_AtEveryScale() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		var measured = new List<string>();

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				studio.View.UpdateLayout();
				WpfTestHost.Flush();

				foreach (double dpi in s_scales)
				{
					BitmapSource render = studio.Render("visual-pass-studio", palette, dpi);
					double scale = dpi / 96.0;

					// The tab headers of the groups that hold the panes (the Problems group, the Explorer group): the selected one against an unselected one of the same group.
					foreach (IGrouping<object?, LayoutAnchorableTabItem> group in Descendants<LayoutAnchorableTabItem>(studio.View).Where(static item => item.IsVisible).GroupBy(static item => (object?)item.Model.Parent))
					{
						LayoutAnchorableTabItem[] items = [.. group];
						LayoutAnchorableTabItem? selected = items.FirstOrDefault(static item => item.Model.IsSelected);
						LayoutAnchorableTabItem? other = items.FirstOrDefault(static item => !item.Model.IsSelected);

						if (selected is null || other is null)
							continue;

						Rect a = selected.TransformToAncestor(studio.View).TransformBounds(new Rect(0, 0, selected.ActualWidth, selected.ActualHeight));
						Rect b = other.TransformToAncestor(studio.View).TransformBounds(new Rect(0, 0, other.ActualWidth, other.ActualHeight));
						Color first = BackgroundOf(render, a, scale);
						Color second = BackgroundOf(render, b, scale);
						double ratio = ColorContrast.GetRatio(first, second);

						measured.Add($"{palette} {scale * 100:0}% '{selected.Model.Title}' {first} against '{other.Model.Title}' {second}: {ratio:0.00}:1");

						// The Dark palette, which the owner reads well, has 1.2:1 between the two.
						if (ratio < 1.15)
							failures.Add($"{palette} {scale * 100:0}%: the selected tab '{selected.Model.Title}' ({first}) cannot be told from '{other.Model.Title}' ({second}): {ratio:0.00}:1");
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);

			Directory.CreateDirectory(ThemeTestKit.RenderFolder);
			File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "visual-pass-tabs-measured.txt"), measured);
		}

		Assert.IsTrue(measured.Count >= 12, "The tab headers of the groups were found and measured: " + measured.Count);
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
