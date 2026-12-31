using System.Numerics;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace TombLib.Data.Tests.Wad.MeshEditing;

/// <summary>The edits of the faces of a mesh: a face takes a texture, a mirror or a turn, and writes only the attributes that are applied.</summary>
[TestClass]
public sealed class MeshFaceEditsTests
{
    private static readonly FaceAttributes s_attributes = new(ApplySheen: true, ShineStrength: 40, ApplyBlend: true, BlendMode: BlendMode.Subtract, DoubleSided: true);

    [TestMethod]
    public void AnAssignedTextureFitsATriangleOnItsFirstThreeCorners_AndTheAttributesAreWritten()
    {
        var mesh = Mesh(out var texture);
        var area = Area(texture, new Vector2(0, 0), new Vector2(8, 0), new Vector2(8, 8), new Vector2(0, 8));

        var triangle = MeshFaceEdits.Paint(mesh.Polys[1], s_attributes, FaceTextureEdit.Assign, area);
        var quad = MeshFaceEdits.Paint(mesh.Polys[0], s_attributes, FaceTextureEdit.Assign, area);

        Assert.AreEqual(area.TexCoord2, triangle.Texture.TexCoord3);
        Assert.AreEqual(area.TexCoord3, quad.Texture.TexCoord3);
        Assert.AreEqual((byte)40, quad.ShineStrength);
        Assert.AreEqual(BlendMode.Subtract, quad.Texture.BlendMode);
        Assert.IsTrue(quad.Texture.DoubleSided);
    }

    [TestMethod]
    public void AttributesThatAreNotAppliedStayAsTheFaceHadThem()
    {
        var mesh = Mesh(out _);
        var face = mesh.Polys[2];

        var painted = MeshFaceEdits.Paint(face, s_attributes with { ApplySheen = false, ApplyBlend = false }, FaceTextureEdit.Keep, default);

        Assert.AreEqual(face, painted);
    }

    [TestMethod]
    public void ATurnMovesTheCornersOfTheFace_AndAMirrorFlipsItsTexture()
    {
        var mesh = Mesh(out _);
        var face = mesh.Polys[0];
        var attributes = s_attributes with { ApplySheen = false, ApplyBlend = false };

        var turned = MeshFaceEdits.Paint(face, attributes, FaceTextureEdit.Rotate, default);
        var mirrored = MeshFaceEdits.Paint(face, attributes, FaceTextureEdit.Mirror, default);

        Assert.AreEqual((face.Index3, face.Index0, face.Index1, face.Index2), (turned.Index0, turned.Index1, turned.Index2, turned.Index3));
        Assert.AreEqual(face.Texture, turned.Texture);
        Assert.AreEqual((face.Index0, face.Index1, face.Index2, face.Index3), (mirrored.Index0, mirrored.Index1, mirrored.Index2, mirrored.Index3));
        Assert.AreNotEqual(face.Texture, mirrored.Texture);
    }

    [TestMethod]
    public void PaintingEveryFaceKeepsTheirTexturesWhenNoneIsGiven()
    {
        var mesh = Mesh(out _);
        var textures = mesh.Polys.Select(face => face.Texture.TexCoords).ToList();

        MeshFaceEdits.PaintAll(mesh, s_attributes, null);

        CollectionAssert.AreEqual(textures.SelectMany(corners => corners).ToList(), mesh.Polys.SelectMany(face => face.Texture.TexCoords).ToList());
        Assert.IsTrue(mesh.Polys.All(face => face.ShineStrength == 40 && face.Texture.BlendMode == BlendMode.Subtract && face.Texture.DoubleSided));
    }

    private static WadMesh Mesh(out WadTexture texture)
    {
        texture = WadFixture.CheckerTexture(32, 32);
        return WadFixture.Mesh("Faces", 6, texture, 3, WadMeshLightingType.VertexColors);
    }

    private static TextureArea Area(WadTexture texture, Vector2 first, Vector2 second, Vector2 third, Vector2 fourth)
        => new() { Texture = texture, TexCoord0 = first, TexCoord1 = second, TexCoord2 = third, TexCoord3 = fourth };
}
