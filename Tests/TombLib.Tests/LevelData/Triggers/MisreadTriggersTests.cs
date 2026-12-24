using TombLib.LevelData;
using TombLib.LevelData.Triggers;

namespace TombLib.Tests.LevelData.Triggers;

/// <summary>The trigger types and target types that an engine does not know: they are not offered, and a trigger that has one is still part of the level.</summary>
[TestClass]
public class MisreadTriggersTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false)]
    [DataRow(TRVersion.Game.TR2, true)]
    [DataRow(TRVersion.Game.TR3, true)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TR1X, true)]
    [DataRow(TRVersion.Game.TRNG, true)]
    public void AnAntitriggerIsOfferedFromTr2On_AndInTr1X(TRVersion.Game version, bool expected)
    {
        var settings = new LevelSettings { GameVersion = version };
        var existing = new TriggerInstance(RectangleInt2.Zero) { TriggerType = TriggerType.Antitrigger, TargetType = TriggerTargetType.FlipMap, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) };

        Assert.AreEqual(expected, TriggerSlots.TypesOf(settings).Contains(TriggerType.Antitrigger));
        Assert.IsTrue(TriggerSlots.TypesOf(settings, existing).Contains(TriggerType.Antitrigger));
        Assert.IsTrue(TriggerSlots.IsValid(settings, existing), "The compiler leaves out a trigger that is not valid, and this one was written before.");
        Assert.AreEqual(expected ? 0 : 1, TriggerMisreads.Of(settings, existing).Count());
    }
}
