using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;

namespace TombLib.Tests.LevelData.Triggers;

/// <summary>Which trigger of a sector sets it up, and which triggers act: the order of the level file.</summary>
[TestClass]
public class SectorTriggerChainTests
{
    [TestMethod]
    public void TheOldestTriggerSetsTheSectorUp_AndEveryTriggerActs()
    {
        SectorTriggerChain chain = Chain(TriggerType.Trigger, TriggerType.Pad);

        Assert.AreEqual(TriggerType.Trigger, chain.Setup?.TriggerType);
        Assert.IsFalse(chain.WaitsForObject);
        Assert.AreEqual(2, chain.Actions.Count());
    }

    [TestMethod]
    [DataRow(TriggerType.Key, true)]
    [DataRow(TriggerType.Switch, true)]
    [DataRow(TriggerType.Pickup, true)]
    [DataRow(TriggerType.Heavy, false)]
    public void ALeadingTypeSetsTheSectorUpWhereverItStands_AndOnlyAnObjectThatIsWaitedForTakesTheFirstAction(TriggerType type, bool waits)
    {
        SectorTriggerChain chain = Chain(TriggerType.Trigger, type, TriggerType.Trigger);

        Assert.AreEqual(type, chain.Setup?.TriggerType);
        Assert.AreEqual(waits, chain.WaitsForObject);
        Assert.AreEqual(waits ? 2 : 3, chain.Actions.Count());
    }

    [TestMethod]
    public void ATriggerThatTheEngineDoesNotHaveIsNotInTheChain()
    {
        SectorTriggerChain chain = Chain(TriggerType.ConditionNg, TriggerType.Trigger);

        Assert.AreEqual(TriggerType.Trigger, chain.Setup?.TriggerType, "Only the extended trigger set has conditions.");
        Assert.AreEqual(1, chain.Triggers.Count);
        Assert.IsNull(Chain().Setup);
    }

    // The triggers of one sector of a level for the original TR4 engine, in the order they were placed.
    private static SectorTriggerChain Chain(params TriggerType[] types)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Hall", 4, 4);

        foreach (TriggerType type in types)
        {
            room.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
            {
                TriggerType = type,
                TargetType = TriggerTargetType.FinishLevel,
                Target = new TriggerParameterUshort(0),
                Timer = new TriggerParameterUshort(0)
            });
        }

        return SectorTriggerChain.Of(builder.Build().Settings, room.Room.Sectors[1, 1]);
    }
}
