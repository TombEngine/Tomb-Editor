using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill of the AvalonDock tool button and button templates (rework plan, "R6 template pattern"): hover takes the semantic hover overlay,
/// a checked or pressed tool button takes the dock checked overlay, and a pressed button takes the pressed overlay.
/// </summary>
[TestClass]
public class DockButtonStateTests
{
    private static readonly Lazy<ResourceDictionary> s_dock = new(static () => new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Styles/AvalonDock/Theme.xaml") });

    [TestMethod]
    public void TheToolButton_FillsWithTheHoverOverlay_AndWithTheDockCheckedOverlay_WhenCheckedOrPressed()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ToggleButton button, ControlChrome chrome) = BuildTool();

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chrome.OverlayBrush!).Color, "hovered");

            button.IsChecked = true;
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0x4B, 0x6E, 0xAF), ((SolidColorBrush)chrome.OverlayBrush!).Color, "checked");
        });
    }

    [TestMethod]
    public void TheButton_FillsWithThePressedOverlay_WhenPressed()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var button = new Button { Style = (Style)s_dock.Value["AvalonDockThemeVs2013ButtonStyle"], Content = ElementKit.CreateContent(ContentKind.Rectangle), Width = 30, Height = 24 };
            var chrome = Lay(button);

            ElementKit.ForceState(button, PrimitiveState.Pressed);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x80, 0x00, 0x00, 0x00), ((SolidColorBrush)chrome.OverlayBrush!).Color);
        });
    }

    private static (ToggleButton Button, ControlChrome Chrome) BuildTool()
    {
        var button = new ToggleButton { Style = (Style)s_dock.Value["AvalonDockThemeVs2013ToolButtonStyle"], Content = ElementKit.CreateContent(ContentKind.Rectangle), Width = 30, Height = 24 };

        return (button, Lay(button));
    }

    private static ControlChrome Lay(FrameworkElement button)
    {
        var size = new Size(button.Width, button.Height);

        button.Measure(size);
        button.Arrange(new Rect(size));
        button.UpdateLayout();
        ElementKit.Settle();

        return (ControlChrome)ElementKit.FindPart(button, "Chrome")!;
    }
}
