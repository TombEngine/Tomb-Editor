using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class WadMeshPickerTests
{
    [TestMethod]
    public void RepeatedClicksCycleOnlyCoincidentVerticesAtTheNearestHit()
    {
        var mesh = new WadMesh
        {
            VertexPositions = [new(0, 0, 10), new(0, 0, 4), new(3, 0, 4), new(0, 0, 4)]
        };
        var ray = new Ray(Vector3.Zero, Vector3.UnitZ);
        int first = WadMeshPicker.PickVertex(mesh, ray, 1.0f);
        int second = WadMeshPicker.PickVertex(mesh, ray, 1.0f, first);
        Assert.AreEqual(1, first);
        Assert.AreEqual(3, second);
        Assert.AreEqual(first, WadMeshPicker.PickVertex(mesh, ray, 1.0f, second));

        var adjacent = new Ray(new Vector3(3, 0, 0), Vector3.UnitZ);
        Assert.AreEqual(2, WadMeshPicker.PickVertex(mesh, adjacent, 1.0f, first));
        mesh.VertexPositions[0] = new Vector3(0, 0, 2);
        Assert.AreEqual(0, WadMeshPicker.PickVertex(mesh, ray, 1.0f, first));
        Assert.AreEqual(-1, WadMeshPicker.PickVertex(mesh, new Ray(Vector3.Zero, -Vector3.UnitZ), 1.0f, first));
    }

    [TestMethod]
    public void FacePickingChecksBothQuadTrianglesAndRespectsSingleSidedMaterials()
    {
        var mesh = new WadMesh
        {
            VertexPositions = [new(0, 0, 2), new(2, 0, 2), new(2, 2, 2), new(0, 2, 2)],
            Polys = [new WadPolygon { Shape = WadPolygonShape.Quad, Index1 = 1, Index2 = 2, Index3 = 3 }]
        };

        foreach (var point in new[] { new Vector3(1.5f, 0.5f, 0), new Vector3(0.5f, 1.5f, 0) })
        {
            var back = new Ray(point, Vector3.UnitZ);
            var front = new Ray(point + Vector3.UnitZ * 5.0f, -Vector3.UnitZ);
            Assert.AreEqual(0, WadMeshPicker.PickFace(mesh, front));
            Assert.AreEqual(-1, WadMeshPicker.PickFace(mesh, back));
        }

        var polygon = mesh.Polys[0];
        polygon.Texture = new TextureArea { DoubleSided = true };
        mesh.Polys[0] = polygon;
        Assert.AreEqual(0, WadMeshPicker.PickFace(mesh, new Ray(new Vector3(0.5f, 1.5f, 0), Vector3.UnitZ)));
    }
}
