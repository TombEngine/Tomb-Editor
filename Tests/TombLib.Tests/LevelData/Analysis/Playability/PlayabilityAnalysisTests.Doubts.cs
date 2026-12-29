using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Playability;

public partial class PlayabilityAnalysisTests
{
    [TestMethod]
    [DataRow("swing", TriggerType.Monkey)]
    [DataRow("swing", TriggerType.Trigger)]
    [DataRow("ROPE", TriggerType.Trigger)]
    [DataRow("TIGHT_ROPE", TriggerType.TightRope)]
    public void AFlipMapThatTurnsWhileLaraHangsLetsHerGoOnTheSameWay(string way, TriggerType type)
    {
        (Level level, RoomBuilder hall, RoomBuilder flipped) = HangingHall(way, type);

        PlayabilityReport report = PlayabilityAnalysis.Run(level);

        Assert.AreEqual(1, report.Items.Single().ReachedAt, "The item behind the wall that the flip map takes away.");
        Assert.IsFalse(report.Reached.ContainsKey(new RoomCell(hall.Room, 6, 2)), "The floor of the pit.");
        Assert.IsFalse(report.Reached.ContainsKey(new RoomCell(flipped.Room, 6, 2)), "The floor of the pit in the flip room.");
    }

    [TestMethod]
    [DataRow(-512, true)]
    [DataRow(-8192, false)]
    public void AFlipMapThatTakesTheSwingAwayLetsLaraFall(int floor, bool lands)
    {
        (Level level, _, RoomBuilder flipped) = HangingHall("swing", TriggerType.Monkey);
        flipped.Floor(new RectangleInt2(4, 1, 9, 3), floor);

        foreach (Sector sector in flipped.Room.Sectors)
            sector.Flags = SectorFlags.None;

        Assert.AreEqual(lands, PlayabilityAnalysis.Run(level).Reached.ContainsKey(new RoomCell(flipped.Room, 6, 2)));
    }

