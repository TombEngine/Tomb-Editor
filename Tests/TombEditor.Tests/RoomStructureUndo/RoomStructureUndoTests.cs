using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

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

    [TestMethod]
    public void SplitSectorObjectOnSelectionUndoRestoresTheTriggerAndItsOrder()
    {
        using var scenario = new RoomStructureScenario();
        var trigger = scenario.TriggerInRoom1;
        var later = new TriggerInstance(new RectangleInt2(9, 9, 10, 9)) { TargetType = TriggerTargetType.FinishLevel };
        scenario.Room1.AddObject(scenario.Level, later);

        scenario.Editor.SelectedObject = trigger;
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(9, 9), End = new VectorInt2(10, 9) };

        scenario.AssertRoundTrip(() => EditorActions.SplitSectorObjectOnSelection(trigger));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(trigger, scenario.Editor.SelectedObject);
        CollectionAssert.AreEqual(new[] { trigger, later }, scenario.Room1.Sectors[9, 9].Triggers);
        Assert.AreEqual(new RectangleInt2(8, 8, 11, 10), trigger.Area);
    }

    [TestMethod]
    public void SplitSectorObjectOnSelectionUndoRestoresPortalsOnBothSides()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var oppositePortal = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0);

        scenario.Editor.SelectedRooms = [scenario.Room0];
        scenario.Editor.SelectedObject = portal;
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(19, 5), End = new VectorInt2(19, 8) };

        scenario.AssertRoundTrip(() => EditorActions.SplitSectorObjectOnSelection(portal));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(portal, scenario.Room0.Portals.Single());
        Assert.AreSame(oppositePortal, scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0));
        Assert.AreEqual(new RectangleInt2(19, 1, 19, 18), portal.Area);
    }

    [TestMethod]
    public void SplitSectorObjectOnSelectionWithoutOverlapPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.SelectedObject = scenario.TriggerInRoom1;
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(3, 3) };

        EditorActions.SplitSectorObjectOnSelection(scenario.TriggerInRoom1);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void SplitRoomUndoRemovesTheSplitRoomAndRestoresObjectsAndPortals()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) };

        scenario.AssertRoundTrip(() => EditorActions.SplitRoom(null));

        Assert.AreEqual(4, scenario.Level.ExistingRooms.Count);

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(3, scenario.Level.ExistingRooms.Count);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.AreSame(scenario.Room1, scenario.Camera.Room);
    }

    [TestMethod]
    public void SplitRoomAlongAnEdgeUndoRestoresTheOriginalSize()
    {
        using var scenario = new RoomStructureScenario();
        var size = scenario.Room1.SectorSize;
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(0, 0), End = new VectorInt2(18, 6) };

        scenario.AssertRoundTrip(() => EditorActions.SplitRoom(null));

        Assert.AreNotEqual(size, scenario.Room1.SectorSize);

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(size, scenario.Room1.SectorSize);
    }

    [TestMethod]
    public void SplitRoomWithAFlipRoomUndoRemovesBothSplitRooms()
    {
        using var scenario = new RoomStructureScenario();
        EditorActions.AlternateRoomEnable(scenario.Room1, 1);
        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.SelectedRoom = scenario.Room1;
        scenario.Editor.SelectedSectors = new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) };

        scenario.AssertRoundTrip(() => EditorActions.SplitRoom(null));

        Assert.AreEqual(6, scenario.Level.ExistingRooms.Count);

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(4, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void SplitRoomWithoutASectorSelectionPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        EditorActions.SplitRoom(null);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void CropRoomUndoRestoresTheSectorsObjectsAndPortalsThatTheCropRemoved()
    {
        using var scenario = new RoomStructureScenario();
        var size = scenario.Room1.SectorSize;
        var camera = scenario.Camera;
        var position = camera.Position;

        scenario.AssertRoundTrip(() => EditorActions.CropRoomToArea(scenario.Room1, new RectangleInt2(2, 2, 15, 15), true));

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(size, scenario.Room1.SectorSize);
        Assert.AreEqual(position, camera.Position);
        Assert.AreEqual(2, scenario.Room1.Portals.Count());
    }

    [TestMethod]
    public void CropRoomWithAFlipRoomUndoRestoresBothRooms()
    {
        using var scenario = new RoomStructureScenario();
        EditorActions.AlternateRoomEnable(scenario.Room1, 1);
        scenario.Editor.UndoManager.ClearAll();

        scenario.AssertRoundTrip(() => EditorActions.CropRoomToArea(scenario.Room1, new RectangleInt2(2, 2, 15, 15), false));
    }

    [TestMethod]
    public void MergeRoomsHorizontallyUndoBringsBackTheMergedRooms()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);

        scenario.AssertRoundTrip(() => EditorActions.MergeRoomsHorizontally([scenario.Room1, scenario.Room2], null));

        Assert.IsNotNull(scenario.Level.Rooms[1]);
        Assert.IsNull(scenario.Level.Rooms[2]);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room2, scenario.Level.Rooms[2]);
        Assert.AreSame(scenario.FarCamera, scenario.Level.GlobalScriptingIdsTable[9]);
        Assert.AreSame(scenario.Room2, scenario.FarCamera.Room);
    }

    [TestMethod]
    public void MergeRoomsHorizontallyWithFlipRoomsUndoRestoresAllRooms()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        EditorActions.AlternateRoomEnable(scenario.Room1, 1);
        EditorActions.AlternateRoomEnable(scenario.Room2, 2);
        scenario.Editor.UndoManager.ClearAll();

        scenario.AssertRoundTrip(() => EditorActions.MergeRoomsHorizontally([scenario.Room1, scenario.Room2], null));
    }

    [TestMethod]
    public void MergeRoomsHorizontallyOfOneRoomPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        EditorActions.MergeRoomsHorizontally([scenario.Room1], null);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void TransformRoomsUndoPutsTheOriginalRoomInstancesBackIntoTheirSlots()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Editor.SelectedRooms = [scenario.Room0, scenario.Room1, scenario.Room2];
        var rotation = new RectTransformation { QuadrantRotation = 1 };

        scenario.AssertRoundTrip(() => Assert.IsTrue(EditorActions.TransformSelectedRooms(rotation, _ => false)));

        Assert.AreNotSame(scenario.Room1, scenario.Level.Rooms[1]);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room1, scenario.Level.Rooms[1]);
        Assert.AreSame(scenario.Room1, scenario.Camera.Room);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        CollectionAssert.AreEqual(new[] { scenario.Room0, scenario.Room1, scenario.Room2 }, scenario.Editor.SelectedRooms.ToArray());
    }

    [TestMethod]
    public void TransformRoomsMirrorWithFlipRoomsUndoRestoresBothVersions()
    {
        using var scenario = new RoomStructureScenario();
        EditorActions.AlternateRoomEnable(scenario.Room1, 1);
        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.SelectedRooms = [scenario.Room0, scenario.Room1, scenario.Room2];
        var mirror = new RectTransformation { MirrorX = true };

        scenario.AssertRoundTrip(() => Assert.IsTrue(EditorActions.TransformSelectedRooms(mirror, _ => false)));
    }

    [TestMethod]
    public void TransformRoomsUndoRestoresPortalsToRoomsOutsideTheSelection()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Editor.SelectedRooms = [scenario.Room1];
        var rotation = new RectTransformation { QuadrantRotation = -1 };
        var portalInRoom0 = scenario.Room0.Portals.Single();
        var portalInRoom2 = scenario.Room2.Portals.Single();

        scenario.AssertRoundTrip(() => Assert.IsTrue(EditorActions.TransformSelectedRooms(rotation, _ => true)));

        Assert.IsFalse(scenario.Room0.Portals.Any());

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(portalInRoom0, scenario.Room0.Portals.Single());
        Assert.AreSame(portalInRoom2, scenario.Room2.Portals.Single());
    }

    [TestMethod]
    public void TransformRoomsDeclinedByTheUserChangesAndPushesNothing()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Editor.SelectedRooms = [scenario.Room1];
        var before = scenario.Fingerprint;

        var result = EditorActions.TransformSelectedRooms(new RectTransformation { QuadrantRotation = 1 }, _ => false);

        Assert.IsFalse(result);
        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }
}
