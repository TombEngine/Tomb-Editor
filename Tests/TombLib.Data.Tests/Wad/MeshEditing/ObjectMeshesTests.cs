using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace TombLib.Data.Tests.Wad.MeshEditing;

/// <summary>A mesh put into its place in an object of a wad: the mesh of a bone, the skin, or the mesh of a static, with a new version, and only a new instance counts as a replacement.</summary>
[TestClass]
public sealed class ObjectMeshesTests
{
    [TestMethod]
    public void AMeshGoesToItsBone_ToTheSkinPastTheLastBone_OrToTheStatic()
    {
        var wad = WadFixture.Create();
        var texture = WadFixture.CheckerTexture(32, 32);
        var moveable = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];
        var staticMesh = wad.Statics[new WadStaticId(WadFixture.StaticIds[0])];
        var bone = WadFixture.Mesh("Bone", 4, texture, 1, WadMeshLightingType.VertexColors);
        var skin = WadFixture.Mesh("Skin", 4, texture, 2, WadMeshLightingType.VertexColors);
        var other = WadFixture.Mesh("Static", 4, texture, 3, WadMeshLightingType.VertexColors);
        DataVersion version = moveable.Version;

        Assert.AreEqual(true, ObjectMeshes.Put(wad, moveable.Id, 1, bone));
        Assert.AreEqual(true, ObjectMeshes.Put(wad, moveable.Id, moveable.Bones.Count, skin));
        Assert.AreEqual(true, ObjectMeshes.Put(wad, staticMesh.Id, 0, other));

        Assert.AreSame(bone, moveable.Bones[1].Mesh);
        Assert.AreSame(bone, moveable.Meshes[1]);
        Assert.AreSame(skin, moveable.Skin);
        Assert.AreSame(other, staticMesh.Mesh);
        Assert.AreNotEqual(version, moveable.Version, "The views draw the moveable again.");
    }

    [TestMethod]
    public void TheMeshThatIsAlreadyInItsPlaceIsNoReplacement()
    {
        var wad = WadFixture.Create();
        var staticMesh = wad.Statics[new WadStaticId(WadFixture.StaticIds[0])];

        Assert.AreEqual(false, ObjectMeshes.Put(wad, staticMesh.Id, 0, staticMesh.Mesh));
    }

    [TestMethod]
    public void AnObjectThatTheWadDoesNotHaveIsLeftAlone()
    {
        var wad = WadFixture.Create();
        var mesh = WadFixture.Mesh("Mesh", 4, WadFixture.CheckerTexture(32, 32), 1, WadMeshLightingType.VertexColors);

        Assert.IsNull(ObjectMeshes.Put(wad, new WadStaticId(99), 0, mesh));
        Assert.IsFalse(wad.Statics.ContainsKey(new WadStaticId(99)));
    }
}
