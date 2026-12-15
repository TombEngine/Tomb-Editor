using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using TombIDE.Wpf.Imaging;
using TombIDE.Wpf.Tests.Infrastructure;
using TombLib.Icons;

namespace TombIDE.Wpf.Tests.Imaging;

/// <summary>
/// An icon follows the theme without a view that loads it again (round 3, F44): a binding that evaluates once, the <c>{tomb:Icon}</c> markup extension (also as the value of a setter of a style) and a
/// static field show the glyph of the theme that is applied after a switch, and the pictures of the sidebar are icons of the library.
/// </summary>
[TestClass]
public class IconThemeFollowTests
{
	private static readonly Color s_white = Color.FromRgb(0xFF, 0xFF, 0xFF);

	private static readonly Color s_black = Color.FromRgb(0x00, 0x00, 0x00);

	[TestMethod]
	public void TheImageOfAConverter_ShowsTheGlyphOfTheThemeAfterASwitch() => WpfTestHost.Run(() =>
	{
		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		var converter = new ShellImageConverter { Kind = ShellImageKind.Icon };
		var image = (ImageSource)converter.Convert("General/undo", typeof(ImageSource), null!, System.Globalization.CultureInfo.InvariantCulture)!;

		Assert.AreEqual(s_white, GlyphColor(image), "Dark");

		ThemeManager.Apply(Theme.Light);
		WpfTestHost.Flush();

		Assert.AreEqual(s_black, GlyphColor(image), "the same image, after the switch to Light");

		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		Assert.AreEqual(s_white, GlyphColor(image), "and back");
	});

	[TestMethod]
	public void TheMarkupExtension_ShowsTheGlyphOfTheThemeAfterASwitch_OnAnElementAndInAStyle() => WpfTestHost.Run(() =>
	{
		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		const string xaml = """
			<StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:tomb="clr-namespace:TombLib.Icons;assembly=TombLib.Icons">
				<StackPanel.Resources>
					<Style x:Key="Styled" TargetType="Image" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
						<Setter Property="Source" Value="{tomb:Icon General/undo}" />
					</Style>
				</StackPanel.Resources>
				<Image x:Name="Direct" Source="{tomb:Icon General/undo}" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" />
				<Image x:Name="Styled" Style="{StaticResource Styled}" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" />
			</StackPanel>
			""";

		var panel = (StackPanel)XamlReader.Parse(xaml);
		var direct = (Image)panel.Children[0];
		var styled = (Image)panel.Children[1];

		panel.Measure(new Size(100, 100));
		panel.Arrange(new Rect(0, 0, 100, 100));

		Assert.AreEqual(s_white, GlyphColor(direct.Source), "direct, Dark");
		Assert.AreEqual(s_white, GlyphColor(styled.Source), "in a style, Dark");

		ThemeManager.Apply(Theme.Light);
		WpfTestHost.Flush();

		Assert.AreEqual(s_black, GlyphColor(direct.Source), "direct, Light");
		Assert.AreEqual(s_black, GlyphColor(styled.Source), "in a style, Light");

		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();
	});

	[TestMethod]
	public void TheMarkupExtension_InADataTemplate_ShowsTheGlyphOfTheThemeAfterASwitch() => WpfTestHost.Run(() =>
	{
		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		const string xaml = """
			<DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:tomb="clr-namespace:TombLib.Icons;assembly=TombLib.Icons">
				<Image Source="{tomb:Icon General/undo}" />
			</DataTemplate>
			""";

		var template = (DataTemplate)XamlReader.Parse(xaml);
		var presenter = new ContentPresenter { Content = "x", ContentTemplate = template };
		var window = new Window { Content = presenter, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();
			WpfTestHost.Flush();

			var image = (Image)VisualTreeHelper.GetChild(presenter, 0);

			Assert.AreEqual(s_white, GlyphColor(image.Source), "Dark");

			ThemeManager.Apply(Theme.Light);
			WpfTestHost.Flush();

			Assert.AreEqual(s_black, GlyphColor(image.Source), "Light");
		}
		finally
		{
			window.Close();
			ThemeManager.Apply(Theme.Dark);
			WpfTestHost.Flush();
		}
	});

	[TestMethod]
	public void AFrozenLiveImage_IsNotKept_SoTheNextLoadGetsOneThatFollows() => WpfTestHost.Run(() =>
	{
		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		DrawingImage frozen = IconSources.LoadLive("General/redo");

		frozen.Freeze();

		ThemeManager.Apply(Theme.Light);
		WpfTestHost.Flush();

		DrawingImage next = IconSources.LoadLive("General/redo");

		Assert.AreNotSame(frozen, next);
		Assert.IsFalse(next.IsFrozen);
		Assert.AreEqual(s_white, GlyphColor(frozen), "the frozen one keeps the drawing it had");
		Assert.AreEqual(s_black, GlyphColor(next), "the new one is drawn for Light");

		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();
	});

	[TestMethod]
	public void ALiveIcon_ShownInAWindow_DoesNotKeepTheWindowAlive() => WpfTestHost.Run(() =>
	{
		ThemeManager.Apply(Theme.Dark);
		WpfTestHost.Flush();

		WeakReference reference = ShowAndClose();

		for (int attempt = 0; attempt < 5 && reference.IsAlive; attempt++)
		{
			WpfTestHost.Flush();
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
		}

		Assert.IsFalse(reference.IsAlive, "the window is collected although the shared image is live");

		static WeakReference ShowAndClose()
		{
			var image = new Image { Source = IconSources.LoadLive("General/undo") };
			var viaConverter = new Image { Source = (ImageSource?)new ShellImageConverter { Kind = ShellImageKind.Icon }.Convert("General/undo", typeof(ImageSource), null!, System.Globalization.CultureInfo.InvariantCulture) };
			var panel = new StackPanel();

			var viaMarkup = (Image)XamlReader.Parse("""<Image xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:tomb="clr-namespace:TombLib.Icons;assembly=TombLib.Icons" Source="{tomb:Icon General/undo}" />""");

			panel.Children.Add(image);
			panel.Children.Add(viaConverter);
			panel.Children.Add(viaMarkup);

			var window = new Window { Content = panel, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

			window.Show();
			window.Close();

			return new WeakReference(window);
		}
	});

	[TestMethod]
	public void ThePicturesOfTheSidebarModes_AreIconsOfTheLibrary_ThatExist()
	{
		foreach (string key in new[] { "Misc/ide-levels", "Misc/ide-script", "Misc/ide-vscode", "Misc/ide-plugins", "Misc/ide-game" })
			Assert.IsNotNull(WpfTestHost.Run(() => ShellImageConverter.Load(ShellImageKind.Mode, key)), key);
	}

	private static Color GlyphColor(ImageSource source)
	{
		Color? found = null;

		void Walk(Drawing drawing)
		{
			switch (drawing)
			{
				case GeometryDrawing { Pen.Brush: SolidColorBrush { Color.A: > 0 } stroke }:
					found ??= Color.FromRgb(stroke.Color.R, stroke.Color.G, stroke.Color.B);

					break;

				case DrawingGroup group:
					foreach (Drawing child in group.Children)
						Walk(child);

					break;
			}
		}

		Walk(((DrawingImage)source).Drawing);

		return found ?? throw new AssertFailedException("The icon has no stroke.");
	}
}
