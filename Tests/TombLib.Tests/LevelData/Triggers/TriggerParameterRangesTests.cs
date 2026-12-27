using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.NG;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Triggers;

/// <summary>What the target and the extra value of a trigger are picked from in the trigger window (<see cref="NgParameterInfo"/>).</summary>
[TestClass]
public class TriggerParameterRangesTests
{
    [TestMethod]
    public void AVolumeEventTargetNamesAVolumeEventSetInTombEngine_AndTakesAnyNumberElsewhere()
    {
        Assert.AreEqual(NgParameterKind.VolumeEventSets, TargetOf(Settings(TRVersion.Game.TombEngine), TriggerTargetType.VolumeEvent).Kind);
        Assert.AreEqual(NgParameterKind.AnyNumber, TargetOf(Settings(TRVersion.Game.TR4), TriggerTargetType.VolumeEvent).Kind);
    }

    [TestMethod]
    public void AnObjectTargetNamesMoveables_AndACameraTargetNamesCameras()
    {
        Assert.AreEqual(NgParameterKind.MoveablesInLevel, TargetOf(Settings(TRVersion.Game.TR4), TriggerTargetType.Object).Kind);
        Assert.AreEqual(NgParameterKind.CamerasInLevel, TargetOf(Settings(TRVersion.Game.TR4), TriggerTargetType.Camera).Kind);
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
            TriggerParameterUshort[] offered = Choices(TargetOf(level.Settings, type), level);
            TriggerParameterUshort[] kept = Choices(TargetOf(level.Settings, type, existing), level);

            CollectionAssert.AreEqual(Enumerable.Range(0, 10).ToArray(), offered.Select(static choice => (int)choice.Key).ToArray());
            CollectionAssert.AreEqual(new[] { "9", "12" }, kept.Skip(9).Select(static choice => choice.Name).ToArray());
        }

        Assert.IsTrue(NgParameterInfo.TriggerIsValid(level.Settings, existing), "The compiler leaves out a trigger that is not valid, and this one was written before.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFlipMapTargetOfTheOtherEnginesTakesAnyNumber(TRVersion.Game version)
        => Assert.AreEqual(NgParameterKind.AnyNumber, TargetOf(Settings(version), TriggerTargetType.FlipMap).Kind);

    [TestMethod]
    public void TombEngineHasNoPlugins()
        => Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TombEngine).Triggers.HasPlugins);

    [TestMethod]
    [DataRow((ushort)77)]
    [DataRow((ushort)80)]
    public void AFlipEffectThatTakesAnAnimationOfASlot_OffersTheSlotsThatItHasRoomFor(ushort number)
    {
        NgCatalogLoader.EnsureLoaded();

        Level level = Level.CreateSimpleLevel(TRVersion.Game.TRNG);

        foreach (uint slot in new uint[] { 0, 127, 128, 200 })
            InMemoryWad.AddMoveable(level.Settings, new WadMoveableId(slot));

        NgParameterRange extra = NgParameterInfo.GetExtraRange(level.Settings, TriggerType.Trigger, TriggerTargetType.FlipEffect, new TriggerParameterUshort(number), new TriggerParameterUshort(5), null, out _);

        CollectionAssert.AreEqual(new[] { 0, 127 }, Choices(extra, level).Select(static choice => (int)choice.Key).ToArray());
        Assert.IsTrue(extra.ParameterMatches(new TriggerParameterUshort(200), false), "A level that has such a trigger keeps it.");
    }

    private static NgParameterRange TargetOf(LevelSettings settings, TriggerTargetType target, TriggerInstance? existing = null)
        => NgParameterInfo.GetTargetRange(settings, TriggerType.Trigger, target, null, null, existing);

    private static TriggerParameterUshort[] Choices(NgParameterRange range, Level level)
        => [.. range.BuildList(level)!.OfType<TriggerParameterUshort>().OrderBy(static choice => choice.Key)];

    private static LevelSettings Settings(TRVersion.Game version)
        => new() { GameVersion = version };
}
