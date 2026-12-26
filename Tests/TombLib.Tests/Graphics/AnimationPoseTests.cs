using System.Numerics;
using TombLib.Graphics;
using TombLib.Wad;

namespace TombLib.Tests.Graphics;

[TestClass]
public class AnimationPoseTests
{
    [TestMethod]
    public void SharedMeshesHaveDistinctSelectionAndInterpolatedCollisionBounds()
    {
        var mesh = new WadMesh();
        mesh.VertexPositions.AddRange([Vector3.Zero, new Vector3(2, 4, 6)]);
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Name = "Root", Mesh = mesh });
        moveable.Bones.Add(new WadBone
        {
            Name = "Child",
            Mesh = mesh,
            Translation = new Vector3(100, 0, 0),
            OpCode = WadLinkOpcode.NotUseStack
        });

        var pose = new AnimationPose(moveable);
        var child = pose.Meshes.IndexOf(pose.Meshes[1]);
        var first = Frame(0.0f);
        var last = Frame(40.0f);
        pose.BuildAnimationPose(first, last, 0.25f);

        var bounds = first.CalculateBoundingBox(pose, pose, [child]);
        Assert.AreEqual(new Vector3(110, 4, 0), bounds.Minimum);
        Assert.AreEqual(new Vector3(112, 0, 6), bounds.Maximum);
    }

    private static KeyFrame Frame(float offset) => new()
    {
        TranslationsMatrices = [Matrix4x4.CreateTranslation(offset, 0, 0)],
        Quaternions = [Quaternion.Identity, Quaternion.Identity]
    };
}
