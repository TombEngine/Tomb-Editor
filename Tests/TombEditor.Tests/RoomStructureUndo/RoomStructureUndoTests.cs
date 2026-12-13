using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.RoomStructureUndo;

[TestClass]
[DoNotParallelize]
public class RoomStructureUndoTests
{
    [TestMethod]
    public void DeleteRoomsUndoRestoresTheRoomsObjectsPortalsTriggersAndScriptIds()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => EditorActions.DeleteRooms([room1], null));

        // After the last redo the room is gone again; one more undo brings it back with its selection.
        Assert.IsNull(scenario.Level.Rooms[1]);
        scenario.Editor.UndoManager.Undo();
        Assert.AreSame(room1, scenario.Level.Rooms[1]);
        Assert.AreSame(room1, scenario.Editor.SelectedRoom);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.IsTrue(scenario.Room0.Triggers.Contains(scenario.TriggerInRoom0));
    }

    [TestMethod]
    public void DeleteRoomsUndoKeepsOlderEntriesValid()
    {
        using var scenario = new RoomStructureScenario();
        var camera = scenario.Camera;
        var originalPosition = camera.Position;

        scenario.Editor.UndoManager.PushObjectTransformed(camera);
        camera.Position = new Vector3(4096.0f, 0.0f, 4096.0f);

        EditorActions.DeleteRooms([scenario.Room1], null);

        scenario.Editor.UndoManager.Undo(); // The deletion.
        scenario.Editor.UndoManager.Undo(); // The camera move, which holds the camera and room instances.

        Assert.AreEqual(originalPosition, camera.Position);
        Assert.AreSame(scenario.Room1, camera.Room);
    }

    [TestMethod]
    public void DeleteRoomsOfTheLastRoomPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        EditorActions.DeleteRooms([scenario.Room0, scenario.Room1, scenario.Room2], null);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
        Assert.IsNotNull(scenario.Level.Rooms[0]);
    }

    [TestMethod]
    public void UndoOfRoomCreationDoesNotPushAnEntry()
    {
        using var scenario = new RoomStructureScenario();
        var room = new Room(scenario.Level, 12, 12, Vector3.Zero, "New room") { Position = new VectorInt3(0, 0, 40) };
        scenario.Level.Rooms[3] = room;
        scenario.Editor.UndoManager.PushRoomCreated(room);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(scenario.Level.Rooms[3]);
        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AlternateRoomEnableUndoRemovesTheFlipRoomAndItsScriptIds()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => EditorActions.AlternateRoomEnable(room1, 2));

        Assert.IsNotNull(room1.AlternateRoom);
        Assert.AreEqual(2, room1.AlternateGroup);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(room1.AlternateRoom);
        Assert.AreEqual(-1, room1.AlternateGroup);
        Assert.AreEqual(3, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void AlternateRoomDisableUndoBringsBackTheSameFlipRoom()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        EditorActions.AlternateRoomEnable(room1, 2);
        scenario.Editor.UndoManager.ClearAll();

        var flipRoom = room1.AlternateRoom!;
        scenario.Editor.SelectedRoom = flipRoom;

        scenario.AssertRoundTrip(() => EditorActions.AlternateRoomDisable(room1));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(flipRoom, room1.AlternateRoom);
        Assert.AreSame(room1, flipRoom.AlternateBaseRoom);
        Assert.AreSame(flipRoom, scenario.Editor.SelectedRoom);
    }

    [TestMethod]
    public void AlternateRoomDisableOfARoomWithoutFlipPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        EditorActions.AlternateRoomDisable(scenario.Room1);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void FlipRoomCreateAndDeleteUndoInOrder()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;
        var start = scenario.Fingerprint;

        EditorActions.AlternateRoomEnable(room1, 1);
        var flipRoom = room1.AlternateRoom!;
        var flipped = scenario.Fingerprint;

        EditorActions.AlternateRoomDisable(room1);

        scenario.Editor.UndoManager.Undo();
        Assert.AreEqual(flipped, scenario.Fingerprint);
        Assert.AreSame(flipRoom, room1.AlternateRoom);

        scenario.Editor.UndoManager.Undo();
        Assert.AreEqual(start, scenario.Fingerprint);

        scenario.Editor.UndoManager.Redo();
        Assert.AreEqual(flipped, scenario.Fingerprint);
        Assert.AreSame(flipRoom, room1.AlternateRoom);
    }
}
