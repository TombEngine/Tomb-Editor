using System.Numerics;
using TombLib;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The meshes that are made from the data of extensions.
/// </summary>
[TestClass]
public sealed class WadMeshWriterTests
{
    private const int PageSize = 256;

    private readonly WadTexture _texture = CreateTexture(32, 16);

    [TestMethod]
    public void AMeshThatIsReadAndMadeAgain_IsTheSame()
    {
        WadMesh mesh = CreateMesh();
        WadMesh same = CreateWriter().Create(WadModelReader.ReadMesh(mesh));

        Assert.IsTrue(same.HasSameContent(mesh));
        CollectionAssert.AreEqual(mesh.Polys.ConvertAll(static polygon => polygon.Texture.ParentArea), same.Polys.ConvertAll(static polygon => polygon.Texture.ParentArea));
        CollectionAssert.AreEqual(mesh.VertexWeights, same.VertexWeights);
        CollectionAssert.AreEqual(mesh.VertexAttributes, same.VertexAttributes);
    }

    [TestMethod]
    public void ANormalThatIsNoNumber_IsReadAsZero()
    {
        WadMesh mesh = CreateMesh();
        mesh.VertexNormals[0] = new Vector3(float.NaN, 0, 1);
        mesh.VertexNormals[1] = new Vector3(0, float.PositiveInfinity, 0);

        WadMesh made = CreateWriter().Create(WadModelReader.ReadMesh(mesh));

        Assert.AreEqual((Vector3.Zero, Vector3.Zero, mesh.VertexNormals[2]), (made.VertexNormals[0], made.VertexNormals[1], made.VertexNormals[2]));
    }

    [TestMethod]
    public void WhatIsMissing_IsAsAfterAnImport()
    {
        var picture = new ExtensionPicture(2, 1, new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 });
        var texture = new MeshTexture(picture, new Vector2(-4, 0), new Vector2(2, 0), new Vector2(2, 1), new Vector2(9, 9));
        MeshCorner[] corners = [new(new Vector3(0, 0, 0)), new(new Vector3(0, 0, 256)), new(new Vector3(256, 0, 0))];
        var data = new ExtensionMesh(corners, [new MeshFace(0, 1, 2, null) { Texture = texture, Shine = 99 }, new MeshFace(2, 1, 0, null)]);

        WadMesh mesh = CreateWriter().Create(data);
        TextureArea area = mesh.Polys[0].Texture;

