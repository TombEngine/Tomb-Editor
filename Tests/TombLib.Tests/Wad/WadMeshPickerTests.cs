using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class WadMeshPickerTests
{
    [TestMethod]
    public void QuadPickingSamplesBothTrianglesAndContinuesBehindTransparentTexels()
    {
        var image = ImageC.CreateNew(2, 2);
        image.SetPixel(0, 0, 255, 0, 0, 0);
        image.SetPixel(1, 0, 255, 0, 0, 255);
        image.SetPixel(0, 1, 255, 0, 0, 255);
        image.SetPixel(1, 1, 255, 0, 0, 0);
        var mesh = new WadMesh();

        for (int z = 1; z <= 2; z++)
        {
            int start = mesh.VertexPositions.Count;
            mesh.VertexPositions.AddRange([new(0, 0, z), new(1, 0, z), new(1, 1, z), new(0, 1, z)]);
            mesh.Polys.Add(new WadPolygon
            {
                Shape = WadPolygonShape.Quad,
                Index0 = start,
                Index1 = start + 1,
                Index2 = start + 2,
                Index3 = start + 3,
                Texture = new TextureArea
                {
                    Texture = new WadTexture(z == 1 ? image : ImageC.Red),
                    TexCoord1 = new Vector2(2, 0),
                    TexCoord2 = new Vector2(2, 2),
                    TexCoord3 = new Vector2(0, 2)
                }
            });
        }

        var picker = new WadMeshPicker();

        float Pick(float x, float y, bool bilinear = false)
        {
            float nearest = float.PositiveInfinity;
            var ray = new Ray(new Vector3(x, y, 0), Vector3.UnitZ);
            Assert.IsTrue(picker.TryPick(mesh, Matrix4x4.Identity, ray, ref nearest, true, bilinear));
            return nearest;
        }

        Assert.AreEqual(2.0f, Pick(0.25f, 0.25f));
        Assert.AreEqual(2.0f, Pick(0.75f, 0.75f));
        Assert.AreEqual(1.0f, Pick(0.8f, 0.3f));
        Assert.AreEqual(1.0f, Pick(0.25f, 0.25f, bilinear: true));
        Assert.AreEqual(1.0f, Pick(0.75f, 0.75f, bilinear: true));

        // Keep only the upper right texel opaque across the quad diagonal.
        image.SetPixel(0, 1, 255, 0, 0, 0);
        var mirror = Matrix4x4.CreateScale(-1.0f, 1.0f, 1.0f);

        foreach (float y in new[] { 0.1f, 0.3f })
        {
            var ray = new Ray(new Vector3(-0.8f, y, 0), Vector3.UnitZ);
            float nearest = float.PositiveInfinity;
            Assert.IsTrue(picker.TryPick(mesh, mirror, ray, ref nearest, hideTransparentFaces: true, cullBackfaces: true));
            Assert.AreEqual(1.0f, nearest);
        }
    }

    [TestMethod]
    public void DenseMeshPickingIncludesTheFourthCornerAndRefreshesAfterVertexEdits()
    {
        var mesh = new WadMesh();
        mesh.Polys.Add(new WadPolygon { Index0 = -1 });

        for (int i = 0; i < 257; i++)
        {
            var origin = new Vector3(i * 2.0f, 0.0f, 4.0f);
            int start = mesh.VertexPositions.Count;
            mesh.VertexPositions.AddRange([origin, origin + Vector3.UnitX, origin + Vector3.One, origin + Vector3.UnitY * 3.0f]);
            mesh.Polys.Add(new WadPolygon
            {
                Shape = WadPolygonShape.Quad,
                Index0 = start,
                Index1 = start + 1,
                Index2 = start + 2,
                Index3 = start + 3
            });
        }

        var picker = new WadMeshPicker();
        var transform = Matrix4x4.CreateScale(2.0f);
        var ray = new Ray(new Vector3(0.25f, 4.0f, 0.0f), Vector3.UnitZ);
        float nearest = 7.0f;
        Assert.IsFalse(picker.TryPick(mesh, transform, ray, ref nearest));
        Assert.AreEqual(7.0f, nearest);

        nearest = float.PositiveInfinity;
        Assert.IsTrue(picker.TryPick(mesh, transform, ray, ref nearest));
        Assert.AreEqual(8.0f, nearest, 0.0001f);

        // Hit the raised corner on the other side of the quad diagonal.
        var second = new Ray(new Vector3(1.5f, 2.0f, 0.0f), Vector3.UnitZ);
        nearest = float.PositiveInfinity;
        Assert.IsTrue(picker.TryPick(mesh, transform, second, ref nearest));
        Assert.AreEqual(8.5f, nearest, 0.0001f);

        for (int i = 0; i < 4; i++)
            mesh.VertexPositions[i] += Vector3.UnitZ * 10.0f;

        picker.Clear();
        nearest = float.PositiveInfinity;
        Assert.IsTrue(picker.TryPick(mesh, transform, ray, ref nearest));
        Assert.AreEqual(28.0f, nearest, 0.0001f);
    }

    [TestMethod]
    public void CachedFacePickingPreservesSourceOrderAndReadsMaterialChanges()
    {
        var mesh = new WadMesh();

        // The first and last triangles overlap, with their centers in opposite spatial partitions.
        for (int i = 0; i <= 256; i++)
        {
            float x = 1.0f - i / 128.0f;
            float y = i is 0 or 256 ? 0.0f : 4.0f;
            var corner = new Vector3(x - 2.0f, y, 0.0f);
            int start = mesh.VertexPositions.Count;
            mesh.VertexPositions.AddRange([corner, corner + Vector3.UnitX * 4.0f, corner + Vector3.UnitY * 4.0f]);
            mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = start, Index1 = start + 1, Index2 = start + 2 });
        }

        var picker = new WadMeshPicker();
        var front = new Ray(new Vector3(0.0f, 0.5f, 1.0f), -Vector3.UnitZ);
        var back = new Ray(new Vector3(0.0f, 0.5f, -1.0f), Vector3.UnitZ);
        Assert.AreEqual(0, picker.PickCachedFace(mesh, front));
        Assert.AreEqual(-1, picker.PickCachedFace(mesh, back));

        var face = mesh.Polys[256];
        face.Texture.DoubleSided = true;
        mesh.Polys[256] = face;
        Assert.AreEqual(256, picker.PickCachedFace(mesh, back));
        Assert.AreEqual(0, picker.PickCachedFace(mesh, front));

        float nearest = float.PositiveInfinity;
        Assert.IsTrue(picker.TryPick(mesh, Matrix4x4.Identity, back, ref nearest));
        Assert.AreEqual(1.0f, nearest);
    }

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

        foreach (var point in new[] { new Vector3(0.5f, 0.5f, 0), new Vector3(1.5f, 1.5f, 0) })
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
