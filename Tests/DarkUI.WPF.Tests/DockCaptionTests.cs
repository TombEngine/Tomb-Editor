using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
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
            var docked = new LayoutAnchorable { Title = "Docked", Content = new TextBlock { Text = "Docked" } };

            var floated = new LayoutAnchorable
            {
                Title = "Floating",
                Content = new TextBlock { Text = "Floating" },
                FloatingLeft = -10000,
                FloatingTop = -10000,
                FloatingWidth = 200,
                FloatingHeight = 200
            };

            var manager = new DockingManager
            {
                Theme = new DarkUIDockTheme(),
                Layout = new LayoutRoot { RootPanel = new LayoutPanel { Children = { new LayoutAnchorablePane(docked), new LayoutAnchorablePane(floated) } } }
            };

            var window = new Window
            {
                Content = manager,
                Width = 500,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            try
            {
                window.Show();
                Update(window);
                floated.Float();
                Update(window);

                LayoutAnchorableFloatingWindowControl floating = manager.FloatingWindows.OfType<LayoutAnchorableFloatingWindowControl>().Single();
                Update(floating);

                AnchorablePaneTitle title = ElementKit.Descendants(manager).OfType<AnchorablePaneTitle>().Single(candidate => candidate.IsVisible);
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
                Update(floating);

                Rect bounds = caption.TransformToAncestor(floating).TransformBounds(new Rect(caption.RenderSize));

                Assert.AreEqual(MaximizedFrame, bounds.Left, Tolerance, "left edge, maximized");
                Assert.AreEqual(MaximizedFrame, bounds.Top, Tolerance, "top edge, maximized");
                Assert.AreEqual(MaximizedFrame, floating.ActualWidth - bounds.Right, Tolerance, "right edge, maximized");
                Assert.AreEqual(title.ActualHeight, bounds.Height, Tolerance, "height of the caption, maximized");

                chrome = WindowChrome.GetWindowChrome(floating);

                Assert.AreEqual(bounds.Bottom, chrome.ResizeBorderThickness.Top + chrome.CaptionHeight, Tolerance, "the part that moves the window, maximized");
            }
            finally
            {
                window.Close();
            }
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

    private static void Update(Window window)
    {
        window.UpdateLayout();
        ElementKit.Settle();
        window.UpdateLayout();
    }
}