        Assert.AreEqual(3, mesh.VertexNormals.Count);
        Assert.AreEqual(0, mesh.VertexColors.Count);
        Assert.AreEqual(0, mesh.VertexWeights.Count);
        Assert.AreEqual(0, mesh.VertexAttributes.Count);
        Assert.AreEqual(WadMeshLightingType.Normals, mesh.LightingType);
        Assert.AreEqual(new Vector3(256, 0, 256), mesh.BoundingBox.Maximum);
        Assert.AreEqual(63, mesh.Polys[0].ShineStrength);
        Assert.AreEqual((Vector2.Zero, area.TexCoord2), (area.TexCoord0, area.TexCoord3), "What a face shows ends at the edge of its picture.");
        Assert.AreEqual(area.Texture.Image.GetRect(), area.ParentArea);
        Assert.AreEqual(new ColorC(10, 20, 30, 255), area.Texture.Image.GetPixel(0, 0));
        Assert.AreSame(_texture, mesh.Polys[1].Texture.Texture, "A face without a texture gets one of the wad.");
    }

    [TestMethod]
    public void ACornerKeepsItsFourStrongestBones()
    {
        BoneWeight[] bones = [new(0, 0.4f), new(1, 0.001f), new(2, 0.3f), new(3, 0.1f), new(4, 0.2f), new(5, 0.05f)];
        var corner = new MeshCorner(Vector3.Zero) { Weights = bones };

        VertexWeight weight = CreateWriter().Create(new ExtensionMesh([corner], [])).VertexWeights[0];

        CollectionAssert.AreEqual(new[] { 0, 2, 3, 4 }, weight.Index);
        Assert.AreEqual(1.0f, weight.Weight.Sum(), 0.0001f);
        Assert.AreEqual(0.4f, weight.Weight[0], 0.0001f);
    }

    [TestMethod]
    public void EqualPictures_AreOneTexture()
    {
        ExtensionPicture picture = WadModelReader.ReadPicture(_texture.Image);
        ExtensionPicture copy = WadModelReader.ReadPicture(_texture.Image);
        ExtensionPicture other = WadModelReader.ReadPicture(CreateTexture(8, 8).Image);
        var corner = new MeshCorner(Vector3.Zero);

        WadMesh mesh = CreateWriter().Create(new ExtensionMesh([corner], [CreateFace(picture), CreateFace(copy), CreateFace(other), CreateFace(other)]));

        Assert.AreSame(_texture, mesh.Polys[0].Texture.Texture);
        Assert.AreSame(_texture, mesh.Polys[1].Texture.Texture);
        Assert.AreSame(mesh.Polys[2].Texture.Texture, mesh.Polys[3].Texture.Texture);
        Assert.AreNotSame(_texture, mesh.Polys[2].Texture.Texture);

        static MeshFace CreateFace(ExtensionPicture picture)
            => new(0, 0, 0, null) { Texture = new MeshTexture(picture, Vector2.Zero, Vector2.One, Vector2.One, Vector2.One) };
    }

    [TestMethod]
    public void AMeshThatAWadCannotHold_IsRefusedWithTheReason()
    {
        ExtensionMesh mesh = WadModelReader.ReadMesh(CreateMesh());
        MeshCorner first = mesh.Corners[0];
        MeshTexture texture = mesh.Faces[0].Texture!;

        AssertRefused("The face 0 has a corner", mesh with { Faces = [new MeshFace(0, 1, 4, null)] });
        AssertRefused("The face 0 has a corner", mesh with { Faces = [new MeshFace(0, -1, 2, null)] });
        AssertRefused("A place", WithCorner(first with { Position = new Vector3(0, float.NaN, 0) }));
        AssertRefused("Only some of the corners have a direction", WithCorner(first with { Normal = null }));
        AssertRefused("Only some of the corners have a color", WithCorner(first with { Color = null }));
        AssertRefused("Only some of the corners have bones", WithCorner(first with { Weights = null }));
        AssertRefused("A corner has a bone", WithCorner(first with { Weights = [new BoneWeight(-1, 1.0f)] }));
        AssertRefused("The sphere", mesh with { Sphere = new MeshSphere(Vector3.Zero, float.NaN) });
        AssertRefused("The face 0 has the blend mode \"Glitter\"", WithTexture(texture with { Blend = "Glitter" }));
        AssertRefused("The face 0 has the blend mode \"2\"", WithTexture(texture with { Blend = "2" }));
        AssertRefused("The face 0 has a place", WithTexture(texture with { Corner2 = new Vector2(float.PositiveInfinity, 0) }));

        ExtensionMesh WithCorner(MeshCorner corner)
            => mesh with { Corners = [corner, .. mesh.Corners.Skip(1)] };

        ExtensionMesh WithTexture(MeshTexture texture)
            => mesh with { Faces = [mesh.Faces[0] with { Texture = texture }] };

        void AssertRefused(string reason, ExtensionMesh data)
            => StringAssert.StartsWith(Assert.ThrowsException<ArgumentException>(() => CreateWriter().Create(data)).Message, reason);
    }

    private WadMeshWriter CreateWriter()
        => new(new TextureArea { Texture = _texture, TexCoord1 = Vector2.One }, PageSize, [_texture]);

    private WadMesh CreateMesh()
    {
        var mesh = new WadMesh { Name = "Box", Hidden = true, LightingType = WadMeshLightingType.VertexColors, BoundingSphere = new BoundingSphere(new Vector3(1, 2, 3), 77) };

        for (int i = 0; i < 4; i++)
        {
            var weight = new VertexWeight();

            (weight.Index[0], weight.Weight[0]) = (i, 0.7f);
            (weight.Index[1], weight.Weight[1]) = (i + 1, 0.3f);

            mesh.VertexPositions.Add(new Vector3(i * 32, i % 2 * 1.2345f, -i));
            mesh.VertexNormals.Add(Vector3.Normalize(new Vector3(i, 1, 2)));
            mesh.VertexColors.Add(new Vector3(i / 7.0f, 0.5f, 1.5f));
            mesh.VertexAttributes.Add(new VertexAttributes { Glow = i, Move = 63 - i });
            mesh.VertexWeights.Add(weight);
        }

        var area = new TextureArea
        {
            Texture = _texture,
            TexCoord0 = new Vector2(1, 2),
            TexCoord1 = new Vector2(9.5f, 2),
            TexCoord2 = new Vector2(9.5f, 12),
            TexCoord3 = new Vector2(1, 12),
            ParentArea = new Rectangle2(0, 0, 16, 16),
            BlendMode = BlendMode.Additive,
            DoubleSided = true
        };

        TextureArea triangle = area with { ParentArea = Rectangle2.Zero, BlendMode = BlendMode.Normal, TexCoord3 = area.TexCoord2 };

        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Quad, Index1 = 1, Index2 = 2, Index3 = 3, ShineStrength = 12, Texture = area });
        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Triangle, Index0 = 3, Index1 = 1, Index2 = 2, Texture = triangle });
        mesh.BoundingBox = mesh.CalculateBoundingBox();

        return mesh;
    }

    private static WadTexture CreateTexture(int width, int height)
    {
        ImageC image = ImageC.CreateNew(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                image.SetPixel(x, y, (byte)(x * 7), (byte)(y * 5), (byte)width);
        }

        return new WadTexture(image);
    }
}
