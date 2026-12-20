using System.Drawing;
using System.Numerics;
using TombLib.Input;

namespace TombLib.Test.Input;

[TestClass]
public sealed class ViewportMotionTests
{
    [TestMethod]
    public void CrossingACornerPreservesOvershootWithoutRotatingBackOnTheNextMove()
    {
        var size = new Size(160, 100);
        var edge = new Point(162, -2);
        var crossing = ViewportMotion.Calculate(edge, new Point(157, 2), size, wrap: true);
        Assert.AreEqual(new Point(4, 96), crossing.Position);
        Assert.AreEqual(new Vector2(0.05f, -0.04f), crossing.Delta);

        var synthetic = ViewportMotion.Calculate(crossing.Position, edge, size, wrap: true);
        Assert.AreEqual(Vector2.Zero, synthetic.Delta);
        Assert.AreEqual(crossing.Position, synthetic.Position);

        var combined = ViewportMotion.Calculate(new Point(7, 95), edge, size, wrap: true);
        Assert.AreEqual(new Vector2(0.03f, -0.01f), combined.Delta);
    }

    [TestMethod]
    public void UnwrappedDragUsesPhysicalHeightForBothAxesAndKeepsOutsideCoordinates()
    {
        var start = new Point(140, 80);
        var end = new Point(180, 120);
        var normal = ViewportMotion.Calculate(end, start, new Size(160, 100), wrap: false);
        var scaled = ViewportMotion.Calculate(new Point(270, 180), new Point(210, 120), new Size(240, 150), wrap: false);
        Assert.AreEqual(end, normal.Position);
        Assert.AreEqual(new Vector2(0.4f), normal.Delta);
        Assert.AreEqual(normal.Delta, scaled.Delta);
    }
}
