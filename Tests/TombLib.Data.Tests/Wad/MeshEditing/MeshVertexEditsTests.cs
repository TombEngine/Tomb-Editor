using System.Numerics;
using TestSupport;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace TombLib.Data.Tests.Wad.MeshEditing;

/// <summary>
/// The edits of the per-vertex data of a mesh: a remap or an automatic fit reorders the vertices and leaves the shape of the mesh as it was, a conversion of shades gives dark
/// vertices movement and bright ones glow, and a weight given to every vertex is a weight of each vertex's own.
/// </summary>
[TestClass]
public sealed class MeshVertexEditsTests
{
    [TestMethod]
    public void ARemapSwapsTwoVertices_AndEveryFaceKeepsItsCorners()
    {
        var mesh = WadFixture.Mesh("Remap", 6, WadFixture.CheckerTexture(32, 32), 3, WadMeshLightingType.VertexColors);
        var corners = Corners(mesh);

        int changed = MeshVertexEdits.Remap(mesh, 0, 5);

        Assert.AreEqual(2, changed, "The two quads use vertex 0; no face uses vertex 5.");
        CollectionAssert.AreEqual(corners, Corners(mesh), "Every face has the same corners in the same order.");
        Assert.AreEqual(5, mesh.Polys[0].Index0);
    }

    [TestMethod]
    public void ARemapPastTheLastVertexChangesNothing()
    {
        var mesh = WadFixture.Mesh("Remap", 6, WadFixture.CheckerTexture(32, 32), 3, WadMeshLightingType.VertexColors);
        var positions = mesh.VertexPositions.ToArray();
        var faces = mesh.Polys.ToArray();

        Assert.AreEqual(0, MeshVertexEdits.Remap(mesh, 0, 6));
        CollectionAssert.AreEqual(positions, mesh.VertexPositions);
        CollectionAssert.AreEqual(faces, mesh.Polys);
    }

    [TestMethod]
    public void AnAutomaticFitMovesTheOpenEdgesUnderTheLimit_AndKeepsTheShapeOfTheMesh()
    {
        // A quad and a triangle that share an edge, with every corner past the limit.
        var mesh = new WadMesh();

        for (int i = 0; i < 10; i++)
            mesh.VertexPositions.Add(new Vector3(i * 64, i % 2 * 128, 0));

        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = 6, Index1 = 7, Index2 = 8, Index3 = 9 });
        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 8, Index1 = 7, Index2 = 5, Index3 = 5 });
        var corners = Corners(mesh);

        int next = MeshVertexEdits.AutoFit(mesh, 4);

        Assert.IsTrue(next > 0, "Vertices past the limit were moved.");
        CollectionAssert.AreEqual(corners, Corners(mesh), "A fit only reorders the vertices.");
        Assert.IsTrue(mesh.Polys.All(face => Math.Max(Math.Max(face.Index0, face.Index1), face.Index2) <= 4 && (face.IsTriangle || face.Index3 <= 4)), "Every corner is at or under the limit.");
    }

    [TestMethod]
    public void AnAutomaticFitOfAMeshWhoseOpenEdgesAreUnderTheLimitChangesNothing()
    {
        var mesh = WadFixture.Mesh("Fit", 6, WadFixture.CheckerTexture(32, 32), 3, WadMeshLightingType.VertexColors);
        var faces = mesh.Polys.ToArray();

        Assert.AreEqual(0, MeshVertexEdits.AutoFit(mesh, 32));
        CollectionAssert.AreEqual(faces, mesh.Polys);
    }

    [TestMethod]
    public void ConvertingShadesGivesDarkVerticesMovementAndBrightOnesGlow_AndDropsTheShades()
    {
        var mesh = new WadMesh
        {
            VertexPositions = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            VertexColors = [new Vector3(0.25f), new Vector3(0.75f), Vector3.One]
        };

        MeshVertexEdits.ConvertShadesToEffects(mesh);

        Assert.AreEqual(0, mesh.VertexColors.Count, "The shades are gone.");
        Assert.AreEqual(3, mesh.VertexAttributes.Count);
        Assert.IsTrue(mesh.VertexAttributes[0].Move > 0 && mesh.VertexAttributes[0].Glow == 0, "A dark vertex moves.");
        Assert.IsTrue(mesh.VertexAttributes[1].Glow > 0 && mesh.VertexAttributes[1].Move == 0, "A bright vertex glows.");
        Assert.AreEqual(new VertexAttributes(), mesh.VertexAttributes[2], "A white vertex does neither.");
    }

    [TestMethod]
    public void ConvertingAMeshWithoutShadesGivesEveryVertexEffectsThatDoNothing()
    {
        var mesh = new WadMesh { VertexPositions = [Vector3.Zero, Vector3.UnitX] };

        MeshVertexEdits.ConvertShadesToEffects(mesh);

        CollectionAssert.AreEqual(new[] { new VertexAttributes(), new VertexAttributes() }, mesh.VertexAttributes);
    }

    [TestMethod]
    public void AWeightGivenToEveryVertexIsAWeightOfEachVertexsOwn()
    {
        var mesh = new WadMesh { VertexPositions = [Vector3.Zero, Vector3.UnitX], VertexWeights = [new VertexWeight(), new VertexWeight()] };
        var weight = new MeshVertexWeight(3, 0.75f, 4, 0.25f, 0, 0.0f, 0, 0.0f);

        MeshVertexEdits.SetAllWeights(mesh, weight);
        mesh.VertexWeights[0].Index[0] = 9;

        Assert.AreEqual(weight, MeshVertexWeight.From(mesh.VertexWeights[1]), "Editing the weight of one vertex leaves the other.");
        Assert.AreEqual(weight with { Bone0 = 9 }, MeshVertexWeight.From(mesh.VertexWeights[0]));
    }

    // The positions of the corners of every face, in the order of the face.
    private static List<Vector3> Corners(WadMesh mesh)
    {
        var corners = new List<Vector3>();

        foreach (var face in mesh.Polys)
        {
            corners.Add(mesh.VertexPositions[face.Index0]);
            corners.Add(mesh.VertexPositions[face.Index1]);
            corners.Add(mesh.VertexPositions[face.Index2]);

            if (!face.IsTriangle)
                corners.Add(mesh.VertexPositions[face.Index3]);
        }

        return corners;
    }
}
