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

    private static TriggerInstance Condition(ushort number, ITriggerParameter target)
        => new(Things.Sector) { TriggerType = TriggerType.ConditionNg, TargetType = TriggerTargetType.ParameterNg, Target = target, Timer = new TriggerParameterUshort(number) };

    private static TriggerInstance ForObject(MoveableInstance target)
        => new(Things.Sector) { TriggerType = TriggerType.Trigger, TargetType = TriggerTargetType.Object, Target = target, Timer = new TriggerParameterUshort(0) };

    private static string Hex(params int[] words)
        => string.Join(" ", words.Select(static word => word.ToString("X4")));

    private static string Hex(IEnumerable<ushort> words)
        => string.Join(" ", words.Select(static word => word.ToString("X4")));

    // Compiles a level of one flat room and reads the words of the sector that has the triggers.
    private static ushort[] WordsOf(TRVersion.Game version, Action<Things> addTriggers)
    {
        Things? things = null;
        List<ushort> words = [];
        Level level = CompileLevels.Build(builder => addTriggers(things = new Things(builder)), version);

        _ = CompiledLevel.Compile(level, compiler =>
        {
            words = ClassicFloorData.Build((LevelCompilerClassicTR)compiler, things!.Hall.Room, Things.Sector.Start).Words;
            return string.Empty;
        });

        return [.. words];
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
