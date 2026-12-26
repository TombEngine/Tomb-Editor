using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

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
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        Room neighbor = AddRoom(editor.Level, new VectorInt3(room.NumXSectors - 2, 0, 0));
        int lastX = room.NumXSectors - 1;
        room.AddObject(editor.Level, new PortalInstance(new RectangleInt2(lastX, 1, lastX, room.NumZSectors - 2), PortalDirection.WallPositiveX, neighbor));

        AssertThePasteReachesTheNeighbor(editor, room, neighbor, new VectorInt2(lastX - 1, 5));
    }

    [TestMethod]
    public void APasteOnAFloorPortalRebuildsTheRoomBelow_AndUndoAndRedoDoToo()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0];
        Room below = AddRoom(editor.Level, new VectorInt3(0, -Room.DefaultHeight, 0));
        room.AddObject(editor.Level, new PortalInstance(new RectangleInt2(2, 2, 5, 5), PortalDirection.Floor, below));

        AssertThePasteReachesTheNeighbor(editor, room, below, new VectorInt2(3, 3));
    }

    private static void AssertThePasteReachesTheNeighbor(Editor editor, Room room, Room neighbor, VectorInt2 target)
    {
        // The copied sector is a raised one, away from the portal.
        var source = new VectorInt2(12, 12);

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            room.Sectors[source.X, source.Y].Floor.SetHeight(corner, 4 * Step);

        room.Rebuild(relight: false);
        neighbor.Rebuild(relight: false);

        editor.SelectedRooms = [room];
        editor.SelectedSectors = new SectorSelection { Region = new RectangleInt2(target, target) };

        Vector3[] before = [.. neighbor.RoomGeometry.VertexPositions];
        List<Room> announced = [];
        editor.EditorEventRaised += obj => announced.AddRange(obj is Editor.RoomGeometryChangedEvent change ? [change.Room] : []);

        ClipboardInteractiveCommands.PasteSectors(editor, new SectorsClipboardData(room, new RectangleInt2(source, source)));

        Assert.AreEqual(4 * Step, room.Sectors[target.X, target.Y].Floor.Max, "The sector was pasted.");

        Vector3[] pasted = [.. neighbor.RoomGeometry.VertexPositions];
        AssertIsUpToDate(neighbor, "the paste");
        CollectionAssert.AreNotEqual(before, pasted, "The paste changes the geometry of the room behind the portal.");
        CollectionAssert.Contains(announced, neighbor);

        editor.UndoManager.Undo();
        CollectionAssert.AreEqual(before, neighbor.RoomGeometry.VertexPositions.ToArray(), "Undo brings the room behind the portal back.");
        Assert.AreEqual(0, room.Sectors[target.X, target.Y].Floor.Max);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The paste is one step.");

        editor.UndoManager.Redo();
        CollectionAssert.AreEqual(pasted, neighbor.RoomGeometry.VertexPositions.ToArray(), "Redo changes the room behind the portal again.");
    }

    // The geometry that the room has must be the one that a rebuild gives it.
    private static void AssertIsUpToDate(Room room, string change)
    {
        Vector3[] positions = [.. room.RoomGeometry.VertexPositions];
        room.Rebuild(relight: false);

        CollectionAssert.AreEqual(room.RoomGeometry.VertexPositions.ToArray(), positions, $"The geometry of {room.Name} is stale after {change}.");
    }

    private static Room AddRoom(Level level, VectorInt3 position)
    {
        var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Neighbor") { Position = position };
        level.Rooms[1] = room;

        return room;
    }
}
