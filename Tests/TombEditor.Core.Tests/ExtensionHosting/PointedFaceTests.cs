using System.Numerics;
using TestSupport;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What a tool gets for a place of a face: where it is on the face, the way the face looks, its texture there, and whose it is.
/// </summary>
[TestClass]
public sealed class PointedFaceTests
{
    private static readonly Vector3 s_down = -Vector3.UnitY;

    private readonly Level _level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
    private readonly LevelTexture _texture;

    public PointedFaceTests()
    {
        _texture = new LevelTexture(_level.Settings, Path.Combine(Path.GetTempPath(), "Sand.png"));
        _level.Settings.Textures.Add(_texture);
    }

    private Room Room => _level.Rooms[0];

    // Along is X and up is Z. The pixel is the same mean of the corners of the triangle as the place.
    [TestMethod]
    public void AFloorTellsItsPlaceItsSlopeAndItsPixel()
    {
        Sector sector = Room.Sectors[3, 4];

        sector.SetFaceTexture(SectorFace.Floor, new TextureArea { Texture = _texture, TexCoord0 = Vector2.Zero, TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(64), TexCoord3 = new Vector2(0, 64), DoubleSided = true });
        sector.Floor.SetHeight(SectorEdge.XpZp, 1024);
        sector.Floor.SetHeight(SectorEdge.XpZn, 1024);
        Room.BuildGeometry();

        Assert.IsTrue(Room.Drawn.TryGet(new FaceId(3, 4, SectorFace.Floor), out RoomFace floor));

        Vector3 shares = new(0.5f, 0.25f, 0.25f);
        Vector3 position = Mix(Room.Drawn.Positions, static (corner, share) => corner * share, static (first, second) => first + second);
        Vector2 pixel = Mix(Room.Drawn.TextureCoordinates, static (corner, share) => corner * share, static (first, second) => first + second);
        ToolPoint point = Describe(floor.Id, added: null, position, s_down);

        Assert.AreEqual(position.X - 3072, point.Place!.Value.Along, 0.01f);
        Assert.AreEqual(position.Z - 4096, point.Place.Value.Up, 0.01f);
        Assert.AreEqual(0.0f, Vector3.Distance(Vector3.Normalize(new Vector3(-1, 1, 0)), point.Normal!.Value), 0.0001f);
        Assert.AreEqual((_texture.Path, true), (point.Texture!.Texture.File, point.Texture.Texture.IsDoubleSided));
        Assert.AreEqual(0.0f, Vector2.Distance(pixel, point.Texture.Pixel), 0.01f);
        Assert.IsNull(point.Added);

        T Mix<T>(IReadOnlyList<T> values, Func<T, float, T> scale, Func<T, T, T> add)
            => add(add(scale(values[floor.FirstVertex], shares.X), scale(values[floor.FirstVertex + 1], shares.Y)), scale(values[floor.FirstVertex + 2], shares.Z));
    }

    [TestMethod]
    public void AFaceWithoutATexture_AndAnInvisibleOne_AreToldApart()
    {
        Room.Sectors[3, 4].SetFaceTexture(SectorFace.Floor, TextureArea.None);
        Room.Sectors[4, 4].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        Room.BuildGeometry();

        Assert.IsNull(Describe(new FaceId(3, 4, SectorFace.Floor), added: null, new Vector3(3500, 0, 4500), s_down).Texture);
        Assert.AreEqual(new PickedTexture((string?)null), Describe(new FaceId(4, 4, SectorFace.Floor), added: null, new Vector3(4500, 0, 4500), s_down).Texture?.Texture);
    }

    // The leaf is a triangle that stands 100 units over the floor and leans over its sector.
    [TestMethod]
    public void AnAddedFaceTellsWhereItBelongs_AndTurnsItsNormalToTheViewer()
    {
        AddedFaceCorner[] corners = [new(0, 0) { OffsetX = -200, OffsetY = 100 }, new(0, 1024) { OffsetX = -200, OffsetY = 100 }, new(1024, 0) { OffsetX = -200, OffsetY = 100 }];

        Room.Sectors[3, 4].Looks.AddFaces(new AddedFaceGroup("other.leaves", new AddedFaceTarget(SectorFace.Floor), [.. corners], [new(0, 1, 2)]) { ExtensionName = "Leaves", Name = "Ivy" });
        Room.BuildGeometry();

        AddedRoomFace leaf = Room.Added!.Faces.Single();
        var position = new Vector3(3 * 1024 - 100, 100, 4 * 1024 + 300);
        ToolPoint above = Describe(leaf.Plain, leaf, position, s_down);
        ToolPoint below = Describe(leaf.Plain, leaf, position, -s_down, "OTHER.leaves");

        Assert.AreEqual(100.0f, above.Place!.Value.Along, 0.01f);
        Assert.AreEqual(300.0f, above.Place.Value.Up, 0.01f);
        Assert.AreEqual((Vector3.UnitY, -Vector3.UnitY), (above.Normal, below.Normal));
        Assert.AreEqual(new AddedFaceHit("Leaves", "Ivy", 0), above.Added);
        Assert.AreEqual(new AddedFaceHit("Leaves", "Ivy", 0) { IsOwn = true }, below.Added);
    }

    private ToolPoint Describe(FaceId face, AddedRoomFace? added, Vector3 position, Vector3 direction, string extension = "test.test")
        => PointedFace.Describe(new ToolPoint { Room = default, Position = position + Room.WorldPos, PositionInRoom = position, SectorX = 0, SectorZ = 0 }, Room, face, added, direction, extension);
}
