using System.Numerics;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Deleting portals: a portal exists on both sides (and in the flip rooms), so the delete is a room structure step that brings back
/// the same portal instances and the sector links on every side. A selection that mixes portals with other objects is one step.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalDeleteUndoTests
{
    private const int PortalX = Room.DefaultRoomDimensions - 1;

    [TestMethod]
    public void PortalComesBackOnBothSidesAsTheSameInstances()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var opposite = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal]));

        Assert.IsNull(portal.Room);
        Assert.IsNull(opposite.Room);
        Assert.IsNull(scenario.Room0.Sectors[PortalX, 1].WallPortal);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room0, portal.Room);
        Assert.AreSame(scenario.Room1, opposite.Room);
        Assert.AreSame(portal, scenario.Room0.Sectors[PortalX, 1].WallPortal);
        Assert.AreSame(opposite, scenario.Room1.Sectors[0, 1].WallPortal);
    }

    [TestMethod]
    public void PortalAndItsOppositeInOneSelectionAreOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var opposite = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal, opposite]));
    }

    [TestMethod]
    public void PortalOfTheMiddleRoomTakesNothingFromItsNeighborsOnTheOtherSide()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room2);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal]));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(portal, scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room2));
        Assert.AreEqual(1, scenario.Room0.Portals.Count());
    }

    [TestMethod]
    public void PortalAndObjectsOfTheSameRoomsAreOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();

        // The camera and the light live in room 1, which the portal touches; three triggers in three rooms point at the camera.
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera, portal, scenario.Light]));

        Assert.IsNull(scenario.Camera.Room);

        scenario.Editor.UndoManager.Undo();

        CollectionAssert.AreEqual(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light }, scenario.Room1.Objects.ToList());
        Assert.AreSame(scenario.Room3, scenario.TriggerInRoom3.Room);
        Assert.AreSame(scenario.Camera, scenario.TriggerInRoom3.Target);
        Assert.AreSame(portal, scenario.Room0.Sectors[PortalX, 1].WallPortal);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
    }

    [TestMethod]
    public void PortalAndAnObjectOfAnotherRoomAreOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();

        // Room 4 has no portal and no trigger holder in common with the portal's rooms, so only the object entry knows its camera.
        var outside = new Room(scenario.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 4") { Position = new VectorInt3(0, 0, 80) };
        var camera = new CameraInstance { Position = new Vector3(3072.0f, 0.0f, 3072.0f) };
        var trigger = new TriggerInstance(new RectangleInt2(5, 6, 5, 6)) { TargetType = TriggerTargetType.Camera, Target = camera };

        scenario.Level.Rooms[4] = outside;
        outside.AddObject(scenario.Level, camera);
        scenario.Room0.AddObject(scenario.Level, trigger);
        scenario.Editor.UndoManager.ClearAll();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal, camera]));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(outside, camera.Room);
        Assert.AreSame(scenario.Room0, trigger.Room);
        Assert.AreSame(portal, scenario.Room0.Sectors[PortalX, 1].WallPortal);
    }

    [TestMethod]
    public void PortalAndGhostBlockAreOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var ghost = new GhostBlockInstance();

        Assert.IsTrue(scenario.Editor.Service<GhostBlockPlacing>().TryPlace(scenario.Room1, new VectorInt2(8, 8), ghost));
        scenario.Editor.UndoManager.ClearAll();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([ghost, portal]));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room1, ghost.Room);
        Assert.AreSame(ghost, scenario.Room1.Sectors[8, 8].GhostBlock);
        Assert.AreSame(portal, scenario.Room0.Sectors[PortalX, 1].WallPortal);
    }

    [TestMethod]
    public void PortalsOfTheFlipRoomsComeBackToo()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);
        var portal = scenario.Room0.Portals.Single();
        var flipPortals = flip.Portals.ToList();
        var flipPortalsToRoom0 = flipPortals.Where(candidate => candidate.AdjoiningRoom == scenario.Room0).ToList();

        Assert.IsTrue(flipPortalsToRoom0.Count > 0, "The flip room has no portal to room 0 to delete with the portal.");

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal]));

        Assert.IsTrue(flipPortalsToRoom0.All(candidate => candidate.Room is null), "The portals of the flip room were not deleted with the portal.");

        scenario.Editor.UndoManager.Undo();

        CollectionAssert.AreEquivalent(flipPortals, flip.Portals.ToList());
    }

    [TestMethod]
    public void PortalOfAFlipRoomCanBeDeletedAndComesBack()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);
        var portal = flip.Portals.First();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal]));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(flip, portal.Room);
    }

    [TestMethod]
    public void LuaNameThatObjectsOutsideTheRoomsSharedBeforeTheDeleteDoesNotBlockTheUndo()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var messages = new List<string>();
        var portal = scenario.Room0.Portals.Single();

        scenario.Camera.LuaName = "shared";
        AddOutsideTwin(scenario, "shared");
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        // An old level can hold duplicate names; the portal delete and its undo keep working there.
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal]));

        Assert.AreEqual(0, messages.Count, string.Join("; ", messages));

        // The camera is recorded by the step and the twin is not, so the name check had something to refuse on.
        var snapshot = scenario.PeekUndoInstance().Snapshot;

        CollectionAssert.Contains(snapshot.Rooms.ToList(), scenario.Room1);
        CollectionAssert.Contains(snapshot.CapturedObjects.ToList(), scenario.Camera);
        CollectionAssert.DoesNotContain(snapshot.Rooms.ToList(), scenario.Level.Rooms[4]);
    }

    [TestMethod]
    public void LuaNameThatAnObjectOutsideTheRoomsTookAfterTheDeleteRefusesTheUndo()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var messages = new List<string>();
        var portal = scenario.Room0.Portals.Single();

        scenario.Camera.LuaName = "unique";
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);
        AddOutsideTwin(scenario, "unique");

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(portal.Room);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    // A camera in a room that no portal or trigger of the portal's rooms reaches.
    private static void AddOutsideTwin(RoomStructureScenario scenario, string luaName)
    {
        var outside = new Room(scenario.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 4") { Position = new VectorInt3(0, 0, 80) };

        scenario.Level.Rooms[4] = outside;
        outside.AddObject(scenario.Level, new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f), LuaName = luaName });
    }

    [TestMethod]
    public void EarlierGeometryStepsOfBothRoomsStayValid()
    {
        using var scenario = new RoomStructureScenario();
        var messages = new List<string>();
        var portal = scenario.Room0.Portals.Single();

        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        int floor0 = scenario.Room0.Sectors[5, 5].Floor.XnZn;
        int floor1 = scenario.Room1.Sectors[5, 5].Floor.XnZn;

        scenario.Editor.UndoManager.PushGeometryChanged(scenario.Room0);
        scenario.Room0.Sectors[5, 5].Floor.XnZn += 256;
        scenario.Editor.UndoManager.PushGeometryChanged(scenario.Room1);
        scenario.Room1.Sectors[5, 5].Floor.XnZn += 256;

        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);

        scenario.Editor.UndoManager.Undo(); // The portal.
        scenario.Editor.UndoManager.Undo(); // Room 1.

        Assert.AreEqual(floor1, scenario.Room1.Sectors[5, 5].Floor.XnZn);

        scenario.Editor.UndoManager.Undo(); // Room 0.

        Assert.AreEqual(floor0, scenario.Room0.Sectors[5, 5].Floor.XnZn);
        Assert.AreEqual(0, messages.Count, string.Join("; ", messages));
        Assert.AreSame(portal, scenario.Room0.Sectors[PortalX, 1].WallPortal);
    }

    [TestMethod]
    public void GeometryChangeAfterTheDeleteIsUndoneBeforeThePortalComesBack()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();

        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);

        int floor = scenario.Room1.Sectors[5, 5].Floor.XnZn;

        scenario.Editor.UndoManager.PushGeometryChanged(scenario.Room1);
        scenario.Room1.Sectors[5, 5].Floor.XnZn += 256;

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(floor, scenario.Room1.Sectors[5, 5].Floor.XnZn);
        Assert.IsNull(portal.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room0, portal.Room);
        Assert.AreEqual(floor, scenario.Room1.Sectors[5, 5].Floor.XnZn);
    }

    [TestMethod]
    public void DeletingAPortalEndsTheRedoOfTheStepsBeforeIt()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();

        scenario.Editor.Service<RoomDeletion>().Delete([scenario.Room3]);
        scenario.Editor.UndoManager.Undo();

        Assert.IsTrue(scenario.Editor.UndoManager.RedoPossible);

        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);

        Assert.IsNull(portal.Room);
        Assert.IsFalse(scenario.Editor.UndoManager.RedoPossible, "The redo could bring back the deleted portal.");
        Assert.IsTrue(scenario.Editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void DeletingNothingThatIsLeftPushesNothing()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();

        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);
        scenario.Editor.UndoManager.ClearAll();

        // The portal is gone already: a second delete of the same instance has nothing to record.
        scenario.Editor.Service<ObjectDeletion>().Delete([portal]);

        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
    }
}
