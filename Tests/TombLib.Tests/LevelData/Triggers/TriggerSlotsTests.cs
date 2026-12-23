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
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        TriggerSlot target = TriggerSlots.For(Settings(TRVersion.Game.TR4), TriggerType.Trigger, TriggerTargetType.FlipMap, null, null, null).Target;

        Assert.IsTrue(target.TakesAnyNumber);
        Assert.AreEqual(0x3ff, target.NumberLimit);
        Assert.AreEqual((ushort)1023, target.ResolveNumber(1023, level)?.Key);
        Assert.IsNull(target.ResolveNumber(1024, level), "The compilers keep only the low ten bits of a target.");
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
