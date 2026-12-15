using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill of the tool bar overflow buttons (rework plan, "R6 template pattern"): a hovered or checked button takes the semantic hover overlay
/// (the tool bar family has no overlay of its own for it), and only the glyphs dim when the button is disabled.
/// </summary>
[TestClass]
public class ToolBarOverflowButtonStateTests
{
    [DataTestMethod]
    [DataRow("ToolBarHorizontalOverflowButtonStyle")]
    [DataRow("ToolBarVerticalOverflowButtonStyle")]
    public void HoverAndChecked_TakeTheHoverOverlay(string styleKey)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ToggleButton button, ControlChrome chrome) = Build(styleKey);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), ElementKit.ColorOf(chrome.OverlayBrush), "hovered");
        });

        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ToggleButton button, ControlChrome chrome) = Build(styleKey);

            button.IsChecked = true;
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), ElementKit.ColorOf(chrome.OverlayBrush), "checked");
        });
    }

    [TestMethod]
    public void Disabled_DimsTheGlyphs_AndNotTheChrome()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ToggleButton button, ControlChrome chrome) = Build("ToolBarHorizontalOverflowButtonStyle");

            button.IsEnabled = false;
            ElementKit.Settle();

            Assert.AreEqual(1.0, chrome.Opacity);
            Assert.IsTrue(ElementKit.FindRequiredPart(button, "glyphs").Opacity < 1.0);
        });
    }

    private static (ToggleButton Button, ControlChrome Chrome) Build(string styleKey)
    {
        var button = new ToggleButton { Style = ElementKit.FindStyle(styleKey), Width = 40, Height = 30 };
        var size = new Size(40, 30);

        button.Measure(size);
        button.Arrange(new Rect(size));
        button.UpdateLayout();
        ElementKit.Settle();

        return (button, ElementKit.FindRequiredPart<ControlChrome>(button, "Chrome"));
    }
}
