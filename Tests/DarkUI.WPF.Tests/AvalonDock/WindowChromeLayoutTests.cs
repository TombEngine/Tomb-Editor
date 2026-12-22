using DarkUI.WPF.AvalonDock;

namespace DarkUI.WPF.Tests.AvalonDock;

/// <summary>
/// The part of a window under a pixel, on monitors of different scales.
/// </summary>
[TestClass]
public class WindowChromeLayoutTests
{
    // The chrome of a floating tool window, 300 by 200 units large.
    private static readonly WindowChromeLayout s_layout = new(CaptionHeight: 18, Left: 5, Top: 5, Right: 5, Bottom: 5);

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public void EveryPart_IsWhereItIsDrawn_AtEveryScale(double scale)
    {
        Assert.AreEqual(WindowChromeArea.TopLeft, HitTest(2, 2, scale));
        Assert.AreEqual(WindowChromeArea.Top, HitTest(150, 2, scale));
        Assert.AreEqual(WindowChromeArea.TopRight, HitTest(298, 2, scale));
        Assert.AreEqual(WindowChromeArea.Left, HitTest(2, 12, scale));
        Assert.AreEqual(WindowChromeArea.Caption, HitTest(150, 12, scale));
        Assert.AreEqual(WindowChromeArea.Right, HitTest(298, 12, scale));
        Assert.AreEqual(WindowChromeArea.Left, HitTest(2, 100, scale));
        Assert.AreEqual(WindowChromeArea.Client, HitTest(150, 100, scale));
        Assert.AreEqual(WindowChromeArea.Right, HitTest(298, 100, scale));
        Assert.AreEqual(WindowChromeArea.BottomLeft, HitTest(2, 198, scale));
        Assert.AreEqual(WindowChromeArea.Bottom, HitTest(150, 198, scale));
        Assert.AreEqual(WindowChromeArea.BottomRight, HitTest(298, 198, scale));
    }

    [TestMethod]
    [DataRow(1.0, 22, 23)]
    [DataRow(1.25, 28, 29)]
    [DataRow(1.5, 34, 35)]
    public void TheCaption_EndsAtItsLastPixelRow(double scale, int last, int next)
    {
        int width = (int)(300 * scale);
        int height = (int)(200 * scale);

        Assert.AreEqual(WindowChromeArea.Caption, s_layout.HitTest(width / 2, last, width, height, scale));
        Assert.AreEqual(WindowChromeArea.Client, s_layout.HitTest(width / 2, next, width, height, scale));
    }

    private static WindowChromeArea HitTest(double x, double y, double scale)
        => s_layout.HitTest((int)(x * scale), (int)(y * scale), (int)(300 * scale), (int)(200 * scale), scale);
}
