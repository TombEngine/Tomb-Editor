using TestSupport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>A trigger that is moved off a sector and back takes its old place among the triggers of the sector, which the compilers and the editor read in order.</summary>
[TestClass]
public class SectorTriggerPlacesTests
{
    [TestMethod]
    public void TheCaptureOfATrigger_PutsItBackAtItsPlaceOnEverySectorItCovered()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Hall", 10, 10).Room;
        var first = new TriggerInstance(new RectangleInt2(2, 2, 2, 3));
        var second = new TriggerInstance(new RectangleInt2(2, 3, 3, 3));
        var third = new TriggerInstance(new RectangleInt2(2, 3, 2, 3));

        foreach (TriggerInstance trigger in new[] { first, second, third })
            room.AddObject(builder.Level, trigger);

        Func<ObjectState> capture = ObjectStateCaptures.Trigger(first);
        ObjectState undo = capture();

        ObjectStateCaptures.MoveTrigger(room, first, new RectangleInt2(5, 5, 5, 5));
        CollectionAssert.AreEqual(new[] { second, third }, room.Sectors[2, 3].Triggers);

        ObjectState redo = capture();

        undo.Restore();

        Assert.AreEqual(new RectangleInt2(2, 2, 2, 3), first.Area);
        CollectionAssert.AreEqual(new[] { first, second, third }, room.Sectors[2, 3].Triggers, "The trigger is first again.");
        CollectionAssert.AreEqual(new[] { first }, room.Sectors[2, 2].Triggers);
        Assert.AreEqual(0, room.Sectors[5, 5].Triggers.Count);

        redo.Restore();

        CollectionAssert.AreEqual(new[] { second, third }, room.Sectors[2, 3].Triggers);
        CollectionAssert.AreEqual(new[] { first }, room.Sectors[5, 5].Triggers);
    }
}
