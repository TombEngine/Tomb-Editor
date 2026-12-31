using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// What the compilers say and write when they leave something out of the level: a trigger that runs an event set that is gone, a trigger that the engine does not have, and a static mesh that no
/// wad has.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LeftOutObjectsTests
{
    [TestMethod]
    public void ASectorWhoseOnlyActionRunsAMissingEventSetGetsNoTrigger()
    {
        CompiledLevel without = Compile(TRVersion.Game.TombEngine, static hall => Finish(hall, 4));
        CompiledLevel compiled = Compile(TRVersion.Game.TombEngine, static hall =>
        {
            Event(hall, 2, "Gone");
            Finish(hall, 4);
        });

        Assert.AreEqual(without.State, compiled.State, "Without an action there is no end mark, so the engine would run the trigger of the next sector.");
        Assert.AreEqual(1, compiled.Warnings.Count(static warning => warning.Contains("missing event set 'Gone'", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AKeyTriggerWithoutAnActionLeftGetsNoTriggerEither()
    {
        CompiledLevel without = Compile(TRVersion.Game.TombEngine, static hall =>
        {
            _ = Hole(hall);
            Finish(hall, 4);
        });

        CompiledLevel compiled = Compile(TRVersion.Game.TombEngine, static hall =>
        {
            Trigger(hall, 2, TriggerType.Key, TriggerTargetType.Object, Hole(hall));
            Event(hall, 2, "Gone");
            Finish(hall, 4);
        });

        Assert.AreEqual(without.State, compiled.State, "The word of the key trigger names the hole and is no action.");
        Assert.IsTrue(compiled.Warnings.Any(static warning => warning.Contains("no additional actions", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AMissingEventSetBesideAnotherActionLeavesThatActionAsItIs()
    {
        CompiledLevel without = Compile(TRVersion.Game.TombEngine, static hall => Finish(hall, 2));
        CompiledLevel compiled = Compile(TRVersion.Game.TombEngine, static hall =>
        {
            Finish(hall, 2);
            Event(hall, 2, "Gone");
        });

        Assert.AreEqual(without.State, compiled.State);
        Assert.AreNotEqual(Compile(TRVersion.Game.TombEngine, static _ => { }).State, compiled.State);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ATriggerThatTheEngineDoesNotHaveIsOneWarning_HoweverManySectorsItCovers(TRVersion.Game version)
    {
        CompiledLevel compiled = Compile(version, static hall =>
        {
            TriggerInstance condition = Finish(hall, 2);
            condition.TriggerType = TriggerType.ConditionNg;
            hall.Add(new TriggerInstance(new RectangleInt2(3, 2, 5, 4)) { TriggerType = TriggerType.ConditionNg, TargetType = TriggerTargetType.FinishLevel, Target = Number(0), Timer = Number(0) });
        });

        string[] warnings = [.. compiled.Warnings.Where(static warning => warning.Contains("not supported by", StringComparison.Ordinal))];

        Assert.AreEqual(2, warnings.Length, string.Join(Environment.NewLine, compiled.Warnings));
        StringAssert.Contains(warnings[1], "(3,2)");
        Assert.AreEqual(Compile(version, static _ => { }).State, compiled.State);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AStaticThatNoWadHasIsOneWarningPerKindWithTheNumberOfThem(TRVersion.Game version)
    {
        CompiledLevel compiled = Compile(version, static hall =>
        {
            Static(hall, 0, 1);
            Static(hall, 40, 2);
            Static(hall, 40, 3);
            Static(hall, 41, 4);
        });

        string[] warnings = [.. compiled.Warnings.Where(static warning => warning.Contains("Static mesh", StringComparison.Ordinal))];

        Assert.AreEqual(2, warnings.Length, string.Join(Environment.NewLine, compiled.Warnings));
        StringAssert.Contains(warnings[0], "(40)");
        StringAssert.Contains(warnings[0], "2 placed");
        StringAssert.Contains(warnings[0], "(2,5)");
        StringAssert.Contains(warnings[1], "(41)");
        StringAssert.Contains(warnings[1], "1 placed");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false, 1, 1)]
    [DataRow(TRVersion.Game.TR1, true, 1, 0)]
    [DataRow(TRVersion.Game.TR1X, false, 0, 0)]
    public void AStaticInASlotThatTr1DoesNotHaveIsOneWarningPerKind_AndThoseThatAreNotPlacedAreOneTogether(TRVersion.Game version, bool removesUnused, int expected, int expectedUnplaced)
    {
        CompiledLevel compiled = Compile(version, hall =>
        {
            hall.Room.Level.Settings.RemoveUnusedObjects = removesUnused;

            foreach (uint slot in new uint[] { 49, 50, 58, 70 })
            {
                var id = new WadStaticId(slot);
                var wad = new Wad2 { GameVersion = hall.Room.Level.Settings.GameVersion };
                wad.Statics.Add(id, new WadStatic(id));
                hall.Room.Level.Settings.Wads.Add(InMemoryWad.Create(wad));
            }

            Static(hall, 49, 1);
            Static(hall, 50, 2);
            Static(hall, 50, 3);
        });

        string[] warnings = [.. compiled.Warnings.Where(static warning => warning.Contains("in the slot ", StringComparison.Ordinal))];

        Assert.AreEqual(expected, warnings.Length, string.Join(Environment.NewLine, compiled.Warnings));
        Assert.IsTrue(expected == 0 || (warnings[0].Contains("slot 50, but TR1", StringComparison.Ordinal) && warnings[0].Contains("(2 placed", StringComparison.Ordinal) && warnings[0].Contains("(2,5)", StringComparison.Ordinal)));
        Assert.AreEqual(expectedUnplaced, compiled.Warnings.Count(static warning => warning.Contains("in the slots 58, 70, but TR1", StringComparison.Ordinal)));
    }

    // The state is the floor data of the level, word by word.
    private static CompiledLevel Compile(TRVersion.Game version, Action<RoomBuilder> fill)
    {
        Level level = CompileLevels.Build(builder => fill(builder.AddRoom("Hall", 10, 8)), version);

        return CompiledLevel.Compile(level, static compiler =>
        {
            var words = (IList)CompilerStateText.RequiredField(compiler, "_floorData");

            return string.Join(" ", words.Cast<ushort>().Select(static word => word.ToString("X4")));
        });
    }

    private static TriggerInstance Finish(RoomBuilder hall, int x)
        => Trigger(hall, x, TriggerType.Trigger, TriggerTargetType.FinishLevel, Number(0));

    private static void Event(RoomBuilder hall, int x, string name)
        => _ = Trigger(hall, x, TriggerType.Trigger, TriggerTargetType.VolumeEvent, new TriggerParameterString(name));

    private static MoveableInstance Hole(RoomBuilder hall)
        => hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(CompileLevels.SecondMoveableId), Position = Center(2, 2) });

    private static void Static(RoomBuilder hall, uint id, int x)
        => _ = hall.Add(new StaticInstance { WadObjectId = new WadStaticId(id), Position = Center(x, 5) });

    private static TriggerInstance Trigger(RoomBuilder hall, int x, TriggerType type, TriggerTargetType targetType, ITriggerParameter target)
        => hall.Add(new TriggerInstance(new RectangleInt2(x, 2, x, 2)) { TriggerType = type, TargetType = targetType, Target = target, Timer = Number(0) });

    private static TriggerParameterUshort Number(ushort value)
        => new(value);

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);
}
