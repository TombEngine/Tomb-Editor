using System.Drawing;
using System.Numerics;
using TombLib;
using TombEditor.Rendering;

namespace TombEditor.Tests.Rendering;

[TestClass]
public sealed class BillboardProjectionTests
{
    [TestMethod]
    [DataRow(0.8f)]
    [DataRow(1.6f)]
    public void OffAxisMarkerPickingUsesCameraDistanceAtEveryFieldOfView(float fieldOfView)
    {
        var projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(fieldOfView, 2.0f, 1.0f, 5000.0f);
        var billboards = new BillboardProjection(projection);
        var center = new Vector3(600, 0, 800);
        var clip = Vector4.Transform(new Vector4(center, 1.0f), projection);
        float x = (1.0f + clip.X / clip.W) * 1000.0f;

        // At a distance of 1000 in a 1000-pixel-high view, the marker spans 311 pixels.
        var inside = Ray.GetPickRay(new Vector2(x, 655), projection, 2000, 1000);
        var outside = Ray.GetPickRay(new Vector2(x, 656), projection, 2000, 1000);
        Assert.IsTrue(billboards.TryPickMarker(inside, Vector3.Zero, center, out _, out _));
        Assert.IsFalse(billboards.TryPickMarker(outside, Vector3.Zero, center, out _, out _));
    }

    [TestMethod]
    public void RolledCameraHitsTheMarkerPlaneAndRejectsOccludedDepths()
    {
        var rotation = Matrix4x4.CreateRotationZ(MathF.PI / 2.0f);
        var projection = rotation * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 2.0f, 1.0f, 1.0f, 5000.0f);
        var billboards = new BillboardProjection(projection);
        var center = new Vector3(0, 0, 1000);

        Assert.IsTrue(Vector3.Dot(billboards.Right, -Vector3.UnitY) > 0.999f);
        Assert.IsTrue(Vector3.Dot(billboards.Up, Vector3.UnitX) > 0.999f);
        var inside = Ray.GetPickRay(new Vector2(590, 410), projection, 1000, 1000);
        Assert.IsTrue(billboards.TryPickMarker(inside, Vector3.Zero, center, out float distance, out var uv));
        Assert.AreEqual(0.5f + 90.0f / 311.0f, uv.X, 0.001f);
        Assert.AreEqual(0.5f - 90.0f / 311.0f, uv.Y, 0.001f);
        Assert.AreEqual(center.Z, (inside.Position + inside.Direction * distance).Z, 0.01f);
        var outside = Ray.GetPickRay(new Vector2(657, 500), projection, 1000, 1000);
        Assert.IsFalse(billboards.TryPickMarker(outside, Vector3.Zero, center, out _, out _));

        var straight = Ray.GetPickRay(new Vector2(500, 500), projection, 1000, 1000);
        Assert.IsFalse(billboards.TryPickMarker(straight, Vector3.Zero, -center, out _, out _));
        Assert.IsFalse(billboards.TryPickMarker(straight, Vector3.Zero, center * 6.0f, out _, out _));
    }

    [TestMethod]
    [DataRow(-20, -40, 20, 0)]
    [DataRow(20, -40, -20, 0)]
    [DataRow(-20, 0, 20, -40)]
    [DataRow(20, 0, -20, -40)]
    public void SpriteHitAreaShrinksWithDistanceRegardlessOfOrientation(int left, int top, int rightEdge, int bottom)
    {
        var viewport = new Size(800, 400);
        var projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 3.0f, 2.0f, 1.0f, 20000.0f);
        var billboards = new BillboardProjection(projection);
        var alignment = new RectangleInt2(left, top, rightEdge, bottom);
        var inside = Ray.GetPickRay(new Vector2(419, 161), projection, viewport.Width, viewport.Height);
        var below = Ray.GetPickRay(new Vector2(400, 201), projection, viewport.Width, viewport.Height);
        var right = Ray.GetPickRay(new Vector2(433, 180), projection, viewport.Width, viewport.Height);

        var center = new Vector3(0, 0, 250);
        Assert.IsTrue(billboards.TryPickSprite(inside, Vector3.Zero, center, alignment, viewport, out _, out _));
        Assert.IsFalse(billboards.TryPickSprite(below, Vector3.Zero, center, alignment, viewport, out _, out _));
        Assert.IsFalse(billboards.TryPickSprite(right, Vector3.Zero, center, alignment, viewport, out _, out _));
        Assert.IsFalse(billboards.TryPickSprite(inside, Vector3.Zero, center * 4.0f, alignment, viewport, out _, out _));
    }
}
