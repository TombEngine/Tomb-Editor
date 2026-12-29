using System.Globalization;
using System.Linq;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;

namespace TombLib.Data.Tests.Wad.SkeletonEditing;

/// <summary>The weights of a mesh name the same bones after the list of the bones changed, and the mesh that others hold stays as it is.</summary>
[TestClass]
public sealed class BoneWeightsTests
{
    [TestMethod]
    public void TheWeightsOfTheBonesBehindANewOneMoveUp()
        => AssertWeights(BoneWeights.Insert(Mesh("0:0.5 1:0.5", "2:1"), 1), "0:0.5 2:0.5", "3:1");

    [TestMethod]
    public void TheWeightsOfTwoSwappedBonesChangePlaces()
        => AssertWeights(BoneWeights.Swap(Mesh("0:0.25 1:0.75", "2:1", "3:1"), 1, 2), "0:0.25 2:0.75", "1:1", "3:1");

    [TestMethod]
    public void TheWeightOfARemovedBoneGoesToItsParent()
        => AssertWeights(BoneWeights.Remove(Mesh("2:1", "3:0.5 2:0.5", "1:1"), 2, 0), "0:1", "2:0.5 0:0.5", "1:1");

    [TestMethod]
    public void AParentThatMovesTheVertexAlreadyGetsBothStrengthsInOneSlot()
        => AssertWeights(BoneWeights.Remove(Mesh("0:0.25 2:0.5 3:0.25", "2:0.5 0:0.5"), 2, 0), "0:0.75 0:0 2:0.25", "0:1");

    [TestMethod]
    public void TheWeightOfARemovedRootGoesToTheNewOne()
        => AssertWeights(BoneWeights.Remove(Mesh("0:1", "0:0.5 1:0.5", "2:1"), 0, null), "0:1", "0:1", "1:1");

    [TestMethod]
    public void ANumberThatNoBoneHasStaysPastTheLastOne()
    {
        // A chain of three bones.
        AssertWeights(BoneWeights.Insert(Mesh("3:1", "-1:1"), 3), "4:1", "-1:1");
        AssertWeights(BoneWeights.Remove(Mesh("3:1", "-1:1"), 2, 1), "2:1", "-1:1");
    }

    [TestMethod]
    public void AMeshWithOtherWeightsIsACopy()
    {
        var mesh = Mesh("0:0.5 1:0.5");
        var changed = BoneWeights.Insert(mesh, 1);

        Assert.AreNotSame(mesh, changed);
        Assert.AreEqual(mesh.Name, changed.Name);
        CollectionAssert.AreEqual(mesh.VertexPositions, changed.VertexPositions);
        AssertWeights(mesh, "0:0.5 1:0.5");
    }

    [TestMethod]
    public void AMeshThatNamesNoMovedBoneComesBackItself()
    {
        var mesh = Mesh("0:0.5 1:0.5");
        var bare = new WadMesh { VertexPositions = [Vector3.Zero] };

        Assert.AreSame(mesh, BoneWeights.Insert(mesh, 2));
        Assert.AreSame(mesh, BoneWeights.Swap(mesh, 2, 3));
        Assert.AreSame(bare, BoneWeights.Remove(bare, 0, null));
    }

    // Each text holds the bones and the strengths of a vertex.
    private static WadMesh Mesh(params string[] vertices)
        => new() { Name = "Mesh", VertexPositions = [.. vertices.Select(static _ => Vector3.One)], VertexWeights = [.. vertices.Select(Parse)] };

    private static VertexWeight Parse(string text)
    {
        var weight = new VertexWeight();
        string[] slots = text.Split(' ');

        for (int i = 0; i < slots.Length; i++)
        {
            string[] slot = slots[i].Split(':');
            weight.Index[i] = int.Parse(slot[0]);
            weight.Weight[i] = float.Parse(slot[1], CultureInfo.InvariantCulture);
        }

        return weight;
    }

    private static void AssertWeights(WadMesh mesh, params string[] expected)
        => CollectionAssert.AreEqual(expected.Select(Parse).ToArray(), mesh.VertexWeights);
}
