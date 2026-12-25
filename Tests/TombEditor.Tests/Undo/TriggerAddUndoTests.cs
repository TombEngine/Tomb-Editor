using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The undo of an add of triggers removes them, and the redo puts them back at their places in the trigger lists of their sectors, after the
/// triggers that were there before.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriggerAddUndoTests
{
    [TestMethod]
    public void TriggersAddedInOneStepAreUndoneAndRedone_InTheOrderOfTheSectorLists()
    {
        using var scenario = new RoomStructureScenario();
        var area = new RectangleInt2(8, 8, 9, 9);
        var first = new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.Camera };
        var second = new TriggerInstance(area) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(5) };

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<TriggerPlacing>().Place(scenario.Room1, area, [first, second]));

        CollectionAssert.AreEqual(new[] { scenario.TriggerInRoom1, first, second }, scenario.Room1.Sectors[8, 9].Triggers, "The redo keeps the order of the triggers of a sector.");
        Assert.IsFalse(scenario.Editor.UndoManager.RedoPossible);
        Assert.IsTrue(scenario.Editor.UndoManager.UndoPossible);
    }
}
