using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>
/// A paste of sectors rebuilds the rooms behind the portals that the pasted sectors touch, also when the portal lies on the sectors beside them, and its one undo step brings the
/// geometry of all of them back.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SectorPasteUndoTests
{
    private const int Step = Level.FullClickHeight;

    [TestMethod]
    public void APasteBesideAWallPortalRebuildsTheRoomBehindIt_AndUndoAndRedoDoToo()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        Room neighbor = AddRoom(workspace.Level, new VectorInt3(room.NumXSectors - 2, 0, 0));
        int lastX = room.NumXSectors - 1;
        room.AddObject(workspace.Level, new PortalInstance(new RectangleInt2(lastX, 1, lastX, room.NumZSectors - 2), PortalDirection.WallPositiveX, neighbor));

        AssertThePasteReachesTheNeighbor(workspace, room, neighbor, new VectorInt2(lastX - 1, 5));
    }

    [TestMethod]
    public void APasteOnAFloorPortalRebuildsTheRoomBelow_AndUndoAndRedoDoToo()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        Room below = AddRoom(workspace.Level, new VectorInt3(0, -Room.DefaultHeight, 0));
        room.AddObject(workspace.Level, new PortalInstance(new RectangleInt2(2, 2, 5, 5), PortalDirection.Floor, below));

        AssertThePasteReachesTheNeighbor(workspace, room, below, new VectorInt2(3, 3));
    }

    // The order of the textures is that of the faces in a compiled level. A redo gives the textures that the undo took away their places in reverse.
    [TestMethod]
    public void APaste_TakesOverTheTexturesAndTheSplits_AndEachUndoBringsBackWhatWasThere()
    {
        using Workspace workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0];
        Sector sector = room.Sectors[3, 3];

        Fill(sector, -Step, SectorFace.Floor, SectorFace.Ceiling);
        Fill(room.Sectors[12, 12], -2 * Step, SectorFace.Wall_PositiveX_QA, SectorFace.Ceiling, SectorFace.Wall_NegativeX_WS);
        workspace.Selection.SelectRooms([room]);
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(3, 3, 3, 3) });

        Sector before = sector.Clone();
        workspace.Get<SectorClipboard>().Paste(new SectorsClipboardData(room, new RectangleInt2(12, 12, 12, 12)));

        Assert.IsTrue(sector.HasSameGeometry(room.Sectors[12, 12]));
        Assert.AreEqual("Ceiling Wall_PositiveX_QA Wall_NegativeX_WS", OrderOf(sector));

        workspace.Undo.Undo();
        Assert.IsTrue(sector.HasSameGeometry(before));
        Assert.AreEqual("Floor Ceiling", OrderOf(sector));

        workspace.Undo.Redo();
        Assert.IsTrue(sector.HasSameGeometry(room.Sectors[12, 12]));
        Assert.AreEqual("Ceiling Wall_NegativeX_WS Wall_PositiveX_QA", OrderOf(sector));

        // An edit after the redo changes the splits in place, and none of the steps may know of it.
        Sector pasted = sector.Clone();
        workspace.Undo.PushGeometryChanged(room);
        sector.SetHeight(SectorVerticalPart.Floor2, SectorEdge.XnZp, -5 * Step);
        sector.SetFaceTexture(SectorFace.Wall_NegativeX_WS, TextureArea.None);

        workspace.Undo.Undo();
        Assert.IsTrue(sector.HasSameGeometry(pasted));
        workspace.Undo.Undo();
        Assert.IsTrue(sector.HasSameGeometry(before));
    }

    private static void Fill(Sector sector, int split, params SectorFace[] faces)
    {
        sector.ExtraFloorSplits.Add(new SectorSplit(split));

        foreach (SectorFace face in faces)
            sector.SetFaceTexture(face, TextureArea.Invisible);
    }

    private static string OrderOf(Sector sector)
        => string.Join(' ', sector.GetFaceTextures().Keys);

    private static void AssertThePasteReachesTheNeighbor(Workspace workspace, Room room, Room neighbor, VectorInt2 target)
    {
        // The copied sector is a raised one, away from the portal.
        var source = new VectorInt2(12, 12);

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            room.Sectors[source.X, source.Y].Floor.SetHeight(corner, 4 * Step);

        room.Rebuild(relight: false);
        neighbor.Rebuild(relight: false);

        workspace.Selection.SelectRooms([room]);
        workspace.Selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(target, target) });

        Vector3[] before = [.. neighbor.Drawn.Positions];
        List<Room> announced = [];
        workspace.Hear(obj => announced.AddRange(obj is RoomGeometryChangedMessage change ? [change.Room] : []));

        workspace.Get<SectorClipboard>().Paste(new SectorsClipboardData(room, new RectangleInt2(source, source)));

        Assert.AreEqual(4 * Step, room.Sectors[target.X, target.Y].Floor.Max, "The sector was pasted.");

        Vector3[] pasted = [.. neighbor.Drawn.Positions];
        AssertIsUpToDate(neighbor, "the paste");
        CollectionAssert.AreNotEqual(before, pasted, "The paste changes the geometry of the room behind the portal.");
        CollectionAssert.Contains(announced, neighbor);

        workspace.Undo.Undo();
        CollectionAssert.AreEqual(before, neighbor.Drawn.Positions.ToArray(), "Undo brings the room behind the portal back.");
        Assert.AreEqual(0, room.Sectors[target.X, target.Y].Floor.Max);
        Assert.IsFalse(workspace.Undo.UndoPossible, "The paste is one step.");

        workspace.Undo.Redo();
        CollectionAssert.AreEqual(pasted, neighbor.Drawn.Positions.ToArray(), "Redo changes the room behind the portal again.");
    }

    // The geometry that the room has must be the one that a rebuild gives it.
    private static void AssertIsUpToDate(Room room, string change)
    {
        Vector3[] positions = [.. room.Drawn.Positions];
        room.Rebuild(relight: false);

        CollectionAssert.AreEqual(room.Drawn.Positions.ToArray(), positions, $"The geometry of {room.Name} is stale after {change}.");
    }

    private static Room AddRoom(Level level, VectorInt3 position)
    {
        var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Neighbor") { Position = position };
        level.Rooms[1] = room;

        return room;
    }
}
