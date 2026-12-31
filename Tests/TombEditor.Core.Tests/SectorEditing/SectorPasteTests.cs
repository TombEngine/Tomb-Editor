using System.Numerics;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// A paste of sectors stays off the last border row and column and inside the selection, and it names the rooms behind the portals of the pasted sectors and of the sectors beside
/// them, whose geometry follows the paste.
/// </summary>
[TestClass]
public sealed class SectorPasteTests
{
    private const int Step = Level.FullClickHeight;
    private const int Size = 8;

    [TestMethod]
    public void TheAreaIsTheCopiedSize_CutOffBeforeTheLastBorderWalls()
    {
        Room room = CreateRoom(new Level(), 0);

        Assert.AreEqual(new RectangleInt2(2, 3, 4, 4), SectorPaste.GetArea(room, new VectorInt2(2, 3), new VectorInt2(3, 2)));
        Assert.AreEqual(new RectangleInt2(5, 6, 6, 6), SectorPaste.GetArea(room, new VectorInt2(5, 6), new VectorInt2(9, 9)));
        Assert.IsNull(SectorPaste.GetArea(room, new VectorInt2(Size - 1, 3), new VectorInt2(3, 3)), "Nothing is pasted on the last column.");
        Assert.IsNull(SectorPaste.GetArea(room, new VectorInt2(3, Size - 1), new VectorInt2(3, 3)), "Nothing is pasted on the last row.");
    }

    [TestMethod]
    public void APasteBesideAWallPortalTouchesTheRoomBehindIt()
    {
        (Level level, Room room, Room neighbor) = CreateRoomsWithAWallPortal();

        AssertThePasteReachesTheNeighbor(level, room, neighbor, new VectorInt2(Size - 2, 3));
        Assert.AreEqual(0, SectorPaste.GetNeighborsTouched(room, new RectangleInt2(1, 1, Size - 3, Size - 2)).Count, "A paste away from the portal touches no other room.");
    }

    [TestMethod]
    public void APasteOnAFloorPortalTouchesTheRoomBelow()
    {
        var level = new Level();
        Room room = CreateRoom(level, 0);
        Room below = CreateRoom(level, 1);
        below.Position = new VectorInt3(0, -Room.DefaultHeight, 0);
        room.AddObject(level, new PortalInstance(new RectangleInt2(2, 2, 4, 4), PortalDirection.Floor, below));

        AssertThePasteReachesTheNeighbor(level, room, below, new VectorInt2(3, 3));
    }

    [TestMethod]
    public void OnlyTheSectorsOfTheSelectionChange()
    {
        var level = new Level();
        Room room = CreateRoom(level, 0);
        SectorRegion selection = SectorRegion.FromRectangles([new RectangleInt2(1, 1, 1, 1), new RectangleInt2(2, 2, 2, 2)]);

        SectorPaste.Apply(level, room, selection.Bounds, selection, CreateRaisedSectors(2, 2));

        Assert.AreEqual(Step, room.Sectors[1, 1].Floor.Max);
        Assert.AreEqual(Step, room.Sectors[2, 2].Floor.Max);
        Assert.AreEqual(0, room.Sectors[1, 2].Floor.Max);
        Assert.AreEqual(0, room.Sectors[2, 1].Floor.Max);
    }

    [TestMethod]
    public void ACopiedBorderWallDoesNotReplaceTheInsideOfARoom()
    {
        var level = new Level();
        Room room = CreateRoom(level, 0);
        Sector[,] copied = CreateRaisedSectors(1, 1);
        copied[0, 0].Type = SectorType.BorderWall;

        Assert.IsFalse(SectorPaste.TakesAny(room, new RectangleInt2(3, 3, 3, 3), null, copied));
        Assert.IsTrue(SectorPaste.TakesAny(room, new RectangleInt2(0, 3, 0, 3), null, copied));

        SectorPaste.Apply(level, room, new RectangleInt2(3, 3, 3, 3), null, copied);
        SectorPaste.Apply(level, room, new RectangleInt2(0, 3, 0, 3), null, copied);

        Assert.AreEqual(SectorType.Floor, room.Sectors[3, 3].Type);
        Assert.AreEqual(0, room.Sectors[3, 3].Floor.Max);
        Assert.AreEqual(Step, room.Sectors[0, 3].Floor.Max);
    }

    [TestMethod]
    public void APastedSectorHasTheTexturesThatWereCopied()
    {
        var level = new Level();
        Room room = CreateRoom(level, 0);
        Sector[,] copied = CreateRaisedSectors(1, 1);

        foreach (SectorFace face in new[] { SectorFace.Wall_PositiveX_QA, SectorFace.Ceiling, SectorFace.Floor })
            copied[0, 0].SetFaceTexture(face, TextureArea.Invisible);

        room.Sectors[3, 3].SetFaceTexture(SectorFace.Wall_NegativeZ_WS, TextureArea.Invisible);
        SectorPaste.Apply(level, room, new RectangleInt2(3, 3, 3, 3), null, copied);

        Assert.IsTrue(room.Sectors[3, 3].HasSameGeometry(copied[0, 0]));
        Assert.AreEqual("Wall_PositiveX_QA Ceiling Floor", string.Join(' ', room.Sectors[3, 3].GetFaceTextures().Keys));
    }

    private static void AssertThePasteReachesTheNeighbor(Level level, Room room, Room neighbor, VectorInt2 target)
    {
        RectangleInt2 area = SectorPaste.GetArea(room, target, new VectorInt2(1, 1)) ?? throw new AssertFailedException("The sector is inside the room.");
        room.Rebuild(relight: false);
        neighbor.Rebuild(relight: false);
        Vector3[] before = [.. neighbor.Drawn.Positions];

        SectorPaste.Apply(level, room, area, null, CreateRaisedSectors(1, 1));
        room.SmartBuildGeometry(area, relight: false);

        Vector3[] after = [.. neighbor.Drawn.Positions];
        neighbor.Rebuild(relight: false);

        CollectionAssert.AreNotEqual(before, after, "The raised sector changes the room behind the portal.");
        CollectionAssert.AreEqual(neighbor.Drawn.Positions.ToArray(), after, "The room behind the portal is up to date.");
        CollectionAssert.AreEqual(new[] { neighbor }, SectorPaste.GetNeighborsTouched(room, area).ToArray());
    }

    private static (Level Level, Room Room, Room Neighbor) CreateRoomsWithAWallPortal()
    {
        var level = new Level();
        Room room = CreateRoom(level, 0);
        Room neighbor = CreateRoom(level, 1);
        neighbor.Position = new VectorInt3(Size - 2, 0, 0);
        room.AddObject(level, new PortalInstance(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, neighbor));

        return (level, room, neighbor);
    }

    private static Room CreateRoom(Level level, int index)
        => level.Rooms[index] = new Room(level, Size, Size, Vector3.One, $"Room {index}");

    private static Sector[,] CreateRaisedSectors(int width, int height)
    {
        var sectors = new Sector[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < height; z++)
                sectors[x, z] = new Sector(Step, Room.DefaultHeight);
        }

        return sectors;
    }
}
