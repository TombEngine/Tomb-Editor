using System.Numerics;
using TombLib.Graphics;

namespace TombLib.Tests.Graphics;

[TestClass]
public class FrustumTests
{
    [TestMethod]
    public void ResizeAndRollChangeVisibilityWithAStationaryCamera()
    {
        var frustum = new Frustum();
        var point = new Vector3(180, 0, 100);
        var wide = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 2, 2, 20, 1000000);
        frustum.Update(Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(MathF.PI / 2, 1, 20, 1000000));
        Assert.IsFalse(frustum.Contains(point));

        frustum.Update(wide);
        Assert.IsTrue(frustum.Contains(point));

        frustum.Update(Matrix4x4.CreateRotationZ(MathF.PI / 2) * wide);
        Assert.IsFalse(frustum.Contains(point));
        Assert.IsTrue(frustum.Contains(new Vector3(0, 180, 100)));
    }

    [TestMethod]
    public void NearPlaneKeepsIntersectingBoundsAtWorldOffsets()
    {
        var frustum = new Frustum();
        var camera = new Vector3(240000, -16000, 120000);
        var projection = MathC.Matrix4x4CreatePerspectiveFieldOfViewLH(MathF.PI / 2, 1, 20, 1000000);
        frustum.Update(Matrix4x4.CreateTranslation(-camera) * projection);

        Assert.IsFalse(frustum.Contains(camera - Vector3.UnitZ));
        Assert.IsFalse(frustum.Contains(new BoundingSphere(camera, 10)));
        Assert.IsTrue(frustum.Contains(new BoundingSphere(camera, 25)));
        Assert.IsTrue(frustum.Contains(new BoundingBox(camera - Vector3.One, camera + new Vector3(30))));
        Assert.IsFalse(frustum.Contains(new BoundingBox(camera - Vector3.One, camera + new Vector3(10))));
    }
}
