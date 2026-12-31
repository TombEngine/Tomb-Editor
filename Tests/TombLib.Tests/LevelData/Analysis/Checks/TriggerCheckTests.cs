using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>
/// The check of the triggers: those that the compiler leaves out, those whose event set is gone, and the values that the setup trigger of a sector overrides, with no warning for the usual
/// ways to put several triggers on a sector.
/// </summary>
[TestClass]
public class TriggerCheckTests
{
    private const byte AllBits = 0x1F;

    // Slots of Tomb Engine.
    private const uint Wolf = 100;
    private const uint Sarcophagus = 421;
    private const uint PuzzleItem = 500;
    private const uint PuzzleHole = 668;
    private const uint Lever = 800;
    private const uint Pulley = 830;
    private const uint Door = 850;

    [TestMethod]
    public void ATriggerThatTheEngineDoesNotHaveIsOneError_HoweverManySectorsItCovers()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        rig.Add(TriggerTargetType.FinishLevel);
        rig.Add(TriggerTargetType.FinishLevel, TriggerType.ConditionNg, area: new RectangleInt2(2, 2, 4, 4));

        LevelFinding finding = rig.Run().Single();

        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        Assert.AreEqual(new VectorInt2(2, 2), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "leaves out");
        StringAssert.EndsWith(finding.Message.ToString(), ": TR4 does not take the trigger type ConditionNg.");
    }

    [TestMethod]
    public void ATriggerThatIsLeftOutNamesTheValueThatTheEngineDoesNotTake()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        TriggerInstance trigger = rig.Add(TriggerTargetType.VolumeEvent);

        void AssertNames(string value)
            => StringAssert.EndsWith(rig.Run().Single().Message.ToString(), ": TR4 does not take " + value + ".");

        AssertNames("the target type VolumeEvent");

        trigger.TargetType = TriggerTargetType.Camera;
        trigger.Target = null;
        AssertNames("its target (none)");

        trigger.TargetType = TriggerTargetType.FinishLevel;
        trigger.Target = new TriggerParameterUshort(1);
        trigger.Extra = new TriggerParameterUshort(3);
        AssertNames("its extra value (3)");
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, TriggerTargetType.ActionNg, (ushort)60000, 100, "the action in its timer (60000)")]
    [DataRow(TriggerType.ConditionNg, TriggerTargetType.ParameterNg, (ushort)60000, 100, "the condition in its timer (60000)")]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipEffect, (ushort)5, 60000, "its target (60000)")]
    [DataRow(TriggerType.ConditionNg, TriggerTargetType.ParameterNg, (ushort)2, -1, "its target (none)")]
    public void TheNumberOfAnUnknownActionIsNamed_AndNotTheValuesThatDependOnIt(TriggerType type, TriggerTargetType targetType, ushort timer, int target, string named)
    {
        NgCatalogLoader.EnsureLoaded();

        Rig rig = Rig.Create(TRVersion.Game.TRNG);
        TriggerInstance trigger = rig.Add(targetType, type, timer: timer);
        trigger.Target = target < 0 ? null : new TriggerParameterUshort((ushort)target);

        StringAssert.EndsWith(rig.Run().Single().Message.ToString(), " does not take " + named + ".");
    }

    [TestMethod]
    public void AValueThatTheEngineDoesNotTakeAsItIsMeantIsAWarning()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR2);
        rig.Add(TriggerTargetType.FlipMap, target: new TriggerParameterUshort(9));
        rig.Add(TriggerTargetType.FlipMap, target: new TriggerParameterUshort(12), area: new RectangleInt2(2, 2, 2, 2));

        LevelFinding finding = rig.Run().Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        Assert.AreEqual(new VectorInt2(2, 2), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "names the flip map 12, but TR2 has room for 0 to 9");
        StringAssert.Contains(finding.Suggestion?.ToString(), "from 0 to 9");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 0, true)]
    [DataRow(TRVersion.Game.TR1, 4, false)]
    [DataRow(TRVersion.Game.TR1, 11, false)]
    [DataRow(TRVersion.Game.TR1, 12, true)]
    [DataRow(TRVersion.Game.TR1, 13, true)]
    [DataRow(TRVersion.Game.TR1, 14, true)]
    [DataRow(TRVersion.Game.TR1, 16, false)]
    [DataRow(TRVersion.Game.TR1, 17, true)]
    [DataRow(TRVersion.Game.TR1X, 0, false)]
    [DataRow(TRVersion.Game.TR2, 17, false)]
    public void AFlipEffectThatTr1CannotRunIsAWarning(TRVersion.Game version, int effect, bool found)
    {
        Rig rig = Rig.Create(version);
        rig.Add(TriggerTargetType.FlipMap, target: new TriggerParameterUshort(0));
        rig.Add(TriggerTargetType.FlipEffect, target: new TriggerParameterUshort((ushort)effect), timer: 5);

        LevelFinding[] findings = rig.Run().Where(static finding => finding.Message.ToString().Contains("names the flip effect", StringComparison.Ordinal)).ToArray();

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0].Suggestion!.ToString().Contains("4, 5, 6, 7, 8, 9, 10, 11, 15, 16,", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, true)]
    [DataRow(TRVersion.Game.TR2, false)]
    [DataRow(TRVersion.Game.TR1X, false)]
    public void AFlipEffectOfTr1WithoutAFlipMapInItsSectorIsAWarning(TRVersion.Game version, bool found)
    {
        Rig rig = Rig.Create(version);
        rig.Add(TriggerTargetType.FlipEffect, target: new TriggerParameterUshort(5), area: new RectangleInt2(2, 2, 3, 2));

        Assert.AreEqual(found ? 1 : 0, rig.Run().Length, "It covers two sectors and is one finding.");

        rig.Add(TriggerTargetType.FlipOn, target: new TriggerParameterUshort(0), area: new RectangleInt2(2, 2, 2, 2));
        LevelFinding[] findings = rig.Run();

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0].Sector == new VectorInt2(3, 2), "Only one of the two sectors flips the rooms.");

        rig.Add(TriggerTargetType.FlipMap, target: new TriggerParameterUshort(0), area: new RectangleInt2(3, 2, 3, 2));

        Assert.AreEqual(0, rig.Run().Length);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 0)]
    [DataRow(TRVersion.Game.TR1X, 1)]
    public void TheTimerOfAFlipEffectIsNotMissedInTr1_WhichDoesNotReadIt(TRVersion.Game version, int expected)
    {
        Rig rig = Rig.Create(version);
        rig.Add(TriggerTargetType.FlipMap, target: new TriggerParameterUshort(0));
        rig.Add(TriggerTargetType.FlipEffect, target: new TriggerParameterUshort(5), timer: 7);

        Assert.AreEqual(expected, rig.Run().Count(static finding => finding.Message.ToString().Contains("the timer 7", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ATriggerWhoseEventSetIsGoneIsAnError_AndOneWithItsSetPasses()
    {
        Rig rig = Rig.Create(TRVersion.Game.TombEngine);
        var set = new VolumeEventSet { Name = "Bell" };
        rig.Level.Settings.VolumeEventSets.Add(set);
        TriggerInstance trigger = rig.Add(TriggerTargetType.VolumeEvent, target: new TriggerParameterString("Bell"));

        Assert.AreEqual(0, rig.Run().Length);

        set.Name = "Gong";
        LevelFinding finding = rig.Run().Single();

        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        Assert.AreEqual(trigger.Area.Start, finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "event set");
    }

    [TestMethod]
    [DataRow(TriggerType.Switch)]
    [DataRow(TriggerType.Key)]
    [DataRow(TriggerType.Pickup)]
    [DataRow(TriggerType.Heavy)]
    public void ASwitchKeyPickupOrHeavySectorWithPlainTriggersPasses_WhateverTheValuesOfTheLeadingTrigger(TriggerType type)
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        rig.Add(TriggerTargetType.Object);
        rig.Add(TriggerTargetType.Object, type, timer: 5, oneShot: true, codeBits: 0b00111);
        rig.Add(TriggerTargetType.Object);
        rig.Add(TriggerTargetType.PlayAudio);

        Assert.AreEqual(0, rig.Run().Length);
    }

    [TestMethod]
    public void ValuesThatACameraAFlybyCameraAndAnEventStoreThemselvesPass()
    {
        Rig rig = Rig.Create(TRVersion.Game.TombEngine);
        rig.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "Bell" });
        rig.Add(TriggerTargetType.Object);
        rig.Add(TriggerTargetType.Camera, timer: 4, oneShot: true, target: rig.Room.Add(new CameraInstance()));
        rig.Add(TriggerTargetType.FlyByCamera, oneShot: true, target: rig.Room.Add(new FlybyCameraInstance()));
        rig.Add(TriggerTargetType.VolumeEvent, timer: 2, target: new TriggerParameterString("Bell"));

        Assert.AreEqual(0, rig.Run().Length);
    }

    [TestMethod]
    public void EveryValueThatIsDroppedIsNamedWithTheOneThatTheGameUses()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        rig.Add(TriggerTargetType.Object, timer: 3, codeBits: 0b00001);
        rig.Add(TriggerTargetType.Object, TriggerType.Antitrigger, timer: 7, oneShot: true, codeBits: 0b00010);

        LevelFinding finding = rig.Run().Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "the type Antitrigger (the game uses Trigger)");
        StringAssert.Contains(finding.Message.ToString(), "the timer 7 (the game uses 3)");
        StringAssert.Contains(finding.Message.ToString(), "one-shot (the game uses no one-shot)");
        StringAssert.Contains(finding.Message.ToString(), "the code bits 2 (the game uses 1)");
    }

    [TestMethod]
    public void TwoKeysWithBitsOfTheirOwnOnOneSectorWarnOnce_ThoughTheyMeetOnSeveralSectors()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        var area = new RectangleInt2(2, 2, 3, 2);
        rig.Add(TriggerTargetType.Object, TriggerType.Key, codeBits: 0b00111, area: area);
        rig.Add(TriggerTargetType.Object, TriggerType.Key, codeBits: 0b11000, area: area);
        rig.Add(TriggerTargetType.Object, area: area);

        LevelFinding finding = rig.Run().Single();

        StringAssert.Contains(finding.Message.ToString(), "only the first one waits for its object");
        StringAssert.Contains(finding.Message.ToString(), "the code bits 24 (the game uses 7)");
    }

    [TestMethod]
    public void EqualTriggersOnOneSectorPass()
    {
        Rig rig = Rig.Create(TRVersion.Game.TR4);
        rig.Add(TriggerTargetType.Object, TriggerType.Pad, timer: 3);
        rig.Add(TriggerTargetType.Object, TriggerType.Pad, timer: 3);
        rig.Add(TriggerTargetType.Secret, TriggerType.Pad);

        Assert.AreEqual(0, rig.Run().Length, "A secret does not use the timer.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, (ushort)200, "is 200, but TRNG reads it as -56")]
    [DataRow(TRVersion.Game.TRNG, (ushort)0xFF00, "is -256, but TRNG reads it as 0")]
    [DataRow(TRVersion.Game.TR1X, (ushort)200, "is 200, but TR1X reads it as -56")]
    [DataRow(TRVersion.Game.TR2X, (ushort)200, "is 200, but TR2X reads it as -56")]
    [DataRow(TRVersion.Game.TR3, (ushort)200, "reads it as -56")]
    [DataRow(TRVersion.Game.TR3X, (ushort)200, "is 200, but TR3X reads it as -56")]
    [DataRow(TRVersion.Game.TR4, (ushort)200, "reads it as -56")]
    [DataRow(TRVersion.Game.TR5, (ushort)200, "reads it as -56")]
    [DataRow(TRVersion.Game.TombEngine, (ushort)200, "reads it as -56")]
    public void ATimerThatTheGameReadsAsAnotherNumberIsAWarning(TRVersion.Game version, ushort timer, string message)
    {
        Rig rig = Rig.Create(version);
        TriggerInstance trigger = rig.Add(TriggerTargetType.Object, timer: timer, area: new RectangleInt2(2, 2, 4, 4));

        LevelFinding finding = rig.Run().Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        Assert.AreEqual(new VectorInt2(2, 2), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), message);

        trigger.Timer = new TriggerParameterUshort(127);

        Assert.AreEqual(0, rig.Run().Length);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, true)]
    [DataRow(TRVersion.Game.TR3, false)]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    public void TheAdviceForALongTimerNamesTheTimerFieldOnlyWhereTheEngineHasIt(TRVersion.Game version, bool hasTimerField)
    {
        Rig rig = Rig.Create(version);
        _ = rig.Add(TriggerTargetType.Object, timer: 200);

        string advice = rig.Run().Single().Suggestion!.ToString();

        StringAssert.Contains(advice, "a timer in this range");
        Assert.AreEqual(hasTimerField, advice.Contains(nameof(TriggerTargetType.TimerfieldNg), StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnExtraValueThatTrngReadsAsAnotherNumberIsAWarning()
    {
        NgCatalogLoader.EnsureLoaded();

        Rig rig = Rig.Create(TRVersion.Game.TRNG);
        TriggerInstance trigger = rig.Add(TriggerTargetType.FlipEffect, timer: 5, target: new TriggerParameterUshort(77));
        trigger.Extra = new TriggerParameterUshort(200);

        StringAssert.Contains(rig.Run().Single().Message.ToString(), "is 200, but TRNG reads it as 72");

        trigger.Extra = new TriggerParameterUshort(127);

        Assert.AreEqual(0, rig.Run().Length);
    }

    [TestMethod]
    public void CodeBitsBesideAConditionAreNamed_WhenTheConditionHasNoExtraValueInTheirPlace()
    {
        NgCatalogLoader.EnsureLoaded();

        Rig rig = Rig.Create(TRVersion.Game.TRNG);
        TriggerInstance condition = rig.Add(TriggerTargetType.ParameterNg, TriggerType.ConditionNg, timer: 2, target: new TriggerParameterUshort(190));
        rig.Add(TriggerTargetType.Object, codeBits: 0b00001);

        StringAssert.Contains(rig.Run().Single().Message.ToString(), "the code bits 1 (the game uses 31)");

        condition.Timer = new TriggerParameterUshort(3);
        condition.Extra = new TriggerParameterUshort(1);

        Assert.AreEqual(0, rig.Run().Length, "The engine sets all five bits for a condition with an extra value.");
    }

    [TestMethod]
    [DataRow(TriggerType.Switch, Lever, false)]
    [DataRow(TriggerType.Switch, Door, true)]
    [DataRow(TriggerType.Switch, PuzzleItem, true)]
    [DataRow(TriggerType.Key, PuzzleHole, false)]
    [DataRow(TriggerType.Key, Door, true)]
    [DataRow(TriggerType.Pickup, Lever, true)]
    [DataRow(TriggerType.Switch, Pulley, false, DisplayName = "An object of which nothing tells that it is no switch")]
    [DataRow(TriggerType.Trigger, Door, false)]
    public void ASectorThatWaitsForTheWrongObjectIsAWarning(TriggerType type, uint slot, bool found)
    {
        Rig rig = Rig.Create(TRVersion.Game.TombEngine);
        rig.Add(TriggerTargetType.Object, type, target: rig.Place(slot));

        LevelFinding[] findings = rig.Run();

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0].Message.ToString().Contains("waits for its first target", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnEnemyBeforeTheSwitchIsAWarning_AndADeadEnemyThatASectorWaitsForPasses()
    {
        Rig rig = Rig.Create(TRVersion.Game.TombEngine);
        rig.Add(TriggerTargetType.Object, TriggerType.Switch, target: rig.Place(Wolf), area: new RectangleInt2(2, 2, 3, 2));

        Assert.AreEqual(0, rig.Run().Length);

        rig.Add(TriggerTargetType.Object, target: rig.Place(Lever), area: new RectangleInt2(2, 2, 3, 2));

        StringAssert.Contains(rig.Run().Single().Suggestion?.ToString(), "Make the switch the target");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, PuzzleItem, 0, true)]
    [DataRow(TRVersion.Game.TombEngine, PuzzleItem, 64, false)]
    [DataRow(TRVersion.Game.TombEngine, PuzzleItem, 192, true)]
    [DataRow(TRVersion.Game.TR4, 203u, 2, true)]
    [DataRow(TRVersion.Game.TR3, 224u, 0, false)]
    public void APickupThatItsTriggerDoesNotNoticeIsAWarning_InTheEnginesThatAskForTheOcb(TRVersion.Game version, uint slot, int ocb, bool found)
    {
        Rig rig = Rig.Create(version);
        MoveableInstance item = rig.Place(slot);
        item.Ocb = (short)ocb;
        rig.Add(TriggerTargetType.Object, TriggerType.Pickup, target: item);

        LevelFinding[] findings = rig.Run();

        Assert.AreEqual(found ? 1 : 0, findings.Length);
        Assert.IsTrue(!found || findings[0].Message.ToString().Contains("never fires", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnItemInASarcophagusNeedsNoOcbForItsTrigger()
    {
        Rig rig = Rig.Create(TRVersion.Game.TombEngine);
        rig.Add(TriggerTargetType.Object, TriggerType.Pickup, target: rig.Place(PuzzleItem));
        rig.Place(Sarcophagus);

        Assert.AreEqual(0, rig.Run().Length);
    }

    // A level of one room whose triggers cover the sector (2, 2) unless a test says otherwise.
    private sealed record Rig(Level Level, RoomBuilder Room, MoveableInstance Object)
    {
        public static Rig Create(TRVersion.Game version)
        {
            var builder = new LevelBuilder(version);
            RoomBuilder room = builder.AddRoom("Hall", 8, 8);
            MoveableInstance target = room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(35) });

            return new Rig(builder.Build(), room, target);
        }

        public MoveableInstance Place(uint slot)
            => Room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot) });

        public LevelFinding[] Run()
            => [.. new TriggerCheck().Run(Level)];

        public TriggerInstance Add(TriggerTargetType targetType, TriggerType type = TriggerType.Trigger, ushort timer = 0, bool oneShot = false, byte codeBits = AllBits,
            ITriggerParameter? target = null, RectangleInt2? area = null)
        {
            return Room.Add(new TriggerInstance(area ?? new RectangleInt2(2, 2, 2, 2))
            {
                TriggerType = type,
                TargetType = targetType,
                Target = target ?? (targetType == TriggerTargetType.Object ? Object : new TriggerParameterUshort(1)),
                Timer = new TriggerParameterUshort(timer),
                OneShot = oneShot,
                CodeBits = codeBits
            });
        }
    }
}
