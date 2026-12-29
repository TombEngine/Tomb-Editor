using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for objects that nothing sets off: what counts as setting them off, and what only stands still.</summary>
[TestClass]
public class SleepingObjectsCheckTests
{
    private const uint Spikes = 341;
    private const uint Baddy = 174;
    private const uint RollingBall = 383;
    private const uint TeethSpikesOfTr4 = 132;

    [TestMethod]
    public void SpikesThatNothingSetsOffAreOneWarningPerRoom_WithTheirSectors()
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        Place(room, Spikes, 1, 1);
        Place(room, Spikes, 2, 1);

        LevelFinding finding = Findings(builder).Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        Assert.AreSame(room.Room, finding.Room);
        Assert.AreEqual(new VectorInt2(1, 1), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "TEETH_SPIKES");
        StringAssert.Contains(finding.Message.ToString(), "2 times in the room.");
        CollectionAssert.AreEqual(new[] { new VectorInt2(1, 1), new VectorInt2(2, 1) }, finding.Places.Select(static place => place.Sector).ToArray());
    }

    [TestMethod]
    public void AnObjectWithAllItsCodeBitsIsSetOffWhenTheLevelStarts_AndOneWithSomeOfThemIsNot()
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        Place(room, Spikes, 1, 1).CodeBits = 31;
        Place(room, Spikes, 2, 1).CodeBits = 15;

        Assert.AreEqual(new VectorInt2(2, 1), Findings(builder).Single().Sector);
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, true)]
    [DataRow(TriggerType.Heavy, true)]
    [DataRow(TriggerType.Antitrigger, false)]
    [DataRow(TriggerType.HeavyAntitrigger, false)]
    [DataRow(TriggerType.Dummy, false)]
    public void ATriggerSetsAnObjectOff_AndAnAntitriggerDoesNot(TriggerType type, bool setsOff)
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        Trigger(room, type, Place(room, Spikes, 1, 1));

        Assert.AreEqual(setsOff ? 0 : 1, Findings(builder).Length);
    }

    [TestMethod]
    public void TheFirstTargetOfAPickupSectorIsWaitedForAndNotSetOff()
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        MoveableInstance awaited = Place(room, Baddy, 1, 1);
        MoveableInstance setOff = Place(room, Spikes, 2, 1);
        Trigger(room, TriggerType.Pickup, awaited);
        Trigger(room, TriggerType.Trigger, setOff);

        StringAssert.Contains(Findings(builder).Single().Message.ToString(), "BADDY1");
    }

    [TestMethod]
    public void ABaddyThatAnotherBaddyCallsIsNotListed()
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        Place(room, Baddy, 1, 1);
        Place(room, Baddy, 2, 1).CodeBits = 31;
        Assert.AreEqual(1, Findings(builder).Length, "A baddy without such an OCB calls nobody.");

        room.Room.Objects.OfType<MoveableInstance>().Last().Ocb = 1000;
        Assert.AreEqual(0, Findings(builder).Length);
    }

    [TestMethod]
    [DataRow("""GetMoveableByName("spikes_1"):Enable()""", 1)]
    [DataRow("""for i = 1, 2 do GetMoveableByName("spikes_" .. i):Enable() end""", 0)]
    [DataRow("""for _, m in pairs(GetMoveablesBySlot(Objects.ObjID.TEETH_SPIKES)) do m:Enable() end""", 0)]
    [DataRow("""-- GetMoveablesBySlot(Objects.ObjID.TEETH_SPIKES)""", 2)]
    [DataRow("""local spikes = require("Levels.Spikes")""", 0)]
    public void AScriptSetsOffWhatItNames(string script, int left)
    {
        string scripts = Directory.CreateTempSubdirectory("scripts").FullName;

        try
        {
            Directory.CreateDirectory(Path.Combine(scripts, "Levels"));
            string path = Path.Combine(scripts, "Levels", "Level.lua");
            File.WriteAllText(path, script);
            File.WriteAllText(Path.Combine(scripts, "Levels", "Spikes.lua"), """return { "spikes_1", 'spikes_2' }""");

            LevelBuilder builder = Build(out RoomBuilder room);
            builder.Level.Settings.TenLuaScriptFile = path;
            Place(room, Spikes, 1, 1).LuaName = "spikes_1";
            Place(room, Spikes, 2, 1).LuaName = "spikes_2";

            LevelFinding[] findings = Findings(builder);

            Assert.AreEqual(left == 0 ? 0 : 1, findings.Length);
            Assert.IsTrue(left < 2 || findings[0].Message.ToString().Contains("2 times", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(scripts, recursive: true);
        }
    }

    [TestMethod]
    public void ATrapThatStandsStillIsInformation()
    {
        LevelBuilder builder = Build(out RoomBuilder room);
        Place(room, RollingBall, 1, 1);

        Assert.AreEqual(LevelFindingSeverity.Information, Findings(builder).Single().Severity);
    }

    [TestMethod]
    public void AFindingOfTrngNamesTheScript_WhichTheEditorDoesNotRead()
    {
        LevelBuilder builder = Build(out RoomBuilder room, TRVersion.Game.TRNG);
        Place(room, TeethSpikesOfTr4, 1, 1);

        StringAssert.Contains(Findings(builder).Single().Message.ToString(), "unless the script");
    }

    [TestMethod]
    public void NoSlotIsInBothLists_AndEverySlotOfTombEngineIsAMoveableOfIt()
    {
        CatalogSetup.EnsureLoaded();

        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            SleepingMoveables rules = EngineSpec.Of(version).Objects.SleepingMoveables;
            Assert.IsFalse(rules.Idle.Overlaps(rules.Still), version.ToString());
        }

        SleepingMoveables engine = EngineSpec.Of(TRVersion.Game.TombEngine).Objects.SleepingMoveables;
        IEnumerable<uint> wakers = engine.WokenBy.Values.SelectMany(static list => list.Select(static waker => waker.Slot));
        uint[] unknown = [.. engine.Idle.Concat(engine.Still).Concat(engine.WokenBy.Keys).Concat(wakers).Except(TrCatalog.GetAllMoveables(TRVersion.Game.TombEngine).Keys)];

        Assert.AreEqual(0, unknown.Length, string.Join(", ", unknown));
    }

    private static LevelFinding[] Findings(LevelBuilder builder)
        => [.. new SleepingObjectsCheck().Run(builder.Build())];

    private static LevelBuilder Build(out RoomBuilder room, TRVersion.Game version = TRVersion.Game.TombEngine)
    {
        var builder = new LevelBuilder(version);
        room = builder.AddRoom("Room", 8, 8);
        return builder;
    }

    private static MoveableInstance Place(RoomBuilder room, uint slot, int x, int z)
        => room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0, (z + 0.5f) * Level.SectorSizeUnit) });

    private static void Trigger(RoomBuilder room, TriggerType type, MoveableInstance target)
        => room.Add(new TriggerInstance(new RectangleInt2(4, 4, 4, 4)) { TriggerType = type, TargetType = TriggerTargetType.Object, Target = target, Timer = new TriggerParameterUshort(0) });
}
