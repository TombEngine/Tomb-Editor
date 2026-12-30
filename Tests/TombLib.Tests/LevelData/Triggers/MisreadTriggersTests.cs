using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.NG;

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

        Assert.AreEqual(expected, NgParameterInfo.GetTriggerTypeRange(settings).Contains(TriggerType.Antitrigger));
        Assert.IsTrue(NgParameterInfo.GetTriggerTypeRange(settings, existing).Contains(TriggerType.Antitrigger));
        Assert.IsTrue(NgParameterInfo.TriggerIsValid(settings, existing), "The compiler leaves out a trigger that is not valid, and this one was written before.");
        Assert.AreEqual(expected ? 0 : 1, TriggerMisreads.Of(settings, existing).Count());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TR5, false)]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void ASecretIsNoTargetInTr5(TRVersion.Game version, bool expected)
    {
        var settings = new LevelSettings { GameVersion = version };
        var existing = new TriggerInstance(RectangleInt2.Zero) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(2), Timer = new TriggerParameterUshort(0) };

        Assert.AreEqual(expected, NgParameterInfo.GetTargetTypeRange(settings, TriggerType.Trigger).Contains(TriggerTargetType.Secret));
        Assert.IsTrue(NgParameterInfo.GetTargetTypeRange(settings, TriggerType.Trigger, existing).Contains(TriggerTargetType.Secret));
        Assert.IsTrue(NgParameterInfo.TriggerIsValid(settings, existing), "The compiler leaves out a trigger that is not valid, and this one was written before.");
        Assert.AreEqual(expected ? 0 : 1, TriggerMisreads.Of(settings, existing).Count());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "LEVEL2.PHD comes after LEVEL1.PHD")]
    [DataRow(TRVersion.Game.TR5, "in the script")]
    public void AFinishTriggerOffersTheNextLevelOnly_WhereTheGameTakesNoOther_AndKeepsAnotherNumber(TRVersion.Game version, string advice)
    {
        Level level = Level.CreateSimpleLevel(version);
        var existing = new TriggerInstance(RectangleInt2.Zero) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(0) };

        CollectionAssert.AreEqual(new[] { "0: The next level" }, ChoicesFor(null));
        CollectionAssert.AreEqual(new[] { "0: The next level", "3: 3" }, ChoicesFor(existing));
        Assert.IsTrue(NgParameterInfo.TriggerIsValid(level.Settings, existing));

        TriggerMisread misread = TriggerMisreads.Of(level.Settings, existing).Single();
        StringAssert.Contains(misread.Problem.ToString(), "always goes to the next level");
        StringAssert.Contains(misread.Advice.ToString(), advice);

        existing.Target = new TriggerParameterUshort(0);
        Assert.AreEqual(0, TriggerMisreads.Of(level.Settings, existing).Count());

        string[] ChoicesFor(TriggerInstance? trigger)
            => [.. NgParameterInfo.GetTargetRange(level.Settings, TriggerType.Trigger, TriggerTargetType.FinishLevel, null, null, trigger).BuildList(level)!.OfType<TriggerParameterUshort>().Select(static choice => $"{choice.Key}: {choice.Name}")];
    }

    [TestMethod]
    public void AFinishTriggerOfTr1XGoesToTheLevelThatItNames()
    {
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TR1X };
        var existing = new TriggerInstance(RectangleInt2.Zero) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(0) };

        Assert.AreEqual(NgParameterKind.AnyNumber, NgParameterInfo.GetTargetRange(settings, TriggerType.Trigger, TriggerTargetType.FinishLevel, null, null).Kind);
        Assert.AreEqual(0, TriggerMisreads.Of(settings, existing).Count());
    }
}
