using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TombIDE.ScriptingStudio.Features.FindInFiles;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The layout of the Find in Files panel: the glyphs of the toggles and buttons share one stroke with round caps, and the find box, the replace box and the include and exclude boxes end at
/// the same x. The panel is drawn in Dark and Light to <see cref="ThemeTestKit.RenderFolder"/> for a person to look at.
/// </summary>
[TestClass]
public class FindInFilesViewLayoutTests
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
	public void TheBoxesOfTheThreeRowsEndAtTheSameX_AndTheGlyphsHaveRoundCaps() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var model = studio.Services.GetRequiredService<FindInFilesViewModel>();

		model.ShowReplace = true;
		model.ShowFilters = true;

		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(palette);

				var view = new FindInFilesView(model);
				var root = new Border { Background = (Brush)Application.Current.Resources["Brush_Background"], Child = view };
				var window = new Window { Content = root, Width = 360, Height = 220, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

				window.Show();
				WpfTestHost.Flush();
				window.UpdateLayout();

				_ = ThemeTestKit.Render(root, 360, 220, "find-in-files", palette);

				double Right(FrameworkElement element)
					=> element.TranslatePoint(new Point(element.ActualWidth, 0), view).X;

				TextBox[] boxes = [.. Descendants<TextBox>(view).Where(static box => box.Parent is not null && AutomationProperties.GetName(box).Length > 0)];
				TextBox replace = boxes.Single(static box => Grid.GetRow((FrameworkElement)box.Parent) == 1);
				TextBox include = boxes.Single(static box => Grid.GetRow((FrameworkElement)box.Parent) == 2 && Grid.GetColumn(box) == 0);
				TextBox exclude = boxes.Single(static box => Grid.GetRow((FrameworkElement)box.Parent) == 2 && Grid.GetColumn(box) == 1);

				Assert.AreEqual(Right(view.FindBox), Right(replace), 0.51, $"{palette}: the find box and the replace box end at the same x.");
				Assert.AreEqual(Right(view.FindBox), Right(exclude), 0.51, $"{palette}: and so does the exclude box.");
				Assert.IsTrue(Right(include) < Right(exclude), $"{palette}: the include box is left of the exclude box.");

				// The search icon and the clear mark in the template of the find box are icons of DarkUI, with the line width of DarkUI.
				Path[] glyphs = [.. Descendants<Path>(view).Where(static path => path.Width == 16.0 && path.TemplatedParent is not SearchBox)];

				Assert.IsTrue(glyphs.Length >= 4, "Three toggles and the replace button.");

				foreach (Path glyph in glyphs)
				{
					Assert.AreEqual(1.2, glyph.StrokeThickness, 0.001, palette.ToString());
					Assert.AreEqual(PenLineCap.Round, glyph.StrokeStartLineCap);
					Assert.AreEqual(PenLineCap.Round, glyph.StrokeEndLineCap);
					Assert.AreEqual(PenLineJoin.Round, glyph.StrokeLineJoin);
				}

				window.Close();
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});
}
