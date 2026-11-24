using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using DarkUI.WPF;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Workbench;
using TombLib.Workbench.Wpf.Theming;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The command center box looks like a text box, and a text box of the suite is square. Its pressed state is the overlay of the palette at the opacity of
/// a press, as the DarkUI button paints it, and not a solid block of the palette brush.
/// </summary>
[TestClass]
public class CommandCenterBoxChromeTests
{
	[TestMethod]
	public void TheCommandCenterBox_IsSquare_AndPaintsItsPressAsAnOverlay() => WpfTestHost.Run(() =>
	{
		NickelonyThemeBridge.Install();

		try
		{
			foreach (Theme palette in new[] { Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit })
			{
				ThemeManager.Apply(palette);

				var box = new CommandCenterBox("Go to file or command", static () => { }, static () => string.Empty, static () => string.Empty);

				box.ApplyTemplate();

				var frame = (Border)box.Template.FindName("Frame", box);
				var overlay = (Rectangle)box.Template.FindName("PressOverlay", box);

				Assert.AreEqual(default, frame.CornerRadius, $"{palette}: the frame is square.");
				Assert.AreEqual(Visibility.Hidden, overlay.Visibility, $"{palette}: the press overlay is hidden until the box is pressed.");
				Assert.AreEqual(Application.Current.FindResource("Opacity_PressedHighlight"), overlay.Opacity, $"{palette}: the overlay paints at the opacity of a press.");
				Assert.AreSame(Application.Current.FindResource("Brush_PressHighlight"), overlay.Fill, $"{palette}: the overlay paints the press brush.");

				// The content is above the overlay, as in the DarkUI button: a press tints the frame and does not dim the text.
				var root = (Grid)overlay.Parent;
				var content = root.Children.OfType<Border>().Single(border => border != frame);

				Assert.IsTrue(root.Children.IndexOf(overlay) < root.Children.IndexOf(content), $"{palette}: the press overlay must lie under the content.");
			}
		}
		finally
		{
			NickelonyThemeBridge.Uninstall();
			ThemeManager.Apply(Theme.Dark);
		}
	});
}
