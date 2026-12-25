using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Triggers;

[TestClass]
public class TriggerSlotsTests
{
    [TestMethod]
    public void AVolumeEventTargetNamesAVolumeEventSetInTombEngine_AndTakesAnyNumberElsewhere()
    {
        TriggerSlots ten = TriggerSlots.For(Settings(TRVersion.Game.TombEngine), TriggerType.Trigger, TriggerTargetType.VolumeEvent, null, null, null);
        TriggerSlots tr4 = TriggerSlots.For(Settings(TRVersion.Game.TR4), TriggerType.Trigger, TriggerTargetType.VolumeEvent, null, null, null);

        Assert.AreEqual(TriggerEventSetKind.Volume, ten.Target.EventSets);
        Assert.IsFalse(ten.Target.TakesNumbers);
        Assert.IsNull(tr4.Target.EventSets);
        Assert.IsTrue(tr4.Target.TakesAnyNumber);
    }

    [TestMethod]
    public void AnObjectTargetNamesMoveables_AndACameraTargetNamesCameras()
    {
        LevelSettings settings = Settings(TRVersion.Game.TR4);

        CollectionAssert.AreEqual(new[] { TriggerObjectKind.Moveable }, TriggerSlots.For(settings, TriggerType.Trigger, TriggerTargetType.Object, null, null, null).Target.ObjectKinds.ToArray());
        CollectionAssert.AreEqual(new[] { TriggerObjectKind.Camera }, TriggerSlots.For(settings, TriggerType.Trigger, TriggerTargetType.Camera, null, null, null).Target.ObjectKinds.ToArray());
    }

    [TestMethod]
    public void AFlipMapTargetKeepsTheTenBitsThatTheCompilersWrite()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TRNG);
        TriggerSlot target = TriggerSlots.For(Settings(TRVersion.Game.TRNG), TriggerType.Trigger, TriggerTargetType.FlipMap, null, null, null).Target;

        Assert.IsTrue(target.TakesAnyNumber);
        Assert.AreEqual(0x3ff, target.NumberLimit);
        Assert.AreEqual((ushort)1023, target.ResolveNumber(1023, level)?.Key);
        Assert.IsNull(target.ResolveNumber(1024, level), "The compilers keep only the low ten bits of a target.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    public void AFlipMapTargetOffersTheTenFlipMapsThatTheGameHas_AndATriggerKeepsAHigherOne(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        var existing = new TriggerInstance(RectangleInt2.Zero) { TargetType = TriggerTargetType.FlipOn, Target = new TriggerParameterUshort(12), Timer = new TriggerParameterUshort(0) };

        foreach (TriggerTargetType type in new[] { TriggerTargetType.FlipMap, TriggerTargetType.FlipOn, TriggerTargetType.FlipOff })
        {
            TriggerSlot offered = TriggerSlots.For(level.Settings, TriggerType.Trigger, type, null, null, null).Target;
            TriggerSlot kept = TriggerSlots.For(level.Settings, TriggerType.Trigger, type, null, null, null, existing).Target;

            CollectionAssert.AreEqual(Enumerable.Range(0, 10).ToArray(), offered.Choices(level)?.Select(static choice => choice.Number).ToArray());
            CollectionAssert.AreEqual(new[] { "9", "12" }, kept.Choices(level)?.Skip(9).Select(static choice => choice.Name).ToArray());
            Assert.IsNull(offered.ResolveNumber(12, level));
        }

        Assert.IsTrue(TriggerSlots.IsValid(level.Settings, existing), "The compiler leaves out a trigger that is not valid, and this one was written before.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFlipMapTargetOfTheOtherEnginesTakesAnyNumber(TRVersion.Game version)
        => Assert.IsTrue(TriggerSlots.For(Settings(version), TriggerType.Trigger, TriggerTargetType.FlipMap, null, null, null).Target.TakesAnyNumber);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ATimerTakesANegativeNumber_AndIsReadBackAsTheTriggerWindowShowsIt(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        TriggerSlots slots = TriggerSlots.For(level.Settings, TriggerType.Trigger, TriggerTargetType.Object, null, null, null);

        foreach (int number in new[] { -128, -5, 0, 5, 255 })
        {
            TriggerParameterUshort stored = slots.Timer.ResolveNumber(number, level) ?? throw new AssertFailedException($"The timer takes {number}.");

            Assert.AreEqual(unchecked((ushort)number), stored.Key);
            Assert.AreEqual(number, slots.Timer.NumberOf(stored));
        }

        Assert.IsNull(slots.Timer.ResolveNumber(-129, level));
        Assert.IsNull(slots.Timer.ResolveNumber(256, level));
        Assert.IsNull(TriggerSlots.For(level.Settings, TriggerType.Trigger, TriggerTargetType.PlayAudio, null, null, null).Target.ResolveNumber(-1, level), "Only a timer goes below 0.");
    }

    [TestMethod]
    public void ThePluginIsUnusedOutsideTrng()
    {
        TriggerSlots slots = TriggerSlots.For(Settings(TRVersion.Game.TombEngine), TriggerType.Trigger, TriggerTargetType.FlipEffect, null, null, null);

        Assert.IsTrue(slots.Plugin.IsUnused);
    }

    [TestMethod]
    [DataRow((ushort)77)]
    [DataRow((ushort)80)]
    public void AFlipEffectThatTakesAnAnimationOfASlot_OffersTheSlotsThatItHasRoomFor(ushort number)
    {
        NgCatalogLoader.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(TRVersion.Game.TRNG);

        foreach (uint slot in new uint[] { 0, 127, 128, 200 })
            InMemoryWad.AddMoveable(level.Settings, new WadMoveableId(slot));

        TriggerSlot extra = TriggerSlots.For(level.Settings, TriggerType.Trigger, TriggerTargetType.FlipEffect, new TriggerParameterUshort(number), new TriggerParameterUshort(5), null).Extra;

        CollectionAssert.AreEqual(new[] { 0, 127 }, extra.Choices(level)?.Select(static choice => choice.Number).ToArray());
        Assert.IsTrue(extra.Accepts(new TriggerParameterUshort(200)), "A level that has such a trigger keeps it.");
    }

    private static LevelSettings Settings(TRVersion.Game version)
        => new() { GameVersion = version };
}
