using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace TombLib.Data.Tests.Wad.MeshEditing;

/// <summary>
/// The textures of the meshes of a wad as the mesh editor lists, finds and replaces them: the list holds each texture once with the loaded ones first, the search wraps
/// around the meshes, and a replacement reaches every mesh of the wad and is refused when the new picture is too small for the faces.
/// </summary>
[TestClass]
public sealed class MeshTexturesTests
{
    [TestMethod]
    public void TheListHoldsTheLoadedTexturesFirst_ThenThoseOfTheMesh_ThenThoseOfTheWad_EachOnce()
    {
        var (wad, staticTexture, skinTexture, frameTexture) = Wad();
        var loaded = WadFixture.GradientTexture(8, 8, seed: 3);
        var mesh = wad.Moveables.Values.Single().Skin;

        CollectionAssert.AreEqual(new Texture[] { loaded, skinTexture }, MeshTextures.Collect([loaded], mesh, null));
        CollectionAssert.AreEqual(new Texture[] { loaded, skinTexture, staticTexture, frameTexture }, MeshTextures.Collect([loaded], mesh, wad));
        CollectionAssert.AreEqual(new Texture[] { skinTexture, staticTexture, frameTexture }, MeshTextures.Collect([], null, wad), "Without a mesh the wad is listed alone.");
    }

    [TestMethod]
    public void TheSearchForATextureStartsAtTheGivenMesh_WrapsAround_AndSkipsMissingMeshes()
    {
        var texture = WadFixture.CheckerTexture(32, 32);
        var other = WadFixture.StripeTexture(32, 32);
        var first = WadFixture.Mesh("First", 4, texture, 1, WadMeshLightingType.VertexColors);
        var second = WadFixture.Mesh("Second", 4, other, 2, WadMeshLightingType.VertexColors);
        var third = WadFixture.Mesh("Third", 4, texture, 3, WadMeshLightingType.VertexColors);
        WadMesh?[] meshes = [first, null, second, third];
        var area = first.Polys[0].Texture.GetRect();

        Assert.AreEqual((3, 0), MeshTextures.FindFace(meshes, 1, texture, area));
        Assert.AreEqual((0, 0), MeshTextures.FindFace(meshes, 4, texture, area), "Past the last mesh the search starts again at the first.");
        Assert.IsNull(MeshTextures.FindFace(meshes, 0, WadFixture.GradientTexture(8, 8), area));
    }

    [TestMethod]
    public void AReplacementIsCheckedAgainstTheSizeOfTheNewPicture()
    {
        var (wad, staticTexture, _, frameTexture) = Wad();

        Assert.AreEqual(TextureReplacementCheck.Used, MeshTextures.CheckReplacement(wad, staticTexture, 32, 32));
        Assert.AreEqual(TextureReplacementCheck.TooSmall, MeshTextures.CheckReplacement(wad, staticTexture, 16, 32), "A face reaches to the right edge of the old picture.");
        Assert.AreEqual(TextureReplacementCheck.Unused, MeshTextures.CheckReplacement(wad, frameTexture, 1, 1), "Only the faces of meshes count.");
    }

    [TestMethod]
    public void AReplacementInTheWadReachesEveryMeshThatUsesTheTexture_AndNoOther()
    {
        var (wad, staticTexture, skinTexture, _) = Wad();
        var replacement = WadFixture.GradientTexture(32, 32, seed: 2);
        var moveable = wad.Moveables.Values.Single();
        moveable.Bones[0].Mesh = WadFixture.Mesh("Bone", 4, staticTexture, 4, WadMeshLightingType.VertexColors);

        MeshTextures.Replace(MeshTextures.FindUses(wad, staticTexture), replacement);

        Assert.IsTrue(wad.Statics.Values.Single().Mesh.Polys.All(face => ReferenceEquals(face.Texture.Texture, replacement)));
        Assert.IsTrue(moveable.Bones[0].Mesh.Polys.All(face => ReferenceEquals(face.Texture.Texture, replacement)));
        Assert.IsTrue(moveable.Skin.Polys.All(face => ReferenceEquals(face.Texture.Texture, skinTexture)));
    }

    [TestMethod]
    public void TheUsesOfATextureNameEachMeshOnce_AndTakeAReplacementBack()
    {
        var (wad, staticTexture, skinTexture, _) = Wad();
        var mesh = wad.Statics.Values.Single().Mesh;
        var face = mesh.Polys[1];
        face.Texture.Texture = skinTexture;
        mesh.Polys[1] = face;
        wad.Statics.Add(new WadStaticId(99), new WadStatic(new WadStaticId(99)) { Mesh = mesh });
        List<WadPolygon> before = [.. mesh.Polys];

        var uses = MeshTextures.FindUses(wad, staticTexture);

        Assert.AreSame(mesh, uses.Single().Mesh);
        CollectionAssert.DoesNotContain(uses[0].Faces, 1);
        Assert.AreEqual(mesh.Polys.Count - 1, uses[0].Faces.Length);

        // The replacement can be a texture that other faces have already.
        MeshTextures.Replace(uses, skinTexture);
        Assert.AreEqual(0, MeshTextures.FindUses(wad, staticTexture).Count);

        MeshTextures.Replace(uses, staticTexture);
        CollectionAssert.AreEqual(before.ConvertAll(static poly => poly.Texture.Texture), mesh.Polys.ConvertAll(static poly => poly.Texture.Texture));
    }

    // A wad with a static, a moveable with a skin and an animated texture set, each with a texture of its own.
    private static (Wad2 Wad, WadTexture Static, WadTexture Skin, WadTexture Frame) Wad()
    {
        var staticTexture = WadFixture.CheckerTexture(32, 32);
        var skinTexture = WadFixture.StripeTexture(32, 32);
        var frameTexture = WadFixture.GradientTexture(16, 16, seed: 1);
        var wad = new Wad2();

        wad.Statics.Add(new WadStaticId(1), WadFixture.Static(1, staticTexture, WadMeshLightingType.VertexColors));

        var moveable = WadFixture.BareMoveable(2, skinTexture);
        moveable.Skin = WadFixture.Mesh("Skin", 4, skinTexture, 5, WadMeshLightingType.VertexColors, skinned: true);
        wad.Moveables.Add(moveable.Id, moveable);

        wad.AnimatedTextureSets.Add(new AnimatedTextureSet
        {
            Frames = [new AnimatedTextureFrame { Texture = frameTexture, TexCoord1 = new Vector2(16, 0), TexCoord2 = new Vector2(16, 16), TexCoord3 = new Vector2(0, 16) }]
        });

        return (wad, staticTexture, skinTexture, frameTexture);
    }
}
