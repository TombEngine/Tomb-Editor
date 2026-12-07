using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using static TombIDE.Wpf.Tests.Views.LevelViewTestSupport;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The icons of the buttons at the top of the Level Manager (Re-build All Levels, Publish..., Delete Logs...) and of the notice above the list are there after the page loads in a window, and
/// show the glyph of the theme after a switch (round 3, F44: the images follow the theme without a new view).
/// </summary>
[TestClass]
public class LevelManagerIconsTests
{
	[TestMethod]
	public void TheButtonsOfTheHeading_HaveAnImageAfterLoad_AndTheGlyphOfTheThemeAfterASwitch()
	{
		using var parts = new ShellParts(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			(_, LevelManagerPageViewModel page) = OpenLevelManager(parts);

			ThemeManager.Apply(Theme.Dark);
			WpfTestHost.Flush();

			var view = new LevelManagerView { DataContext = page };
			var window = new Window { Content = view, Width = 1100, Height = 560, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			try
			{
				window.Show();
				view.UpdateLayout();
				WpfTestHost.Flush();

				Image[] icons = [.. new[] { "RebuildAllLevels", "PublishProject", "DeleteLogs" }.Select(id => FindAll<Image>(ById<Button>(view, id)).First())];

				foreach (Image icon in icons)
				{
					Assert.IsNotNull(icon.Source, "Dark");
					Assert.IsTrue(icon.IsVisible && icon.ActualWidth > 0, "the icon is drawn");
					Assert.AreEqual(Colors.White, FirstStroke(icon.Source), "Dark");
				}

				ThemeManager.Apply(Theme.Light);
				WpfTestHost.Flush();

				foreach (Image icon in icons)
					Assert.AreEqual(Colors.Black, FirstStroke(icon.Source), "Light");

				Assert.IsTrue(FindAll<Button>(view).Where(static button => button.IsVisible).SelectMany(static button => FindAll<Image>(button)).Where(static image => image.IsVisible).All(static image => image.Source is not null), "no visible icon of a visible button is empty");
			}
			finally
			{
				window.Close();
				ThemeManager.Apply(Theme.Dark);
			}
		});
	}

	private static Color FirstStroke(ImageSource source)
	{
		Color? found = null;

		void Walk(Drawing drawing)
		{
			switch (drawing)
			{
				case GeometryDrawing { Pen.Brush: SolidColorBrush { Color.A: > 0 } stroke }:
					found ??= Color.FromRgb(stroke.Color.R, stroke.Color.G, stroke.Color.B);

					break;

				case GeometryDrawing { Brush: SolidColorBrush { Color.A: > 0 } fill }:
					found ??= Color.FromRgb(fill.Color.R, fill.Color.G, fill.Color.B);

					break;

				case DrawingGroup group:
					foreach (Drawing child in group.Children)
						Walk(child);

					break;
			}
		}

		Walk(((DrawingImage)source).Drawing);

		return found ?? throw new AssertFailedException("The icon has no color.");
	}
}
