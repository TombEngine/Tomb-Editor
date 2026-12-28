using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// The default texture of a level (<see cref="DefaultTextures"/>): which faces a rebuild of a room gives it to, in which order, and what it leaves alone.
/// </summary>
[TestClass]
public sealed class DefaultTexturesTests
{
    private const int Seeds = 60;

    private static readonly LevelTexture s_picture = new();

    private static readonly SectorFace[] s_surfaceFaces = [SectorFace.Floor, SectorFace.Floor_Triangle2, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2];

    [TestMethod]
    public void BuildingTheFacesAloneLeavesTheSectorsAsTheyAre()
    {
        foreach (Room room in CreateRooms(Tile(0)))
        {
            room.BuildGeometry();

            Assert.AreNotEqual(0, room.Plain.Faces.Count, room.Name);
            Assert.AreEqual(0, room.Sectors.Cast<Sector>().Sum(static sector => sector.GetFaceTextures().Count), room.Name);
            Assert.IsTrue(room.Plain.TriangleTextures().All(static texture => texture == TextureArea.None), room.Name);
        }
    }

    // The order is that of the faces in a compiled level.
    [TestMethod]
    public void EveryFaceGetsTheTextureInTheOrderOfTheBuildAndTheListAgreesWithTheSectors()
    {
        TextureArea texture = Tile(0);

        foreach (Room room in CreateRooms(texture))
        {
            room.Rebuild(relight: false);

            Dictionary<VectorInt2, SectorFace[]> walls = room.Plain.Faces.Select(static face => face.SectorFace())
                .Where(static face => !s_surfaceFaces.Contains(face.Face))
                .GroupBy(static face => face.Position)
                .ToDictionary(static faces => faces.Key, static faces => faces.Select(static face => face.Face).ToArray());

            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    bool hasSurfaces = room.Plain.Contains(new FaceId(x, z, SectorFace.Floor)) || room.Plain.Contains(new FaceId(x, z, SectorFace.Floor_Triangle2));
                    SectorFace[] expected = [.. walls.GetValueOrDefault(new VectorInt2(x, z), []), .. hasSurfaces ? s_surfaceFaces : []];

                    CollectionAssert.AreEqual(expected, room.Sectors[x, z].GetFaceTextures().Keys.ToArray(), $"{room.Name}, sector {x}, {z}");
                }
            }

            foreach (RoomFace face in room.Plain.Faces)
                Assert.AreEqual(texture, room.Plain.TextureOf(face), $"{room.Name}, {face.Id}");

            // A build from the textured sectors gives the same list.
            TextureArea[] filled = room.Plain.TriangleTextures();
            room.BuildGeometry();
            CollectionAssert.AreEqual(room.Plain.TriangleTextures(), filled, room.Name);
        }
    }

    [TestMethod]
    public void ATextureThatIsThereStays()
    {
        Room room = CreateRoom(out Level level);
        TextureArea first = Tile(0);
        TextureArea second = Tile(64);

        room.Rebuild(relight: false);
        Assert.AreEqual(0, CountOf(room, first) + CountOf(room, second), "The level has no default texture.");

        room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        level.Settings.DefaultTexture = first;
        room.Rebuild(relight: false);
        int filled = CountOf(room, first);

        Assert.AreNotEqual(0, filled);
        Assert.AreEqual(TextureArea.Invisible, room.Sectors[1, 1].GetFaceTexture(SectorFace.Floor), "An invisible face is meant so.");

        level.Settings.DefaultTexture = second;
        room.Rebuild(relight: false);
        Assert.AreEqual(filled, CountOf(room, first), "Another default texture is for new faces.");
        Assert.AreEqual(0, CountOf(room, second));

        room.Sectors[2, 2].Floor.SetHeight(Level.FullClickHeight);
        room.Rebuild(relight: false);
        Assert.AreEqual(filled, CountOf(room, first));
        Assert.AreEqual(4, CountOf(room, second), "The step has four new walls.");
    }

    [TestMethod]
    public void ASurfaceThatAPortalOpensGetsNone()
    {
        Room lower = CreateRoom(out Level level);
        var upper = new Room(level, 5, 5, Vector3.One) { Position = new VectorInt3(0, Room.DefaultHeight, 0) };

        level.AssignRoomToFree(upper);
        lower.AddObject(level, new PortalInstance(new RectangleInt2(2, 2, 2, 2), PortalDirection.Ceiling, upper));
        level.Settings.DefaultTexture = Tile(0);
        lower.Rebuild(relight: false);
        upper.Rebuild(relight: false);

        CollectionAssert.AreEqual(new[] { SectorFace.Floor, SectorFace.Floor_Triangle2 }, lower.Sectors[2, 2].GetFaceTextures().Keys.ToArray());
        CollectionAssert.AreEqual(new[] { SectorFace.Ceiling, SectorFace.Ceiling_Triangle2 }, upper.Sectors[2, 2].GetFaceTextures().Keys.ToArray());
    }

    private static IEnumerable<Room> CreateRooms(TextureArea defaultTexture)
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
            Room room = new RandomRooms(seed, maxSplits: 3).Create(level, 0, 0);

            room.Name = $"Seed {seed}";
            level.Settings.DefaultTexture = defaultTexture;
            yield return room;
        }
    }

    private static Room CreateRoom(out Level level)
    {
        level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

        var room = new Room(level, 5, 5, Vector3.One);
        level.AssignRoomToFree(room);
        return room;
    }

    private static int CountOf(Room room, TextureArea texture)
        => room.Sectors.Cast<Sector>().Sum(sector => sector.GetFaceTextures().Values.Count(value => value == texture));

    private static TextureArea Tile(int x) => new()
    {
        Texture = s_picture,
        TexCoord0 = new Vector2(x, 0),
        TexCoord1 = new Vector2(x + 64, 0),
        TexCoord2 = new Vector2(x + 64, 64),
        TexCoord3 = new Vector2(x, 64)
    };
}
