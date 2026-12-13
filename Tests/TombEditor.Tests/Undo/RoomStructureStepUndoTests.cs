using TombEditor.Tests.RoomStructureUndo;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Commands that create a room or a portal: each is one structure step, so undo, redo and undo again converge, and the redo
/// brings back the very same room and portal instances.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomStructureStepUndoTests
{
    [TestMethod]
    public void DuplicateRoomUndoRemovesTheCopyAndRedoBringsItBack()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.SelectedRooms = [scenario.Room1];
        scenario.AssertRoundTrip(() => EditorActions.DuplicateRoom(UndoTestSupport.Owner));

        // After the last redo the copy is in the free slot; the undo frees the slot and selects the original again.
        var copy = scenario.Level.Rooms[4];

        Assert.IsNotNull(copy);
        Assert.AreEqual("Room 1 (copy)", copy.Name);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(scenario.Level.Rooms[4]);
        Assert.AreSame(scenario.Room1, scenario.Editor.SelectedRoom);

        scenario.Editor.UndoManager.Redo();

        Assert.AreSame(copy, scenario.Level.Rooms[4]);
    }

    [TestMethod]
    public void DuplicateRoomUndoFreesTheScriptIdsOfTheCopy()
    {
        using var scenario = new RoomStructureScenario();
        var idsBefore = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        scenario.Editor.SelectedRooms = [scenario.Room1];
        EditorActions.DuplicateRoom(UndoTestSupport.Owner);

        var idsAfter = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        Assert.IsTrue(idsAfter > idsBefore, "The copy did not take a script ID.");

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(idsBefore, Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null));
    }
}
