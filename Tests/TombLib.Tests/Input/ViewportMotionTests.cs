using System.Drawing;
using System.Numerics;
using TombLib.Graphics;
using TombLib.Input;

namespace TombLib.Test.Input;

[TestClass]
public sealed class ViewportMotionTests
{
    [TestMethod]
    public void FastDragInsideOneAxisSurvivesAWarpOnTheOther()
    {
        var size = new Size(160, 100);
        var edge = new Point(159, 10);
        var crossing = ViewportMotion.Calculate(edge, new Point(157, 90), size, wrap: true);
        Assert.AreEqual(new Point(1, 10), crossing.Position);
        Assert.AreEqual(new Vector2(0.02f, -0.8f), crossing.Delta);

        var combined = ViewportMotion.Calculate(new Point(4, 90), edge, size, wrap: true);
        Assert.AreEqual(new Vector2(0.03f, 0.8f), combined.Delta);
    }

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
    public void PreviewNavigationCombinesZoomAndPanWithoutChangingTheOrbit()
    {
        static ArcBallCamera CreateCamera() => new(Vector3.Zero, 0, 0, -1, 1, 100, 1, 1000, 1);

        var delta = new Vector2(0.25f, 0.5f);
        var combined = CreateCamera();
        ViewportMotion.Navigate(combined, delta, PointerButtons.Right, EditorKey.Control | EditorKey.Shift, 2, 20, 40);
        var separate = CreateCamera();
        ViewportMotion.Navigate(separate, delta, PointerButtons.Right, EditorKey.Control, 2, 20, 40);
        Assert.AreEqual(90.0f, separate.Distance);
        Assert.AreEqual(Vector3.Zero, separate.Target);
        ViewportMotion.Navigate(separate, delta, PointerButtons.Middle, EditorKey.None, 2, 20, 40);
        Assert.AreNotEqual(Vector3.Zero, combined.Target);
        Assert.AreEqual(separate.Target, combined.Target);
        Assert.AreEqual(separate.Distance, combined.Distance);
        Assert.AreEqual(0.0f, combined.RotationX);
        Assert.AreEqual(0.0f, combined.RotationY);

        ViewportMotion.Navigate(combined, delta, PointerButtons.Right, EditorKey.None, 2, 20, 40);
        Assert.AreEqual(1.0f, combined.RotationX);
        Assert.AreEqual(0.5f, combined.RotationY);
        Assert.AreEqual(separate.Target, combined.Target);
    }

    [TestMethod]
    public void FlightTravelDependsOnElapsedTimeAndCancelsOppositeKeys()
    {
        static bool Pressed(EditorKey key) => key is EditorKey.A or EditorKey.D or EditorKey.W or EditorKey.E;

        var tick = TimeSpan.FromMilliseconds(10);
        var normal = ViewportMotion.FlightDelta(tick, 5, EditorKey.None, Pressed);
        Assert.AreEqual(new Vector3(0, 25, -25), normal);
        Assert.AreEqual(normal * 4, ViewportMotion.FlightDelta(tick * 4, 5, EditorKey.None, Pressed));
        Assert.AreEqual(normal * 2, ViewportMotion.FlightDelta(tick, 5, EditorKey.Shift, Pressed));
        Assert.AreEqual(normal / 2, ViewportMotion.FlightDelta(tick, 5, EditorKey.Control, Pressed));
        Assert.AreEqual(normal * 10, ViewportMotion.FlightDelta(TimeSpan.FromSeconds(2), 5, EditorKey.None, Pressed));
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
