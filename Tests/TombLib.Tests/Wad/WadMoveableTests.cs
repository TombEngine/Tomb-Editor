using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class WadMoveableTests
{
    [TestMethod]
    public void ReplacingDummiesTracksBothTheAnimationAndTheSkin()
    {
        var actor = new WadMoveable(new WadMoveableId(1));
        var skin = new WadMoveable(new WadMoveableId(2));
        actor.Animations.Add(new WadAnimation());
        actor.Animations[0].KeyFrames.Add(new WadKeyFrame());

        for (int i = 0; i < 15; i++)
        {
            actor.Bones.Add(new WadBone { Mesh = new WadMesh() });
            skin.Bones.Add(new WadBone { Mesh = new WadMesh { VertexPositions = [new Vector3(i)] } });
        }

        actor.Bones[1].Mesh.VertexPositions.Add(Vector3.UnitX);
        var first = actor.ReplaceDummyMeshes(skin);
        Assert.AreEqual(Vector3.UnitX, first.Bones[1].Mesh.VertexPositions.Single());
        Assert.AreEqual(new Vector3(2), first.Bones[2].Mesh.VertexPositions.Single());

        actor.Animations[0].KeyFrames[0].Offset = Vector3.UnitZ;
        actor.Bones[2].Translation = Vector3.UnitY;
        actor.Version = DataVersion.GetNext();
        var edited = actor.ReplaceDummyMeshes(skin);
        Assert.AreEqual(Vector3.UnitZ, edited.Animations[0].KeyFrames[0].Offset);
        Assert.AreEqual(Vector3.UnitY, edited.Bones[2].Translation);
        Assert.AreEqual(Vector3.Zero, first.Animations[0].KeyFrames[0].Offset);

        skin.Bones[2].Mesh.VertexPositions[0] = Vector3.One;
        skin.Version = DataVersion.GetNext();
        var reskinned = actor.ReplaceDummyMeshes(skin);
        Assert.AreEqual(Vector3.One, reskinned.Bones[2].Mesh.VertexPositions.Single());
        Assert.AreEqual(new Vector3(2), edited.Bones[2].Mesh.VertexPositions.Single());
        Assert.AreSame(reskinned, actor.ReplaceDummyMeshes(skin));

        var replacement = skin.Clone();
        replacement.Version = skin.Version;
        replacement.Bones[2].Mesh.VertexPositions[0] = Vector3.UnitY;
        Assert.AreEqual(Vector3.UnitY, actor.ReplaceDummyMeshes(replacement).Bones[2].Mesh.VertexPositions.Single());
    }
}
