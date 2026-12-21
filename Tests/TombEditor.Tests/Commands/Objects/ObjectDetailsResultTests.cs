using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>
/// The answer of <c>objects.get</c> (<see cref="ObjectDetailsResult"/>) compares by its values, its lists item by item, so the answer of an edit equals what <c>objects.get</c> reads after it.
/// </summary>
[TestClass]
public class ObjectDetailsResultTests
{
    [TestMethod]
    public void TheSameObjectReadTwiceIsEqual_AndADifferentItemOfAListMakesTheAnswersDiffer()
    {
        ObjectDetailsResult first = Read(luaValue: "1", triggerCodeBits: 31);
        ObjectDetailsResult again = Read(luaValue: "1", triggerCodeBits: 31);

        Assert.AreNotSame(first.TriggeredBy, again.TriggeredBy);
        Assert.AreNotSame(first.Item?.LuaProperties, again.Item?.LuaProperties);
        Assert.AreEqual(first, again);
        Assert.AreEqual(first.GetHashCode(), again.GetHashCode());

        Assert.AreNotEqual(first, Read(luaValue: "2", triggerCodeBits: 31), "A Lua property differs.");
        Assert.AreNotEqual(first, Read(luaValue: "1", triggerCodeBits: 1), "A trigger differs.");
    }

    // A door with a Lua property and a switch that points at it, each list made anew, as each read of the object makes them.
    private static ObjectDetailsResult Read(string luaValue, int triggerCodeBits)
    {
        var door = new ObjectSummary(0, 3, "moveable", "Door", null, null, 12, "door_main", false);
        var item = new ItemDetails(10, "DOOR_TYPE1", 7, true, false, 3, [new LuaPropertyValue("speed", luaValue)], null);
        var trigger = new TriggerDetails(TriggerType.Switch, TriggerTargetType.Object, null, null, null, null, false, triggerCodeBits);
        TriggerEntry[] triggeredBy = [new TriggerEntry(new ObjectSummary(0, 5, "trigger", "Switch trigger", null, null, null, null, false), "objects-0", trigger)];

        return new ObjectDetailsResult(door, "objects-0", "state-0", null, null, null, null, item, null, null, null, null, null, null, null, null, null, null, null, null, triggeredBy);
    }
}
