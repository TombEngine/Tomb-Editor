using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.NG;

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

    [TestMethod]
    public void OnlyTheConditionsForWhichTheEngineSetsNoCodeBits_LeaveThemToTheLevel()
    {
        // The conditions for which the engine does not set the five bits itself.
        int[] left = [1, 2, 15, 17, 18, 19, 26, 27, 28, 30, 31, 33, 34, 35, 46, 47, 48, 49, 50, 51, 56, 57, 58, 59, 81, 85, 86, 87, 88, 89, 90, 91, 92];

        NgCatalogLoader.EnsureLoaded();

        LevelSettings settings = new LevelBuilder(TRVersion.Game.TRNG).Build().Settings;
        int[] conditions = [.. NgCatalog.Instance.ConditionTrigger.MainList.Keys.Where(number => SectorTriggerChain.HasCodeBits(settings, Condition(number))).Select(static number => (int)number)];

        CollectionAssert.AreEqual(left, conditions);
        Assert.IsTrue(SectorTriggerChain.HasCodeBits(settings, new TriggerInstance(default) { TriggerType = TriggerType.Heavy }));

        static TriggerInstance Condition(ushort number)
            => new(default) { TriggerType = TriggerType.ConditionNg, TargetType = TriggerTargetType.ParameterNg, Timer = new TriggerParameterUshort(number) };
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