    // A hall with a pit too long for a jump, a way over it that Lara hangs on or walks along, a trigger for a flip map in the middle of it, and a wall in front of an item that is gone in the flip room.
    private static (Level Level, RoomBuilder Hall, RoomBuilder Flipped) HangingHall(string way, TriggerType type)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 16, 5, ceiling: way == "swing" ? 1536 : 2560);
        hall.Floor(new RectangleInt2(4, 1, 9, 3), -8192);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 13, 2);

        // The wall is in the way on the swing, and behind the end of the ropes.
        int wall = way == "swing" ? 10 : 12;

        switch (way)
        {
            case "swing":
                hall.Flags(new RectangleInt2(3, 2, 10, 2), SectorFlags.Monkey);
                break;

            case "ROPE":
                level.Item(way, hall, 6, 2);
                break;

            case "TIGHT_ROPE":
                level.Place(way, hall, 3, 2, 270.0f);
                level.Place(way, hall, 10, 2, 90.0f);
                break;
        }

        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(wall, 1, wall, 3));
        FlipTrigger(level, 6, 2, type, TriggerTargetType.FlipMap, 3, AllBits);

        return (builder.Build(), hall, flipped);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, LevelFindingSeverity.Error)]
    [DataRow(TRVersion.Game.TR1X, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TR2, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TR3, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TR4, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TRNG, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TR5, LevelFindingSeverity.Warning)]
    [DataRow(TRVersion.Game.TombEngine, LevelFindingSeverity.Warning)]
    public void AKeyThatIsNotInTheLevelIsAnErrorOnlyWhereLaraCannotStartWithIt(TRVersion.Game game, LevelFindingSeverity severity)
    {
        uint hole = Enumerable.Range(0, 1000).Select(static id => (uint)id).First(id => QuestItem.Of(game, id)?.Role == QuestRole.Hole);
        QuestItem key = QuestItem.Of(game, hole)!.Taken;
        uint item = Enumerable.Range(0, 1000).Select(static id => (uint)id).First(id => QuestItem.Of(game, id) == key);

        Doorway level = Doorway.Build(game: game);
        MoveableInstance switched = level.Place(Moveable(0), level.West, 5, 1);
        level.TriggerFor(level.Place(Moveable(hole), level.West, 2, 3), level.West, 2, 3, TriggerType.Key);
        level.TriggerFor(switched, level.West, 2, 3);
        level.TriggerFor(level.Place(Moveable(hole), level.West, 2, 1), level.West, 2, 1, TriggerType.Key);
        level.TriggerFor(switched, level.West, 2, 1);

        LevelFinding[] missing = [.. new PlayabilityCheck().Run(level.Level).Where(static finding => finding.Id == "Playability.HoleItemMissing")];
        Assert.AreEqual(2, missing.Length);
        Assert.IsTrue(missing.All(finding => finding.Severity == severity));
        Assert.AreEqual(severity == LevelFindingSeverity.Warning, missing[0].Suggestion!.ToString().Contains("from another level", StringComparison.Ordinal));

        level.Place(Moveable(item), level.West, 4, 1);

        LevelFinding shortage = new PlayabilityCheck().Run(level.Level).Single(static finding => finding.Id == "Playability.TooFewItems");
        Assert.AreEqual(severity, shortage.Severity);
        Assert.AreEqual(severity == LevelFindingSeverity.Warning, shortage.Message.ToString().Contains("unless Lara has more", StringComparison.Ordinal));
    }

    [TestMethod]
    public void WhenTheSecondRunStopsAtItsLimit_TheFindingsOfTheFirstAreShown()
    {
        // The jeep may carry her to all sectors of the two rooms, which are more than the limit.
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.Item("JEEP", level.West, 2, 3);
        int first = PlayabilityAnalysis.Run(level.Level).Reached.Count;

        LevelFinding finding = new PlayabilityCheck { MaxPlaces = first + 1 }.Run(level.Level).Single();

        Assert.AreEqual((LevelFindingSeverity.Warning, "Playability.RoomNotReached"), (finding.Severity, finding.Id));
        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR5, TriggerTargetType.FlipOn, true)]
    [DataRow(TRVersion.Game.TR4, TriggerTargetType.FlipOn, false)]
    [DataRow(TRVersion.Game.TR3, TriggerTargetType.FlipOn, false)]
    [DataRow(TRVersion.Game.TR5, TriggerTargetType.FlipOff, false)]
    public void InTr5AloneATriggerForFlipOnWorksWithoutTheCodeBits(TRVersion.Game game, TriggerTargetType target, bool crosses)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, TriggerType.Trigger, target, 3, 0x01);

        Assert.AreEqual(crosses, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    [TestMethod]
    [DataRow(1280, 4, true, DisplayName = "Five clicks above the ledge")]
    [DataRow(1536, 4, false, DisplayName = "Six clicks, a few units under her head")]
    [DataRow(1280, 6, true, DisplayName = "Over two sectors")]
    [DataRow(1280, 7, false, DisplayName = "Over three sectors")]
    public void AMonkeySwingBehindTheLedgeIsCaughtInAJump(int ceiling, int firstSector, bool isCaught)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 16, 5, ceiling: ceiling);
        hall.Floor(new RectangleInt2(4, 1, 11, 3), -8192).Flags(new RectangleInt2(firstSector, 2, 11, 2), SectorFlags.Monkey);
        Doorway.Around(builder, hall).Place("LARA", hall, 2, 2);

        Assert.AreEqual(isCaught, PlayabilityAnalysis.Run(builder.Build()).Reached.ContainsKey(new RoomCell(hall.Room, 13, 2)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, 320u, "SPRINGBOARD")]
    [DataRow(TRVersion.Game.TR2, 86u, "Bounce pad")]
    [DataRow(TRVersion.Game.TR3, 115u, "Springboard, not in the catalog")]
    [DataRow(TRVersion.Game.TR1, 52u, "Movable tall block")]
    [DataRow(TRVersion.Game.TR1X, 52u, "Movable tall block")]
    [DataRow(TRVersion.Game.TR2, 51u, "Black snowmobile")]
    [DataRow(TRVersion.Game.TombEngine, 167u, "SNOWMOBILE_GUN")]
    [DataRow(TRVersion.Game.TRNG, 500u, "MECH_WARRIOR")]
    [DataRow(TRVersion.Game.TRNG, 502u, "UW_PROPULSOR")]
    [DataRow(TRVersion.Game.TRNG, 504u, "MINE_CART")]
    public void AnObjectThatCarriesOrThrowsLaraMayBeTheWay(TRVersion.Game game, uint slot, string name)
    {
        Doorway level = Doorway.Build(game: game);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        Assert.AreEqual(LevelFindingSeverity.Warning, new PlayabilityCheck().Run(level.Level).Single().Severity);

        level.Place(Moveable(slot), level.West, 2, 3);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id, name);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 162u, "The shack on a wire rope")]
    [DataRow(TRVersion.Game.TR2, 71u, "The big bowl")]
    [DataRow(TRVersion.Game.TR2X, 71u, "The big bowl")]
    [DataRow(TRVersion.Game.TR3, 73u, "Tony Firehands")]
    [DataRow(TRVersion.Game.TR5, 274u, "The airlock switch")]
    public void AnObjectThatTurnsAFlipMapByItselfMayBeTheWay(TRVersion.Game game, uint slot, string name)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level, group: 0);
        Assert.AreEqual(LevelFindingSeverity.Warning, new PlayabilityCheck().Run(level.Level).Single().Severity);

        level.Place(Moveable(slot), level.West, 2, 3);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id, name);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 13, true)]
    [DataRow(TRVersion.Game.TR1, 16, true)]
    [DataRow(TRVersion.Game.TR2, 13, true)]
    [DataRow(TRVersion.Game.TR3, 13, true)]
    [DataRow(TRVersion.Game.TR3, 12, false)]
    [DataRow(TRVersion.Game.TR4, 13, false)]
    [DataRow(TRVersion.Game.TRNG, 125, true)]
    public void AFlipEffectThatTurnsAFlipMapMayBeTheWay(TRVersion.Game game, int effect, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level, group: 0);
        FlipEffect(level, effect);

        Assert.AreEqual(isLeftOut, new PlayabilityCheck().Run(level.Level).Single().Severity == LevelFindingSeverity.Information);
    }

    [TestMethod]
    [DataRow(118)]
    [DataRow(127)]
    [DataRow(290)]
    [DataRow(371)]
    [DataRow(378)]
    [DataRow(136)]
    [DataRow(158)]
    [DataRow(350)]
    [DataRow(138)]
    [DataRow(167)]
    [DataRow(115)]
    public void ATrngFlipEffectThatRunsTheScriptOrMovesThingsMayBeTheWay(int effect)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        FlipEffect(level, effect);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id);
    }

    [TestMethod]
    [DataRow(-2560, null)]
    [DataRow(-3072, "Playability.LeftOut")]
    [DataRow(-4352, "Playability.LeftOut")]
    [DataRow(-4608, "Playability.RoomNotReached")]
    public void AFallThatHurtsLaraButDoesNotKillHerMayBeTheWay(int floor, string? id)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 6, 3), floor);
        level.East.Floor(new RectangleInt2(1, 1, 6, 3), floor);

        LevelFinding? finding = new PlayabilityCheck().Run(level.Level).SingleOrDefault();

        Assert.AreEqual(id, finding?.Id);
        Assert.IsTrue(id != "Playability.LeftOut" || finding!.Message.ToString().Contains("a fall that hurts her in the room 'West'", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AFallThatHurtsOffARopeMayBeTheWay()
    {
        // From the end of the rope to the floor beyond the pit it is more than she falls without harm.
        Doorway level = Doorway.Build();
        level.West.Ceiling(new RectangleInt2(1, 1, 6, 3), 4096).Floor(new RectangleInt2(3, 1, 5, 3), -8192).Floor(new RectangleInt2(6, 1, 6, 3), -1024);
        level.East.Floor(new RectangleInt2(1, 1, 6, 3), -1024);
        level.Level.Settings.MovementProfile = MovementProfile.Default with { GrabGap = 2.0f, SafeDropHeight = 768 };
        level.Item("ROPE", level.West, 3, 2);
        level.Builder.Build();

        PlayabilityReport strict = PlayabilityAnalysis.Run(level.Level);
        Assert.AreEqual(0, RoomOf(strict, level.East).Reached);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id);
    }

    private static void FlipEffect(Doorway level, int effect)
        => level.West.Add(new TriggerInstance(new RectangleInt2(2, 1, 2, 1)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort((ushort)effect), Timer = new TriggerParameterUshort(0) });

    private static WadMoveableId Moveable(uint slot)
        => new(slot);
}
