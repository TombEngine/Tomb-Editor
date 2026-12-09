using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using TombIDE.Core.Tests.Shell;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Views;

/// <summary>
/// The title bar of the shell in a window of the DarkUI style (round 5, F78): the text of its buttons, the project switcher and the caption buttons are drawn in the foreground that goes
/// with the title bar background, active and inactive, in every theme. High Contrast Light drew the bar in its contrast border color and the text in its own dark foreground.
/// </summary>
[TestClass]
public class TitleBarThemeTests
{
	private static readonly string[] s_renderedThemes =
	[
		"darkui.classic",
		"darkui.dark",
		"darkui.light",
		"vscode.dark-high-contrast",
		"vscode.light-high-contrast"
	];

	[TestMethod]
	public void TheButtonsAndTheSwitcherOfTheBar_DrawTheTitleBarForeground_ActiveAndInactive()
	{
		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			try
			{
				// The bar, the frame and the text of the window are four unrelated colors, as in a high contrast theme.
				ThemeDefinition definition = ThemeResolver.Resolve(
					"Probe",
					VsCodeThemeKind.Dark,
					new Dictionary<string, Color>
					{
						["titleBar.activeBackground"] = Color.FromRgb(0x10, 0x20, 0x30),
						["titleBar.activeForeground"] = Color.FromRgb(0xFF, 0xE9, 0xA0),
						["titleBar.inactiveBackground"] = Color.FromRgb(0x30, 0x20, 0x10),
						["titleBar.inactiveForeground"] = Color.FromRgb(0xA0, 0xE9, 0xFF),
						["window.activeBorder"] = Color.FromRgb(0xCC, 0x22, 0x22),
						["foreground"] = Color.FromRgb(0x22, 0xCC, 0x22)
					},
					new Dictionary<string, Color>());

				ThemeManager.Apply(definition);

				_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

				using Shown shown = Show(parts);

				Assert.AreNotEqual(definition.Colors["Color_TitleBar_Foreground"], definition.Colors["Color_Text"], "The probe draws the bar text and the window text in two colors.");

				AssertForeground(shown, definition.Colors["Color_TitleBar_Foreground_Inactive"], "inactive");

				SetActive(shown.Window);
				WpfTestHost.Flush();

				AssertForeground(shown, definition.Colors["Color_TitleBar_Foreground"], "active");
			}
			finally
			{
				ThemeManager.Apply(Theme.Dark);
			}
		});
	}

	// Writes the title bar of the shell, active above inactive, in the themes of the F78 report to the folder of the variable DARKUI_RENDER_DIR. It does nothing without the variable.
	[TestMethod]
	public void TheTitleBarOfTheShell_RendersToTheFolderOfTheRenderVariable()
	{
		string? folder = Environment.GetEnvironmentVariable("DARKUI_RENDER_DIR");

		if (string.IsNullOrEmpty(folder))
			return;

		using ShellParts parts = new(static self => self.StandardPages());

		WpfTestHost.Run(() =>
		{
			try
			{
				_ = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));

				foreach (string id in s_renderedThemes)
				{
					WpfTestHost.Themes.Preview(id);
					WpfTestHost.Flush();

					using Shown shown = Show(parts);

					BitmapSource inactive = Capture(shown.Window);

					SetActive(shown.Window);
					WpfTestHost.Flush();

					BitmapSource active = Capture(shown.Window);
					var sheet = new RenderTargetBitmap(active.PixelWidth, active.PixelHeight + inactive.PixelHeight + 4, 96.0, 96.0, PixelFormats.Pbgra32);
					var visual = new DrawingVisual();

					using (DrawingContext context = visual.RenderOpen())
					{
						context.DrawRectangle(Brushes.Magenta, null, new Rect(0.0, 0.0, sheet.Width, sheet.Height));
						context.DrawImage(active, new Rect(0.0, 0.0, active.PixelWidth, active.PixelHeight));
						context.DrawImage(inactive, new Rect(0.0, active.PixelHeight + 4.0, inactive.PixelWidth, inactive.PixelHeight));
					}

					sheet.Render(visual);

					var encoder = new PngBitmapEncoder();

					encoder.Frames.Add(BitmapFrame.Create(sheet));

					using FileStream stream = File.Create(System.IO.Path.Combine(folder, "titlebar-" + id.Replace('.', '-') + ".png"));

					encoder.Save(stream);
				}
			}
			finally
			{
				ThemeManager.Apply(Theme.Dark);
			}
		});
	}

	private static Shown Show(ShellParts parts)
	{
		var window = new Window
		{
			Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
			Content = new Border(),
			Width = 1000,
			Height = 160,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		WindowOptions.SetTitleBarHeight(window, 40.0);
		WindowOptions.SetTitleBarContent(window, new TitleBarView { DataContext = parts.TitleBar });

		window.Show();
		window.UpdateLayout();
		WpfTestHost.Flush();

		return new Shown(window);
	}

	private static void SetActive(Window window)
	{
		var key = typeof(Window).GetField("IsActivePropertyKey", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as DependencyPropertyKey ?? throw new MissingFieldException(nameof(Window), "IsActivePropertyKey");

		window.SetValue(key, true);
	}

	private static BitmapSource Capture(Window window)
	{
		window.UpdateLayout();

		var image = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), 40, 96.0, 96.0, PixelFormats.Pbgra32);

		image.Render(window);
		image.Freeze();

		return image;
	}

	private static void AssertForeground(Shown shown, Color expected, string state)
	{
		Button launch = FindAll<Button>(shown.Window).First(static button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "LaunchGame");
		ToggleButton switcher = FindAll<ToggleButton>(shown.Window).First(static button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "Switcher");

		Assert.AreEqual(expected, ((SolidColorBrush)launch.Foreground).Color, state + ": Launch Game.");
		Assert.AreEqual(expected, ((SolidColorBrush)switcher.Foreground).Color, state + ": the project switcher.");

		// The labels: the implicit TextBlock style sets a foreground of its own, which beats the inherited one, unless the button asks its labels to follow it.
		TextBlock[] labels = [.. FindAll<TextBlock>(launch), .. FindAll<TextBlock>(switcher)];

		Assert.IsTrue(labels.Length >= 2, "The label of Launch Game and the name of the project.");

		foreach (TextBlock label in labels)
			Assert.AreEqual(expected, ((SolidColorBrush)label.Foreground).Color, state + ": the text " + label.Text + ".");

		foreach (Shape shape in FindAll<Shape>(switcher).Where(static shape => shape.Fill is not null))
			Assert.AreEqual(expected, ((SolidColorBrush)shape.Fill).Color, state + ": " + shape.GetType().Name + " of the switcher.");

		var minimize = (Button)shown.Window.Template.FindName("btnMinimize", shown.Window);

		Assert.AreEqual(expected, ((SolidColorBrush)minimize.Foreground).Color, state + ": the caption buttons.");
	}

	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		int count = VisualTreeHelper.GetChildrenCount(root);

		for (int index = 0; index < count; index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T deeper in FindAll<T>(child))
				yield return deeper;
		}
	}

	private sealed class Shown(Window window) : IDisposable
	{
		public Window Window { get; } = window;

		public void Dispose()
			=> Window.Close();
	}
}
