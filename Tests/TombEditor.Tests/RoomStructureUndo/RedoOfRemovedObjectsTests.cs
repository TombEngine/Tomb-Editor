using TombEditor.Commands.Objects;
using TombEditor.Rooms;
using TombLib;

namespace TombEditor.Tests.RoomStructureUndo;

/// <summary>
/// The redo of a structure step restores the state after the operation, including the objects that the operation removed: they are part of
/// no room any more, so their room link is cleared and their script ID is free again, not left over from the undo.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RedoOfRemovedObjectsTests
{
    [TestMethod]
    public void RedoOfDeleteRoomsLeavesNoRoomLinkAndNoScriptIdOnTheRemovedObjects()
    {
        using var scenario = new RoomStructureScenario();
        var removedPortals = scenario.Room1.Portals.ToList();

        Assert.AreEqual(2, removedPortals.Count);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]));

        // The state after the last redo: room 1 is gone with everything in it and every trigger that pointed at its camera.
        Assert.IsNull(scenario.Level.Rooms[1]);
        Assert.IsNull(scenario.Camera.Room);
        Assert.IsNull(scenario.Light.Room);
        Assert.IsNull(scenario.TriggerInRoom1.Room);
        Assert.IsNull(scenario.TriggerInRoom0.Room, "The trigger in another room that pointed at the camera.");
        Assert.IsNull(scenario.TriggerInRoom3.Room, "The trigger in another room that pointed at the camera.");
        Assert.IsTrue(removedPortals.All(portal => portal.Room is null), "The portals of the deleted room.");
        Assert.IsNull(scenario.Level.GlobalScriptingIdsTable[7], "The script ID of the deleted camera.");
        Assert.IsFalse(scenario.Room0.Triggers.Contains(scenario.TriggerInRoom0));
        Assert.AreSame(scenario.FarCamera, scenario.Level.GlobalScriptingIdsTable[9]);
    }

    [TestMethod]
    public void RedoOfSplitSectorObjectOnSelectionLeavesNoRoomLinkOnTheOldTrigger()
    {
        using var scenario = new RoomStructureScenario();
        var trigger = scenario.TriggerInRoom1;

        scenario.Workspace.Selection.SelectObject(trigger);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(9, 9), End = new VectorInt2(10, 9) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(trigger));

        Assert.IsNull(trigger.Room, "The old trigger was replaced by pieces and is part of no room.");
        CollectionAssert.DoesNotContain(scenario.Room1.Triggers.ToList(), trigger);
    }

    [TestMethod]
    public void RedoOfSplitSectorObjectOnSelectionLeavesNoRoomLinkOnTheOldPortals()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var oppositePortal = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0);

        scenario.Workspace.Selection.SelectRooms([scenario.Room0]);
        scenario.Workspace.Selection.SelectObject(portal);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(19, 5), End = new VectorInt2(19, 8) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(portal));

        Assert.IsNull(portal.Room);
        Assert.IsNull(oppositePortal.Room);
    }
}
