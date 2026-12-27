using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;
using TombLib.Tests.LevelData.Compilers;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The order of the face textures of a sector. A compiled level has the faces of a sector in the order in which their textures were set, so a level gives the
/// same file again only while the build of a room, a copy of a sector and a project file keep that order, and no list sorts the faces.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FaceTextureOrderTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ACompiledRoomHasItsFacesInTheOrderTheirTexturesWereSet(TRVersion.Game version)
    {
        // The compile level sets textures too, but a face that has one keeps its place in the order.
        Level level = CompileLevels.Build(MixedLevel, version);
        LevelTexture texture = level.Settings.Textures.Single();

        TextureEveryFaceAlike(level, texture);

        Room room = level.ExistingRooms.First();
        List<string> expected = CornersInMixedOrder(room);
        CompiledRooms compiled = CompiledRooms.Of(level);

        if (version == TRVersion.Game.TombEngine)
        {
            TombEngineRoom compiledRoom = compiled.TombEngine(room);
            TombEngineBucket bucket = compiledRoom.Buckets.Single();

            AssertSameLines(expected, bucket.Polygons.Select(polygon => CornersText(polygon.Indices.Select(index => FromLevel(compiledRoom.Vertices[index].Position)))));
        }
        else
        {
            tr_room compiledRoom = compiled.Classic(room);

            AssertSameLines(expected.Where(static face => face.Count(static c => c == '(') == 4), compiledRoom.Quads.Select(quad => ClassicCorners(compiledRoom, quad.Vertices)));
            AssertSameLines(expected.Where(static face => face.Count(static c => c == '(') == 3), compiledRoom.Triangles.Select(triangle => ClassicCorners(compiledRoom, triangle.Vertices)));
        }
    }

    [TestMethod]
    public void ACopyOfASectorAndASavedLevelKeepTheOrderOfTheTextures()
    {
        Level level = TexturedLevel();
        Level loaded = SaveAndLoad(level);

        foreach ((Room room, Room loadedRoom) in level.ExistingRooms.Zip(loaded.ExistingRooms))
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    string place = $"{room.Name} {x},{z}";
                    Sector sector = room.Sectors[x, z];
                    var replaced = new Sector(0, Room.DefaultHeight);
                    replaced.ReplaceGeometry(level, sector);

                    // Also the textures of the faces that the sector does not have now.
                    CollectionAssert.AreEqual(EveryShapeLevel.MixedOrder.ToList(), OrderOf(sector), place);
                    CollectionAssert.AreEqual(OrderOf(sector), OrderOf(sector.Clone()), "A copy of " + place);
                    CollectionAssert.AreEqual(OrderOf(sector), OrderOf(replaced), "A sector that took over the geometry of " + place);

                    // A file has the textures of the faces that are there, and no others.
                    CollectionAssert.AreEqual(OrderOf(sector).Where(face => room.IsFaceDefined(x, z, face)).ToList(), OrderOf(loadedRoom.Sectors[x, z]), "The file has of " + place);
                }
            }
        }
    }

    // The place of a texture in the order stays when the texture is replaced, and a texture that is set after others were taken away fills their places,
    // the last one that became free first. Turning a sector takes textures away and sets them again.
    [TestMethod]
    public void ATextureThatIsSetAgainFillsTheLastFreePlace()
    {
        var texture = new TextureArea { Texture = new TexturePictures.Picture(ImageC.CreateNew(64, 64)), TexCoord1 = new Vector2(64.0f, 0.0f), TexCoord2 = new Vector2(64.0f, 64.0f), TexCoord3 = new Vector2(0.0f, 64.0f) };
        var sector = new Sector(0, Room.DefaultHeight);

        foreach (SectorFace face in new[] { SectorFace.Floor, SectorFace.Wall_PositiveX_QA, SectorFace.Ceiling, SectorFace.Wall_NegativeZ_WS })
            sector.SetFaceTexture(face, texture);

        sector.SetFaceTexture(SectorFace.Wall_PositiveX_QA, TextureArea.Invisible);
        Assert.AreEqual("Floor Wall_PositiveX_QA Ceiling Wall_NegativeZ_WS", string.Join(' ', OrderOf(sector)), "A replaced texture");

        sector.SetFaceTexture(SectorFace.Floor, TextureArea.None);
        sector.SetFaceTexture(SectorFace.Ceiling, TextureArea.None);
        sector.SetFaceTexture(SectorFace.Wall_PositiveZ_QA, texture);
        sector.SetFaceTexture(SectorFace.Floor, texture);
        sector.SetFaceTexture(SectorFace.Ceiling, texture);
        Assert.AreEqual("Floor Wall_PositiveX_QA Wall_PositiveZ_QA Wall_NegativeZ_WS Ceiling", string.Join(' ', OrderOf(sector)), "Two textures taken away and three set");

        sector.Transform(new RectTransformation { QuadrantRotation = 1 });
        Assert.AreEqual("Floor Wall_NegativeX_QA Wall_PositiveZ_QA Ceiling Wall_PositiveX_WS", string.Join(' ', OrderOf(sector)), "A quarter turn");
    }

    private static void MixedLevel(LevelBuilder builder)
    {
        EveryShapeLevel.Shape(builder);

        foreach (Sector sector in builder.Level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()))
        {
            foreach (SectorFace face in EveryShapeLevel.MixedOrder)
                sector.SetFaceTexture(face, TextureArea.Invisible);
        }
    }

    private static Level TexturedLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        var texture = new MemoryTexture(builder.Level.Settings, "textures/shapes.png", ImageC.CreateNew(256, 256));

        builder.Level.Settings.Textures.Add(texture);
        EveryShapeLevel.Shape(builder);
        EveryShapeLevel.SetTexturesInMixedOrder(builder.Level, texture);

        return builder.Build();
    }

    // One plain texture for all faces, so that TombEngine has all of them in one bucket and no face has a back.
    private static void TextureEveryFaceAlike(Level level, LevelTexture texture)
    {
        var area = new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(192.0f, 0.0f),
            TexCoord1 = new Vector2(256.0f, 0.0f),
            TexCoord2 = new Vector2(256.0f, 64.0f),
            TexCoord3 = new Vector2(192.0f, 64.0f),
            ParentArea = new Rectangle2(192.0f, 0.0f, 256.0f, 64.0f)
        };

        foreach (Room room in level.ExistingRooms)
        {
            foreach (Sector sector in room.Sectors)
            {
                foreach (SectorFace face in EveryShapeLevel.MixedOrder)
                    sector.SetFaceTexture(face, area);
            }

            room.BuildGeometry();
        }
    }

    // The corners of the faces of a room, sector by sector along X within Z, as text: the same whichever corner a face starts with.
    private static List<string> CornersInMixedOrder(Room room)
    {
        var faces = new List<string>();

        for (int z = 0; z < room.NumZSectors; z++)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                foreach (SectorFace face in EveryShapeLevel.MixedOrder)
                {
                    if (room.RoomGeometry.VertexRangeLookup.TryGetValue(new SectorFaceIdentity(x, z, face), out VertexRange range))
                        faces.Add(CornersText(Enumerable.Range(range.Start, range.Count).Select(vertex => room.RoomGeometry.VertexPositions[vertex])));
                }
            }
        }

        return faces;
    }

    private static string CornersText(IEnumerable<Vector3> corners)
        => string.Join(' ', corners.Select(static corner => $"({Invariant.I((int)corner.X)},{Invariant.I((int)corner.Y)},{Invariant.I((int)corner.Z)})").Distinct().Order(StringComparer.Ordinal));

    private static string ClassicCorners(tr_room room, ushort[] vertices)
        => CornersText(vertices.Select(index => room.Vertices[index].Position).Select(static position => FromLevel(new Vector3(position.X, position.Y, position.Z))));

    // A level counts heights downward.
    private static Vector3 FromLevel(Vector3 position)
        => position with { Y = -position.Y };

    private static void AssertSameLines(IEnumerable<string> expected, IEnumerable<string> actual)
        => Assert.AreEqual(string.Join('\n', expected), string.Join('\n', actual));

    private static List<SectorFace> OrderOf(Sector sector)
        => [.. sector.GetFaceTextures().Keys];

    private static Level SaveAndLoad(Level level)
    {
        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, level);
        stream.Position = 0;

        return Prj2Loader.LoadFromPrj2("order.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
