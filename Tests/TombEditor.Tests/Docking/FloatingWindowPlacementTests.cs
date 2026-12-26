#nullable enable

using DarkUI.WPF.AvalonDock;
using System.Windows;

namespace TombEditor.Tests.Docking;

[TestClass]
public class FloatingWindowPlacementTests
{
    // A 2560x1440 main monitor with a 1080x1920 portrait monitor to its right, as on the machine that lost a window.
    private static readonly Rect s_main = new(0, 0, 2560, 1392);
    private static readonly Rect s_portrait = new(2560, 2, 1080, 1872);
    private static readonly Rect s_left = new(-2560, 476, 1707, 1019);

    private static readonly Rect[] s_monitors = [s_main, s_portrait, s_left];

    [TestMethod]
    public void WindowOnAMonitor_IsLeftAlone()
    {
        var window = new Rect(2926, 363, 265, 1296);

        Assert.IsTrue(FloatingWindowPlacement.IsReachable(window, s_monitors));
        Assert.AreEqual(window, FloatingWindowPlacement.Rescue(window, s_monitors));
    }

    [TestMethod]
    public void WindowOnAMonitorThatIsGone_MovesToTheNearestOneKeepingItsSize()
    {
        // The portrait monitor is unplugged: the window saved at 2926, 363 is beyond the main monitor.
        Rect[] monitors = [s_main, s_left];
        var window = new Rect(2926, 363, 265, 1296);

        Rect result = FloatingWindowPlacement.Rescue(window, monitors);

        Assert.AreEqual(265, result.Width);
        Assert.AreEqual(1296, result.Height);
        Assert.IsTrue(s_main.Contains(result), $"{result} is not inside {s_main}.");
        Assert.AreEqual(s_main.Right - 265, result.Left, "The window is pushed back just inside the right edge.");
        Assert.AreEqual(s_main.Bottom - 1296, result.Top, "The window is also pulled up until its bottom edge is on the monitor.");
    }

    [TestMethod]
    public void WindowFarOutsideEverything_LandsOnTheClosestMonitor()
    {
        var window = new Rect(7000, -3000, 260, 1296);

        Rect result = FloatingWindowPlacement.Rescue(window, s_monitors);

        Assert.IsTrue(s_portrait.Contains(result), $"{result} is not inside the portrait monitor {s_portrait}.");
        Assert.AreEqual(new Size(260, 1296), result.Size);
    }

    [TestMethod]
    public void WindowAboveAndLeftOfAllMonitors_IsClampedToTheTopLeftOfTheNearestOne()
    {
        var window = new Rect(-9000, -9000, 400, 300);

        Rect result = FloatingWindowPlacement.Rescue(window, s_monitors);

        Assert.IsTrue(s_left.Contains(result), $"{result} is not inside the left monitor {s_left}.");
        Assert.AreEqual(s_left.Left, result.Left);
        Assert.AreEqual(s_left.Top, result.Top);
    }

    [TestMethod]
    public void WindowLargerThanTheMonitor_IsReducedToIt()
    {
        var window = new Rect(9000, 9000, 4000, 3000);

        Rect result = FloatingWindowPlacement.Rescue(window, [s_main]);

        Assert.AreEqual(s_main, result);
    }

    [TestMethod]
    public void OnlyASliverOfTheCaptionOnAMonitor_CountsAsLost()
    {
        // 5 px of the window show on the main monitor: it intersects, but nobody can grab it.
        var window = new Rect(s_main.Right - 5, 100, 600, 400);

        Assert.IsFalse(FloatingWindowPlacement.IsReachable(window, [s_main]));
        Assert.IsTrue(s_main.Contains(FloatingWindowPlacement.Rescue(window, [s_main])));
    }

    [TestMethod]
    public void CaptionAboveTheWorkArea_CountsAsLost()
    {
        // The body is on the monitor, the caption is above it.
        var window = new Rect(100, -200, 600, 400);

        Assert.IsFalse(FloatingWindowPlacement.IsReachable(window, [s_main]));
        Assert.AreEqual(0, FloatingWindowPlacement.Rescue(window, [s_main]).Top);
    }

    [TestMethod]
    public void CaptionGrabbableAtTheEdge_IsLeftAlone()
    {
        var window = new Rect(s_main.Right - 100, 100, 600, 400);

        Assert.IsTrue(FloatingWindowPlacement.IsReachable(window, [s_main]));
        Assert.AreEqual(window, FloatingWindowPlacement.Rescue(window, [s_main]));
    }

    [TestMethod]
    public void WindowBetweenTwoMonitors_StaysWhenOneSideIsGrabbable()
    {
        // Straddles the border of the main and the portrait monitor.
        var window = new Rect(2400, 300, 500, 400);

        Assert.IsTrue(FloatingWindowPlacement.IsReachable(window, s_monitors));
    }

    [TestMethod]
    public void NoMonitors_LeavesTheWindowAlone()
    {
        var window = new Rect(7000, 7000, 300, 300);

        Assert.AreEqual(window, FloatingWindowPlacement.Rescue(window, []));
    }

    [TestMethod]
    public void EqualDistance_PicksTheMonitorWhoseCenterIsCloser()
    {
        // Same gap to both monitors (the window sits in the corner between them); the nearer center wins.
        Rect[] monitors = [new Rect(0, 0, 1000, 1000), new Rect(2000, 0, 3000, 1000)];
        var window = new Rect(1450, 100, 100, 100);

        Rect result = FloatingWindowPlacement.Rescue(window, monitors);

        Assert.IsTrue(monitors[0].Contains(result));
    }
}
