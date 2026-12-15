using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.SpacedPanels.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The filter row of the Problems list wraps in a narrow pane (F75): the lines are one medium gap apart, and so are the neighbors of a line.
/// </summary>
[TestClass]
public class ProblemsToolbarWrapTests
{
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
	public void WhenTheFiltersWrap_TheLinesAndTheNeighborsAreOneMediumGapApart() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var model = studio.Services.GetRequiredService<ProblemsViewModel>();
		Theme before = ThemeManager.Current.BaseTheme;

		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(palette);

				var gap = (double)Application.Current.FindResource("Metric_MediumThicknessWidth");
				var view = new ProblemsView(model);
				var root = new Border { Background = (Brush)Application.Current.Resources["Brush_Background"], Child = view };
				var window = new Window { Content = root, Width = 420, Height = 240, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

				try
				{
					window.Show();
					WpfTestHost.Flush();
					window.UpdateLayout();

					_ = ThemeTestKit.Render(root, 420, 240, "problems-wrapped", palette);

					SpacedWrapPanel panel = Descendants<SpacedWrapPanel>(view).Single();
					Rect[] bounds =
					[
						.. panel.Children
							.Cast<FrameworkElement>()
							.Where(static child => child.Visibility == Visibility.Visible)
							.Select(child => new Rect(child.TranslatePoint(new Point(0, 0), view), child.RenderSize))
					];
					Rect[][] lines =
					[
						.. bounds
							.GroupBy(static rect => Math.Round(rect.Top))
							.OrderBy(static group => group.Key)
							.Select(static group => group.OrderBy(static rect => rect.Left).ToArray())
					];

					Assert.IsTrue(lines.Length >= 2, $"{palette}: the filters wrap into more than one line.");

					for (int line = 1; line < lines.Length; line++)
					{
						double under = lines[line].Min(static rect => rect.Top) - lines[line - 1].Max(static rect => rect.Bottom);

						Assert.AreEqual(gap, under, 0.5, $"{palette}: line {line + 1} is one medium gap under line {line}.");
					}

					foreach (Rect[] items in lines)
					{
						for (int i = 1; i < items.Length; i++)
							Assert.AreEqual(gap, items[i].Left - items[i - 1].Right, 0.5, $"{palette}: neighbors of a line are one medium gap apart.");
					}
				}
				finally
				{
					window.Content = null;
					window.Close();
				}
			}
		}
		finally
		{
			ThemeManager.Apply(before);
		}
	});
}
