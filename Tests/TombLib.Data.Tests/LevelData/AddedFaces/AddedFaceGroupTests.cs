using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.AddedFaces;

/// <summary>What a group of added faces accepts, and what turning and new textures make of it.</summary>
[TestClass]
public sealed class AddedFaceGroupTests
{
    private static readonly AddedFaceTarget s_floor = new(SectorFace.Floor);
    private static readonly ImmutableArray<AddedFaceCorner> s_corners = [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)];

    private static readonly RectTransformation s_quarter = new() { QuadrantRotation = 1 };
    private static readonly RectTransformation s_mirror = new() { MirrorX = true };

    [TestMethod]
    public void AGroupWithAValueOutOfItsRangeIsRefused()
    {
        AddedFacePolygon square = new(0, 1, 2, 3);
        LevelTexture picture = CreateTexture("a.png");
        AddedFaceCorner corner = new(0, 0);

        Action[] wrong =
        [
            () => Create([new(1025, 0)], []),
            () => Create([new(0, 1025)], []),
            () => Create([corner with { Color = new Vector3(-0.1f, 1.0f, 1.0f) }], []),
            () => Create([corner with { Color = new Vector3(float.NaN) }], []),
            () => Create([corner with { Color = new Vector3(float.PositiveInfinity) }], []),
            () => Create([corner with { OffsetX = short.MinValue }], []),
            () => Create(s_corners, [new(0, 1, 4)]),
            () => Create(s_corners, [new(0, 1, 2, 4)]),
            () => Create(s_corners, [new(0, 1, 1)]),
            () => Create(s_corners, [new(0, 1, 2, 0)]),
            () => Create([.. Enumerable.Repeat(corner, AddedFaceGroup.MaxCorners + 1)], []),
            () => Create(s_corners, [.. Enumerable.Repeat(square, AddedFaceGroup.MaxFaces + 1)]),
            () => Create(s_corners, [square], [Area(picture), Area(picture)]),
            () => Create(s_corners, [square], [TextureArea.Invisible]),
            () => Create(s_corners, [square], [Area(picture) with { TexCoord0 = new Vector2(float.NaN, 0.0f) }]),
            () => Create(s_corners, [square], [Area(picture) with { TexCoord1 = new Vector2(0.0f, float.NegativeInfinity) }]),
            () => Create(s_corners, [square], [Area(picture) with { TexCoord2 = new Vector2(float.PositiveInfinity, 0.0f) }]),
            () => Create(s_corners, [square], [Area(picture) with { TexCoord3 = new Vector2(0.0f, float.NaN) }]),
            () => Create(s_corners, [square], [Area(picture) with { ParentArea = new Rectangle2(float.NaN, 0.0f, 64.0f, 64.0f) }]),
            () => Create(s_corners, [square], [Area(picture) with { ParentArea = new Rectangle2(0.0f, 0.0f, 64.0f, float.PositiveInfinity) }]),
            () => _ = new AddedFaceGroup(" ", s_floor, [], []),
            () => _ = new AddedFaceTarget(SectorFace.Floor_Triangle2),
            () => _ = new AddedFaceTarget(SectorFace.Count),
            () => _ = new AddedFaceTarget(SectorFace.Wall_Diagonal_QA, SurfaceHalf.Step),
            () => _ = new AddedFaceTarget(SectorFace.Floor, (SurfaceHalf)2)
        ];

        foreach ((int number, Action make) in wrong.Index())
        {
            try
            {
                make();
            }
            catch (ArgumentException)
            {
                continue;
            }

            Assert.Fail($"The group {number} was accepted.");
        }

        Create(s_corners, [square], [Area(picture)]);
        Create([], []);
    }

    [TestMethod]
    public void GroupsWithTheSameValuesAreEqual()
    {
        LevelTexture picture = CreateTexture("a.png");
        AddedFaceGroup first = Create(s_corners, [new(0, 1, 2, 3)], [Area(picture)]);

        Assert.AreEqual(first, Create(s_corners, [new(0, 1, 2, 3)], [Area(picture)]));
        Assert.AreEqual(Create(s_corners, [new(0, 1, 2, 3)]), Create(s_corners, [new(0, 1, 2, 3)], [TextureArea.None]));
        Assert.AreNotEqual(first, Create(s_corners, [new(0, 1, 2, 3)]));
        Assert.AreNotEqual(first, Create(s_corners, [new(0, 1, 2, 3)], [Area(CreateTexture("a.png"))]));
        Assert.AreNotEqual(first, Create(s_corners.SetItem(2, s_corners[2] with { OffsetY = 1 }), [new(0, 1, 2, 3)], [Area(picture)]));
        Assert.AreNotEqual(first, new AddedFaceGroup("Test", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]) { CoversFace = true });
        Assert.AreNotEqual(first, new AddedFaceGroup("Other", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]));
        Assert.AreNotEqual(first, new AddedFaceGroup("Test", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]) { Name = "Name" });
        Assert.AreNotEqual(first, new AddedFaceGroup("Test", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]) { Data = new AddedFaceData(1, []) });
        Assert.AreNotEqual(first, new AddedFaceGroup("Test", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]) { Turn = s_mirror });
        Assert.AreNotEqual(first, new AddedFaceGroup("Test", s_floor, s_corners, [new(0, 1, 2, 3)], [Area(picture)]) { Turn = s_quarter });
        Assert.AreEqual(new AddedFaceData(1, [2, 3]), new AddedFaceData(1, [2, 3]));
        Assert.AreNotEqual(new AddedFaceData(1, [2, 3]), new AddedFaceData(1, [2, 4]));
        Assert.AreNotEqual(new AddedFaceData(1, [2, 3]), new AddedFaceData(2, [2, 3]));
        Assert.IsTrue(first.Replaces(new AddedFaceGroup("TEST", s_floor, [], [])));
        Assert.IsFalse(first.Replaces(new AddedFaceGroup("TEST", s_floor, [], []) { Name = "Name" }));
        Assert.IsFalse(first.Replaces(new AddedFaceGroup("Test", new AddedFaceTarget(SectorFace.Floor, SurfaceHalf.Main), [], [])));
    }

    [TestMethod]
    public void FourQuarterTurnsAndTwoMirrorsGiveAGroupBack()
    {
        var random = new RandomAddedFaces(1);
        LevelTexture[] pictures = [CreateTexture("a.png"), CreateTexture("b.png")];

        foreach (SectorFace face in Enum.GetValues<SectorFace>().Where(static face => AddedFaceTarget.IsValid(face, null)))
        {
            AddedFaceGroup group = random.Create(new AddedFaceTarget(face), pictures);
            AddedFaceGroup turned = group;

            for (int quarter = 0; quarter < 4; quarter++)
            {
                turned = turned.Transform(s_quarter);
                Assert.AreEqual(quarter == 3, turned.Equals(group), $"{quarter + 1} quarter turns of {face}");
            }

            AddedFaceGroup mirrored = group.Transform(s_mirror);

            Assert.AreNotEqual(group, mirrored);
            Assert.AreEqual(group, mirrored.Transform(s_mirror), $"Two mirrors of {face}");
        }
    }

    // The turn of a group says where an offset of the first group is now, whatever was done in between and in whichever order.
    [TestMethod]
    public void TheTurnIsAllThatHappenedToTheGroup()
    {
        var random = new Random(4);
        var data = new AddedFaceData(1, [9]);

        for (int round = 0; round < 200; round++)
        {
            AddedFaceGroup group = new("Test", s_floor, [new(100, 200) { OffsetX = 3, OffsetZ = 7 }], []) { Name = "Name", Data = data, ExtensionName = "Extension" };

            for (int step = random.Next(6); step >= 0; step--)
                group = group.Transform(new RectTransformation { MirrorX = random.Next(2) == 0, QuadrantRotation = random.Next(4) });

            Assert.AreEqual(group.Turn.Transform(new Vector2(3, 7), Vector2.Zero), new Vector2(group.Corners[0].OffsetX, group.Corners[0].OffsetZ));
            Assert.AreEqual(group.Turn.Transform(new Vector2(100, 200), new Vector2(1024)), new Vector2(group.Corners[0].Along, group.Corners[0].Up));
            Assert.AreEqual(("Name", "Extension", data), (group.Name, group.ExtensionName, group.Data));
        }
    }

    // A quad keeps its cut from the first to the third corner, and each corner keeps its own place of the texture.
    [TestMethod]
    public void AMirrorTurnsTheCornersAround_WithTheirTextures()
    {
        LevelTexture picture = CreateTexture("a.png");
        TextureArea square = Area(picture);
        AddedFaceGroup group = Create(s_corners, [new(0, 1, 2, 3), new(0, 1, 2)], [square, square]);

        AddedFaceGroup mirrored = group.Transform(s_mirror);

        Assert.AreEqual(new AddedFacePolygon(0, 3, 2, 1), mirrored.Faces[0]);
        Assert.AreEqual(new AddedFacePolygon(0, 2, 1), mirrored.Faces[1]);
        Assert.AreEqual((square.TexCoord0, square.TexCoord3, square.TexCoord2, square.TexCoord1), CoordinatesOf(mirrored.Textures[0]));
        Assert.AreEqual((square.TexCoord0, square.TexCoord2, square.TexCoord1, square.TexCoord1), CoordinatesOf(mirrored.Textures[1]));
    }

    [TestMethod]
    public void NewTexturesMakeANewGroup_AndNoneThatChangesKeepsIt()
    {
        LevelTexture first = CreateTexture("a.png");
        LevelTexture second = CreateTexture("b.png");
        AddedFaceGroup group = Create(s_corners, [new(0, 1, 2, 3), new(0, 1, 2, 3), new(0, 1, 2)], [Area(first), TextureArea.None, Area(second)]);

        Assert.AreSame(group, group.WithTextures(static texture => texture));

        AddedFaceGroup without = group.WithTextures(texture => texture.Texture == first ? TextureArea.None : texture);

        Assert.AreEqual(Area(first), group.GetTexture(0));
        Assert.AreEqual(TextureArea.None, without.GetTexture(0));
        Assert.AreEqual(group.GetTexture(2), without.GetTexture(2));
        Assert.IsTrue(without.WithTextures(static _ => TextureArea.None).Textures.IsEmpty);
    }

    private static (Vector2, Vector2, Vector2, Vector2) CoordinatesOf(TextureArea area)
        => (area.TexCoord0, area.TexCoord1, area.TexCoord2, area.TexCoord3);

    private static AddedFaceGroup Create(ImmutableArray<AddedFaceCorner> corners, ImmutableArray<AddedFacePolygon> faces, ImmutableArray<TextureArea> textures = default)
        => new("Test", s_floor, corners, faces, textures);

    private static LevelTexture CreateTexture(string path)
        => new(new LevelSettings(), path);

    private static TextureArea Area(Texture texture)
        => new() { Texture = texture, TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) };
}
