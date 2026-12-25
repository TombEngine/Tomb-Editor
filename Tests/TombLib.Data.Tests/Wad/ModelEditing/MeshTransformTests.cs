#nullable enable

using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;

namespace TombLib.Data.Tests.Wad.ModelEditing;

/// <summary>The scale, the turn and the move of a mesh, and the rules for its factors.</summary>
[TestClass]
public class MeshTransformTests
{
    [TestMethod]
    public void DifferentFactorsKeepANormalUprightOnItsSurface()
    {
        // A roof that rises from the left to the right, turned by a quarter afterwards.
        var mesh = new WadMesh
        {
            VertexPositions = [new(0, 0, 0), new(100, 100, 0), new(0, 0, 100)],
            VertexNormals = [Vector3.Normalize(new Vector3(-1, 1, 0)), new Vector3(-2, 2, 0), Vector3.Zero]
        };

        new MeshTransform(new Vector3(4, 1, 2), new Vector3(0, MathF.PI / 2.0f, 0), new Vector3(0, 10, 0)).Apply(mesh);

        AssertNear(new Vector3(0, 110, -400), mesh.VertexPositions[1]);
        AssertNear(new Vector3(200, 10, 0), mesh.VertexPositions[2]);

        for (int i = 0; i < 2; i++)
        {
            Assert.AreEqual(0.0f, Vector3.Dot(mesh.VertexNormals[i], mesh.VertexPositions[1] - mesh.VertexPositions[0]), 0.001f);
            Assert.AreEqual(0.0f, Vector3.Dot(mesh.VertexNormals[i], mesh.VertexPositions[2] - mesh.VertexPositions[0]), 0.001f);
            Assert.IsTrue(mesh.VertexNormals[i].Y > 0.0f, "The normal stays on its side.");
        }

        Assert.AreEqual(1.0f, mesh.VertexNormals[0].Length(), 0.0001f);
        Assert.AreEqual(MathF.Sqrt(8.0f), mesh.VertexNormals[1].Length(), 0.0001f, "A normal keeps the length that it had.");
        Assert.AreEqual(Vector3.Zero, mesh.VertexNormals[2]);
        Assert.AreEqual(mesh.CalculateBoundingBox(), mesh.BoundingBox);
    }

    [TestMethod]
    public void ACalculatedSphereIsCalculatedAgain_AndASetOneGetsTheMeanFactor()
    {
        var calculated = CreateBox();
        calculated.BoundingSphere = calculated.CalculateBoundingSphere();
        var set = CreateBox();
        set.BoundingSphere = new BoundingSphere(new Vector3(10, 20, 30), 500.0f);
        var transform = new MeshTransform(new Vector3(8, 1, 1), Vector3.Zero, Vector3.Zero);

        transform.Apply(calculated);
        transform.Apply(set);

        Assert.AreEqual(calculated.CalculateBoundingSphere(), calculated.BoundingSphere);
        Assert.AreEqual(new Vector3(80, 20, 30), set.BoundingSphere.Center);
        Assert.AreEqual(1000.0f, set.BoundingSphere.Radius, 0.001f);
    }

    [TestMethod]
    public void NoTransformLeavesEveryByte()
    {
        var mesh = CreateBox();
        mesh.BoundingBox = new BoundingBox(Vector3.One, Vector3.Zero);
        byte[] before = mesh.ToByteArray();

        new MeshTransform(Vector3.One, Vector3.Zero, Vector3.Zero).Apply(mesh);

        CollectionAssert.AreEqual(before, mesh.ToByteArray());
        Assert.AreEqual(new BoundingBox(Vector3.One, Vector3.Zero), mesh.BoundingBox);
    }

    [TestMethod]
    public void AFactorChangesAlone_OrTakesTheOthersAlongWithinTheLimits()
    {
        Assert.AreEqual(new Vector3(1, 3, 1), ScaleFactors.With(Vector3.One, 1, 3, false, 0.5f, 8));
        Assert.AreEqual(new Vector3(3), ScaleFactors.With(Vector3.One, 1, 3, true, 0.5f, 8));
        Assert.AreEqual(new Vector3(8), ScaleFactors.With(Vector3.One, 1, 30, true, 0.5f, 8));
        Assert.AreEqual(new Vector3(2, 0.5f, 2), ScaleFactors.With(new Vector3(2), 1, 0.01f, false, 0.5f, 8));

        Assert.AreEqual(new Vector3(2, 4, 6), ScaleFactors.With(new Vector3(1, 2, 3), 0, 2, true, 0.5f, 8));
        Assert.AreEqual(new Vector3(2, 4, 8), ScaleFactors.With(new Vector3(1, 2, 4), 0, 100, true, 0.5f, 8), "The first factor at a limit stops the others too.");
        Assert.AreEqual(new Vector3(0.5f, 1, 2), ScaleFactors.With(new Vector3(1, 2, 4), 2, 0.001f, true, 0.5f, 8));
    }

    private static WadMesh CreateBox()
        => new() { VertexPositions = [new(-10, 0, -30), new(10, 20, 30)], VertexNormals = [Vector3.UnitX, Vector3.UnitY] };

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.AreEqual(0.0f, Vector3.Distance(expected, actual), 0.001f, expected + " is not " + actual);
}
