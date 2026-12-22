using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using AvalonDock.Controls;
using DarkUI.WPF.Tests.Infrastructure;
using WindowChrome = Microsoft.Windows.Shell.WindowChrome;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The title bar of a tool window looks the same docked and floating: the height, the buttons and the glyphs in them.
/// </summary>
[TestClass]
public class DockCaptionTests
{
    // Layout rounding moves an edge by at most half a pixel.
    private const double Tolerance = 0.5;

    private const double MaximizedFrame = 8.0;

    [TestMethod]
    public void TheCaptionOfAFloatingToolWindow_HasTheSizesOfTheDockedOne()
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            using var host = new FloatingToolWindow();
            LayoutAnchorableFloatingWindowControl floating = host.Window;

            AnchorablePaneTitle title = ElementKit.Descendants(host.Manager).OfType<AnchorablePaneTitle>().Single(candidate => candidate.IsVisible);
            var caption = ElementKit.FindRequired<Border>(floating, candidate => candidate.Name == "Header");

            Assert.IsTrue(title.ActualHeight > 0.0, "The docked caption has a layout.");
            Assert.AreEqual(title.ActualHeight, caption.ActualHeight, Tolerance, "height of the caption");

            AssertSameSize(title, "MenuDropDownButton", floating, "SinglePaneContextMenu");
            AssertSameSize(title, "PART_HidePin", floating, "PART_PinClose");
            AssertSameSize(title, "PART_HidePin", floating, "PART_PinMaximize");
            AssertSameGlyph(title, "PART_ImgMenuPin", floating, "PART_ImgPinMenu");
            AssertSameGlyph(title, "PART_ImgHidePin", floating, "PART_ImgPinClose");

            // The chrome of the window moves the window from its caption, which starts below the resize border: the two together are the caption that is seen.
            WindowChrome chrome = WindowChrome.GetWindowChrome(floating);

            Assert.AreEqual(caption.ActualHeight, chrome.ResizeBorderThickness.Top + chrome.CaptionHeight, Tolerance, "the part that moves the window");

            // Windows places the frame of a maximized window outside of the screen: the caption and the content start inside of it.
            floating.WindowState = WindowState.Maximized;
            FloatingToolWindow.Update(floating);

            Rect bounds = caption.TransformToAncestor(floating).TransformBounds(new Rect(caption.RenderSize));

            Assert.AreEqual(MaximizedFrame, bounds.Left, Tolerance, "left edge, maximized");
            Assert.AreEqual(MaximizedFrame, bounds.Top, Tolerance, "top edge, maximized");
            Assert.AreEqual(MaximizedFrame, floating.ActualWidth - bounds.Right, Tolerance, "right edge, maximized");
            Assert.AreEqual(title.ActualHeight, bounds.Height, Tolerance, "height of the caption, maximized");

            chrome = WindowChrome.GetWindowChrome(floating);

            Assert.AreEqual(bounds.Bottom, chrome.ResizeBorderThickness.Top + chrome.CaptionHeight, Tolerance, "the part that moves the window, maximized");
        });

    private static void AssertSameSize(FrameworkElement docked, string dockedPart, FrameworkElement floating, string floatingPart)
    {
        FrameworkElement expected = ElementKit.FindRequiredPart(docked, dockedPart);
        FrameworkElement actual = ElementKit.FindRequiredPart(floating, floatingPart);

        Assert.AreEqual(expected.ActualWidth, actual.ActualWidth, Tolerance, $"width of {floatingPart}");
        Assert.AreEqual(expected.ActualHeight, actual.ActualHeight, Tolerance, $"height of {floatingPart}");
    }

    private static void AssertSameGlyph(FrameworkElement docked, string dockedPart, FrameworkElement floating, string floatingPart)
    {
        AssertSameSize(docked, dockedPart, floating, floatingPart);

        var expected = (Path)ElementKit.FindRequiredPart(docked, dockedPart);
        var actual = (Path)ElementKit.FindRequiredPart(floating, floatingPart);

        Assert.AreEqual(expected.Opacity, actual.Opacity, $"opacity of {floatingPart}");
    }
}
