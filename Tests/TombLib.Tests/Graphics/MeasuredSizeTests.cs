#nullable enable

using System;
using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;

namespace TombLib.Tests.Graphics;

/// <summary>
/// The size of an object that the commands of the agents answer: of the mesh of a static with its scale, and of a moveable as it stands, not of its loose bones. The sizes of the objects of the
/// wad that comes with the editor are those that the level-building guide names.
/// </summary>
[TestClass]
public class MeasuredSizeTests
{
    private const uint LaraSkin = 12;
    private const uint Quad = 53;
    private const uint Jeep = 63;

    private static readonly Lazy<Wad2> s_wad = new(static () => Wad2Loader.LoadFromFile(
        Path.Combine(RepositoryLocator.FindRoot(), "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2"), false));

    [TestMethod]
    public void TheSizeOfAStaticIsThatOfItsMesh_WithTheScaleItIsPlacedWith()
    {
        var table = new WadStatic(new WadStaticId(1)) { Mesh = new WadMesh() };

        Assert.IsNull(MeasuredSize.OfMeshes(table), "A mesh without a vertex has no size.");

        table.Mesh.VertexPositions.AddRange([new Vector3(-300.0f, 0.0f, 100.0f), new Vector3(300.0f, 381.0f, 100.4f)]);

        Assert.AreEqual(new MeasuredSize(600, 381, 0, 0.5f), MeasuredSize.OfMeshes(table));
        Assert.AreEqual(new MeasuredSize(1200, 762, 1, 1.0f), MeasuredSize.OfMeshes(table, 2.0f));
    }

    [TestMethod]
    public void AMoveableIsMeasuredAsItStands()
    {
        Assert.AreEqual(new MeasuredSize(599, 528, 959, 0.69f), Measure(Quad));
        Assert.AreEqual(new MeasuredSize(599, 715, 1283, 0.94f), Measure(Jeep));
        Assert.AreEqual(798.0f, Measure(LaraSkin).Y, "Lara stands in the first key frame of her skin.");
    }

    [TestMethod]
    public void LaraIsMeasuredAsSheStandsStill_NotAsSheRunsInHerFirstAnimation()
    {
        var lara = new WadMoveable(WadMoveableId.Lara);
        var mesh = new WadMesh();

        mesh.VertexPositions.AddRange([new Vector3(-100.0f, 0.0f, -50.0f), new Vector3(100.0f, 762.0f, 50.0f)]);
        lara.Bones.Add(new WadBone { Name = "Hips", Mesh = mesh });
        lara.Animations.Add(Pose(1, 90.0f));
        lara.Animations.Add(Pose(2, 0.0f));

        Assert.AreEqual(new MeasuredSize(200, 762, 100, 1.0f), MeasuredSize.OfMeshes(lara));

        // Any other moveable stands as its first key frame has it.
        var other = new WadMoveable(new WadMoveableId(Quad));

        other.Bones.AddRange(lara.Bones);
        other.Animations.AddRange(lara.Animations);

        Assert.AreEqual(100.0f, MeasuredSize.OfMeshes(other)!.Y, 2.0f);
    }

    private static WadAnimation Pose(ushort state, float tilt)
    {
        var frame = new WadKeyFrame();

        frame.Angles.Add(new WadKeyFrameRotation { Rotations = new Vector3(tilt, 0.0f, 0.0f) });

        return new WadAnimation { StateId = state, KeyFrames = { frame } };
    }

    private static MeasuredSize Measure(uint moveable)
        => MeasuredSize.OfMeshes(s_wad.Value.Moveables[new WadMoveableId(moveable)]) ?? throw new AssertFailedException("The moveable has meshes.");
}
