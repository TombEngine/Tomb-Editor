using System.Numerics;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>The normals that a mesh calculates from its faces.</summary>
[TestClass]
public sealed class WadMeshNormalsTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AFaceWithoutAnAreaSpoilsNoNormal_AndAVertexWithoutAFaceGetsNone(bool weighted)
    {
        var mesh = new WadMesh
        {
            VertexPositions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitX * 2, Vector3.One],
            Polys =
            [
                new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 0, Index1 = 1, Index2 = 2 },
                new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 0, Index1 = 1, Index2 = 3 }
            ]
        };

        mesh.CalculateNormals(weighted);

        CollectionAssert.AreEqual(new[] { Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ, Vector3.Zero, Vector3.Zero }, mesh.VertexNormals);
    }
}
