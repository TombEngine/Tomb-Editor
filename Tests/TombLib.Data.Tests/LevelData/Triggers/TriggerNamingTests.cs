using TombLib.LevelData;
using TombLib.LevelData.Triggers;

namespace TombLib.Data.Tests.LevelData.Triggers;

/// <summary>What a trigger has to do with an object, whichever of its parameters names the object: a plugin of TRNG can take one in each of them.</summary>
[TestClass]
public class TriggerNamingTests
{
    [TestMethod]
    [DataRow(TriggerType.Trigger, TriggerTargetType.Object, TriggerNaming.Triggers, TriggerNaming.Mentions)]
    [DataRow(TriggerType.Antitrigger, TriggerTargetType.Object, TriggerNaming.Triggers, TriggerNaming.Mentions)]
    [DataRow(TriggerType.Trigger, TriggerTargetType.ActionNg, TriggerNaming.ActsOn, TriggerNaming.ActsOn)]
    [DataRow(TriggerType.Heavy, TriggerTargetType.FlipEffect, TriggerNaming.ActsOn, TriggerNaming.ActsOn)]
    [DataRow(TriggerType.Trigger, TriggerTargetType.TimerfieldNg, TriggerNaming.ActsOn, TriggerNaming.ActsOn)]
    [DataRow(TriggerType.ConditionNg, TriggerTargetType.ParameterNg, TriggerNaming.Mentions, TriggerNaming.Mentions)]
    [DataRow(TriggerType.Trigger, TriggerTargetType.Target, TriggerNaming.Mentions, TriggerNaming.Mentions)]
    public void EachParameterCanNameTheObject(TriggerType type, TriggerTargetType targetType, TriggerNaming asTarget, TriggerNaming asOther)
    {
        var door = new MoveableInstance();
        var other = new MoveableInstance();

        TriggerInstance New(ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? extra)
            => new(RectangleInt2.Zero) { TriggerType = type, TargetType = targetType, Target = target, Timer = timer, Extra = extra };

        var number = new TriggerParameterUshort(1);

        Assert.AreEqual(asTarget, New(door, number, null).NamingOf(door));
        Assert.AreEqual(asOther, New(number, door, null).NamingOf(door));
        Assert.AreEqual(asOther, New(number, number, door).NamingOf(door));
        Assert.AreEqual(TriggerNaming.None, New(other, number, other).NamingOf(door));
    }

    [TestMethod]
    public void TheNamedMoveablesAreThoseOfAllParameters_EachOnce()
    {
        var first = new MoveableInstance();
        var second = new MoveableInstance();
        var trigger = new TriggerInstance(RectangleInt2.Zero) { Target = first, Timer = second, Extra = first };

        CollectionAssert.AreEqual(new[] { first, second }, trigger.NamedMoveables().ToArray());

        trigger.Target = new CameraInstance();
        trigger.Timer = trigger.Extra = null;

        Assert.IsFalse(trigger.NamedMoveables().Any());
    }
}
