using System.Windows;
using DarkUI.WPF.Extensions;

namespace DarkUI.WPF.Tests;

/// <summary>The place of a window that opens at a point: at the point, or as near to it as the work area of the monitor allows.</summary>
[TestClass]
public class PixelPlacementTests
{
    // The primary monitor with a task bar, one to its right, and one to its left that starts higher.
    private static readonly Rect s_primary = new(0.0, 0.0, 1920.0, 1040.0);
    private static readonly Rect s_right = new(1920.0, -200.0, 2880.0, 1800.0);
    private static readonly Rect s_left = new(-1280.0, -300.0, 1280.0, 1024.0);

    [TestMethod]
    public void AWindowThatFits_OpensAtThePoint()
    {
        Assert.AreEqual(new Point(400.0, 300.0), Fit(s_primary, 400.0, 300.0));
        Assert.AreEqual(new Point(2400.0, -100.0), Fit(s_right, 2400.0, -100.0));
        Assert.AreEqual(new Point(-1000.0, -250.0), Fit(s_left, -1000.0, -250.0));
    }

    [TestMethod]
    public void AWindowThatWouldLeaveTheMonitorOfThePoint_StaysOnIt()
    {
        Assert.AreEqual(new Point(1580.0, 600.0), Fit(s_primary, 1900.0, 1000.0));
        Assert.AreEqual(new Point(4460.0, 1160.0), Fit(s_right, 4790.0, 1590.0));
        Assert.AreEqual(new Point(-340.0, 284.0), Fit(s_left, -10.0, 700.0));
        Assert.AreEqual(new Point(-1280.0, -300.0), Fit(s_left, -1500.0, -400.0));
    }

    [TestMethod]
    public void AWindowThatIsLargerThanTheMonitor_ShowsItsTopLeftCorner()
        => Assert.AreEqual(s_left.TopLeft, PixelPlacement.Fit(new Rect(-500.0, 0.0, 2000.0, 1500.0), s_left));

    private static Point Fit(Rect area, double x, double y)
        => PixelPlacement.Fit(new Rect(x, y, 340.0, 440.0), area);
}
