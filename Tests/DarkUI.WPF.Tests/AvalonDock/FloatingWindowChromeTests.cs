using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using AvalonDock.Controls;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests.AvalonDock;

/// <summary>
/// The caption and the caption buttons of a floating tool window answer the pointer where they are drawn, on a monitor whose scale differs from that of the system too.
/// </summary>
[TestClass]
public class FloatingWindowChromeTests
{
    private const uint WmNcHitTest = 0x0084;
    private const uint WmDpiChanged = 0x02E0;

    [TestMethod]
    public void TheCaptionAndItsButtons_AnswerWhereTheyAreDrawn_AtAnotherScaleThanTheSystem()
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            using var host = new FloatingToolWindow();
            LayoutAnchorableFloatingWindowControl floating = host.Window;

            AssertParts(floating);

            double scale = GetScale(floating) * 1.5;

            ChangeScale(floating, scale);

            Assert.AreEqual(scale, GetScale(floating), 0.01, "The window has the scale of another monitor.");
            AssertParts(floating);

            floating.WindowState = WindowState.Maximized;
            FloatingToolWindow.Update(floating);

            AssertParts(floating);
        });

    private static void AssertParts(LayoutAnchorableFloatingWindowControl floating)
    {
        double scale = GetScale(floating);
        string state = $"{floating.WindowState} at {scale}";

        foreach (string name in new[] { "SinglePaneContextMenu", "PART_PinClose" })
        {
            FrameworkElement button = ElementKit.FindRequiredPart(floating, name);
            Point center = button.TransformToAncestor(floating).Transform(new Point(button.ActualWidth / 2, button.ActualHeight / 2));

            Assert.AreEqual(WindowChromeArea.Client, HitTest(floating, center, scale), $"{name}, {state}");
        }

        var header = ElementKit.FindRequired<Border>(floating, candidate => candidate.Name == "Header");
        Rect caption = header.TransformToAncestor(floating).TransformBounds(new Rect(header.RenderSize));

        Assert.AreEqual(WindowChromeArea.Caption, HitTest(floating, new Point(caption.Left + 20, caption.Bottom - 2), scale), $"lowest rows of the caption, {state}");
        Assert.AreEqual(WindowChromeArea.Client, HitTest(floating, new Point(caption.Left + 20, caption.Bottom + 4), scale), $"below the caption, {state}");
    }

    private static WindowChromeArea HitTest(Window window, Point point, double scale)
    {
        WindowPlacementKit.NativeRect bounds = WindowPlacementKit.GetRectInOwnPixels(window);
        int x = bounds.Left + (int)(point.X * scale);
        int y = bounds.Top + (int)(point.Y * scale);

        return (WindowChromeArea)SendMessage(new WindowInteropHelper(window).Handle, WmNcHitTest, 0, (y << 16) | (x & 0xFFFF));
    }

    // Tells the window what the window system tells it when it moves onto a monitor of another scale.
    private static void ChangeScale(Window window, double scale)
    {
        WindowPlacementKit.NativeRect bounds = WindowPlacementKit.GetRectInOwnPixels(window);
        double ratio = scale / GetScale(window);
        int dpi = (int)Math.Round(scale * 96);

        int[] suggested = [bounds.Left, bounds.Top, bounds.Left + (int)(bounds.Width * ratio), bounds.Top + (int)(bounds.Height * ratio)];

        _ = SendMessage(new WindowInteropHelper(window).Handle, WmDpiChanged, (dpi << 16) | dpi, suggested);
        FloatingToolWindow.Update(window);
    }

    private static double GetScale(Window window)
        => PresentationSource.FromVisual(window)?.CompositionTarget?.TransformToDevice.M11 ?? throw new InvalidOperationException("The window is not shown.");

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, int[] lParam);
}
