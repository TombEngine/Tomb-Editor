using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The words that TRNG gets for the triggers of a sector, each worked out from what the engine reads in them.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TrngTriggerWordsTests
{
    private const int DoorItem = 12;
    private const uint StaticScriptId = 5;

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void AConditionAboutAStatic_NamesItAsAParameterAndNotAsAnItem(TRVersion.Game version)
    {
        ushort[] words = WordsOf(version, static things => things.Add(Condition(34, things.Static)));

        Assert.AreEqual(Hex(0xB405), Hex(words[^1]), "The static with the script ID 5, as the last word of the sector.");
    }

    [TestMethod]
    public void AConditionAboutAMoveable_StillNamesTheItem()
    {
        ushort[] words = WordsOf(TRVersion.Game.TRNG, static things => things.Add(Condition(26, things.Door)));

        Assert.AreEqual(Hex(0x8000 | DoorItem), Hex(words[^1]));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void AConditionWithoutAnExtraValue_HasTheCodeBitsForTheObjectsOfItsSector(TRVersion.Game version)
    {
        ushort[] words = WordsOf(version, static things =>
        {
            things.Add(Condition(2, new TriggerParameterUshort(190)));
            things.Add(ForObject(things.Door));
        });

        Assert.AreEqual(Hex(0x8C04, 0x3E02, 0x34BE, 0x800C), Hex(words), "Condition 2 about the inventory item 190 with all five bits, and the item 12.");
    }

    [TestMethod]
    public void AConditionWithAnExtraValue_KeepsItInThePlaceOfTheCodeBits()
    {
        ushort[] words = WordsOf(TRVersion.Game.TRNG, static things =>
        {
            TriggerInstance condition = Condition(3, new TriggerParameterUshort(190));
            condition.Extra = new TriggerParameterUshort(1);

            things.Add(condition);
            things.Add(ForObject(things.Door));
        });

        Assert.AreEqual(Hex(0x8C04, 0x0203, 0x34BE, 0x800C), Hex(words));
    }

    [TestMethod]
    [DataRow(-5, 0b00001, 0x02FB, DisplayName = "a negative timer sets neither one shot nor the other code bits")]
    [DataRow(-5, 0b11111, 0x3EFB, DisplayName = "a negative timer with all code bits")]
    [DataRow(300, 0b11111, 0x3E2C, DisplayName = "a timer that does not fit does not set one shot")]
    [DataRow(127, 0b11111, 0x3E7F, DisplayName = "the longest timer")]
    public void TheTimerOfASector_IsOnlyTheLowByte(int timer, int codeBits, int setup)
    {
        ushort[] words = WordsOf(TRVersion.Game.TRNG, things => things.Add(ForObject(things.Door, timer, codeBits)));

        Assert.AreEqual(Hex(0x8004, setup, 0x800C), Hex(words));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void TheExtraValueOfAnAction_DoesNotMakeItsSectorOneShot(TRVersion.Game version)
    {
        ushort[] words = WordsOf(version, static things => things.Add(Action(1, things.Door, 1)));

        Assert.AreEqual(Hex(0x8004, 0x3E01, 0x2C0C, 0x8101), Hex(words), "Action 1 with the extra value 1, which only the last word holds.");
    }

    [TestMethod]
    public void ATimerField_KeepsItsTenBits()
    {
        ushort[] words = WordsOf(TRVersion.Game.TRNG, static things => things.Add(TimerField(-10)));

        Assert.AreEqual(Hex(0x8004, 0x3E00, 0xBFF6), Hex(words));
    }

    [TestMethod]
    [DataRow(200, "is 200, but TRNG reads it as -56")]
    [DataRow(300, "is 300, but TRNG reads it as 44")]
    [DataRow(-129, "is -129, but TRNG reads it as 127")]
    public void ATimerThatDoesNotFit_IsAWarningOnce(int timer, string message)
    {
        // The trigger covers four sectors.
        string warning = WarningsOf(TRVersion.Game.TRNG, things => things.Add(ForObject(things.Door, timer, area: new RectangleInt2(2, 2, 3, 3)))).Single(static text => text.Contains("timer", StringComparison.Ordinal));

        StringAssert.Contains(warning, message);
    }

    [TestMethod]
    public void ATimerThatFitsOrIsNotUsed_IsNoWarning()
    {
        Assert.IsFalse(WarningsOf(TRVersion.Game.TRNG, static things => things.Add(ForObject(things.Door, -128))).Any(IsAboutTimers));
        Assert.IsFalse(WarningsOf(TRVersion.Game.TR2, static things => things.Add(ForObject(things.Door, 200))).Any(IsAboutTimers), "How TR2 reads it is not known.");
        Assert.IsFalse(WarningsOf(TRVersion.Game.TRNG, static things =>
        {
            things.Add(ForObject(things.Door, 300));
            things.Add(TimerField(300));
        }).Any(IsAboutTimers), "The timer field holds the timer of the sector.");

        static bool IsAboutTimers(string warning)
            => warning.Contains("timer", StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void AnActionAboutAFlybyCamera_NamesItsSequence(TRVersion.Game version)
    {
        ushort[] words = WordsOf(version, static things =>
        {
            for (int number = 0; number < 6; number++)
                things.Hall.Add(new FlybyCameraInstance { Sequence = 0, Number = (ushort)number });

            things.Add(Action(45, things.Hall.Add(new FlybyCameraInstance { Sequence = 1, Number = 0 }), 0));
        });

        Assert.AreEqual(Hex(0x8004, 0x3E2D, 0x2C01, 0x802D), Hex(words), "The camera is the seventh one of the level.");
    }

    [TestMethod]
    [DataRow(200, 0xC805, "is 200, but TRNG reads it as 72 and leaves out the triggers that follow it")]
    [DataRow(300, 0x2C05, "is 300, but TRNG reads it as 44:")]
    public void ASlotThatAFlipEffectHasNoRoomFor_IsWrittenWithAWarning(int slot, int word, string message)
    {
        (ushort[] words, IReadOnlyList<string> warnings) = Compile(TRVersion.Game.TRNG, things =>
        {
            things.Add(FlipEffect(77, 5, slot, new RectangleInt2(2, 2, 3, 3)));
            things.Add(ForObject(things.Door));
        });

        Assert.AreEqual(Hex(0x8004, 0x3E00, 0x244D, word, 0x800C), Hex(words));
        StringAssert.Contains(warnings.Single(static text => text.Contains("extra value", StringComparison.Ordinal)), message);
    }

    [TestMethod]
    public void TheLastSlotThatFits_IsNoWarning()
        => Assert.IsFalse(WarningsOf(TRVersion.Game.TRNG, static things => things.Add(FlipEffect(80, 5, 127))).Any(static text => text.Contains("extra value", StringComparison.Ordinal)));

    private static TriggerInstance FlipEffect(ushort number, ushort timer, int extra, RectangleInt2? area = null)
        => new(area ?? Things.Sector) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.FlipEffect, Target = Number(number), Timer = Number(timer), Extra = Number(extra) };

    private static TriggerInstance Condition(ushort number, ITriggerParameter target)
        => new(Things.Sector) { TriggerType = TriggerType.ConditionNg, TargetType = TriggerTargetType.ParameterNg, Target = target, Timer = new TriggerParameterUshort(number) };

    private static TriggerInstance ForObject(MoveableInstance target, int timer = 0, int codeBits = 0b11111, RectangleInt2? area = null)
        => new(area ?? Things.Sector) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.Object, Target = target, Timer = Number(timer), CodeBits = (byte)codeBits };

    private static TriggerInstance Action(ushort number, ITriggerParameter target, ushort extra)
        => new(Things.Sector) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.ActionNg, Target = target, Timer = Number(number), Extra = Number(extra) };

    private static TriggerInstance TimerField(int timer)
        => new(Things.Sector) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.TimerfieldNg, Target = Number(timer), Timer = null };

    // A negative number as the trigger window stores it.
    private static TriggerParameterUshort Number(int number)
        => new(unchecked((ushort)number));

    private static string Hex(params int[] words)
        => string.Join(" ", words.Select(static word => word.ToString("X4")));

    private static string Hex(IEnumerable<ushort> words)
        => string.Join(" ", words.Select(static word => word.ToString("X4")));

    // Compiles a level of one flat room and reads the words of the sector that has the triggers.
    private static ushort[] WordsOf(TRVersion.Game version, Action<Things> addTriggers)
        => Compile(version, addTriggers).Words;

    private static IReadOnlyList<string> WarningsOf(TRVersion.Game version, Action<Things> addTriggers)
        => Compile(version, addTriggers).Warnings;

    private static (ushort[] Words, IReadOnlyList<string> Warnings) Compile(TRVersion.Game version, Action<Things> addTriggers)
    {
        Things? things = null;
        List<ushort> words = [];
        Level level = CompileLevels.Build(builder => addTriggers(things = new Things(builder)), version);

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            words = ClassicFloorData.Build((LevelCompilerClassicTR)compiler, things!.Hall.Room, Things.Sector.Start).Words;
            return string.Empty;
        });

        return ([.. words], compiled.Warnings);
    }

    // A room with a door that is the item 12 of the level and a static mesh with the script ID 5.
    private sealed class Things
    {
        public static readonly RectangleInt2 Sector = new(2, 2, 2, 2);

        public Things(LevelBuilder builder)
        {
            Hall = builder.AddRoom("Hall", 8, 8);

            for (int i = 0; i < DoorItem; i++)
                Hall.Add(NewMoveable());

            Door = Hall.Add(NewMoveable());
            Static = Hall.Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Center(5, 5), ScriptId = StaticScriptId });
        }

        public RoomBuilder Hall { get; }

        public MoveableInstance Door { get; }

        public StaticInstance Static { get; }

        public void Add(TriggerInstance trigger)
            => Hall.Add(trigger);

        private static MoveableInstance NewMoveable()
            => new() { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = Center(4, 4) };

        private static Vector3 Center(int x, int z)
            => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);
    }
}
