using System.IO;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The extra splits of a wall sector with a portal in a PRJ2 file. The wall above and below the opening is drawn with them, so they are saved with the
/// textures of their faces, whichever way they came to the wall.
/// </summary>
[TestClass]
public class Prj2PortalWallSplitsTests
{
    private const string FileName = "portal.prj2";
    private const int Click = 256;

    // The wall of room A at its high X side, the sector with the portal and one without.
    private const int WallX = 7;
    private const int PortalZ = 2;
    private const int PlainZ = 4;

    [TestMethod]
    public void SplitsMadeOnAPortalWallComeBackFromASavedLevel()
    {
        Level level = CreateLevel();
        Room room = level.Rooms[0];

        AddPortal(level);

        // As the keys and commands that raise a part of a wall make them.
        foreach (SectorEdge edge in Enum.GetValues<SectorEdge>().Where(edge => edge < SectorEdge.Count))
        {
            SectorHeights.ChangeCorner(room, WallX, PortalZ, SectorVerticalPart.Floor2, edge, 3 * Click);
            SectorHeights.ChangeCorner(room, WallX, PortalZ, SectorVerticalPart.Ceiling2, edge, -3 * Click);
        }

        Assert.AreEqual(1, room.Sectors[WallX, PortalZ].ExtraFloorSplits.Count);
        Assert.AreEqual(1, room.Sectors[WallX, PortalZ].ExtraCeilingSplits.Count);

        AssertTheWallsComeBack(level);
    }

    [TestMethod]
    public void SplitsThatAWallHadBeforeItsPortalComeBackFromASavedLevel()
    {
        Level level = CreateLevel();

        foreach (int z in new[] { PortalZ, PlainZ })
        {
            Sector sector = level.Rooms[0].Sectors[WallX, z];

            sector.ExtraFloorSplits.Add(new SectorSplit(4 * Click));
            sector.ExtraFloorSplits.Add(new SectorSplit(2 * Click));
            sector.ExtraCeilingSplits.Add(new SectorSplit(12 * Click));
        }

        AddPortal(level);
        AssertTheWallsComeBack(level);
    }

    /// <summary>Two rooms side by side; room B is a lower opening in the middle of the wall of room A, with a wall left below and above it.</summary>
    private static Level CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);

        builder.AddRoom("A", 8, 8, slot: 0, ceiling: 16 * Click);
        Room behind = builder.AddRoom("B", 8, 8, new VectorInt3(6, 0, 0), slot: 1, ceiling: 16 * Click).Room;

        foreach (int z in new[] { PortalZ, PlainZ })
        {
            behind.Sectors[1, z].Floor.SetHeight(6 * Click);
            behind.Sectors[1, z].Ceiling.SetHeight(10 * Click);
        }

        Level level = builder.Build();

        foreach (int z in new[] { PortalZ, PlainZ })
        {
            level.Rooms[0].Sectors[WallX, z].Floor.SetHeight(6 * Click);
            level.Rooms[0].Sectors[WallX, z].Ceiling.SetHeight(10 * Click);
        }

        return level;
    }

    private static void AddPortal(Level level)
        => level.Rooms[0].AddObject(level, new PortalInstance(new RectangleInt2(WallX, PortalZ, WallX, PortalZ), PortalDirection.WallPositiveX, level.Rooms[1]));

    // Gives every face of the two walls a texture of its own, saves, loads and compares the faces, their textures and the splits.
    private static void AssertTheWallsComeBack(Level level)
    {
        Room room = level.Rooms[0];
        var texture = new LevelTexture();
        level.Settings.Textures.Add(texture);
        BuildAll(level);

        foreach (int z in new[] { PortalZ, PlainZ })
        {
            int row = 0;

            foreach (SectorFace face in Faces(room, z))
            {
                int top = 64 * row++;
                room.Sectors[WallX, z].SetFaceTexture(face, new TextureArea { Texture = texture, TexCoord0 = new(0, top + 64), TexCoord1 = new(0, top), TexCoord2 = new(64, top), TexCoord3 = new(64, top + 64) });
            }
        }

        BuildAll(level);

        Level loaded = Load(Save(level));

        foreach (int z in new[] { PlainZ, PortalZ })
        {
            string wall = z == PortalZ ? "The wall with the portal" : "The wall without a portal";

            Assert.AreEqual(Describe(room, z), Describe(loaded.Rooms[0], z), wall);
        }
    }

    private static void BuildAll(Level level)
    {
        foreach (Room room in level.ExistingRooms)
            room.BuildGeometry();
    }

    private static SectorFace[] Faces(Room room, int z)
        => [.. room.Drawn.SectorFaces().Where(key => key.Position.X == WallX && key.Position.Y == z).Select(key => key.Face).Order()];

    private static string Describe(Room room, int z)
    {
        Sector sector = room.Sectors[WallX, z];
        string splits = string.Join(", ", sector.ExtraFloorSplits.Concat(sector.ExtraCeilingSplits).Select(split => $"{split.XnZn} {split.XpZn} {split.XnZp} {split.XpZp}"));

        return $"splits {splits}; faces " + string.Join(", ", Faces(room, z).Select(face => $"{face} at {sector.GetFaceTexture(face).TexCoord1.Y}"));
    }

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}
